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
        internal const string RootName = "BlenderUpgrade - Oido to Beomgye";
        internal const string Report = "Library/BlenderUpgrade/Unity.txt";

        static GameObject FindRoute(Scene scene) =>
            scene.GetRootGameObjects().SingleOrDefault(r => r.name == RootName ||
                r.name == "BlenderUpgrade - Oido to Surisan" || r.name == "BlenderUpgrade - Oido to Gojan");

        internal static bool Installed(Scene scene) => scene.isLoaded && FindRoute(scene);

        public static void ApplySavedScene()
        {
            EditorSceneManager.OpenScene(OidoJeongwangSetup.ScenePath);
            Apply();
        }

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

        [MenuItem("Tools/Line 4/Apply BlenderUpgrade route")]
        public static void Apply()
        {
            var scene = SceneManager.GetSceneByPath(OidoJeongwangSetup.ScenePath);
            if (!scene.isLoaded || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open and save Oido_Run in Edit mode first.");
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, $"Unity {Application.unityVersion}\n");
            var manifest = AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "/RouteChain.json");
            var source = JsonUtility.FromJson<BlenderUpgradeManifest>(manifest.text);
            var group = FindRoute(scene);
            var imports = source.segments.Select(model =>
            {
                string folder = Data + "/" + model.asset;
                var fbx = folder + "/" + model.asset + ".fbx";
                var asset = group && group.transform.Find(model.asset)
                    ? AssetDatabase.LoadAssetAtPath<GameObject>(fbx)
                    : OidoJeongwangSetup.ImportModel(fbx, folder);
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
                if (!group)
                {
                    group = new GameObject(RootName, typeof(AuthoredOidoRoute));
                    SceneManager.MoveGameObjectToScene(group, scene);
                    Undo.RegisterCreatedObjectUndo(group, "Add BlenderUpgrade route");
                }
                else if (group.name != RootName)
                {
                    Undo.RecordObject(group, "Update imported route name");
                    group.name = RootName;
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

                var legacyStations = scene.GetRootGameObjects().Where(r =>
                    r.name == "Oido - Geumjeong" || r.name == "Geumjeong - Jinjeop")
                    .SelectMany(r => r.transform.Cast<Transform>()).ToArray();
                foreach (var previous in scene.GetRootGameObjects().Where(r => r != group && r.GetComponent<AuthoredOidoRoute>()))
                    Disable(previous.transform);
                var drive = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Line4Drive>(true)).Single();
                var driveSettings = new SerializedObject(drive);
                var bindings = driveSettings.FindProperty("screenDoors");
                if (bindings.arraySize < source.stations.Length) bindings.arraySize = source.stations.Length;
                for (int i = 0; i < source.stations.Length; i++)
                {
                    var station = source.stations[i];
                    var model = group.GetComponentsInChildren<Transform>().Single(t => t.name == station.name + "Station");
                    if (!model.IsChildOf(models[station.model])) throw new InvalidDataException("Wrong owner for shared station " + station.name);
                    float stopTravel = path.TravelAt(RouteSchedule.Stops[i]);
                    var frame = path.AtTravel(stopTravel);
                    var markerRoot = station.frontOffset == 0 ? model : models[station.model];
                    var marker = markerRoot.GetComponentsInChildren<Transform>().Single(t => t.name == station.stop);
                    var markerFrame = path.AtTravel(stopTravel - station.frontOffset);
                    float error = Vector3.Distance(marker.position, markerFrame.Point(0, TrackMesh.RailTop));
                    if (error > .006f) throw new InvalidDataException($"{station.name} stop displaced by {error:F5}m.");
                    string prefix = string.IsNullOrEmpty(station.doorPrefix) ? $"{station.name}_PSD_T{station.track:00}_" : station.doorPrefix;
                    var doors = OidoJeongwangSetup.BindDoors(model, prefix, frame.Rotation * Vector3.forward);
                    var leaf = (Transform)new SerializedObject(doors).FindProperty("frontLeaves").GetArrayElementAtIndex(0).objectReferenceValue;
                    float side = PlatformSideAtDoor(path, stopTravel, leaf.position);
                    if (Mathf.Abs(side) < 1 || (side > 0) != station.right)
                        throw new InvalidDataException($"{station.name} platform and train doors are on different sides ({side:F2}m).");
                    bindings.GetArrayElementAtIndex(i).objectReferenceValue = doors;
                    Disable(legacyStations.Single(t => t.name.StartsWith(RouteSchedule.Ids[i] + " ", StringComparison.Ordinal)));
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

        static float PlatformSideAtDoor(TrackPath path, float stopTravel, Vector3 door)
        {
            // On a curved platform the door and front of the train have different track normals.
            float nearest = float.PositiveInfinity;
            float side = 0;
            for (float distance = stopTravel - 210; distance <= stopTravel + 2; distance += 1)
            {
                var frame = path.AtTravel(distance);
                var delta = door - frame.Position;
                if (delta.sqrMagnitude >= nearest) continue;
                nearest = delta.sqrMagnitude;
                side = Vector3.Dot(delta, frame.Rotation * Vector3.right);
            }
            return side;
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
                var previous = models[i - 1].GetComponentsInChildren<Transform>(true);
                var right = models[i].GetComponentsInChildren<Transform>(true).ToLookup(t => t.name);
                var handoff = source.handoffs?.SingleOrDefault(link => link.model == i);
                float[] offsets;
                if (handoff != null)
                {
                    if (handoff.previous.Length < 2 || handoff.previous.Length != handoff.next.Length)
                        throw new InvalidDataException("Missing Blender handoff marker pairs for " + models[i].name);
                    var left = previous.ToLookup(t => t.name);
                    offsets = handoff.previous.Select((name, index) =>
                        Vector3.Distance(left[name].Single().position, right[handoff.next[index]].Single().position)).ToArray();
                }
                else
                {
                    string prefix = source.stations[i].name + "_Track_";
                    offsets = previous.Where(t => t.name.StartsWith(prefix) && t.name.Contains("_End_"))
                        .Select(t => Vector3.Distance(t.position, right[t.name].Single().position)).ToArray();
                }
                if (offsets.Length < 2 || offsets.Max() > .006f) throw new InvalidDataException("Blender handoff does not agree: " + models[i].name);
                File.AppendAllText(Report, $"PASS {models[i].name} join: {offsets.Length} track markers, max {offsets.Max() * 1000:F2}mm.\n");
            }
            float sourceAtSeam = path.SourceAt(path.GeneratedTrackStart);
            foreach (bool parallel in new[] { false, true })
            {
                float seam = path.TravelAt(sourceAtSeam, parallel);
                var before = path.AtTravel(seam - .02f, parallel);
                var after = path.AtTravel(seam + .02f, parallel);
                if (Vector3.Distance(before.Position + before.Rotation * Vector3.forward * .04f, after.Position) > .008f)
                    throw new InvalidDataException($"Generated route is disconnected after {source.stations[^1].name} on track {(parallel ? 2 : 1)}.");
                File.AppendAllText(Report, $"PASS {source.stations[^1].name} to existing line, track {(parallel ? 2 : 1)}.\n");
            }
        }
    }
}
