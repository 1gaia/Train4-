using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LineFour.Oido.EditorTools
{
    /// <summary>
    /// Small architectural solids in the caller's authoring space, in metres.
    /// Build returns a snapshot; it does not clear the builder or transform its vertices.
    /// Invalid or degenerate dimensions are ignored, while their material slot is retained.
    /// </summary>
    public sealed class StationStructureMesh
    {
        const float Epsilon = .00001f;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Vector4> tangents = new List<Vector4>();
        readonly List<List<int>> triangles = new List<List<int>>();

        // Counterclockwise I-section boundary in the local XY plane. The caps use
        // ten triangles each, retaining the shoulder vertices without T-junctions.
        static readonly int[] SectionCap =
        {
            0, 1, 2, 0, 2, 3, 0, 3, 10, 0, 10, 11,
            3, 4, 9, 3, 9, 10,
            6, 7, 8, 6, 8, 9, 6, 9, 4, 6, 4, 5
        };

        public void Box(Vector3 center, Vector3 size, int material, Quaternion? rotation = null)
        {
            Slot(material);
            if (!Finite(center) || !Positive(size.x) || !Positive(size.y) || !Positive(size.z)) return;
            Quaternion turn = rotation ?? Quaternion.identity;
            float magnitude = turn.x * turn.x + turn.y * turn.y + turn.z * turn.z + turn.w * turn.w;
            if (!Positive(magnitude)) return;
            float inverse = 1f / Mathf.Sqrt(magnitude);
            turn = new Quaternion(turn.x * inverse, turn.y * inverse, turn.z * inverse, turn.w * inverse);
            Vector3 x = turn * Vector3.right * (size.x * .5f);
            Vector3 y = turn * Vector3.up * (size.y * .5f);
            Vector3 z = turn * Vector3.forward * (size.z * .5f);
            Quad(center - x - y + z, center + x - y + z, center + x + y + z, center - x + y + z, material);
            Quad(center + x - y - z, center - x - y - z, center - x + y - z, center + x + y - z, material);
            Quad(center + x - y + z, center + x - y - z, center + x + y - z, center + x + y + z, material);
            Quad(center - x - y - z, center - x - y + z, center - x + y + z, center - x + y - z, material);
            Quad(center - x + y + z, center + x + y + z, center + x + y - z, center - x + y - z, material);
            Quad(center - x - y - z, center + x - y - z, center + x - y + z, center - x - y + z, material);
        }

        public void Beam(Vector3 a, Vector3 b, float width, float depth, int material)
        {
            Slot(material);
            if (!Positive(width) || !Positive(depth) || !Frame(a, b, out Vector3 axis, out Vector3 right, out Vector3 up, out float length)) return;
            Box(a + (b - a) * .5f, new Vector3(width, depth, length), material, Quaternion.LookRotation(axis, up));
        }

        /// <summary>Extrudes a true I-section, including its recessed web faces and both end caps.</summary>
        public void IBeam(Vector3 a, Vector3 b, float flangeWidth, float sectionDepth,
            float webThickness, float flangeThickness, int material)
        {
            Slot(material);
            if (!Positive(flangeWidth) || !Positive(sectionDepth) || !Positive(webThickness) || !Positive(flangeThickness)
                || webThickness >= flangeWidth || flangeThickness >= sectionDepth * .5f
                || !Frame(a, b, out Vector3 axis, out Vector3 right, out Vector3 up, out float length)) return;
            float x = flangeWidth * .5f, y = sectionDepth * .5f, w = webThickness * .5f, shoulder = y - flangeThickness;
            var section = new[]
            {
                new Vector2(-x, -y), new Vector2(x, -y), new Vector2(x, -shoulder), new Vector2(w, -shoulder),
                new Vector2(w, shoulder), new Vector2(x, shoulder), new Vector2(x, y), new Vector2(-x, y),
                new Vector2(-x, shoulder), new Vector2(-w, shoulder), new Vector2(-w, -shoulder), new Vector2(-x, -shoulder)
            };
            for (int i = 0; i < section.Length; i++)
            {
                int next = (i + 1) % section.Length;
                Vector3 p = right * section[i].x + up * section[i].y;
                Vector3 q = right * section[next].x + up * section[next].y;
                Quad(a + p, a + q, b + q, b + p, material);
            }
            SectionEnd(a, -axis, right, up, section, false, material);
            SectionEnd(b, axis, right, up, section, true, material);
        }

        /// <summary>Closed low-poly cylinder; sides are clamped to 3..64 with a smooth side and hard caps.</summary>
        public void Cylinder(Vector3 a, Vector3 b, float radius, int material, int sides = 12)
        {
            Slot(material);
            if (!Positive(radius) || !Frame(a, b, out Vector3 axis, out Vector3 right, out Vector3 up, out float length)) return;
            sides = Mathf.Clamp(sides, 3, 64);
            int first = vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float angle = i == sides ? 0 : i * (Mathf.PI * 2f / sides);
                Vector3 radial = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                Vector3 tangent = -right * Mathf.Sin(angle) + up * Mathf.Cos(angle);
                float u = i * (Mathf.PI * 2f * radius / sides);
                Vertex(a + radial * radius, radial, new Vector2(u, 0), tangent, 1);
                Vertex(b + radial * radius, radial, new Vector2(u, length), tangent, 1);
                if (i == sides) continue;
                int p = first + i * 2;
                Face(p, p + 2, p + 3, material);
                Face(p, p + 3, p + 1, material);
            }
            CylinderEnd(a, -axis, right, up, radius, sides, false, material);
            CylinderEnd(b, axis, right, up, radius, sides, true, material);
        }

        /// <summary>Triangular plate centred on ABC's plane, with thickness measured normal to that plane.</summary>
        public void Gusset(Vector3 a, Vector3 b, Vector3 c, float thickness, int material)
        {
            Slot(material);
            if (!Finite(a) || !Finite(b) || !Finite(c) || !Positive(thickness)) return;
            Vector3 cross = Vector3.Cross(b - a, c - a);
            if (!Finite(cross) || cross.sqrMagnitude <= Epsilon * Epsilon) return;
            Vector3 offset = cross.normalized * (thickness * .5f);
            Triangle(a - offset, c - offset, b - offset, material);
            Triangle(a + offset, b + offset, c + offset, material);
            Quad(a - offset, b - offset, b + offset, a + offset, material);
            Quad(b - offset, c - offset, c + offset, b + offset, material);
            Quad(c - offset, a - offset, a + offset, c + offset, material);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh
            {
                name = string.IsNullOrEmpty(name) ? "Station structure" : name,
                indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTangents(tangents);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        void Slot(int material)
        {
            if (material < 0) throw new ArgumentOutOfRangeException(nameof(material));
            while (triangles.Count <= material) triangles.Add(new List<int>());
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        static bool Positive(float value) => Finite(value) && value > Epsilon;

        static bool Frame(Vector3 a, Vector3 b, out Vector3 axis, out Vector3 right, out Vector3 up, out float length)
        {
            axis = right = up = Vector3.zero;
            length = 0;
            if (!Finite(a) || !Finite(b)) return false;
            Vector3 delta = b - a;
            length = delta.magnitude;
            if (!Positive(length)) return false;
            axis = delta / length;
            Vector3 reference = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > .999f ? Vector3.forward : Vector3.up;
            right = Vector3.Cross(reference, axis).normalized;
            up = Vector3.Cross(axis, right);
            return true;
        }

        void Vertex(Vector3 point, Vector3 normal, Vector2 texcoord, Vector3 tangent, float handedness)
        {
            vertices.Add(point);
            normals.Add(normal);
            uv.Add(texcoord);
            tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, handedness));
        }

        void Face(int a, int b, int c, int material)
        {
            triangles[material].Add(a);
            triangles[material].Add(b);
            triangles[material].Add(c);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int material)
        {
            Vector3 across = b - a, along = d - a;
            Vector3 normal = Vector3.Cross(across, along).normalized;
            Vector3 tangent = across.normalized;
            int first = vertices.Count;
            Vertex(a, normal, Vector2.zero, tangent, 1);
            Vertex(b, normal, new Vector2(across.magnitude, 0), tangent, 1);
            Vertex(c, normal, new Vector2(across.magnitude, along.magnitude), tangent, 1);
            Vertex(d, normal, new Vector2(0, along.magnitude), tangent, 1);
            Face(first, first + 1, first + 2, material);
            Face(first, first + 2, first + 3, material);
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c, int material)
        {
            Vector3 tangent = (b - a).normalized;
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Vector3 vertical = Vector3.Cross(normal, tangent);
            int first = vertices.Count;
            Vertex(a, normal, Vector2.zero, tangent, 1);
            Vertex(b, normal, new Vector2(Vector3.Distance(a, b), 0), tangent, 1);
            Vertex(c, normal, new Vector2(Vector3.Dot(c - a, tangent), Vector3.Dot(c - a, vertical)), tangent, 1);
            Face(first, first + 1, first + 2, material);
        }

        void SectionEnd(Vector3 center, Vector3 normal, Vector3 right, Vector3 up, Vector2[] section, bool forward, int material)
        {
            int first = vertices.Count;
            foreach (Vector2 p in section)
                Vertex(center + right * p.x + up * p.y, normal, p, right, forward ? 1 : -1);
            for (int i = 0; i < SectionCap.Length; i += 3)
                Face(first + SectionCap[i], first + SectionCap[i + (forward ? 1 : 2)], first + SectionCap[i + (forward ? 2 : 1)], material);
        }

        void CylinderEnd(Vector3 center, Vector3 normal, Vector3 right, Vector3 up, float radius, int sides, bool forward, int material)
        {
            int first = vertices.Count;
            Vertex(center, normal, Vector2.zero, right, forward ? 1 : -1);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * (Mathf.PI * 2f / sides);
                Vector2 point = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
                Vertex(center + right * point.x + up * point.y, normal, point, right, forward ? 1 : -1);
                int current = first + 1 + i, next = first + 1 + (i + 1) % sides;
                Face(first, forward ? current : next, forward ? next : current, material);
            }
        }
    }
}
