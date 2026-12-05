using System;
using System.Collections.Generic;
using UnityEngine;

namespace LineFour.Oido
{
    // Add a vertical profile to the existing map alignment. Distance tables for
    // both tracks include the grade, so sleepers and bogies use true 3D metres.
    internal sealed class TrackElevation
    {
        [Serializable] sealed class Data { public Point[] points; }
        [Serializable] sealed class Point { public float source, height; }
        readonly TrackPath path;
        readonly float[] sources, knots, heights;
        readonly float[] slopes;
        readonly DistanceMap main, parallel;
        internal float Start => sources[0];
        internal float End => sources[sources.Length - 1];

        internal static float OriginalHeightAt(TextAsset asset, float source)
        {
            var points = JsonUtility.FromJson<Data>(asset.text).points;
            for (int i = 1; i < points.Length; i++)
                if (source <= points[i].source)
                    return Mathf.SmoothStep(points[i - 1].height, points[i].height, Mathf.InverseLerp(points[i - 1].source, points[i].source, source));
            return 0;
        }

        internal TrackElevation(TrackPath path, TextAsset asset, Vector2[] precision = null, float resumeSource = 0)
        {
            this.path = path;
            var data = JsonUtility.FromJson<Data>(asset.text);
            if (data?.points == null || data.points.Length < 2)
                throw new FormatException("Missing Line4Elevation points");
            var merged = new List<Point>();
            var gradePositions = new List<float>();
            if (resumeSource > 0) merged.Add(new Point { source = resumeSource, height = OriginalHeightAt(asset, resumeSource) });
            if (precision != null)
            {
                float first = path.PlanTravelAt(RouteSchedule.Stops[2]);
                float last = path.PlanTravelAt(RouteSchedule.Stops[3]);
                float rawLength = precision[precision.Length - 1].x;
                foreach (var sample in precision)
                {
                    if (!float.IsFinite(sample.x) || !float.IsFinite(sample.y) ||
                        (gradePositions.Count > 0 && sample.x <= precision[gradePositions.Count - 1].x))
                        throw new FormatException("Invalid precision elevation sample.");
                    float at = Mathf.Lerp(first, last, sample.x / rawLength);
                    gradePositions.Add(at);
                    merged.Add(new Point { source = path.PlanSourceAt(at), height = Mathf.Max(0, sample.y) });
                }
                merged.Add(new Point { source = RouteSchedule.Stops[3] + 120, height = merged[merged.Count - 1].height });
            }
            foreach (var point in data.points)
                if (point.source > resumeSource && (precision == null || point.source > RouteSchedule.Stops[3] + 120)) merged.Add(point);
            sources = new float[merged.Count];
            knots = new float[sources.Length];
            heights = new float[sources.Length];
            slopes = new float[sources.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                var point = merged[i];
                if (!float.IsFinite(point.source) || !float.IsFinite(point.height) ||
                    point.source <= RouteSchedule.Stops[1] || point.source >= TrackPath.SourceEnd ||
                    point.height < 0 || (i > 0 && point.source <= sources[i - 1]))
                    throw new FormatException("Invalid Line4Elevation point " + i);
                sources[i] = point.source;
                knots[i] = path.PlanTravelAt(point.source);
                heights[i] = point.height;
            }
            if ((resumeSource == 0 && heights[0] != 0) || heights[heights.Length - 1] != 0)
                throw new FormatException("Elevation must meet the existing route at both ends");
            for (int i = 1; i < gradePositions.Count - 1; i++)
            {
                float before = (heights[i] - heights[i - 1]) / (knots[i] - knots[i - 1]);
                float after = (heights[i + 1] - heights[i]) / (knots[i + 1] - knots[i]);
                if (before * after > 0) slopes[i] = 2 * before * after / (before + after);
            }
            main = new DistanceMap(this, false);
            parallel = new DistanceMap(this, true);
        }

        internal bool Contains(float source) => source > Start && source < End;
        internal float HeightAt(float source) => HeightAtTravel(path.PlanTravelAt(source), out _);

        float HeightAtTravel(float travel, out float grade)
        {
            grade = 0;
            if (travel < knots[0] || travel >= knots[knots.Length - 1]) return 0;
            int upper = Array.BinarySearch(knots, travel);
            if (upper >= 0) { grade = slopes[upper]; return heights[upper]; }
            upper = ~upper;
            int lower = upper - 1;
            float length = knots[upper] - knots[lower];
            float t = (travel - knots[lower]) / length;
            float rise = heights[upper] - heights[lower];
            float lowSlope = slopes[lower], highSlope = slopes[upper];
            grade = rise * 6 * t * (1 - t) / length + lowSlope * (1 - 4 * t + 3 * t * t) + highSlope * (3 * t * t - 2 * t);
            return heights[lower] + rise * t * t * (3 - 2 * t) + length * t * (1 - t) * (lowSlope * (1 - t) - highSlope * t);
        }

        internal TrackFrame Apply(TrackFrame frame, float source)
        {
            float height = HeightAtTravel(path.PlanTravelAt(source), out float grade);
            if (height == 0 && grade == 0) return frame;
            Vector3 forward = frame.Rotation * Vector3.forward;
            forward.y += grade;
            return new TrackFrame(frame.Position + Vector3.up * height, Quaternion.LookRotation(forward));
        }

        internal float TravelAt(float flat, bool onParallel) => (onParallel ? parallel : main).Raised(flat);
        internal float PlanAt(float raised, bool onParallel) => (onParallel ? parallel : main).Flat(raised);

        sealed class DistanceMap
        {
            readonly float[] flat, raised;
            readonly float extra;

            internal DistanceMap(TrackElevation elevation, bool onParallel)
            {
                var path = elevation.path;
                float start = path.PlanTravelAt(elevation.Start, onParallel);
                float end = path.PlanTravelAt(elevation.End, onParallel);
                if (end <= start)
                {
                    flat = raised = new[] { start };
                    return;
                }
                int steps = Mathf.CeilToInt(end - start);
                flat = new float[steps + 1];
                raised = new float[steps + 1];
                float previousHeight = 0;
                double distance = start;
                for (int i = 0; i <= steps; i++)
                {
                    float travel = Mathf.Lerp(start, end, (float)i / steps);
                    float source = path.PlanSourceAt(travel, onParallel);
                    float height = elevation.HeightAt(source);
                    if (i > 0)
                    {
                        double run = travel - flat[i - 1];
                        double rise = height - previousHeight;
                        distance += Math.Sqrt(run * run + rise * rise);
                    }
                    flat[i] = travel;
                    raised[i] = (float)distance;
                    previousHeight = height;
                }
                extra = raised[steps] - flat[steps];
            }

            internal float Raised(float travel) => Convert(travel, flat, raised, extra);
            internal float Flat(float travel) => Convert(travel, raised, flat, -extra);

            static float Convert(float value, float[] from, float[] to, float extra)
            {
                if (value <= from[0]) return value;
                if (value >= from[from.Length - 1]) return value + extra;
                return TrackPath.InterpolateDistance(value, from, to);
            }
        }
    }
}
