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
    public static class UnityModelRestoration
    {
        const string ScenePath = "Assets/Scene/Oido_Run.unity";
        const string Output = "Assets/OidoLine4/RestoredParts";
        const string Donor = "Assets/Blender/SourceParts/Editor/Train_Suin_6Car_v3_Cab.fbx";
        const string DonorPart = "Car_03_Pantograph_01";
        internal const string RailName = "Trackside restored FBX rails";
        internal const string SignsName = "Restored FBX sign atlas";
        internal const string PantoName = "Pantograph - temporary Suin donor";
        static readonly string[] SourceNames = { "OidoStation_Precision_v1", "JeongwangStation_Precision_v1_SignFix", "SingilOncheonStation_Precision_v1" };
        static readonly string[] Stations = { "Oido", "Jeongwang", "Singil" };
        static readonly int[] MainTracks = { 4, 1, 2 };
        static readonly int[] ParallelTracks = { 3, 2, 3 };

        [MenuItem("Tools/Line 4/Restore original track and supplied roof part")]
        public static void Apply()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open Oido_Run in Edit Mode.");
            if (OidoJeongwangSetup.Active(scene))
                throw new InvalidOperationException("Oido_Run uses BlenderV2. This menu restores the previous station package.");
            bool preview = RouteScenePreview.Enabled;
            int section = RouteScenePreview.Section;
            RouteScenePreview.Original();
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets/OidoLine4", "RestoredParts");
            var route = scene.GetRootGameObjects().Single(root => root.name == "Oido - Geumjeong").transform;
            var drive = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Line4Drive>()).Single();
            var report = new List<string>();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Restore railway model parts");
            try
            {
                for (int i = 0; i < Stations.Length; i++)
                {
                    var station = route.GetComponentsInChildren<Transform>(true).Single(t => t.name.StartsWith(RouteSchedule.Ids[i] + " ", StringComparison.Ordinal));
                    var precision = station.Find(PrecisionRouteSetup.RootName);
                    if (!precision) throw new InvalidDataException("Missing precision station " + Stations[i]);
                    RestoreStation(scene, precision, i, drive.passengerDoors, report);
                }
                RestorePantograph(scene, drive.consist, report);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Failed to save Oido_Run.");
                Undo.CollapseUndoOperations(group);
                File.WriteAllLines("Library/UnityRestorationApplied.txt", report.Append("PASS scene saved."));
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
            finally
            {
                if (preview) { RouteScenePreview.SetSection(section, false); RouteScenePreview.Invalidate(); }
            }
        }

        public static void ApplyAndReview()
        {
            try
            {
                EditorSceneManager.OpenScene(ScenePath);
                Apply();
                VerifyFallback();
                LineFour.Streets.StationArchitectureReview.Begin("Restoration");
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void VerifyFallback()
        {
            var alignment = Object.Instantiate(Resources.Load<TrackAlignment>("OidoAlignment"));
            var property = new SerializedObject(alignment).FindProperty("precisionRailStrip");
            var incomplete = Object.Instantiate((GameObject)property.objectReferenceValue);
            var parent = new GameObject("Rail fallback review");
            try
            {
                incomplete.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "RailStrip_013").enabled = false;
                foreach (var source in new[] { incomplete, null })
                {
                    var settings = new SerializedObject(alignment);
                    settings.FindProperty("precisionRailStrip").objectReferenceValue = source;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    var path = alignment.Build();
                    if (!path.UsesPrecisionStations) throw new InvalidDataException("Fallback changed the precision driving route.");
                    using var track = new RailwayTrack(path, parent.transform, RouteSceneGeometry.Materials(alignment));
                    float middle = (path.PrecisionRailStart + path.PrecisionRailEnd) * .5f;
                    track.ShowAround(path.SourceAt(middle), 25);
                    var chunks = parent.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("Track chunk ", StringComparison.Ordinal)).ToArray();
                    if (chunks.Length == 0 || chunks.Any(f => f.sharedMesh.GetIndexCount(2) == 0) ||
                        parent.transform.GetChild(0).Find("Authored Singil–Ansan rails"))
                        throw new InvalidDataException("Incomplete or missing strip left a running rail gap.");
                }
                File.AppendAllText("Library/UnityRestorationApplied.txt", "PASS rail fallback with a disabled strip chunk and with a missing strip prefab.\n");
            }
            finally
            {
                Object.DestroyImmediate(parent);
                Object.DestroyImmediate(incomplete);
                Object.DestroyImmediate(alignment);
            }
        }

        static GameObject OpenModel(string path, Scene scene)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer) throw new FileNotFoundException(path);
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
        }

        static void RestoreStation(Scene scene, Transform parent, int index, float[] doors, List<string> report)
        {
            var model = OpenModel("Assets/Blender/" + SourceNames[index] + ".fbx", scene);
            try
            {
                var calibration = new StationCalibration(model, MainTracks[index], ParallelTracks[index], index, doors);
                var rails = new MeshCopy();
                var signs = new MeshCopy();
                var filters = model.GetComponentsInChildren<MeshFilter>(true);
                int railParts = 0;
                float stop = RouteSchedule.Stops[index];
                foreach (var filter in filters)
                {
                    if (!filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                    string name = filter.name;
                    var matrix = filter.transform.localToWorldMatrix;
                    bool reverse = calibration.Reversed != (matrix.determinant < 0);
                    if (name.StartsWith("Rails_", StringComparison.Ordinal) || name.StartsWith("RailClip_Chunk", StringComparison.Ordinal) ||
                        name.StartsWith("Track_RailSeats", StringComparison.Ordinal))
                    {
                        rails.Add(filter.sharedMesh, matrix, renderer.sharedMaterials.Select(TrackMaterial).ToArray(),
                            calibration.RailPoint, calibration.MainLine, reverse);
                        railParts++;
                    }
                    else if (name.StartsWith("Wayfinding_Atlas_", StringComparison.Ordinal))
                    {
                        var atlas = renderer.sharedMaterials.Select(m => AtlasMaterial(index, m.name.EndsWith("_1", StringComparison.Ordinal) ? 1 : 0)).ToArray();
                        if (atlas.Any(m => !m)) continue;
                        signs.Add(filter.sharedMesh, matrix, atlas, calibration.StationPoint, null, reverse);
                    }
                }
                if (railParts < 4 || rails.Materials.Length < 3) throw new InvalidDataException("Incomplete station rail set " + Stations[index]);
                var rail = Attach(parent, RailName, rails, Stations[index] + " source rails", Vector3.forward * stop);
                var section = rail.GetComponent<AuthoredRailSection>();
                if (!section) section = Undo.AddComponent<AuthoredRailSection>(rail);
                var parameters = new SerializedObject(section);
                parameters.FindProperty("startSource").floatValue = stop + calibration.Start;
                parameters.FindProperty("endSource").floatValue = stop + calibration.End;
                parameters.ApplyModifiedProperties();
                rail.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (signs.Materials.Length > 0)
                {
                    Attach(parent, SignsName, signs, Stations[index] + " original signs", Vector3.forward * stop);
                    var fallback = parent.Find("Projected station name boards");
                    if (fallback) { Undo.RecordObject(fallback.gameObject, "Hide duplicate fallback signs"); fallback.gameObject.SetActive(false); }
                }
                report.Add($"{Stations[index]}: {railParts} native rail source meshes; chainage {stop + calibration.Start:F3}–{stop + calibration.End:F3}; {signs.Materials.Length} original sign atlases.");
            }
            finally { Object.DestroyImmediate(model); }
        }

        static Material TrackMaterial(Material source)
        {
            if (!source) return null;
            var gameMaterial = AssetDatabase.LoadAssetAtPath<Material>(PrecisionRouteSetup.Generated + "/" + source.name + ".mat");
            return gameMaterial ? gameMaterial : source;
        }

        static Material AtlasMaterial(int station, int index)
        {
            string name = Stations[station] + index;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Blender/SourceParts/Signs/" + name + ".png");
            if (!texture) return null;
            string path = Output + "/" + name + " atlas.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Unlit/Transparent Cutout")) { mainTexture = texture };
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        static void RestorePantograph(Scene scene, Transform consist, List<string> report)
        {
            var donor = OpenModel(Donor, scene);
            try
            {
                var part = donor.GetComponentsInChildren<MeshFilter>(true).Single(f => f.name == DonorPart);
                var car = consist.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Car_4454");
                var skin = car.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "Car_4454_LOD0");
                var roof = new Mesh();
                Vector3 seat;
                try
                {
                    skin.BakeMesh(roof);
                    seat = FindRoofSeat(car, skin, roof);
                }
                finally { Object.DestroyImmediate(roof); }

                var copies = new MeshCopy();
                var raw = part.sharedMesh;
                var matrix = part.transform.localToWorldMatrix;
                Vector3 baseCenter = part.transform.position;
                baseCenter.y = raw.vertices.Min(p => matrix.MultiplyPoint3x4(p).y);
                var materials = part.GetComponent<MeshRenderer>().sharedMaterials.Select(CopyDonorMaterial).ToArray();
                // Imported cars retain the FBX root axes and scale. Bake the donor
                // into the car's local basis without resizing either source model.
                var intoCar = car.worldToLocalMatrix;
                copies.Add(raw, matrix, materials, p => intoCar.MultiplyVector(p - baseCenter),
                    null, matrix.determinant * intoCar.determinant < 0);

                var lod = car.GetComponent<LODGroup>();
                Undo.RecordObject(lod, "Include donor part in each car LOD");
                var roofPart = Attach(car, PantoName, copies, "Suin original pantograph", seat);
                var renderer = roofPart.GetComponent<MeshRenderer>();
                var levels = lod.GetLODs();
                for (int i = 0; i < levels.Length; i++)
                    levels[i].renderers = levels[i].renderers.Where(r => r && r != renderer).Append(renderer).ToArray();
                lod.SetLODs(levels);
                lod.RecalculateBounds();
                report.Add($"4054 consist: original {DonorPart} attached {seat.y - car.position.y:F3}m above car origin; {copies.TriangleCount} triangles, in all three LODs. Temporary position.");
            }
            finally { Object.DestroyImmediate(donor); }
        }

        static Material CopyDonorMaterial(Material original)
        {
            if (!original) return null;
            string path = Output + "/Suin_" + original.name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var material = new Material(original);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Vector3 FindRoofSeat(Transform car, SkinnedMeshRenderer skin, Mesh baked)
        {
            var local = Matrix4x4.Translate(-car.position) * skin.transform.localToWorldMatrix;
            var points = Array.ConvertAll(baked.vertices, local.MultiplyPoint3x4);
            var indices = baked.triangles;
            float height = float.NegativeInfinity;
            // Use the actual roof mesh at the center of the intermediate car.
            // Project faces into XZ and recover the highest point at the mount.
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = points[indices[i]], b = points[indices[i + 1]], c = points[indices[i + 2]];
                float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(det) < 1e-6f) continue;
                float u = ((b.z - c.z) * -c.x + (c.x - b.x) * -c.z) / det;
                float v = ((c.z - a.z) * -c.x + (a.x - c.x) * -c.z) / det;
                if (u >= -.0001f && v >= -.0001f && u + v <= 1.0001f)
                    height = Mathf.Max(height, u * a.y + v * b.y + (1 - u - v) * c.y);
            }
            if (!float.IsFinite(height) || height < 2 || height > 5)
                throw new InvalidDataException($"Could not locate 4454 roof surface, measured {height}m at car center.");
            return car.position + Vector3.up * (height - .008f);
        }

        static GameObject Attach(Transform parent, string name, MeshCopy copy, string assetName, Vector3 position)
        {
            var previous = parent.Find(name);
            // Update the existing object on reruns. Existing scene children remain intact.
            var result = previous ? previous.gameObject : new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            if (previous)
            {
                Undo.RecordObject(result.transform, "Fit recovered part");
                Undo.RecordObject(result.GetComponent<MeshFilter>(), "Refresh recovered mesh");
                Undo.RecordObject(result.GetComponent<MeshRenderer>(), "Refresh recovered materials");
            }
            else Undo.RegisterCreatedObjectUndo(result, "Restore source mesh");
            result.transform.SetParent(parent, false);
            result.transform.position = position;
            string path = Output + "/" + assetName + ".asset";
            var mesh = copy.Build(assetName);
            var stored = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!stored) { stored = mesh; AssetDatabase.CreateAsset(stored, path); }
            else { EditorUtility.CopySerialized(mesh, stored); EditorUtility.SetDirty(stored); Object.DestroyImmediate(mesh); }
            result.GetComponent<MeshFilter>().sharedMesh = stored;
            result.GetComponent<MeshRenderer>().sharedMaterials = copy.Materials;
            return result;
        }

        sealed class MeshCopy
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Material> materials = new List<Material>();
            readonly List<List<int>> triangles = new List<List<int>>();
            internal Material[] Materials => materials.ToArray();
            internal int TriangleCount => triangles.Sum(t => t.Count / 3);

            internal void Add(Mesh mesh, Matrix4x4 transform, Material[] sourceMaterials,
                Func<Vector3, Vector3> map, Predicate<Vector3> keep, bool reverse)
            {
                var world = Array.ConvertAll(mesh.vertices, transform.MultiplyPoint3x4);
                var tex = mesh.uv;
                var lookup = new Dictionary<int, int>();
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (sub >= sourceMaterials.Length || !sourceMaterials[sub]) continue;
                    int slot = materials.IndexOf(sourceMaterials[sub]);
                    var indices = mesh.GetTriangles(sub);
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                        if (keep != null && !keep((world[a] + world[b] + world[c]) / 3)) continue;
                        if (slot < 0)
                        {
                            slot = materials.Count;
                            materials.Add(sourceMaterials[sub]);
                            triangles.Add(new List<int>());
                        }
                        triangles[slot].Add(Vertex(a));
                        triangles[slot].Add(Vertex(reverse ? c : b));
                        triangles[slot].Add(Vertex(reverse ? b : c));
                    }
                }
                int Vertex(int index)
                {
                    if (lookup.TryGetValue(index, out int found)) return found;
                    int next = vertices.Count;
                    lookup.Add(index, next);
                    vertices.Add(map(world[index]));
                    uv.Add(tex.Length == world.Length ? tex[index] : Vector2.zero);
                    return next;
                }
            }

            internal Mesh Build(string name)
            {
                var result = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                result.SetVertices(vertices);
                result.SetUVs(0, uv);
                result.subMeshCount = triangles.Count;
                for (int i = 0; i < triangles.Count; i++) result.SetTriangles(triangles[i], i, false);
                result.RecalculateNormals();
                result.RecalculateBounds();
                return result;
            }
        }

        sealed class StationCalibration
        {
            readonly Vector3 origin, forward, right;
            readonly float separation, edge, side;
            readonly float[] source, target;
            internal readonly bool Reversed;
            internal readonly float Start, End;

            internal StationCalibration(GameObject model, int main, int parallel, int station, float[] doors)
            {
                var parts = model.GetComponentsInChildren<Transform>(true);
                string code = $"Line4_T{main:00}_10Car_";
                origin = parts.Single(p => p.name == code + "Front_Stop").position;
                Vector3 center = parts.Single(p => p.name == code + "Center_Stop").position;
                forward = (origin - center).normalized;
                right = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 opposite = parts.Single(p => p.name == $"Track_{parallel:00}_End_" + (station == 0 ? "Jeongwang" : "Seoul")).position;
                if (Across(opposite) < 0) { right = -right; Reversed = true; }
                separation = Across(opposite);
                side = station == 0 ? 1 : -1;
                edge = station == 0 ? 1.675f : station == 1 ? 1.825f : 1.7f;
                var sourceDoors = parts.Where(p => p.name.StartsWith($"PSD_T{main:00}_D", StringComparison.Ordinal) && p.name.Contains("_Leaf_"))
                    .GroupBy(p => p.name.Substring(0, p.name.IndexOf("_Leaf_", StringComparison.Ordinal)))
                    .Select(pair => pair.Average(p => Along(p.GetComponent<Renderer>().bounds.center)))
                    .OrderBy(z => z).ToArray();
                if (sourceDoors.Length != 40 || doors.Length != 40 || separation < 3.9f) throw new InvalidDataException("Invalid raw station calibration.");
                source = sourceDoors.SelectMany(z => new[] { z - 1.48f, z + 1.48f }).ToArray();
                target = doors.OrderBy(z => z).SelectMany(z => new[] { z - 1.48f, z + 1.48f }).ToArray();
                var ends = parts.Where(p => p.name.StartsWith($"Track_{main:00}_End_", StringComparison.Ordinal)).Select(p => Z(Along(p.position))).ToArray();
                Start = ends.Min(); End = ends.Max();
            }

            float Across(Vector3 point) => Vector3.Dot(point - origin, right);
            float Along(Vector3 point) => Vector3.Dot(point - origin, forward);
            float Z(float z)
            {
                int index = Array.BinarySearch(source, z);
                if (index >= 0) return target[index];
                int hi = Mathf.Clamp(~index, 1, source.Length - 1);
                return Mathf.LerpUnclamped(target[hi - 1], target[hi], (z - source[hi - 1]) / (source[hi] - source[hi - 1]));
            }

            internal bool MainLine(Vector3 p) { float x = Across(p); return Mathf.Min(Mathf.Abs(x), Mathf.Abs(x - separation)) < 1.92f; }
            internal Vector3 RailPoint(Vector3 p)
            {
                float x = Across(p);
                if (x > separation * .5f) x += TrackPath.ParallelOffset - separation;
                return new Vector3(x, p.y - origin.y + TrackMesh.RailTop, Z(Along(p)));
            }

            internal Vector3 StationPoint(Vector3 p)
            {
                float x = Across(p);
                float shift = side * (1.64f - edge);
                if (side * x >= 0 && Mathf.Abs(x) < edge) x += shift * Mathf.Abs(x) / edge;
                else if (side * x >= 0 && x < (side > 0 ? separation * .5f : 0)) x += shift;
                x += Mathf.Clamp01((x - edge) / Mathf.Max(.12f, separation - 2 * edge)) * (TrackPath.ParallelOffset - separation);
                return new Vector3(x, p.y - origin.y + .135f, Z(Along(p)));
            }
        }
    }
}
