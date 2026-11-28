using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LineFour.Oido
{
    public sealed class RailwayTrack : IDisposable
    {
        const float ChunkLength = 100;
        readonly TrackPath path;
        readonly Transform root;
        readonly Material[] materials;
        readonly Dictionary<int, MeshFilter> chunks = new Dictionary<int, MeshFilter>();
        readonly List<int> expired = new List<int>();
        readonly float start, end;
        readonly CatenaryProfile catenary;
        readonly Vector2[] authoredRanges;
        int previousFirst = -1, previousLast = -1;

        public RailwayTrack(TrackPath path, Transform parent, Material[] materials)
        {
            this.path = path;
            catenary=CatenaryProfile.Load();
            var style=RouteVisualStyle.Load();
            this.materials = style ? style.TrackMaterials : new[]{materials[0],materials[1],materials[2],materials[3],materials[0],materials[2],materials[0]};
            root = new GameObject("Generated double track").transform;
            root.SetParent(parent, false);
            start = path.GeneratedTrackStart;
            end = path.TravelAt(TrackPath.SourceEnd);
            var ranges = new List<Vector2>(path.RestoredRailRanges);
            if (path.UsesPrecisionStations && IsCompleteStrip(path.PrecisionRailStrip))
            {
                var frame = path.Frame(RouteSchedule.Stops[2]);
                var strip = UnityEngine.Object.Instantiate(path.PrecisionRailStrip, root);
                strip.name = "Authored Singil–Ansan rails";
                strip.transform.SetPositionAndRotation(frame.Position, frame.Rotation);
                ranges.Add(new Vector2(path.PrecisionRailStart, path.PrecisionRailEnd));
            }
            // Only suppress generated rails where a complete rendered replacement exists.
            ranges.Sort((a, b) => a.x.CompareTo(b.x));
            authoredRanges = ranges.ToArray();
        }

        internal static bool IsCompleteStrip(GameObject prefab)
        {
            if (!prefab || !prefab.activeSelf) return false;
            const int chunkCount = 27;
            var sections = new bool[chunkCount];
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.name.StartsWith("RailStrip_", StringComparison.Ordinal)) continue;
                if (!int.TryParse(filter.name.Substring(10), out int index) || index < 0 || index >= chunkCount ||
                    sections[index] || !filter.sharedMesh || filter.sharedMesh.vertexCount == 0 ||
                    !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) return false;
                sections[index] = true;
            }
            return Array.TrueForAll(sections, present => present);
        }

        public void ShowAround(float source, float cameraRange)
        {
            float travel = path.TravelAt(source);
            int first = Mathf.Max(0, Mathf.FloorToInt((travel - cameraRange - 240 - start) / ChunkLength));
            int last = Mathf.Min(Mathf.CeilToInt((end - start) / ChunkLength) - 1,
                Mathf.FloorToInt((travel + cameraRange + 120 - start) / ChunkLength));
            if (first == previousFirst && last == previousLast) return;

            for (int number = first; number <= last; number++)
            {
                if (chunks.ContainsKey(number)) continue;
                float from = start + number * ChunkLength;
                float to = Mathf.Min(end, from + ChunkLength);
                var chunk = new GameObject("Track chunk " + number, typeof(MeshFilter), typeof(MeshRenderer));
                chunk.transform.SetParent(root, false);
                var filter = chunk.GetComponent<MeshFilter>();
                var renderer = chunk.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                filter.sharedMesh = TrackMesh.Build(path, from, to, out Vector3 origin, authoredRanges);
                chunk.transform.position = origin;
                filter.sharedMesh.UploadMeshData(true);
                if (path.Structures.HasMapData)
                {
                    var corridor = new GameObject("Track environment", typeof(MeshFilter), typeof(MeshRenderer));
                    corridor.transform.SetParent(chunk.transform, false);
                    var environment = RailwayCorridor.Build(path, from, to,!catenary);
                    corridor.GetComponent<MeshFilter>().sharedMesh = environment;
                    var environmentRenderer = corridor.GetComponent<MeshRenderer>();
                    environmentRenderer.sharedMaterials = materials;
                    environmentRenderer.shadowCastingMode = ShadowCastingMode.On;
                    environment.UploadMeshData(true);
                }
                if(catenary){
                    var detailMesh=CatenaryMesh.Build(catenary,path,from,to,false);
                    if(detailMesh.vertexCount>0){
                    var near=new GameObject("Provided catenary",typeof(MeshFilter),typeof(MeshRenderer));near.transform.SetParent(chunk.transform,false);
                    near.GetComponent<MeshFilter>().sharedMesh=detailMesh;
                    var nearRenderer=near.GetComponent<MeshRenderer>();nearRenderer.sharedMaterials=catenary.Materials;nearRenderer.shadowCastingMode=ShadowCastingMode.Off;
                    var far=new GameObject("Catenary LOD",typeof(MeshFilter),typeof(MeshRenderer));far.transform.SetParent(near.transform,false);
                    far.GetComponent<MeshFilter>().sharedMesh=CatenaryMesh.Build(catenary,path,from,to,true);
                    var farRenderer=far.GetComponent<MeshRenderer>();farRenderer.sharedMaterials=catenary.Materials;farRenderer.shadowCastingMode=ShadowCastingMode.Off;
                    var lod=near.AddComponent<LODGroup>();
                    lod.SetLODs(new[]{new LOD(.07f,new Renderer[]{nearRenderer}),new LOD(.001f,new Renderer[]{farRenderer})});
                    lod.fadeMode=LODFadeMode.CrossFade;lod.animateCrossFading=true;lod.RecalculateBounds();lod.size=26;
                    near.GetComponent<MeshFilter>().sharedMesh.UploadMeshData(true);far.GetComponent<MeshFilter>().sharedMesh.UploadMeshData(true);
                    }else DestroyGenerated(detailMesh);
                }
                chunks.Add(number, filter);
            }
            expired.Clear();
            foreach (var entry in chunks)
                if (entry.Key < first || entry.Key > last) expired.Add(entry.Key);
            foreach (int number in expired)
            {
                Release(chunks[number]);
                chunks.Remove(number);
            }
            previousFirst = first;
            previousLast = last;
        }

        static void Release(MeshFilter filter)
        {
            if (!filter) return;
            foreach (var mesh in filter.GetComponentsInChildren<MeshFilter>(true))
                DestroyGenerated(mesh.sharedMesh);
            DestroyGenerated(filter.gameObject);
        }

        static void DestroyGenerated(UnityEngine.Object value){
            if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);
        }

        public void Dispose()
        {
            foreach (var chunk in chunks.Values) Release(chunk);
            chunks.Clear();
            if (root) DestroyGenerated(root.gameObject);
        }
    }

    public static class TrackMesh
    {
        public const float Gauge = 1.435f;
        public const float HeadHalfWidth = .0355f;
        public const float RailCenter = Gauge * .5f + HeadHalfWidth;
        public const float RailSeat = .065f;
        public const float RailTop = .2275f;
        public const float SleeperWidth = 2.43f;
        public const float SleeperDepth = .255f;
        public const float SleeperBottom = -.105f;
        const float SweepStep = .75f;

        internal static readonly Vector2[] RailProfile = {
            new Vector2(-.0685f, RailSeat), new Vector2(.0685f, RailSeat),
            new Vector2(.0685f, .088f), new Vector2(.012f, .111f),
            new Vector2(.012f, .181f), new Vector2(HeadHalfWidth, .193f),
            new Vector2(HeadHalfWidth, RailTop), new Vector2(-HeadHalfWidth, RailTop),
            new Vector2(-HeadHalfWidth, .193f), new Vector2(-.012f, .181f),
            new Vector2(-.012f, .111f), new Vector2(-.0685f, .088f)
        };
        static readonly Vector2[] FoundationProfile = {
            new Vector2(-3.65f, -.66f), new Vector2(8.95f, -.66f),
            new Vector2(8.95f, -.30f), new Vector2(-3.65f, -.30f)
        };
        static readonly Vector2[] BallastProfile = {
            new Vector2(-1.61f, -.33f), new Vector2(6.91f, -.33f),
            new Vector2(6.68f, -.095f), new Vector2(-1.38f, -.095f)
        };
        static readonly Vector2[] SourceBallastSupport = {
            new Vector2(-1.72f, -.31f), new Vector2(1.72f, -.31f),
            new Vector2(1.72f, -.048f), new Vector2(-1.72f, -.048f)
        };
        static readonly Vector3[] Axes = { Vector3.right, Vector3.up, Vector3.forward };

        // Half-open ranges keep a single continuous sleeper grid across chunk boundaries.
        public static void SleeperRange(TrackPath path, float from, float to, bool parallel, out int first, out int end)
        {
            if (parallel)
            {
                from = path.TravelAt(path.SourceAt(from), true);
                to = path.TravelAt(path.SourceAt(to), true);
            }
            first = Mathf.CeilToInt(from / path.SleeperSpacing);
            end = Mathf.CeilToInt(to / path.SleeperSpacing);
        }

        public static Mesh Build(TrackPath path, float from, float to, out Vector3 origin) =>
            Build(path, from, to, out origin, Array.Empty<Vector2>());

        internal static Mesh Build(TrackPath path, float from, float to, out Vector3 origin, Vector2[] authoredRanges)
        {
            origin = path.AtTravel(from).Position;
            var builder = new Builder(origin);
            var samples=RouteMeshSampling.Rows(from,to,SweepStep);
            var frames = new TrackFrame[samples.Length];
            for (int i = 0; i < samples.Length; i++) frames[i] = path.AtTravel(samples[i]);
            builder.Sweep(frames, FoundationProfile, 0, 0,samples);
            if (authoredRanges.Length == 0)
                BuildRunningRails(path, builder, from, to, frames, samples);
            else
            {
                float cursor = from;
                foreach (var range in authoredRanges)
                {
                    float a = Mathf.Max(cursor, range.x), b = Mathf.Min(to, range.y);
                    if (b <= a) continue;
                    if (a > cursor) BuildRunningRails(path, builder, cursor, a);
                    var rows = RouteMeshSampling.Rows(a, b, SweepStep);
                    var supports = Array.ConvertAll(rows, distance => path.AtTravel(distance));
                    builder.Sweep(supports, SourceBallastSupport, 0, 0, rows);
                    builder.Sweep(supports, SourceBallastSupport, TrackPath.ParallelOffset, 0, rows);
                    cursor = b;
                }
                if (cursor < to) BuildRunningRails(path, builder, cursor, to);
            }
            path.StationTracks?.Add(builder, from, to);
            return builder.Finish();
        }

        static void BuildRunningRails(TrackPath path, Builder builder, float from, float to,
            TrackFrame[] frames = null, float[] samples = null)
        {
            if (samples == null)
            {
                samples = RouteMeshSampling.Rows(from, to, SweepStep);
                frames = new TrackFrame[samples.Length];
                for (int i = 0; i < samples.Length; i++) frames[i] = path.AtTravel(samples[i]);
            }
            builder.Sweep(frames, BallastProfile, 0, 1,samples);
            for (int track = 0; track < 2; track++)
            {
                bool parallel = track == 1;
                float offset = track * TrackPath.ParallelOffset;
                var railFrames = frames;
                if (parallel && !Mathf.Approximately(path.ParallelOffsetAtSource(path.SourceAt(from)), TrackPath.ParallelOffset))
                {
                    railFrames = new TrackFrame[frames.Length];
                    for (int i = 0; i < frames.Length; i++)
                        railFrames[i] = new TrackFrame(frames[i].Point(path.ParallelOffsetAtSource(path.SourceAt(samples[i])), 0), frames[i].Rotation);
                    offset = 0;
                }
                builder.Sweep(railFrames, RailProfile, offset - RailCenter, 2,samples);
                builder.Sweep(railFrames, RailProfile, offset + RailCenter, 2,samples);
                SleeperRange(path, from, to, parallel, out int first, out int end);
                for (int index = first; index < end; index++)
                {
                    float travel = index * path.SleeperSpacing;
                    var frame = path.AtTravel(travel, parallel);
                    if (path.StationTracks != null) path.StationTracks.MainSleeper(builder, frame, travel, parallel);
                    else builder.Sleeper(frame);
                }
            }
        }

        internal sealed class Builder
        {
            readonly Vector3 origin;
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int>[] faces = { new(),new(),new(),new(),new(),new(),new() };

            internal Builder(Vector3 origin) => this.origin = origin;

            internal void Sweep(TrackFrame[] frames, Vector2[] profile, float offset, int material,float[] along=null)
            {
                float perimeter=0;
                for (int side = 0; side < profile.Length; side++)
                {
                    Vector2 a = profile[side], b = profile[(side + 1) % profile.Length];
                    Vector2 edge = b - a;
                    Vector3 normal = new Vector3(edge.y, -edge.x, 0).normalized;
                    int start = vertices.Count;
                    for (int row = 0; row < frames.Length; row++)
                    {
                        TrackFrame frame = frames[row];
                        vertices.Add(frame.Point(offset + a.x, a.y) - origin);
                        vertices.Add(frame.Point(offset + b.x, b.y) - origin);
                        Vector3 n = frame.Rotation * normal;
                        normals.Add(n);
                        normals.Add(n);
                        float distance=along!=null?along[row]:frame.Position.z;
                        uv.Add(new Vector2(perimeter,distance));
                        uv.Add(new Vector2(perimeter+edge.magnitude,distance));
                        if (row > 0)
                        {
                            int i = start + (row - 1) * 2;
                            Quad(faces[material], i, i + 1, i + 3, i + 2);
                        }
                    }
                    perimeter+=edge.magnitude;
                }
            }

            internal void Sleeper(TrackFrame frame) =>
                Box(frame, new Vector3(0, (RailSeat + SleeperBottom) * .5f, 0),
                    new Vector3(SleeperWidth, RailSeat - SleeperBottom, SleeperDepth), 3);

            internal void Ribbon(TrackFrame[] frames,float[] left,float[] right,float height,int material,float[] along,float[] leftLift=null,float[] rightLift=null)
            {
                int first=vertices.Count;
                for(int row=0;row<frames.Length;row++){
                    float l=leftLift?[row]??0,r=rightLift?[row]??0;
                    vertices.Add(frames[row].Point(left[row],height+l)-origin);
                    vertices.Add(frames[row].Point(right[row],height+r)-origin);
                    var normal=frames[row].Rotation*new Vector3(l-r,Mathf.Max(.01f,right[row]-left[row]),0).normalized;
                    normals.Add(normal);normals.Add(normal);
                    uv.Add(new Vector2(left[row],along[row]));uv.Add(new Vector2(right[row],along[row]));
                    if(row>0){int i=first+(row-1)*2;Quad(faces[material],i,i+2,i+3,i+1);}
                }
            }

            internal void Box(TrackFrame frame, Vector3 localCenter, Vector3 size, int material)
            {
                Vector3 half = size * .5f;
                Vector3 center = frame.Position + frame.Rotation * localCenter - origin;
                for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 n = frame.Rotation * Axes[axis] * sign;
                    Vector3 face = center + n * half[axis];
                    Vector3 u = frame.Rotation * Axes[(axis + 1) % 3] * half[(axis + 1) % 3];
                    Vector3 v = frame.Rotation * Axes[(axis + 2) % 3] * (half[(axis + 2) % 3] * sign);
                    int i = vertices.Count;
                    vertices.Add(face - u - v);
                    vertices.Add(face + u - v);
                    vertices.Add(face + u + v);
                    vertices.Add(face - u + v);
                    for (int j = 0; j < 4; j++) normals.Add(n);
                    float width=size[(axis+1)%3],height=size[(axis+2)%3];
                    uv.Add(Vector2.zero);uv.Add(new Vector2(width,0));uv.Add(new Vector2(width,height));uv.Add(new Vector2(0,height));
                    Quad(faces[material], i, i + 1, i + 2, i + 3);
                }
            }

            static void Quad(List<int> indices, int a, int b, int c, int d)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
                indices.Add(a);
                indices.Add(c);
                indices.Add(d);
            }

            internal Mesh Finish()
            {
                var mesh = new Mesh { name = "Standard gauge double track" };
                if (vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0,uv);
                mesh.subMeshCount = faces.Length;
                for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }
    }
}
