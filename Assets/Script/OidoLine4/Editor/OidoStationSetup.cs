using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LineFour.Oido.EditorTools
{
    public static class OidoStationSetup
    {
        const string ScenePath = "Assets/Scene/Oido_Run.unity";
        const string RootName = "Outer platform screen doors";
        const string Folder = "Assets/OidoLine4/RouteAssets/";

        [MenuItem("Tools/Line 4/Restore Oido four tracks")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before restoring the station.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var station = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Single(t => t.name == "456 OIDO");
            var original = station.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => !HasOuterAncestor(f.transform, station)).ToArray();
            var previous = station.Find(RootName);
            if (previous) Undo.DestroyObjectImmediate(previous.gameObject);
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Restore Oido platform edges");
            root.transform.SetParent(station, false);
            MakeFace(original, root.transform, "Departure", -8.34f, "Oido outer west PSD");
            MakeFace(original, root.transform, "Opposite", 18.94f, "Oido outer east PSD");
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Oido station.");
            if (opened) EditorSceneManager.CloseScene(scene, true);
            Debug.Log("Restored the outer platform screen doors for Oido's four-track layout.");
        }

        static bool HasOuterAncestor(Transform item, Transform station)
        {
            while (item && item != station)
            {
                if (item.name == RootName) return true;
                item = item.parent;
            }
            return false;
        }

        static void MakeFace(MeshFilter[] source, Transform parent, string side, float mirrorSum, string name)
        {
            var parts = source.Where(f => f.name == "Barrier_" + side || f.name.StartsWith(side + "_", StringComparison.Ordinal)).ToArray();
            if (parts.Length != 81) throw new InvalidDataException("Expected an Oido barrier and 80 leaves for " + side);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var materials = new List<Material>();
            var triangles = new List<List<int>>();
            foreach (var part in parts)
            {
                var mesh = part.sharedMesh;
                var points = mesh.vertices;
                var directions = mesh.normals;
                var coordinates = mesh.uv;
                int first = vertices.Count;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 point = part.transform.TransformPoint(points[i]);
                    Vector3 normal = part.transform.TransformDirection(directions[i]);
                    point.x = mirrorSum - point.x;
                    normal.x = -normal.x;
                    vertices.Add(parent.InverseTransformPoint(point));
                    normals.Add(parent.InverseTransformDirection(normal));
                    uv.Add(coordinates.Length == points.Length ? coordinates[i] : Vector2.zero);
                }
                var paints = part.GetComponent<MeshRenderer>().sharedMaterials;
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    var paint = paints[submesh];
                    int slot = materials.IndexOf(paint);
                    if (slot < 0) { slot = materials.Count; materials.Add(paint); triangles.Add(new List<int>()); }
                    int[] faces = mesh.GetTriangles(submesh);
                    for (int i = 0; i < faces.Length; i += 3)
                    {
                        triangles[slot].Add(first + faces[i]);
                        triangles[slot].Add(first + faces[i + 2]);
                        triangles[slot].Add(first + faces[i + 1]);
                    }
                }
            }
            var result = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            result.SetVertices(vertices); result.SetNormals(normals); result.SetUVs(0, uv);
            result.subMeshCount = materials.Count;
            for (int i = 0; i < materials.Count; i++) result.SetTriangles(triangles[i], i, false);
            result.RecalculateBounds();
            string path = Folder + name + ".asset";
            var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (stored) { EditorUtility.CopySerialized(result, stored); Object.DestroyImmediate(result); EditorUtility.SetDirty(stored); }
            else { stored = result; AssetDatabase.CreateAsset(stored, path); }
            var face = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            Undo.RegisterCreatedObjectUndo(face, "Restore Oido platform edges");
            face.transform.SetParent(parent, false);
            face.GetComponent<MeshFilter>().sharedMesh = stored;
            var renderer = face.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials.ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
