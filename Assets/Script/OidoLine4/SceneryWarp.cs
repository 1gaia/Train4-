using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LineFour.Oido
{
    // The legacy tunnel and open-line meshes have faces up to 80 authored metres long.
    // Slice them in travel metres before bending so walls and overhead lines follow the track.
    internal static class SceneryWarp
    {
        const float SliceLength = 12;

        readonly struct Vertex
        {
            internal readonly Vector3 Position;
            internal readonly Vector2 Uv;
            internal readonly Vector3 Normal;
            internal readonly Color Color;

            internal Vertex(Vector3 position, Vector2 uv, Vector3 normal, Color color)
            {
                Position = position;
                Uv = uv;
                Normal = normal;
                Color = color;
            }
        }

        internal static Mesh Corridor(TrackPath path, Mesh source, Matrix4x4 toWorld, Matrix4x4 toLocal)
            => Warp(path,source,toWorld,toLocal,p=>path.SceneryPoint(p),SliceLength);

        internal static Mesh Warp(TrackPath path, Mesh source, Matrix4x4 toWorld, Matrix4x4 toLocal,
            Func<Vector3,Vector3> map, float sliceLength,float clipStart=float.NegativeInfinity,float clipEnd=float.PositiveInfinity)
        {
            var positions = source.vertices;
            var uv = source.uv;
            bool hasUv = uv.Length == positions.Length;
            var sourceNormals=source.normals;
            var sourceColors=source.colors;
            var normalMatrix=toWorld.inverse.transpose;
            var authored = new Vertex[positions.Length];
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            for (int i = 0; i < authored.Length; i++)
            {
                Vector3 world = toWorld.MultiplyPoint3x4(positions[i]);
                authored[i] = new Vertex(world, hasUv ? uv[i] : Vector2.zero,
                    normalMatrix.MultiplyVector(sourceNormals.Length==positions.Length?sourceNormals[i]:Vector3.up).normalized,
                    sourceColors.Length==positions.Length?sourceColors[i]:Color.black);
                min = Mathf.Min(min, world.z);
                max = Mathf.Max(max, world.z);
            }

            float start = path.TravelAt(min);
            float end = path.TravelAt(max);
            var slices = new List<float>();
            for (float travel = Mathf.Ceil(start / sliceLength) * sliceLength; travel < end; travel += sliceLength)
                slices.Add(path.SourceAt(travel));

            var vertices = new List<Vector3>();
            var coordinates = new List<Vector2>();
            var normals=new List<Vector3>();
            var colors=new List<Color>();
            var faces = new List<int>[source.subMeshCount];
            var polygon = new List<Vertex>(6);
            var floor = new List<Vertex>(6);
            var ceiling = new List<Vertex>(6);
            for (int submesh = 0; submesh < source.subMeshCount; submesh++)
            {
                var triangles = source.GetTriangles(submesh);
                var indices = faces[submesh] = new List<int>();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vertex a = authored[triangles[i]], b = authored[triangles[i + 1]], c = authored[triangles[i + 2]];
                    float from = Mathf.Min(a.Position.z, b.Position.z, c.Position.z);
                    float to = Mathf.Max(a.Position.z, b.Position.z, c.Position.z);
                    polygon.Clear();
                    polygon.Add(a);
                    polygon.Add(b);
                    polygon.Add(c);
                    if(clipStart>from){Clip(polygon,floor,clipStart,false);(polygon,floor)=(floor,polygon);}
                    if(clipEnd<to){Clip(polygon,floor,clipEnd,true);(polygon,floor)=(floor,polygon);}
                    if(polygon.Count<3)continue;
                    int first = slices.BinarySearch(from);
                    if (first < 0) first = ~first;
                    for (int j = first; j < slices.Count && slices[j] < to; j++)
                    {
                        float edge = slices[j];
                        if (edge <= from) continue;
                        Clip(polygon, floor, edge, true);
                        Clip(polygon, ceiling, edge, false);
                        Emit(floor, indices, vertices, coordinates,normals,colors,map,toLocal,toWorld.transpose);
                        (polygon, ceiling) = (ceiling, polygon);
                    }
                    Emit(polygon, indices, vertices, coordinates,normals,colors,map,toLocal,toWorld.transpose);
                }
            }

            var mesh = new Mesh { name = source.name + " curved" };
            if (vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            if (hasUv) mesh.SetUVs(0, coordinates);
            mesh.SetNormals(normals);mesh.SetColors(colors);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
            if(hasUv)mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Clip(List<Vertex> input, List<Vertex> output, float edge, bool before)
        {
            output.Clear();
            if (input.Count == 0) return;
            Vertex a = input[input.Count - 1];
            foreach (Vertex b in input)
            {
                float from = a.Position.z - edge;
                float to = b.Position.z - edge;
                if ((from < 0 && to > 0) || (from > 0 && to < 0))
                {
                    float t = from / (from - to);
                    Vector3 point = Vector3.LerpUnclamped(a.Position, b.Position, t);
                    point.z = edge;
                    output.Add(new Vertex(point, Vector2.LerpUnclamped(a.Uv, b.Uv, t),
                        Vector3.LerpUnclamped(a.Normal,b.Normal,t).normalized,Color.LerpUnclamped(a.Color,b.Color,t)));
                }
                if (before ? to <= 0 : to >= 0) output.Add(b);
                a = b;
            }
        }

        static void Emit(List<Vertex> polygon, List<int> faces, List<Vector3> vertices, List<Vector2> coordinates,
            List<Vector3> normals,List<Color> colors,Func<Vector3,Vector3> map,Matrix4x4 toLocal,Matrix4x4 normalToLocal)
        {
            if (polygon.Count < 3) return;
            int first = vertices.Count;
            foreach (Vertex vertex in polygon)
            {
                vertices.Add(toLocal.MultiplyPoint3x4(map(vertex.Position)));
                coordinates.Add(vertex.Uv);
                normals.Add(normalToLocal.MultiplyVector(MapNormal(vertex.Position,vertex.Normal,map)).normalized);
                colors.Add(vertex.Color);
            }
            for (int i = 1; i < polygon.Count - 1; i++)
            {
                faces.Add(first);
                faces.Add(first + i);
                faces.Add(first + i + 1);
            }
        }

        internal static Vector3 MapNormal(Vector3 point,Vector3 normal,Func<Vector3,Vector3> map)
        {
            const float delta=.1f;
            Vector3 x=map(point+Vector3.right*delta)-map(point-Vector3.right*delta);
            Vector3 y=map(point+Vector3.up*delta)-map(point-Vector3.up*delta);
            Vector3 z=map(point+Vector3.forward*delta)-map(point-Vector3.forward*delta);
            return (Vector3.Cross(y,z)*normal.x+Vector3.Cross(z,x)*normal.y+Vector3.Cross(x,y)*normal.z).normalized;
        }
    }
}
