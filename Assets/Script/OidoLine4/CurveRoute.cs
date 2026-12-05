using System;
using System.Collections.Generic;
using UnityEngine;

namespace LineFour.Oido
{
    public sealed class CurveRoute : MonoBehaviour
    {
        const float TrainLength = 205.2f;
        const float WarningDistance = 120;
        const float HalfBogieSpacing = 6.55f; // The FBX axles are 5.5 m and 7.6 m from each car's pivot.
        const string AlignmentResource = "OidoAlignment";

        static TrackPath activePath;
        public static TrackPath Path => activePath ??= CreatePath(Resources.Load<TrackAlignment>(AlignmentResource));

        static TrackPath CreatePath(TrackAlignment alignment) =>
            alignment ? alignment.Build() : new TrackPath(null);

        public static void ResetPath() => activePath = null;

        sealed class Car
        {
            public LODGroup Lod;
            public Vector3 Center;
            public Quaternion RestRotation;
            public Quaternion RouteRotation;
        }

        readonly List<Car> cars = new List<Car>();
        readonly List<Mesh> generated = new List<Mesh>();

        RailwayTrack railway;

        public static Quaternion Heading(float source) => Path.Frame(source).Rotation;

        public static Vector3 Map(Vector3 source) => Path.Frame(source.z).Point(source.x, source.y);

        public static TrackFrame AtOffset(float source, float offset, bool reverse = false) =>
            RunningFrame(Path.TravelAt(source, reverse) + (reverse ? -offset : offset), reverse);

        internal static TrackFrame RunningFrame(float travel, bool reverse)
        {
            var frame = Path.AtTravel(travel, reverse);
            return reverse ? new TrackFrame(frame.Position, frame.Rotation * Quaternion.Euler(0, 180, 0)) : frame;
        }

        public static bool TryCurveLimit(float source, out float remaining, out int limitKmh, bool reverse = false) =>
            TryCurveLimitAtTravel(Path.TravelAt(source, reverse), out remaining, out limitKmh, reverse);


        static int GetCurveSpeed(float radius)
        {
            if (radius < 200f) return 40;
            if (radius < 400f) return 55;
            if (radius < 600f) return 70;
            if (radius < 800f) return 80;

            return 100;
        }

        static float GetCurveRadius(TrackPath path, float travel, bool reverse)
        {
            const float halfWindow = 25f;

            float a = Mathf.Max(0f, travel - halfWindow);
            float b = travel + halfWindow;

            Vector3 forwardA =
                path.AtTravel(a, reverse).Rotation * Vector3.forward;

            Vector3 forwardB =
                path.AtTravel(b, reverse).Rotation * Vector3.forward;

            forwardA.y = 0f;
            forwardB.y = 0f;

            if (forwardA.sqrMagnitude < 0.0001f ||
                forwardB.sqrMagnitude < 0.0001f)
                return float.PositiveInfinity;

            float angle = Vector3.Angle(forwardA, forwardB)
                          * Mathf.Deg2Rad;

            if (angle < 0.0001f)
                return float.PositiveInfinity;

            return (b - a) / angle;
        }

        internal static bool TryCurveLimitAtTravel(
            float travel,
            out float remaining,
            out int limitKmh,
            bool reverse = false)
        {
            const float lookAhead = 450f;
            const float sampleStep = 20f;
            const float deceleration = 0.8f;

            TrackPath path = Path;

            float bestAllowed = float.PositiveInfinity;

            remaining = 0f;
            limitKmh = 0;

            for (float ahead = -TrainLength;
                 ahead <= lookAhead;
                 ahead += sampleStep)
            {
                float sample = travel + (reverse ? -ahead : ahead);

                if (sample < 0f)
                    continue;

                float radius = GetCurveRadius(path, sample, reverse);
                int limit = GetCurveSpeed(radius);

                if (limit >= 100)
                    continue;

                float distance = Mathf.Max(0f, ahead - 25f);
                float speed = limit / 3.6f;

                float allowed = Mathf.Sqrt(
                    speed * speed +
                    2f * deceleration * distance
                );

                if (allowed < bestAllowed)
                {
                    bestAllowed = allowed;
                    remaining = distance;
                    limitKmh = limit;
                }
            }

            return limitKmh > 0;
        }


        public void Prepare(Line4Drive drive)
        {
            var alignment = Resources.Load<TrackAlignment>(AlignmentResource);
            activePath = CreatePath(alignment);
            var materials = alignment ? alignment.Materials : null;
            bool generateTrack = materials != null && Array.TrueForAll(materials, material => material);
            TrackFrame outbound = Path.OutboundTransform;
            Vector3 nose = drive.consist.position;
            RouteSceneGeometry.PrepareLayout(Path, drive.gameObject.scene);
            foreach (var group in drive.consist.GetComponentsInChildren<LODGroup>())
                cars.Add(new Car { Lod = group, Center = group.transform.position - nose, RestRotation = group.transform.rotation });
            cars.Sort((a, b) => b.Center.z.CompareTo(a.Center.z));
            if (cars.Count > 0)
            {
                foreach (var renderer in drive.consist.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!renderer.name.StartsWith("Console_")) continue;
                    var car = renderer.name.Contains("4954") ? cars[cars.Count - 1] : cars[0];
                    renderer.transform.SetParent(car.Lod.transform, true);
                }
                for (int i = 0; i < cars.Count; i++)
                {
                    var riders = drive.consist.Find("Saloon occupants " + (i + 1));
                    if (riders) riders.SetParent(cars[i].Lod.transform, true);
                }
            }

            foreach (var root in drive.gameObject.scene.GetRootGameObjects())
            {
                if (root == drive.gameObject || root == drive.consist.gameObject || root == drive.cabCamera.gameObject || root.GetComponent<Light>())
                    continue;
                if (root.GetComponent<AuthoredOidoRoute>()) continue;
                bool routeRoot = root.name == "Oido - Geumjeong" || root.name == "Geumjeong - Jinjeop";
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!filter.gameObject.activeInHierarchy) continue;
                    if (generateTrack && Path.Structures.HasMapData && RouteSceneGeometry.IsLegacyCorridor(filter))
                    {
                        filter.GetComponent<MeshRenderer>().enabled = false;
                        continue;
                    }
                    if (generateTrack && routeRoot && RouteSceneGeometry.IsLegacyTrack(filter))
                    {
                        filter.GetComponent<MeshRenderer>().enabled = false;
                        continue;
                    }
                    WarpMesh(filter, root.name != "역세권 상가");
                }
                // Preserve the authored local transforms used by screen doors and station assets.
                var t = root.transform;
                t.SetPositionAndRotation(outbound.Position + outbound.Rotation * t.position, outbound.Rotation * t.rotation);
                // Running rails must remain visible independently from station distance culling.
                if (routeRoot)
                    foreach (var rail in root.GetComponentsInChildren<AuthoredRailSection>())
                        if (rail.TryGetRange(Path, out _)) rail.transform.SetParent(t, true);
                foreach(var lod in root.GetComponentsInChildren<LODGroup>(true)){
                    if(!lod.enabled)continue;
                    float size=lod.size;lod.RecalculateBounds();lod.size=root.name=="역세권 상가"?25:size;
                }
            }
            if (generateTrack) railway = new RailwayTrack(Path, transform, materials);
            ShowTrack(nose.z, drive.cabCamera.farClipPlane);
            PlaceTrain(nose);
            if(!drive.GetComponent<RouteStationVisibility>())drive.gameObject.AddComponent<RouteStationVisibility>();
            if(RouteVisualStyle.Load()&&!drive.cabCamera.GetComponent<RouteImageGrade>())drive.cabCamera.gameObject.AddComponent<RouteImageGrade>();
        }

        public void ShowTrack(float source, float viewDistance) => railway?.ShowAround(source, viewDistance);

        void WarpMesh(MeshFilter filter, bool followElevation)
        {
            var mesh=RouteSceneGeometry.Apply(Path,filter,followElevation);
            if(mesh)generated.Add(mesh);
        }

        public void PlaceTrain(Vector3 nose, bool reverse = false)
        {
            float travel = Path.TravelAt(nose.z, reverse);
            int direction = reverse ? -1 : 1;
            foreach (var car in cars)
            {
                float center = travel + direction * car.Center.z;
                float across = nose.x + car.Center.x;
                float height = nose.y + car.Center.y;
                Vector3 front = RunningFrame(center + direction * HalfBogieSpacing, reverse).Point(across, height);
                Vector3 rear = RunningFrame(center - direction * HalfBogieSpacing, reverse).Point(across, height);
                car.RouteRotation = Quaternion.LookRotation(front - rear);
                car.Lod.transform.SetPositionAndRotation((front + rear) * .5f, car.RouteRotation * car.RestRotation);
            }
        }

        public Vector3 CameraOnTrain(Vector3 nose, Vector3 eye, bool saloon, out Quaternion rotation, bool reverse = false)
        {
            Car nearest = null;
            float distance = float.MaxValue;
            foreach (var car in cars)
            {
                float gap = Mathf.Abs(eye.z - car.Center.z);
                car.Lod.ForceLOD(saloon && gap < 26 ? 0 : -1);
                if (gap >= distance) continue;
                nearest = car;
                distance = gap;
            }
            rotation = nearest != null ? nearest.RouteRotation : AtOffset(nose.z, eye.z, reverse).Rotation;
            return nearest != null ? nearest.Lod.transform.position + rotation * (eye - nearest.Center) :
                AtOffset(nose.z, eye.z, reverse).Point(nose.x + eye.x, nose.y + eye.y);
        }

        public void ResetLods()
        {
            foreach (var car in cars) car.Lod.ForceLOD(-1);
        }

        void OnDestroy()
        {
            railway?.Dispose();
            foreach (var mesh in generated) Destroy(mesh);
        }
    }
}
