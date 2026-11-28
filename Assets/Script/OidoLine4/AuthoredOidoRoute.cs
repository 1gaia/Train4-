using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace LineFour.Oido
{
    // This scene root already occupies final world coordinates. Its FBX is drawn as imported.
    [DisallowMultipleComponent]
    public sealed class AuthoredOidoRoute : MonoBehaviour { }

    internal sealed class AuthoredOidoApproach
    {
        const float OidoFrontStopDistance = 248;
        const float JeongwangDepartureLength = 48;
        const float ParallelJoinLength = 40;
        internal readonly TrackFrame[] Frames;
        internal readonly float[] Distances;
        internal readonly Vector3 ModelPosition;
        internal readonly Quaternion ModelRotation;
        internal readonly float EndSource;
        readonly float parallelAtEnd;

        internal AuthoredOidoApproach(TextAsset forward, TextAsset reverse)
        {
            var samples = Read(forward);
            var returning = Read(reverse);
            int first = StopIndex(samples, OidoFrontStopDistance);
            int last = StopIndex(samples, samples[^1].distance - JeongwangDepartureLength);
            var origin = samples[first];
            ModelRotation = Quaternion.Inverse(Quaternion.LookRotation(origin.direction));
            ModelPosition = Vector3.up * TrackMesh.RailTop - ModelRotation * origin.point;
            Frames = new TrackFrame[last - first + 1];
            Distances = new float[Frames.Length];
            for (int i = first; i <= last; i++)
            {
                var sample = samples[i];
                var heading = Quaternion.LookRotation(ModelRotation * sample.direction);
                var surface = ModelPosition + ModelRotation * sample.point;
                Frames[i - first] = new TrackFrame(surface - heading * Vector3.up * TrackMesh.RailTop, heading);
                Distances[i - first] = sample.distance - origin.distance;
            }
            float runout = samples[^1].distance - samples[last].distance;
            EndSource = RouteSchedule.Stops[1] + runout;
            var end = ModelPosition + ModelRotation * samples[^1].point;
            var opposite = ModelPosition + ModelRotation * returning[0].point;
            var delta = Quaternion.Inverse(Frames[^1].Rotation) * (opposite - end);
            if (delta.x <= 0 || Mathf.Abs(delta.z) > .01f || Mathf.Abs(delta.y) > .01f)
                throw new InvalidDataException("The two supplied rails do not share the Jeongwang end plane.");
            parallelAtEnd = delta.x;
        }

        internal float ParallelOffsetAt(float source)
        {
            float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(EndSource, EndSource + ParallelJoinLength, source));
            return Mathf.Lerp(parallelAtEnd, TrackPath.ParallelOffset, t);
        }

        static int StopIndex((float distance, Vector3 point, Vector3 direction)[] samples, float distance)
        {
            int index = Array.FindIndex(samples, row => Mathf.Abs(distance - row.distance) < .002f);
            if (index < 0) throw new InvalidDataException("Missing Blender route stop sample at " + distance);
            return index;
        }

        static (float distance, Vector3 point, Vector3 direction)[] Read(TextAsset csv)
        {
            if (!csv) throw new InvalidDataException("Both Blender route CSVs are required.");
            var samples = new List<(float distance, Vector3 point, Vector3 direction)>();
            using var reader = new StringReader(csv.text);
            reader.ReadLine();
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var columns = line.Split(',');
                if (columns.Length != 7) throw new InvalidDataException("Invalid track row in " + csv.name);
                var values = Array.ConvertAll(columns, column => float.Parse(column, CultureInfo.InvariantCulture));
                var direction = new Vector3(values[4], values[5], values[6]);
                if (Array.Exists(values, value => !float.IsFinite(value)) || direction.sqrMagnitude < .9f ||
                    (samples.Count > 0 && values[0] <= samples[^1].distance))
                    throw new InvalidDataException("Invalid distance or direction in " + csv.name);
                samples.Add((values[0], new Vector3(values[1], values[2], values[3]), direction));
            }
            if (samples.Count < 3) throw new InvalidDataException("Track CSV is empty: " + csv.name);
            return samples.ToArray();
        }
    }
}
