using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineFour.Oido
{
    // Rendering-only road/terrain contract. It does not modify the railway path.
    public sealed class RouteSurfaceLayout
    {
        public const float StreetCenter = 22;
        public const float InnerGroundEdge = 13.15f;
        public const float GroundDepth = .17f;
        readonly float[] west = new float[RouteSchedule.Stops.Length];
        readonly float[] east = new float[RouteSchedule.Stops.Length];

        public RouteSurfaceLayout(Scene scene)
        {
            for (int i = 0; i < west.Length; i++) west[i] = east[i] = StreetCenter;
            if (!scene.IsValid()) return;
            foreach (var root in scene.GetRootGameObjects())
            {
            if(root.name!="Oido - Geumjeong"&&root.name!="Geumjeong - Jinjeop")continue;
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                int station = Array.FindIndex(RouteSchedule.Ids, id => transform.name.StartsWith(id + " ", StringComparison.Ordinal));
                if (station < 0 || !transform.gameObject.activeInHierarchy) continue;
                foreach (var renderer in transform.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!renderer.enabled || renderer.name.Contains("Ground") || renderer.name.Contains("Landscape") ||
                        renderer.name.Contains("Trackside") || renderer.name == "Stop10") continue;
                    var bounds = renderer.bounds;
                    west[station] = Mathf.Max(west[station], -bounds.min.x + 9.5f);
                    east[station] = Mathf.Max(east[station], bounds.max.x - TrackPath.ParallelOffset + 9.5f);
                }
            }
            }
        }

        // Bring the outer street rows in around Oido. The transfer forecourt
        // and the inner streets retain the spacing defined by the station model.
        public static float RearStreetAdjustment(float source, bool right)
        {
            float weight = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(45, 310, source));
            return -(right ? 11 : 17) * weight;
        }

        public static float BuildingDatum(float source)
        {
            var stops = RouteSchedule.Stops;
            if(StationGroundProfile.Load()&&source<stops[9]){
                int previous=TrackPath.Section(source);if(previous<0)return Datum(0);
                int nextStation=Mathf.Min(previous+1,stops.Length-1);
                float t=Mathf.InverseLerp(stops[previous]+90,stops[nextStation]-285,source);
                t=t*t*t*(10+t*(-15+6*t));
                return Mathf.Lerp(Datum(previous),Datum(nextStation),t);
            }
            int next = Array.FindIndex(stops, stop => source <= stop + 30);
            if (next <= 0) return Datum(next == 0 ? 0 : stops.Length - 1);
            return Mathf.Lerp(Datum(next - 1), Datum(next), (source - stops[next - 1] - 30) / 125);
        }

        static float Datum(int station) => StationGroundProfile.TryDatum(station,out float value)?value:RouteSchedule.Tunnel(station) ? 7.52f : -.42f;
        public static float GroundHeight(float source) => BuildingDatum(source) - GroundDepth;

        internal static float PrecisionGroundAdjustment(TrackPath path, float source)
        {
            if (!path.UsesPrecisionStations) return 0;
            float ansan = RouteSchedule.Stops[3];
            float enter = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ansan - 315, ansan - 245, source));
            float leave = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(ansan + 120, ansan + 250, source));
            return Mathf.Min(path.ElevationAt(source), path.PrecisionAnsanHeight) * enter * leave;
        }

        internal static float BuildingDatum(TrackPath path, float source) =>
            BuildingDatum(source) + PrecisionGroundAdjustment(path, source);

        public float Shift(float source, bool right)
        {
            var values = right ? east : west;
            var stops = RouteSchedule.Stops;
            int section = Array.BinarySearch(stops, source);
            if (section >= 0) return values[section] - StreetCenter;
            section = ~section - 1;
            if (section < 0) return values[0] - StreetCenter;
            if (section >= stops.Length - 1) return values[values.Length - 1] - StreetCenter;
            float t = Mathf.InverseLerp(stops[section] + 90, stops[section + 1] - 285, source);
            t = t * t * t * (10 + t * (-15 + 6 * t));
            return Mathf.Lerp(values[section], values[section + 1], t) - StreetCenter;
        }

        public Vector3 CityPoint(Vector3 authored)
        {
            bool right = authored.x > TrackPath.ParallelOffset * .5f;
            authored.x += (right ? 1 : -1) * Shift(authored.z, right);
            return authored;
        }

        public float GroundEdge(float source, bool right) => right
            ? TrackPath.ParallelOffset + InnerGroundEdge + Shift(source, true)
            : -InnerGroundEdge - Shift(source, false);
    }
}
