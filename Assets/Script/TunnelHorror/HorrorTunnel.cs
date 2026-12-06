using System;
using System.Collections.Generic;
using LineFour.Oido;
using UnityEngine;

namespace LineFour.Horror
{
    internal sealed class HorrorLine
    {
        readonly TunnelSegment[] sections;
        readonly float[] starts;
        readonly TrackFrame[] origins;
        internal float Length => starts[^1];

        internal HorrorLine(TunnelSegment[] sections)
        {
            if (sections == null || sections.Length == 0) throw new ArgumentException("The tunnel has no segments.");
            this.sections = sections;
            starts = new float[sections.Length + 1];
            origins = new TrackFrame[sections.Length];
            origins[0] = new TrackFrame(Vector3.zero, Quaternion.identity);
            for (int i = 0; i < sections.Length; i++)
            {
                if (sections[i].length < 1 || sections[i].halfWidth < 4.5f)
                    throw new ArgumentException("A tunnel segment is too short or narrow.");
                if (i > 0) origins[i] = Evaluate(i - 1, sections[i - 1].length);
                starts[i + 1] = starts[i] + sections[i].length;
            }
        }

        int Find(float distance)
        {
            int index = Array.BinarySearch(starts, distance);
            if (index < 0) index = ~index - 1;
            return Mathf.Clamp(index, 0, sections.Length - 1);
        }

        internal TrackFrame At(float distance)
        {
            int i = Find(distance);
            return Evaluate(i, distance - starts[i]);
        }

        TrackFrame Evaluate(int index, float offset)
        {
            var origin = origins[index];
            var section = sections[index];
            float local = Mathf.Clamp(offset, 0, section.length);
            float curvature = section.turnDegrees * Mathf.Deg2Rad / section.length;
            if (Mathf.Abs(curvature) < .000001f)
                return new TrackFrame(origin.Point(0, 0) + origin.Rotation * Vector3.forward * offset, origin.Rotation);
            float angle = curvature * local;
            var position = origin.Position + origin.Rotation *
                new Vector3((1 - Mathf.Cos(angle)) / curvature, 0, Mathf.Sin(angle) / curvature);
            var rotation = origin.Rotation * Quaternion.Euler(0, angle * Mathf.Rad2Deg, 0);
            return new TrackFrame(position + rotation * Vector3.forward * (offset - local), rotation);
        }

        internal float Width(float distance)
        {
            const float taper = 26;
            int i = Find(distance);
            float x = distance - starts[i];
            float y = starts[i + 1] - distance;
            float width = sections[i].halfWidth;
            if (i > 0 && x < taper) return Mathf.Lerp((width + sections[i - 1].halfWidth) * .5f, width,
                Mathf.SmoothStep(0, 1, x / taper));
            if (i + 1 < sections.Length && y < taper) return Mathf.Lerp((width + sections[i + 1].halfWidth) * .5f, width,
                Mathf.SmoothStep(0, 1, y / taper));
            return width;
        }

        internal TunnelUse Use(float distance) => sections[Find(distance)].use;
        internal float SectionEnd(float distance) => starts[Find(distance) + 1];

        internal bool Secondary(float distance, out float offset)
        {
            int i = Find(distance);
            offset = SecondaryOffset(i, distance);
            return sections[i].secondTrack && distance < SecondaryEnd(i);
        }

        internal bool SecondarySpan(float from, float to, out float first, out float last, out float railEnd)
        {
            int i = Find((from + to) * .5f);
            railEnd = Mathf.Min(to, SecondaryEnd(i));
            first = SecondaryOffset(i, from);
            last = SecondaryOffset(i, railEnd);
            return sections[i].secondTrack && from < railEnd;
        }

        internal bool BufferBetween(float from, float to, out float distance, out float offset)
        {
            int i = Find((from + to) * .5f);
            distance = SecondaryEnd(i) - .72f;
            offset = SecondaryOffset(i, distance);
            return sections[i].secondTrack && SecondaryEnd(i) < starts[i + 1] &&
                from <= distance && distance < to;
        }

        float SecondaryEnd(int i) => i + 1 >= sections.Length || !sections[i + 1].secondTrack
            ? starts[i + 1] - Mathf.Min(8, sections[i].length * .18f) : starts[i + 1];

        float SecondaryOffset(int i, float distance)
        {
            const float parallel = 4.08f;
            if (sections[i].use != TunnelUse.Junction) return parallel;
            float entry = i > 0 && sections[i - 1].secondTrack ? parallel : 0;
            bool returnsToParallel = i + 1 < sections.Length && sections[i + 1].secondTrack;
            float exit = returnsToParallel ? parallel : 8.3f;
            float t = Mathf.InverseLerp(starts[i], SecondaryEnd(i), distance);
            float transition = Mathf.SmoothStep(entry, exit, t);
            return returnsToParallel ? transition + 4.22f * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 2) : transition;
        }
    }

    internal sealed class HorrorTunnel : IDisposable
    {
        internal const int ChunkLength = 48;
        static readonly Vector2[] Roof =
        {
            new Vector2(-1, -.24f), new Vector2(-1, 2.9f), new Vector2(-.86f, 4.35f),
            new Vector2(-.61f, 5.2f), new Vector2(-.28f, 5.65f), new Vector2(0, 5.75f),
            new Vector2(.28f, 5.65f), new Vector2(.61f, 5.2f), new Vector2(.86f, 4.35f),
            new Vector2(1, 2.9f), new Vector2(1, -.24f)
        };

        sealed class Chunk
        {
            internal GameObject root;
            internal readonly List<Mesh> meshes = new List<Mesh>();
            internal Light light;
        }
        readonly Dictionary<int, Chunk> active = new Dictionary<int, Chunk>();
        readonly List<int> retire = new List<int>();
        readonly Transform parent;
        readonly HorrorChapterSettings settings;
        int previous = -1;
        int previousViewer = -1;
        internal HorrorLine Line { get; }
        internal int Count => active.Count;

        internal HorrorTunnel(Transform parent, HorrorChapterSettings settings)
        {
            this.parent = parent;
            this.settings = settings;
            Line = new HorrorLine(settings.sections);
        }

        internal void Show(float distance, float viewerOffset = 0)
        {
            int center = Mathf.FloorToInt(distance / ChunkLength);
            int viewer = Mathf.FloorToInt((distance + viewerOffset) / ChunkLength);
            if (center == previous && viewer == previousViewer) return;
            previous = center;
            previousViewer = viewer;
            int first = Mathf.Max(Mathf.Min(center - 6, viewer - 5), 0);
            int end = Mathf.Min(center + 5, Mathf.CeilToInt(Line.Length / ChunkLength) - 1);
            // Create the adjoining geometry before freeing the chunk behind the player.
            for (int i = first; i <= end; i++) if (!active.ContainsKey(i)) active.Add(i, Build(i));
            retire.Clear();
            foreach (var pair in active)
            {
                if (pair.Key < first || pair.Key > end) retire.Add(pair.Key);
                else pair.Value.light.enabled = Mathf.Abs(pair.Key - viewer) <= 2;
            }
            foreach (int i in retire)
            {
                Destroy(active[i]);
                active.Remove(i);
            }
        }

        Chunk Build(int index)
        {
            var chunk = new Chunk { root = new GameObject($"Tunnel {index:00}") };
            chunk.root.transform.SetParent(parent, false);
            float first = index * ChunkLength;
            float end = Mathf.Min(first + ChunkLength, Line.Length);
            var lining = new Panels(chunk, settings.lining);
            var ground = new Panels(chunk, settings.darkConcrete);
            var stones = new Panels(chunk, settings.bed);
            var rails = new Panels(chunk, settings.rail);
            var ties = new Panels(chunk, settings.sleeper);
            var utilities = new Panels(chunk, settings.cable);
            var glow = new Panels(chunk, settings.emergencyGlass);
            for (float s = first; s < end;)
            {
                float next = Mathf.Min(Mathf.Min(s + 2, end), Line.SectionEnd(s));
                var a = Line.At(s);
                var b = Line.At(next);
                float aw = Line.Width(s);
                float bw = Line.Width(next);
                for (int j = 0; j < Roof.Length - 1; j++)
                {
                    Vector2 l = Roof[j], r = Roof[j + 1];
                    lining.Quad(a.Point(l.x * aw, l.y), a.Point(r.x * aw, r.y),
                        b.Point(r.x * bw, r.y), b.Point(l.x * bw, l.y), s / 4, next / 4, 1.4f);
                }
                ground.Strip(a, b, -aw, aw, -bw, bw, -.24f, s, next);
                stones.Strip(a, b, -1.72f, 1.72f, -1.72f, 1.72f, -.015f, s, next);
                Track(rails, a, b, s, next, 0, 0);
                if (Line.SecondarySpan(s, next, out float oa, out float ob, out float railEnd) && ob > .085f)
                {
                    var last = Line.At(railEnd);
                    Track(rails, a, last, s, railEnd, oa, ob);
                    if (oa > 3.24f)
                        stones.Strip(a, last, oa - 1.55f, oa + 1.55f, ob - 1.55f, ob + 1.55f, -.018f, s, railEnd);
                }
                if (Line.BufferBetween(s, next, out float at, out float offset))
                {
                    utilities.Bar(Line.At(at), Line.At(at + .31f), offset, offset, .79f, 2.34f, .26f, at, at + .31f);
                    glow.Bar(Line.At(at - .015f), Line.At(at + .028f), offset, offset, .81f, 1.85f, .089f, at, at + .043f);
                }
                utilities.Bar(a, b, -aw + 1.05f, -bw + 1.05f, .16f, .054f, .32f, s, next);
                utilities.Bar(a, b, -aw + .29f, -bw + .29f, 1.82f, .07f, .09f, s, next);
                utilities.Bar(a, b, -aw + .29f, -bw + .29f, 2.04f, .07f, .09f, s, next);
                utilities.Bar(a, b, 0, 0, 4.79f, .027f, .027f, s, next);
                s = next;
            }
            for (int tie = Mathf.CeilToInt((first - .0001f) / .6f); tie * .6f < end - .0002f; tie++)
            {
                float s = tie * .6f;
                var a = Line.At(s - .105f);
                var b = Line.At(s + .105f);
                ties.Bar(a, b, 0, 0, .056f, 2.54f, .104f, s, s + .2f);
                if (Line.Secondary(s, out float offset) && offset > 2.59f)
                    ties.Bar(a, b, offset, offset, .056f, 2.54f, .104f, s, s + .2f);
            }
            for (float s = first + 4; s < end; s += 8)
            {
                float half = Line.Width(s);
                var a = Line.At(s);
                var b = Line.At(s + .16f);
                for (int j = 0; j < Roof.Length - 1; j++)
                {
                    Vector2 l = Roof[j], r = Roof[j + 1];
                    utilities.Quad(a.Point(l.x * half * .983f, l.y - .05f), a.Point(r.x * half * .983f, r.y - .05f),
                        b.Point(r.x * half * .983f, r.y - .05f), b.Point(l.x * half * .983f, l.y - .05f),
                        s, s + .16f, 1);
                }
                utilities.Bar(a, b, 0, 0, 5.02f, .08f, .26f, s, s + .16f);
                if (((int)s + index) % 3 != 0)
                {
                    float side = index % 2 == 0 ? 1 : -1;
                    utilities.Bar(a, Line.At(s + 1.18f), side * (half - .41f), side * (half - .41f),
                        2.69f, .19f, .18f, s, s + 1.18f);
                    glow.Bar(Line.At(s + .10f), Line.At(s + 1.07f), side * (half - .52f), side * (half - .52f),
                        2.65f, .045f, .089f, s, s + 1);
                }
            }
            if (Line.Use(first + 4) == TunnelUse.Flooded)
                for (float s = first + 1; s + 4 < end; s += 4)
                    glow.Strip(Line.At(s), Line.At(s + 4), 1.67f, Line.Width(s) - .28f,
                        1.67f, Line.Width(s + 4) - .28f, -.231f, s, s + 4);
            if (first == 0) lining.Seal(Line.At(first), Line.Width(first), false);
            if (end == Line.Length) lining.Seal(Line.At(end), Line.Width(end), true);
            lining.Finish("Tunnel lining", true);
            ground.Finish("Floor", true);
            stones.Finish("Ballast");
            rails.Finish("Running rails");
            ties.Finish("Sleepers");
            utilities.Finish("Cable, ribs and catenary");
            glow.Finish("Guide lights");
            var lamp = new GameObject("Sparse service light", typeof(Light));
            lamp.transform.SetParent(chunk.root.transform, false);
            lamp.transform.position = Line.At(first + 24).Point(index % 2 == 0 ? 2.5f : -2.5f, 4);
            var light = lamp.GetComponent<Light>();
            light.type = LightType.Point;
            light.range = 20;
            light.color = index % 3 == 1 ? new Color(.94f, .53f, .23f) : new Color(.52f, .72f, .91f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.None;
            chunk.light = light;
            return chunk;
        }

        static void Track(Panels rails, TrackFrame a, TrackFrame b, float s, float next, float oa, float ob)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                // 1.435 m clear gauge between 73 mm railheads.
                float off = (1.435f + .073f) * .5f * side;
                rails.Bar(a, b, oa + off, ob + off, .122f, .105f, .036f, s, next);
                rails.Bar(a, b, oa + off, ob + off, .166f, .032f, .062f, s, next);
                rails.Bar(a, b, oa + off, ob + off, TrackMesh.RailTop - .020f, .073f, .040f, s, next);
            }
        }

        static void Destroy(Chunk chunk)
        {
            UnityEngine.Object.Destroy(chunk.root);
            foreach (var mesh in chunk.meshes) UnityEngine.Object.Destroy(mesh);
        }

        public void Dispose()
        {
            foreach (var pair in active) Destroy(pair.Value);
            active.Clear();
        }

        sealed class Panels
        {
            readonly Chunk chunk;
            readonly Material material;
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> triangles = new List<int>();

            internal Panels(Chunk chunk, Material material) { this.chunk = chunk; this.material = material; }

            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float start, float end, float width)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                uv.Add(new Vector2(0, start)); uv.Add(new Vector2(width, start));
                uv.Add(new Vector2(width, end)); uv.Add(new Vector2(0, end));
                triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
                triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
            }

            internal void Strip(TrackFrame a, TrackFrame b, float l0, float r0, float l1, float r1,
                float y, float start, float end)
            {
                Quad(a.Point(r0, y), a.Point(l0, y), b.Point(l1, y), b.Point(r1, y),
                    start / 3.2f, end / 3.2f, (r0 - l0) / 3.2f);
            }

            internal void Bar(TrackFrame a, TrackFrame b, float x0, float x1, float y, float width,
                float height, float start, float end)
            {
                float h = height * .5f, w = width * .5f;
                Vector3 al = a.Point(x0 - w, y + h), ar = a.Point(x0 + w, y + h);
                Vector3 bl = b.Point(x1 - w, y + h), br = b.Point(x1 + w, y + h);
                Vector3 drop = Vector3.down * height;
                Quad(ar, al, bl, br, start, end, width);
                Quad(al, al + drop, bl + drop, bl, start, end, height);
                Quad(ar + drop, ar, br, br + drop, start, end, height);
                if (end - start < .25f)
                {
                    Quad(al, ar, ar + drop, al + drop, 0, height, width);
                    Quad(br, bl, bl + drop, br + drop, 0, height, width);
                }
            }

            internal void Seal(TrackFrame frame, float halfWidth, bool end)
            {
                for (int j = 0; j < Roof.Length; j++)
                {
                    Vector2 a = Roof[j], b = Roof[(j + 1) % Roof.Length];
                    int index = vertices.Count;
                    vertices.Add(frame.Point(0, 2.6f));
                    vertices.Add(frame.Point(a.x * halfWidth, a.y));
                    vertices.Add(frame.Point(b.x * halfWidth, b.y));
                    uv.Add(new Vector2(0, .65f));
                    uv.Add(new Vector2(a.x * halfWidth / 4, a.y / 4));
                    uv.Add(new Vector2(b.x * halfWidth / 4, b.y / 4));
                    triangles.Add(index);
                    triangles.Add(index + (end ? 1 : 2));
                    triangles.Add(index + (end ? 2 : 1));
                }
            }

            internal void Finish(string name, bool collider = false)
            {
                if (vertices.Count == 0) return;
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(chunk.root.transform, false);
                obj.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = obj.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (collider) obj.AddComponent<MeshCollider>().sharedMesh = mesh;
                chunk.meshes.Add(mesh);
            }
        }
    }
}
