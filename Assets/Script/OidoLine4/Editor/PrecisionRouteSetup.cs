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
    [InitializeOnLoad]
    public static class PrecisionRouteSetup
    {
        internal const string RootName = "Precision station";
        const string ScenePath = "Assets/Scene/Oido_Run.unity";
        const string Models = "Assets/Blender/StationArchitecture/Precision";
        internal const string Generated = "Assets/OidoLine4/PrecisionRoute";
        const string Request = "Library/PrecisionRoute.request";
        const string Report = "Library/PrecisionRoute.txt";
        static readonly string[] Names = { "Oido", "Jeongwang", "Singil" };

        static PrecisionRouteSetup() => EditorApplication.update += ProcessRequest;

        static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) return;
            string command = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try
            {
                if (command != "apply") throw new InvalidDataException("Unknown precision route command.");
                Apply();
            }
            catch (Exception error)
            {
                File.WriteAllText(Report, error.ToString());
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Line 4/Apply supplied precision stations and track")]
        public static void Apply()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open Oido_Run in Edit Mode before applying the precision route.");
            if (OidoJeongwangSetup.Active(scene))
                throw new InvalidOperationException("Oido_Run uses BlenderV2. This menu applies the previous route package.");

            var sources = Names.Select(name => LoadModel(name + "PrecisionGame", true)).ToArray();
            var rawStrip = LoadModel("SingilAnsanTrackGame", false);
            var alignment = Resources.Load<TrackAlignment>("OidoAlignment");
            var mapped = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/Line4PrecisionTrack.csv");
            var definition = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/Line4PrecisionRoute.json");
            if (!alignment || !mapped || !definition) throw new InvalidDataException("Precision route data is missing.");

            bool preview = RouteScenePreview.Enabled;
            int section = RouteScenePreview.Section;
            RouteScenePreview.Original();
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder("Assets/OidoLine4", "PrecisionRoute");
            var materials = new Dictionary<string, Material>();
            var all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            var drive = all.Select(t => t.GetComponent<Line4Drive>()).First(d => d);
            var stations = Names.Select((_, i) => all.Single(t =>
                t.name.StartsWith(RouteSchedule.Ids[i] + " ", StringComparison.Ordinal))).ToArray();
            var operations = new SerializedObject(drive);
            var bindings = operations.FindProperty("screenDoors");
            var changed = new List<string>();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Apply supplied precision route");
            try
            {
                var strip = MakeStrip(rawStrip, scene, materials);
                var config = new SerializedObject(alignment);
                config.FindProperty("mappedTrack").objectReferenceValue = mapped;
                config.FindProperty("precisionDefinition").objectReferenceValue = definition;
                config.FindProperty("precisionRailStrip").objectReferenceValue = strip;
                config.ApplyModifiedProperties();
                var track = alignment.Build();
                VerifyTrack(track, strip);

                for (int i = 0; i < Names.Length; i++)
                {
                    var station = stations[i];
                    var old = station.Find(RootName);
                    var root = new GameObject(RootName);
                    Undo.RegisterCreatedObjectUndo(root, "Place precision station");
                    root.transform.SetParent(station, false);
                    var model = AddModel(sources[i], scene, root.transform);
                    model.transform.position += Vector3.forward * RouteSchedule.Stops[i];
                    var renderers = model.GetComponentsInChildren<MeshRenderer>();
                    foreach (var renderer in renderers) Paint(renderer, materials);
                    CreateLods(renderers);
                    AddSigns(root.transform, i);
                    if (old)
                    {
                        foreach (var name in new[] { UnityModelRestoration.RailName, UnityModelRestoration.SignsName })
                        {
                            var restored = old.Find(name);
                            if (restored) Undo.SetTransformParent(restored, root.transform, "Keep restored source part");
                        }
                        if (root.transform.Find(UnityModelRestoration.SignsName))
                        {
                            var fallback = root.transform.Find("Projected station name boards");
                            if (fallback) fallback.gameObject.SetActive(false);
                        }
                    }
                    var controller = root.AddComponent<PlatformScreenDoors>();
                    var doors = new SerializedObject(controller);
                    var front = renderers.Single(r => r.name == "PSD_Front");
                    var rear = renderers.Single(r => r.name == "PSD_Rear");
                    StationArchitectureSetup.SetLeaf(doors.FindProperty("frontLeaves"), front.transform);
                    StationArchitectureSetup.SetLeaf(doors.FindProperty("rearLeaves"), rear.transform);
                    doors.ApplyModifiedProperties();
                    bindings.GetArrayElementAtIndex(i).objectReferenceValue = controller;
                    foreach (var renderer in station.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (renderer.transform.IsChildOf(root.transform) || renderer.name == "Stop10" || !renderer.enabled) continue;
                        Undo.RecordObject(renderer, "Hide superseded model");
                        renderer.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    }
                    foreach (var lod in station.GetComponentsInChildren<LODGroup>(true))
                    {
                        if (lod.transform.IsChildOf(root.transform) || !lod.enabled) continue;
                        Undo.RecordObject(lod, "Disable superseded model LOD");
                        lod.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(lod);
                    }
                    var prior = station.Find("Station architecture 2026");
                    if (prior && prior.TryGetComponent<StationArchitectureInfo>(out var original))
                    {
                        var info = root.AddComponent<StationArchitectureInfo>();
                        EditorUtility.CopySerialized(original, info);
                    }
                    if (old) Undo.DestroyObjectImmediate(old.gameObject);
                    changed.Add($"{RouteSchedule.Names[i]}: {renderers.Length} renderers, two synchronized PSD meshes.");
                }

                operations.ApplyModifiedProperties();
                CurveRoute.ResetPath();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Failed to save Oido_Run.");
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undo);
                File.WriteAllLines(Report, changed.Append($"PASS saved Oido_Run. Authored strip length: {track.PrecisionRailEnd - track.PrecisionRailStart:F2}m."));
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                CurveRoute.ResetPath();
                throw;
            }
            finally
            {
                if (preview)
                {
                    RouteScenePreview.SetSection(section, false);
                    RouteScenePreview.Invalidate();
                }
            }
        }

        static GameObject LoadModel(string name, bool readable)
        {
            string path = Models + "/" + name + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer) throw new FileNotFoundException(path);
            if (importer.isReadable != readable || importer.addCollider || importer.importAnimation)
            {
                importer.isReadable = readable;
                importer.addCollider = false;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static GameObject AddModel(GameObject prefab, Scene scene, Transform parent = null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.transform.SetParent(parent, false);
            StationArchitectureSetup.Normalize(instance.transform);
            return instance;
        }

        static GameObject MakeStrip(GameObject source, Scene scene, Dictionary<string, Material> materials)
        {
            var wrapper = new GameObject("SingilAnsanRailStrip");
            SceneManager.MoveGameObjectToScene(wrapper, scene);
            try
            {
                var model = AddModel(source, scene, wrapper.transform);
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    Paint(renderer, materials);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                return PrefabUtility.SaveAsPrefabAsset(wrapper, Generated + "/SingilAnsanRailStrip.prefab");
            }
            finally { Object.DestroyImmediate(wrapper); }
        }

        static void Paint(MeshRenderer renderer, Dictionary<string, Material> materials)
        {
            renderer.sharedMaterials = renderer.sharedMaterials.Select(source =>
            {
                string name = source.name;
                if (materials.TryGetValue(name, out var material)) return material;
                string path = Generated + "/" + name + ".mat";
                material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = new Material(source) { name = name };
                    AssetDatabase.CreateAsset(material, path);
                }
                if (material.HasProperty("_Color") && source.color == Color.white)
                    material.color = StationArchitectureSetup.AuthoredColor(name, source.color);
                if (material.HasProperty("_Glossiness"))
                {
                    bool transparent = material.renderQueue >= 3000;
                    bool metal = name.IndexOf("steel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 name.IndexOf("rail", StringComparison.OrdinalIgnoreCase) >= 0;
                    material.SetFloat("_Glossiness", transparent ? .36f : metal ? .28f : .15f);
                }
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
                materials.Add(name, material);
                return material;
            }).ToArray();
            if (renderer.name.StartsWith("PSD_", StringComparison.Ordinal)) renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void CreateLods(MeshRenderer[] renderers)
        {
            foreach (var near in renderers.Where(r => r.name.StartsWith("Near_", StringComparison.Ordinal)))
            {
                var far = renderers.SingleOrDefault(r => r.name == "Far_" + near.name.Substring(5));
                if (!far) continue;
                var lod = near.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(.12f, new Renderer[] { near }), new LOD(.001f, new Renderer[] { far }) });
                lod.RecalculateBounds();
                lod.size = 25;
            }
        }

        static void AddSigns(Transform parent, int station)
        {
            string code = "S" + RouteSchedule.Ids[station];
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/OidoLine4/Signs/" + code + ".png");
            if (!texture) return;
            string materialPath = Generated + "/" + code + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(Shader.Find("Unlit/Texture")) { mainTexture = texture };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            float x = station == 0 ? 2.65f : -3.65f;
            float stop = RouteSchedule.Stops[station];
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            foreach (float offset in new[] { -32f, -95f, -158f })
            foreach (float side in new[] { -1f, 1f })
            {
                int first = vertices.Count;
                float z = offset + side * .016f;
                vertices.AddRange(new[] { new Vector3(x - side, 3.25f, z), new Vector3(x + side, 3.25f, z),
                    new Vector3(x + side, 3.85f, z), new Vector3(x - side, 3.85f, z) });
                uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                indices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            string path = Generated + "/" + code + " boards.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = new Mesh { name = code + " boards" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals();
            EditorUtility.SetDirty(mesh);
            var sign = new GameObject("Projected station name boards", typeof(MeshFilter), typeof(MeshRenderer));
            sign.transform.SetParent(parent, false);
            sign.transform.position = Vector3.forward * stop;
            sign.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = sign.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void VerifyTrack(TrackPath track, GameObject strip)
        {
            if (!track.UsesPrecisionStations || strip.GetComponentsInChildren<MeshRenderer>().Length < 20)
                throw new InvalidDataException("Missing authored rail chunks.");
            float a = track.PrecisionRailStart, b = track.PrecisionRailEnd;
            if (b - a < 1850 || b - a > 2050) throw new InvalidDataException("Unexpected rail strip length.");
            float previous = track.SourceAt(a);
            for (float d = a + 5; d < b; d += 5)
            {
                float source = track.SourceAt(d);
                if (source <= previous || Mathf.Abs(track.TravelAt(source) - d) > .03f)
                    throw new InvalidDataException("Precision railway chainage is discontinuous.");
                previous = source;
            }
        }
    }
}
