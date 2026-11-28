using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LineFour.Oido.EditorTools
{
    public static class StationModelSetup
    {
        const string ScenePath = "Assets/Scene/Oido_Run.unity";
        const string ModelFolder = "Assets/Blender/AnsanLineStations/";
        const string ContainerName = "Imported station model";
        static readonly string[] Models = { "Choji", "Gojan", "Jungang" };

        [MenuItem("Tools/Line 4/Apply Choji Gojan Jungang stations")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before applying station models.");

            foreach (string name in Models) ConfigureImport(ModelFolder + "Line4_" + name + "_Game.fbx");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var drive = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Line4Drive>(true)).Single();
            var doors = new SerializedObject(drive);
            var screenDoors = doors.FindProperty("screenDoors");
            screenDoors.arraySize = Mathf.Max(screenDoors.arraySize, 7);

            for (int i = 0; i < Models.Length; i++)
            {
                int stationIndex = i + 4;
                string id = RouteSchedule.Ids[stationIndex].ToString();
                var station = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Single(t => t.name.StartsWith(id + " ", StringComparison.Ordinal));
                var previous = station.Find(ContainerName);
                if (previous) Undo.DestroyObjectImmediate(previous.gameObject);

                var container = new GameObject(ContainerName);
                Undo.RegisterCreatedObjectUndo(container, "Apply station model");
                container.transform.SetParent(station, false);
                string path = ModelFolder + "Line4_" + Models[i] + "_Game.fbx";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(model, "Apply station model");
                model.transform.SetParent(container.transform, false);
                Normalize(model.transform);
                model.transform.position += Vector3.forward * RouteSchedule.Stops[stationIndex];

                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(SharedMaterial).ToArray();
                    renderer.shadowCastingMode = renderer.name.StartsWith("PSD_", StringComparison.Ordinal)
                        ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
                var front = model.GetComponentsInChildren<Transform>().Single(t => t.name == "PSD_Front");
                var rear = model.GetComponentsInChildren<Transform>().Single(t => t.name == "PSD_Rear");
                var controller = Undo.AddComponent<PlatformScreenDoors>(container);
                var leaves = new SerializedObject(controller);
                AssignLeaf(leaves.FindProperty("frontLeaves"), front);
                AssignLeaf(leaves.FindProperty("rearLeaves"), rear);
                leaves.ApplyModifiedProperties();
                screenDoors.GetArrayElementAtIndex(stationIndex).objectReferenceValue = controller;

                foreach (var renderer in station.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.transform.IsChildOf(container.transform) || renderer.name == "Stop10") continue;
                    Undo.RecordObject(renderer, "Replace procedural station");
                    renderer.enabled = false;
                }
                StopMarker(container.transform, RouteSchedule.Stops[stationIndex]);

                var visibility = station.GetComponent<StationModelVisibility>();
                if (!visibility) visibility = Undo.AddComponent<StationModelVisibility>(station.gameObject);
                var settings = new SerializedObject(visibility);
                settings.FindProperty("model").objectReferenceValue = container;
                settings.FindProperty("station").intValue = stationIndex;
                settings.ApplyModifiedProperties();
            }
            doors.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the station scene.");
            if (opened) EditorSceneManager.CloseScene(scene, true);
            Debug.Log("Applied Choji, Gojan and Jungang station models.");
        }

        static void ConfigureImport(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer) throw new FileNotFoundException("Export the game station model first.", path);
            importer.isReadable = true;
            importer.addCollider = false;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.SaveAndReimport();
        }

        static void ReserveArchitecture(Scene scene, int station)
        {
            var city = scene.GetRootGameObjects().FirstOrDefault(root => root.name == "역세권 상가");
            if (!city) return;
            var district = city.transform.Find(RouteSchedule.Names[station]);
            if (!district) return;
            foreach (var filter in district.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.Contains("HighSt") && !filter.name.Contains("Rear")) continue;
                var bounds = filter.GetComponent<MeshRenderer>().bounds;
                float stop = RouteSchedule.Stops[station];
                if (bounds.max.z < stop - 250 || bounds.min.z > stop + 60 ||
                    Mathf.Abs(filter.transform.position.x) >= 80) continue;
                Undo.RecordObject(filter.transform, "Reserve station architecture");
                filter.transform.position += Vector3.right * (filter.transform.position.x < 0 ? -85 : 85);
            }
        }

        static void Normalize(Transform model)
        {
            var transforms = model.GetComponentsInChildren<Transform>();
            Transform origin = transforms.Single(t => t.name == "GameOrigin");
            Vector3 forward = transforms.Single(t => t.name == "TrackForward").position - origin.position;
            Vector3 up = transforms.Single(t => t.name == "TrackUp").position - origin.position;
            Transform left = transforms.Single(t => t.name == "TrackLeft");
            model.rotation = Quaternion.Inverse(Quaternion.LookRotation(forward, up)) * model.rotation;
            model.localScale /= forward.magnitude;
            if ((left.position - origin.position).x > 0)
                model.localScale = Vector3.Scale(model.localScale, new Vector3(-1, 1, 1));
            model.position -= origin.position;
            if (Vector3.Distance(left.position, Vector3.left) > .001f)
                throw new InvalidDataException("The station coordinate frame could not be aligned.");
        }

        static Material SharedMaterial(Material imported)
        {
            if (!imported) throw new InvalidDataException("A station material is missing.");
            string name = Regex.Replace(imported.name, @"\.\d{3}$", "");
            var material = AssetDatabase.LoadAssetAtPath<Material>(ModelFolder + "Materials/" + name + ".mat");
            if (!material) material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Blender/StationBuildings/Station_" + name + ".mat");
            if (material) return material;
            string path = ModelFolder + "Materials/" + name + ".mat";
            material = new Material(Shader.Find("Standard")) { name = name, color = imported.color };
            material.mainTexture = imported.mainTexture;
            material.SetFloat("_Glossiness", .2f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void AssignLeaf(SerializedProperty property, Transform leaf)
        {
            property.arraySize = 1;
            property.GetArrayElementAtIndex(0).objectReferenceValue = leaf;
        }

        static void StopMarker(Transform parent, float stop)
        {
            var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/OidoLine4/RouteAssets/Rail steel.mat");
            var yellow = AssetDatabase.LoadAssetAtPath<Material>("Assets/OidoLine4/RouteAssets/Tactile.mat");
            MarkerBox(parent, "Stop marker post", new Vector3(-1.93f, 1.91f, stop), new Vector3(.09f, 1.4f, .09f), steel);
            MarkerBox(parent, "Stop marker board", new Vector3(-1.93f, 2.66f, stop), new Vector3(.47f, .43f, .1f), yellow);
        }

        static void MarkerBox(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(box, "Apply station stop marker");
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
