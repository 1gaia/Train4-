using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineFour.Oido.EditorTools
{
    public static class BlenderUpgradeSetup
    {
        const string Data = "Assets/BlenderUpgrade";
        const string RootName = "BlenderUpgrade - Oido to Gojan";
        internal const string Report = "Library/BlenderUpgrade/Unity.txt";

        internal static bool Installed(Scene scene) => scene.isLoaded && scene.GetRootGameObjects().Any(r => r.name == RootName);

        public static void ApplyAndReview()
        {
            try
            {
                if (!SceneManager.GetSceneByPath(OidoJeongwangSetup.ScenePath).isLoaded)
                    EditorSceneManager.OpenScene(OidoJeongwangSetup.ScenePath);
                Apply();
                BlenderUpgradeReview.Begin();
            }
            catch (Exception error)
            {
                File.AppendAllText(Report, error + Environment.NewLine);
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static void ReviewSavedScene()
        {
            EditorSceneManager.OpenScene(OidoJeongwangSetup.ScenePath);
            BlenderUpgradeReview.Begin();
        }

        [MenuItem("Tools/Line 4/Apply BlenderUpgrade Oido to Gojan")]
        public static void Apply()
        {
            var scene = SceneManager.GetSceneByPath(OidoJeongwangSetup.ScenePath);
            if (!scene.isLoaded || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open and save Oido_Run in Edit mode first.");
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, $"Unity {Application.unityVersion}\n");
            var manifest = AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "/RouteChain.json");
            var source = JsonUtility.FromJson<BlenderUpgradeManifest>(manifest.text);
            var imports = source.segments.Select(model =>
            {
                string folder = Data + "/" + model.asset;
                var fbx = folder + "/" + model.asset + ".fbx";
                var asset = OidoJeongwangSetup.ImportModel(fbx, folder);
                CheckInventory(model, asset, fbx);
                return asset;
            }).ToArray();

            bool preview = RouteScenePreview.Enabled;
            int section = RouteScenePreview.Section;
            RouteScenePreview.Original();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply BlenderUpgrade models and track paths");
            try
            {
                var alignment = Resources.Load<TrackAlignment>("OidoAlignment");
                var serializedPath = new SerializedObject(alignment);
                serializedPath.FindProperty("blenderUpgrade").objectReferenceValue = manifest;
                serializedPath.ApplyModifiedProperties();
                var path = alignment.Build();
                var group = scene.GetRootGameObjects().SingleOrDefault(r => r.name == RootName);
                if (!group)
                {
                    group = new GameObject(RootName, typeof(AuthoredOidoRoute));
                    SceneManager.MoveGameObjectToScene(group, scene);
                    Undo.RegisterCreatedObjectUndo(group, "Add BlenderUpgrade route");
                }

                var models = new Transform[imports.Length];
                for (int i = 0; i < imports.Length; i++)
                {
                    var definition = source.segments[i];
                    var holder = group.transform.Find(definition.asset);
                    if (!holder)
                    {
                        var node = new GameObject(definition.asset);
                        node.transform.SetParent(group.transform, false);
                        Undo.RegisterCreatedObjectUndo(node, "Add BlenderUpgrade section");
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(imports[i], node.transform);
                        Undo.RegisterCreatedObjectUndo(instance, "Reference BlenderUpgrade FBX");
                        holder = node.transform;
                    }
                    Undo.RecordObject(holder, "Use the supplied neighboring route transform");
                    holder.SetLocalPositionAndRotation(definition.position, Quaternion.Euler(0, definition.yaw, 0));
                    var parts = holder.GetComponentsInChildren<Transform>(true).ToLookup(t => t.name);
                    foreach (string hidden in definition.hidden) Disable(parts[hidden].Single());
                    models[i] = holder;
                }

                var oldRoute = scene.GetRootGameObjects().Single(r => r.name == "Oido - Geumjeong");
                foreach (var previous in scene.GetRootGameObjects().Where(r => r != group && r.GetComponent<AuthoredOidoRoute>()))
                    Disable(previous.transform);
                var drive = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Line4Drive>(true)).Single();
                var driveSettings = new SerializedObject(drive);
                var bindings = driveSettings.FindProperty("screenDoors");
                for (int i = 0; i < source.stations.Length; i++)
                {
                    var station = source.stations[i];
                    var model = group.GetComponentsInChildren<Transform>().Single(t => t.name == station.name + "Station");
                    if (!model.IsChildOf(models[station.model])) throw new InvalidDataException("Wrong owner for shared station " + station.name);
                    var frame = path.Frame(RouteSchedule.Stops[i]);
                    var marker = model.GetComponentsInChildren<Transform>().Single(t => t.name == station.stop);
                    float error = Vector3.Distance(marker.position, frame.Point(0, TrackMesh.RailTop));
                    if (error > .006f) throw new InvalidDataException($"{station.name} stop displaced by {error:F5}m.");
                    var doors = OidoJeongwangSetup.BindDoors(model, $"{station.name}_PSD_T{station.track:00}_", frame.Rotation * Vector3.forward);
                    bindings.GetArrayElementAtIndex(i).objectReferenceValue = doors;
                    Disable(oldRoute.transform.Cast<Transform>().Single(t => t.name.StartsWith(RouteSchedule.Ids[i] + " ", StringComparison.Ordinal)));
                    File.AppendAllText(Report, $"PASS {station.name}, T{station.track:00}, {path.TravelAt(RouteSchedule.Stops[i]):F2}m, stop error {error * 1000:F2}mm, doors {(station.right ? "right" : "left")}.\n");
                }
                driveSettings.ApplyModifiedProperties();
                VerifyHandoffs(source, models, path);
                CurveRoute.ResetPath();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Failed to save Oido_Run.");
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undo);
                File.AppendAllText(Report, "PASS scene saved. Existing station models and BlenderV2 retained inactive.\n");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                CurveRoute.ResetPath();
                throw;
            }
            finally
            {
                if (preview) { RouteScenePreview.SetSection(section, false); RouteScenePreview.Invalidate(); }
            }
        }

        static void Disable(Transform item)
        {
            Undo.RecordObject(item.gameObject, "Suppress overlapping display");
            item.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item.gameObject);
        }

        static void CheckInventory(BlenderUpgradeManifest.Model source, GameObject asset, string fbx)
        {
            var filters = asset.GetComponentsInChildren<MeshFilter>(true);
            long triangles = filters.Sum(filter => Enumerable.Range(0, filter.sharedMesh.subMeshCount).Sum(sub => (long)filter.sharedMesh.GetIndexCount(sub) / 3));
            if (filters.Length != source.meshCount || triangles != source.triangles || filters.Any(f => AssetDatabase.GetAssetPath(f.sharedMesh) != fbx))
                throw new InvalidDataException($"{source.asset} FBX inventory differs: {filters.Length} meshes, {triangles} triangles.");
            File.AppendAllText(Report, $"PASS {source.asset}: {filters.Length} original FBX meshes, {triangles} triangles.\n");
        }

        static void VerifyHandoffs(BlenderUpgradeManifest source, Transform[] models, TrackPath path)
        {
            for (int i = 1; i < models.Length; i++)
            {
                var station = source.stations[i];
                var left = models[i - 1].GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(station.name + "_Track_") && t.name.Contains("_End_"));
                var right = models[i].GetComponentsInChildren<Transform>(true).ToLookup(t => t.name);
                var offsets = left.Select(t => Vector3.Distance(t.position, right[t.name].Single().position)).ToArray();
                if (offsets.Length < 4 || offsets.Max() > .006f) throw new InvalidDataException("Blender handoff does not agree: " + station.name);
                File.AppendAllText(Report, $"PASS {station.name} shared station: {offsets.Length} track markers, max {offsets.Max() * 1000:F2}mm.\n");
            }
            float seam = path.GeneratedTrackStart;
            float distance = Vector3.Distance(path.AtTravel(seam - .02f).Position, path.AtTravel(seam + .02f).Position);
            if (Mathf.Abs(distance - .04f) > .008f) throw new InvalidDataException($"Generated route join at Gojan: distance {distance:F5}m across 4cm.");
            File.AppendAllText(Report, $"PASS Gojan to existing line: {distance * 1000:F2}mm across a 40mm path interval.\n");
        }
    }
}
