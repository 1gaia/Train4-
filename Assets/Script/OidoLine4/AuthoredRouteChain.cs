using System;
using UnityEngine;

namespace LineFour.Oido
{
    [Serializable]
    public sealed class BlenderUpgradeManifest
    {
        [Serializable] public sealed class Model
        {
            public string asset;
            public Vector3 position;
            public float yaw;
            public int meshCount, triangles;
            public string[] hidden;
        }

        [Serializable] public sealed class Station
        {
            public string name, stop;
            public int model, track;
            public bool right;
        }

        [Serializable] public sealed class Track
        {
            [Serializable] public sealed class Sample { public float distance; public Vector3 position, forward; }
            public float[] stops;
            public Sample[] samples;
        }

        public Model[] segments;
        public Station[] stations;
        public Track main, parallel;
    }

    internal sealed class AuthoredRouteChain
    {
        readonly Line main, parallel;
        readonly BlenderUpgradeManifest.Station[] stations;
        readonly float parallelAtEnd;
        internal int LastStation => stations.Length - 1;
        internal float EndSource { get; }

        internal AuthoredRouteChain(TextAsset asset)
        {
            var data = JsonUtility.FromJson<BlenderUpgradeManifest>(asset.text);
            stations = data.stations;
            if (stations.Length < 2 || data.main.stops.Length != stations.Length || data.parallel.stops.Length != stations.Length)
                throw new FormatException("Blender route stations and distances do not agree.");
            main = new Line(data.main);
            parallel = new Line(data.parallel);
            EndSource = RouteSchedule.Stops[LastStation] + main.End - main.Stops[LastStation];
            var end = main.Frame(main.End);
            var delta = Quaternion.Inverse(end.Rotation) * (parallel.Frame(parallel.End).Position - end.Position);
            if (delta.x <= 0 || Mathf.Abs(delta.z) > .01f || Mathf.Abs(delta.y) > .01f)
                throw new FormatException("The Blender route tracks do not share the final connection plane.");
            parallelAtEnd = delta.x;
        }

        internal bool OpensRight(int station) => stations[station].right;
        internal float StopDistance(int station, bool other = false) => (other ? parallel : main).Stops[station];
        internal float End(bool other) => (other ? parallel : main).End;
        internal float TravelAt(float source, bool other) => (other ? parallel : main).TravelAt(source);
        internal float SourceAt(float travel, bool other) => (other ? parallel : main).SourceAt(travel);
        internal TrackFrame Frame(float travel, bool other = false) => (other ? parallel : main).Frame(travel);

        internal float ParallelOffsetAt(float source)
        {
            float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(EndSource, EndSource + 40, source));
            return Mathf.Lerp(parallelAtEnd, TrackPath.ParallelOffset, t);
        }

        sealed class Line
        {
            internal readonly float[] Stops;
            readonly float[] distances;
            readonly TrackFrame[] frames;
            internal float End => distances[^1];

            internal Line(BlenderUpgradeManifest.Track track)
            {
                Stops = track.stops;
                distances = new float[track.samples.Length];
                frames = new TrackFrame[distances.Length];
                for (int i = 0; i < distances.Length; i++)
                {
                    var sample = track.samples[i];
                    if (i > 0 && sample.distance <= distances[i - 1]) throw new FormatException("Blender track samples are unsorted.");
                    distances[i] = sample.distance;
                    var heading = Quaternion.LookRotation(sample.forward);
                    frames[i] = new TrackFrame(sample.position - heading * Vector3.up * TrackMesh.RailTop, heading);
                }
            }

            internal TrackFrame Frame(float travel)
            {
                if (travel >= distances[0]) return TrackPath.InterpolateFrame(travel, distances, frames);
                var start = frames[0];
                return new TrackFrame(start.Position + start.Rotation * Vector3.forward * (travel - distances[0]), start.Rotation);
            }

            internal float TravelAt(float source)
            {
                if (source <= 0) return source;
                int n = TrackPath.Section(source);
                if (n >= Stops.Length - 1) return Stops[^1] + source - RouteSchedule.Stops[Stops.Length - 1];
                float offset = source - RouteSchedule.Stops[n];
                float stretchEnd = RouteSchedule.Stops[n + 1] - RouteSchedule.Stops[n] - 225;
                float t = Mathf.InverseLerp(60, stretchEnd, offset);
                return Stops[n] + offset + Extra(n) * t * t * (3 - 2 * t);
            }

            internal float SourceAt(float travel)
            {
                if (travel <= 0) return travel;
                int n = Array.BinarySearch(Stops, travel);
                if (n >= 0) return RouteSchedule.Stops[n];
                n = ~n - 1;
                float offset = travel - Stops[n];
                float start = RouteSchedule.Stops[n];
                if (n == Stops.Length - 1 || offset <= 60) return start + offset;
                float end = RouteSchedule.Stops[n + 1] - 225;
                if (offset >= end - start + Extra(n)) return start + offset - Extra(n);
                float low = start + 60, high = end;
                for (int i = 0; i < 22; i++)
                {
                    float mid = (low + high) * .5f;
                    if (TravelAt(mid) < travel) low = mid; else high = mid;
                }
                return (low + high) * .5f;
            }

            float Extra(int section) => Stops[section + 1] - Stops[section] - (RouteSchedule.Stops[section + 1] - RouteSchedule.Stops[section]);
        }
    }
}
