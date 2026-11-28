using UnityEngine;

namespace LineFour.Oido
{
    // Restore the outer tracks beside the two islands in OidoStation_Compact.
    // The approach connections are game approximations, not a surveyed turnout plan.
    internal sealed class OidoStationTracks
    {
        const float SharedSleeperThreshold = 2.6f;
        const float SampleStep = .5f;
        readonly TrackPath path;
        readonly Branch[] branches;
        static readonly Vector2[] Foundation = {
            new Vector2(-2.05f,-.6608f),new Vector2(2.05f,-.6608f),
            new Vector2(2.05f,-.3008f),new Vector2(-2.05f,-.3008f)
        };
        static readonly Vector2[] Ballast = {
            new Vector2(-1.61f,-.3295f),new Vector2(1.61f,-.3295f),
            new Vector2(1.38f,-.0945f),new Vector2(-1.38f,-.0945f)
        };

        internal OidoStationTracks(TrackPath path)
        {
            this.path = path;
            branches = new[] {
                new Branch(path, 0, -8.34f, 30, 210),
                new Branch(path, TrackPath.ParallelOffset, 13.64f, 65, 255)
            };
        }

        internal void Add(TrackMesh.Builder builder, float from, float to)
        {
            foreach (var branch in branches)
            {
                float start = Mathf.Max(from, branch.Start), end = Mathf.Min(to, branch.End);
                if (end <= start) continue;
                int steps = Mathf.Max(1, Mathf.CeilToInt((end - start) / .75f));
                var frames = new TrackFrame[steps + 1];
                var distances=new float[frames.Length];
                for (int i = 0; i <= steps; i++)
                {
                    float at=Mathf.Lerp(start,end,(float)i/steps);
                    frames[i]=branch.Frame(at);distances[i]=branch.DistanceAt(at);
                }
                builder.Sweep(frames, Foundation, 0, 0,distances);
                builder.Sweep(frames, Ballast, 0, 1,distances);
                builder.Sweep(frames, TrackMesh.RailProfile, -TrackMesh.RailCenter, 2,distances);
                builder.Sweep(frames, TrackMesh.RailProfile, TrackMesh.RailCenter, 2,distances);

                // Each branch owns one continuous arc-length sleeper grid across chunks.
                int first = Mathf.CeilToInt(branch.DistanceAt(start) / path.SleeperSpacing);
                int last = Mathf.CeilToInt(branch.DistanceAt(end) / path.SleeperSpacing);
                for (int i = first; i < last; i++)
                {
                    float travel = branch.TravelAt(i * path.SleeperSpacing);
                    if (branch.Gap(travel) < SharedSleeperThreshold) continue;
                    builder.Sleeper(branch.Frame(travel));
                }
            }
        }

        internal void MainSleeper(TrackMesh.Builder builder, TrackFrame frame, float travel, bool parallel)
        {
            var branch = branches[parallel ? 1 : 0];
            if (travel < branch.Start - 1 || travel > branch.End + 5)
            {
                builder.Sleeper(frame);
                return;
            }
            float main = parallel ? path.TravelAt(path.SourceAt(travel, true)) : travel;
            float gap = branch.Gap(main);
            if (main < branch.Start || main >= branch.End || gap >= SharedSleeperThreshold)
            {
                builder.Sleeper(frame);
                return;
            }
            float delta = branch.Offset(main) - branch.MainOffset;
            builder.Box(frame, new Vector3(delta * .5f, (TrackMesh.RailSeat + TrackMesh.SleeperBottom) * .5f, 0),
                new Vector3(TrackMesh.SleeperWidth + gap, TrackMesh.RailSeat - TrackMesh.SleeperBottom, TrackMesh.SleeperDepth), 3);
        }

        sealed class Branch
        {
            readonly TrackPath path;
            readonly float outer, taperStart;
            readonly float[] travel, distance;
            internal float MainOffset { get; }
            internal float Start => TrackPath.SourceStart;
            internal float End { get; }

            internal Branch(TrackPath path, float main, float outer, float taperStart, float end)
            {
                this.path = path;
                MainOffset = main;
                this.outer = outer;
                this.taperStart = taperStart;
                End = end;
                int steps = Mathf.CeilToInt((End - Start) / SampleStep);
                travel = new float[steps + 1];
                distance = new float[steps + 1];
                Vector3 previous = Position(Start);
                double length = 0;
                for (int i = 0; i <= steps; i++)
                {
                    float at = Mathf.Lerp(Start, End, (float)i / steps);
                    Vector3 point = Position(at);
                    if (i > 0) length += Vector3.Distance(previous, point);
                    travel[i] = at;
                    distance[i] = (float)length;
                    previous = point;
                }
            }

            internal float Offset(float at)
            {
                float t = Mathf.InverseLerp(taperStart, End, at);
                float blend = t * t * t * (10 + t * (-15 + 6 * t));
                return Mathf.Lerp(outer, MainOffset, blend);
            }

            internal float Gap(float at) => Mathf.Abs(Offset(at) - MainOffset);
            Vector3 Position(float at) => path.AtTravel(at).Point(Offset(at), 0);

            internal TrackFrame Frame(float at)
            {
                Vector3 tangent = Position(at + .1f) - Position(at - .1f);
                return new TrackFrame(Position(at), Quaternion.LookRotation(tangent));
            }

            internal float DistanceAt(float at) => TrackPath.InterpolateDistance(at, travel, distance);
            internal float TravelAt(float length) => TrackPath.InterpolateDistance(length, distance, travel);
        }
    }
}
