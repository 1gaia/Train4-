using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LineFour.Oido.EditorTools
{
    [InitializeOnLoad]
    public static class OidoJeongwangSetup
    {
        internal const string ScenePath = "Assets/Scene/Oido_Run.unity";
        internal const string Report = "Library/BlenderV2Integration.txt";
        const string Fbx = "Assets/BlenderV2/Line4_Oido_Jeongwang_Route_v1.fbx";
        const string Data = "Assets/BlenderV2/OidoJeongwangData";
        const string Materials = Data + "/Materials";
        const string Request = "Library/BlenderV2Integration.request";
        const string ModelName = "BlenderV2 - Oido to Jeongwang";
        static readonly string[] StopMarkers = { "Oido_Line4_T04_10Car_Front_Stop", "Jeongwang_Line4_T01_10Car_Front_Stop" };
        static readonly string[] LeafPrefixes = { "Oido_PSD_T04_", "Jeongwang_PSD_T01_" };

        [Serializable] sealed class Palette { public Recipe[] materials; }
        [Serializable] sealed class Recipe
        {
            public string name, surface, base_color_map, normal_map, metallic_smoothness_map, occlusion_map;
            public float[] base_color_linear, base_color_srgb, emission_linear;
            public float alpha = 1, metallic, smoothness = .4f, normal_scale = 1, alpha_clip_threshold = .5f;
        }

        static OidoJeongwangSetup() => EditorApplication.update += ProcessRequest;

        static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) return;
            string command = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try
            {
                if (command != "apply") throw new InvalidDataException("Unknown BlenderV2 integration request.");
                Apply();
                OidoJeongwangReview.Begin();
            }
            catch (Exception error)
            {
                File.AppendAllText(Report, error + Environment.NewLine);
                Debug.LogException(error);
            }
        }

        internal static bool Active(Scene scene) => scene.isLoaded && scene.GetRootGameObjects().Any(r => r.GetComponent<AuthoredOidoRoute>());

        public static void ApplyAndReview()
        {
            try
            {
                if (!SceneManager.GetSceneByPath(ScenePath).isLoaded) EditorSceneManager.OpenScene(ScenePath);
                Apply();
                OidoJeongwangReview.Begin();
            }
            catch (Exception error)
            {
                File.AppendAllText(Report, error + Environment.NewLine);
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/Line 4/Apply BlenderV2 Oido and Jeongwang")]
        public static void Apply()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open and save Oido_Run in Edit Mode before applying BlenderV2.");
            if (BlenderUpgradeSetup.Installed(scene))
                throw new InvalidOperationException("Oido_Run already uses the BlenderUpgrade routes.");

            var forward = AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "/TrackPaths/Track_04_Oido_To_Jeongwang_Unity.csv");
            var reverse = AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "/TrackPaths/Track_01_Jeongwang_To_Oido_Unity.csv");
            if (!forward || !reverse) throw new FileNotFoundException("The supplied Blender route CSVs are missing.");
            var asset = ImportModel(Fbx, Data);
            bool preview = RouteScenePreview.Enabled;
            int section = RouteScenePreview.Section;
            RouteScenePreview.Original();

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Connect supplied BlenderV2 route");
            try
            {
                var config = Resources.Load<TrackAlignment>("OidoAlignment");
                var settings = new SerializedObject(config);
                settings.FindProperty("oidoJeongwangForward").objectReferenceValue = forward;
                settings.FindProperty("oidoJeongwangReverse").objectReferenceValue = reverse;
                settings.ApplyModifiedProperties();
                var path = config.Build();
                if (!path.TryGetAuthoredOidoPlacement(out var position, out var rotation) || !path.HasMappedTrack)
                    throw new InvalidDataException("The imported route cannot be joined to the existing route.");

                var wrapper = scene.GetRootGameObjects().SingleOrDefault(r => r.GetComponent<AuthoredOidoRoute>());
                if (!wrapper)
                {
                    wrapper = new GameObject(ModelName, typeof(AuthoredOidoRoute));
                    SceneManager.MoveGameObjectToScene(wrapper, scene);
                    Undo.RegisterCreatedObjectUndo(wrapper, "Add authored route root");
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, wrapper.transform);
                    Undo.RegisterCreatedObjectUndo(model, "Reference original BlenderV2 FBX");
                }
                Undo.RecordObject(wrapper.transform, "Align route at Oido stop marker");
                wrapper.transform.SetPositionAndRotation(position, rotation);

                var parts = wrapper.GetComponentsInChildren<Transform>(true).ToLookup(t => t.name, StringComparer.Ordinal);
                var oldRoute = scene.GetRootGameObjects().Single(r => r.name == "Oido - Geumjeong");
                var drive = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Line4Drive>(true)).Single();
                var operations = new SerializedObject(drive);
                var bindings = operations.FindProperty("screenDoors");
                for (int i = 0; i < 2; i++)
                {
                    var frame = path.Frame(RouteSchedule.Stops[i]);
                    var marker = parts[StopMarkers[i]].Single();
                    if (Vector3.Distance(marker.position, frame.Point(0, TrackMesh.RailTop)) > .005f)
                        throw new InvalidDataException("Blender marker and driving stop disagree: " + marker.name);
                    var station = parts[i == 0 ? "OidoStation" : "JeongwangStation"].Single();
                    var doors = BindDoors(station, LeafPrefixes[i], frame.Rotation * Vector3.forward);
                    bindings.GetArrayElementAtIndex(i).objectReferenceValue = doors;
                    var legacy = oldRoute.transform.Cast<Transform>().Single(t => t.name.StartsWith(RouteSchedule.Ids[i] + " ", StringComparison.Ordinal));
                    Undo.RecordObject(legacy.gameObject, "Retain older station disabled");
                    legacy.gameObject.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(legacy.gameObject);
                }
                operations.ApplyModifiedProperties();
                Verify(path, wrapper);
                CurveRoute.ResetPath();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Failed to save Oido_Run.");
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                CurveRoute.ResetPath();
                throw;
            }
            finally
            {
                if (preview) { RouteScenePreview.SetSection(section, false); RouteScenePreview.Invalidate(); }
            }
        }

        internal static PlatformScreenDoors BindDoors(Transform station, string prefix, Vector3 forward)
        {
            var pairs = station.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith(prefix, StringComparison.Ordinal) && t.name.Contains("_Leaf_"))
                .GroupBy(t => t.name.Substring(0, t.name.LastIndexOf('_')))
                .Select(pair => pair.OrderBy(part => Vector3.Dot(part.position, forward)).ToArray()).ToArray();
            if (pairs.Length != 40 || pairs.Any(pair => pair.Length != 2)) throw new InvalidDataException("Expected 40 existing screen door pairs on " + prefix);

            var binding = station.GetComponent<PlatformScreenDoors>();
            if (!binding) binding = Undo.AddComponent<PlatformScreenDoors>(station.gameObject);
            var settings = new SerializedObject(binding);
            SetLeaves(settings.FindProperty("frontLeaves"), pairs.Select(pair => pair[1]).ToArray());
            SetLeaves(settings.FindProperty("rearLeaves"), pairs.Select(pair => pair[0]).ToArray());
            settings.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(binding);
            return binding;
        }

        static void SetLeaves(SerializedProperty property, Transform[] leaves)
        {
            property.arraySize = leaves.Length;
            for (int i = 0; i < leaves.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = leaves[i];
        }

        internal static GameObject ImportModel(string fbx, string data)
        {
            string materials = data + "/Materials";
            if (!AssetDatabase.IsValidFolder(materials)) AssetDatabase.CreateFolder(data, "Materials");
            var palette = JsonUtility.FromJson<Palette>(File.ReadAllText(data + "/Unity_Material_Recipe.json"));
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.preserveHierarchy = true;
            importer.importCameras = importer.importLights = importer.importAnimation = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            var shader = Shader.Find("Standard");
            foreach (var recipe in palette.materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), recipe.name), MaterialFor(recipe, shader, data));
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        }

        static Material MaterialFor(Recipe recipe, Shader shader, string data)
        {
            var path = data + "/Materials/" + recipe.name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            var linear = recipe.base_color_linear;
            var rgb = recipe.base_color_srgb;
            var color = rgb?.Length == 3 ? new Color(rgb[0], rgb[1], rgb[2]) :
                linear?.Length == 3 ? new Color(linear[0], linear[1], linear[2]).gamma : Color.white;
            color.a = recipe.alpha;
            material.color = color;
            if (recipe.emission_linear?.Length == 3)
            {
                var emission = recipe.emission_linear;
                material.SetColor("_EmissionColor", new Color(emission[0], emission[1], emission[2]).gamma);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            material.mainTexture = LoadTexture(data, recipe.base_color_map, true, false);
            material.SetTexture("_BumpMap", LoadTexture(data, recipe.normal_map, false, true));
            material.SetTexture("_MetallicGlossMap", LoadTexture(data, recipe.metallic_smoothness_map, false, false));
            material.SetTexture("_OcclusionMap", LoadTexture(data, recipe.occlusion_map, false, false));
            material.SetFloat("_BumpScale", recipe.normal_scale);
            material.SetFloat("_Metallic", recipe.metallic);
            material.SetFloat("_Glossiness", recipe.smoothness);
            material.SetFloat("_GlossMapScale", 1);
            if (material.GetTexture("_BumpMap")) material.EnableKeyword("_NORMALMAP");
            if (material.GetTexture("_MetallicGlossMap")) material.EnableKeyword("_METALLICGLOSSMAP");
            bool glass = recipe.surface == "Transparent", cutout = recipe.surface == "AlphaClip";
            material.SetOverrideTag("RenderType", glass ? "Transparent" : cutout ? "TransparentCutout" : "Opaque");
            material.SetFloat("_Mode", glass ? 2 : cutout ? 1 : 0);
            material.SetFloat("_SrcBlend", glass ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            material.SetFloat("_DstBlend", glass ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", glass ? 0 : 1);
            if (glass) material.EnableKeyword("_ALPHABLEND_ON");
            if (cutout) material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cutoff", recipe.alpha_clip_threshold);
            material.renderQueue = glass ? (int)RenderQueue.Transparent : cutout ? (int)RenderQueue.AlphaTest : -1;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D LoadTexture(string data, string name, bool color, bool normal)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var path = name.StartsWith("Assets/", StringComparison.Ordinal) ? name : data + "/" + name;
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) throw new FileNotFoundException(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture != color)
            {
                importer.textureType = type;
                importer.sRGBTexture = color;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Verify(TrackPath path, GameObject wrapper)
        {
            var filters = wrapper.GetComponentsInChildren<MeshFilter>(true);
            long triangles = filters.Sum(filter => Enumerable.Range(0, filter.sharedMesh.subMeshCount).Sum(sub => (long)filter.sharedMesh.GetIndexCount(sub) / 3));
            if (filters.Length != 3041 || triangles != 633298 || filters.Any(f => AssetDatabase.GetAssetPath(f.sharedMesh) != Fbx))
                throw new InvalidDataException($"Original FBX inventory differs: {filters.Length} meshes, {triangles} triangles.");
            int remapped = filters.SelectMany(f => f.GetComponent<MeshRenderer>().sharedMaterials).Distinct().Count(m => AssetDatabase.GetAssetPath(m).StartsWith(Materials, StringComparison.Ordinal));
            if (remapped != 118) throw new InvalidDataException($"Only {remapped}/118 source materials were remapped.");
            var end = wrapper.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Jeongwang_Track_01_End_Seoul");
            float seam = Vector3.Distance(end.position, path.AtTravel(path.GeneratedTrackStart).Point(0, TrackMesh.RailTop));
            if (seam > .005f) throw new InvalidDataException($"Jeongwang join is displaced by {seam:F5}m.");
            File.WriteAllText(Report, $"Unity {Application.unityVersion}\nPASS original {filters.Length} mesh instances, {triangles} triangles, {remapped} materials, unmodified FBX mesh references.\n" +
                $"PASS forward stops match FBX, Jeongwang onward rail join error {seam * 1000:F2} mm. Oido–Jeongwang start-to-stop {path.FirstLength:F2} m.\n" +
                "PASS both original 40-pair platform screen door sets are bound. Legacy stations retained inactive.\n");
        }
    }
}
