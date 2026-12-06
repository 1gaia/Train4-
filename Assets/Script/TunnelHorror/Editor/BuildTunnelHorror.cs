using System;
using System.IO;
using System.Linq;
using System.Reflection;
using LineFour.Oido;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using OidoDrive = LineFour.Oido.Line4Drive;

namespace LineFour.Horror.Editor
{
    public static partial class BuildTunnelHorror
    {
        const string Assets = "Assets/Horror";
        const string ScenePath = "Assets/Scene/TunnelHorror.unity";
        const string MainScene = "Assets/Scene/Oido_Run.unity";
        static HorrorChapterSettings settings;
        static Material yellow, red, iron, screen, glass, workshopConcrete;
        static readonly Color Warm = new Color(1, .55f, .24f);
        static readonly Color Cold = new Color(.36f, .69f, .94f);

        [MenuItem("Tools/Line 4/Build Signal Zero prototype")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play mode to rebuild the prototype.");
            Scene original = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(original.path) && original.isDirty)
                throw new InvalidOperationException("Save the untitled scene before building the prototype.");
            var reference = SceneManager.GetSceneByPath(MainScene);
            bool openedReference = !reference.isLoaded;
            if (openedReference)
                reference = EditorSceneManager.OpenScene(MainScene,
                    string.IsNullOrEmpty(original.path) ? OpenSceneMode.Single : OpenSceneMode.Additive);
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded)
            {
                if (scene.isDirty) throw new InvalidOperationException("Save the TunnelHorror scene before rebuilding.");
                EditorSceneManager.CloseScene(scene, true);
            }
            Directory.CreateDirectory(Assets + "/Prefabs");
            Directory.CreateDirectory(Assets + "/Materials");
            Directory.CreateDirectory(Assets + "/Events");
            Directory.CreateDirectory(Assets + "/Items");
            AssetDatabase.Refresh();

            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            settings = GetOrCreate<HorrorChapterSettings>(Assets + "/Signal Zero.asset");
            BuildMaterials();
            PreserveRainShader();
            BuildItems();
            BuildEvents();
            settings.sections = new[]
            {
                Section(TunnelUse.DoubleTrack, 320, 0, 7.65f, true),
                Section(TunnelUse.GentleCurve, 280, -39, 6.85f, true),
                Section(TunnelUse.Walkway, 200, 0, 6.25f),
                Section(TunnelUse.Maintenance, 256, 0, 15.0f),
                Section(TunnelUse.ClosedPlatform, 128, 0, 11.25f),
                Section(TunnelUse.TightCurve, 192, 61, 6.6f),
                Section(TunnelUse.SingleTrack, 192, 0, 5.55f),
                Section(TunnelUse.Junction, 192, 13, 12.4f, true),
                Section(TunnelUse.Flooded, 144, 0, 6.25f),
                Section(TunnelUse.Refuge, 144, 0, 7.2f),
                Section(TunnelUse.Wide, 144, 0, 8.45f),
                Section(TunnelUse.Straight, 192, 0, 6.8f),
                Section(TunnelUse.DeadEnd, 144, 0, 6.8f)
            };
            settings.stopDistance = 1025;
            settings.endDistance = 2495;
            settings.interactionMask = 1 << HorrorLayers.Interactable;
            settings.trainLoop = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/RouteAudio/MetroLoop.wav");
            settings.strangeVoice = AssetDatabase.LoadAssetAtPath<AudioClip>(Assets + "/SignalZero.wav");
            settings.mixer = MakeMixer();
            settings.trainPrefab = CopyTrain();
            settings.creaturePrefab = MakeCreature();
            settings.servicePrefabricated = MakeService();
            settings.liveSave = true;
            EditorUtility.SetDirty(settings);

            var cameraGO = new GameObject("Signal Zero camera", typeof(Camera), typeof(AudioListener), typeof(HorrorGrade));
            var camera = cameraGO.GetComponent<Camera>();
            camera.nearClipPlane = .042f;
            camera.farClipPlane = 238;
            camera.fieldOfView = 63;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.013f, .021f, .036f);
            camera.allowHDR = true;
            var grade = Material("Night grade", Color.white, 0, .1f, shader: Shader.Find("LineFour/Signal Zero Grade"));
            cameraGO.GetComponent<HorrorGrade>().Configure(grade);
            new GameObject("Signal Zero chapter").AddComponent<HorrorChapter>().Configure(settings, camera);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.22f, .23f, .28f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Cannot save the TunnelHorror scene.");

            if (!EditorBuildSettings.scenes.Any(s => s.path == ScenePath))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(ScenePath, true)).ToArray();
            AssetDatabase.SaveAssets();
            if (original.IsValid() && original.isLoaded && original != scene)
            {
                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(scene, true);
            }
            if (openedReference && reference.isLoaded) EditorSceneManager.CloseScene(reference, true);
            Debug.Log("SIGNAL_ZERO_ASSETS_READY");
        }

        static TunnelSegment Section(TunnelUse use, float length, float angle, float width, bool pair = false)
            => new TunnelSegment { use = use, length = length, turnDegrees = angle, halfWidth = width, secondTrack = pair };

        static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing) return existing;
            var created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        static void BuildMaterials()
        {
            settings.lining = Material("Water-stained concrete", new Color(.40f, .43f, .47f), .06f, .28f,
                "Assets/BlenderUpgrade/Textures/Surisan_tunnel_concrete_BaseColor_dc623a9b2192.png",
                "Assets/BlenderUpgrade/Textures/Line4_concrete_Normal_b36aaf0f7898.png");
            settings.darkConcrete = Material("Repair deck", new Color(.39f, .43f, .46f), .08f, .48f,
                "Assets/BlenderUpgrade/Textures/Line4_concrete_BaseColor_1ffbe8df9dba.png",
                "Assets/BlenderUpgrade/Textures/Line4_concrete_Normal_b36aaf0f7898.png");
            settings.bed = Material("Tunnel ballast", new Color(.43f, .45f, .46f), .02f, .30f,
                "Assets/BlenderUpgrade/Textures/Line4_ballast_BaseColor_51bb41ddb8cb.png",
                "Assets/BlenderUpgrade/Textures/Line4_ballast_Normal_37bde6cb262d.png");
            settings.rail = Material("Polished rail", new Color(.47f, .46f, .43f), .79f, .72f);
            settings.sleeper = Material("Dark concrete sleeper", new Color(.26f, .27f, .27f), .05f, .37f);
            settings.cable = Material("Oiled steel", new Color(.19f, .21f, .23f), .57f, .55f);
            settings.lightHousing = Material("Fixture", new Color(.17f, .2f, .21f), .39f, .49f);
            settings.emergencyGlass = Material("Cool guide strip", new Color(.20f, .47f, .65f), .15f, .66f,
                emission: new Color(.29f, .56f, .90f) * 1.35f);
            settings.sign = Material("Maintenance enamel", new Color(.07f, .23f, .315f), .2f, .5f);
            yellow = Material("Walkway paint", new Color(.67f, .43f, .12f), .16f, .42f,
                emission: new Color(.21f, .074f, .012f));
            red = Material("Red indicator", new Color(.45f, .10f, .055f), .2f, .52f,
                emission: new Color(.98f, .16f, .06f));
            iron = Material("Equipment cabinet", new Color(.19f, .25f, .23f), .52f, .40f);
            screen = Material("Monochrome monitor", new Color(.08f, .29f, .26f), .15f, .50f,
                emission: new Color(.07f, .36f, .275f));
            glass = Material("Water on concrete", new Color(.12f, .17f, .20f), .42f, .94f);
            workshopConcrete = Material("Workshop concrete", new Color(.23f, .255f, .27f), .06f, .6f,
                shader: Shader.Find("LineFour/Route surface metres"));
            workshopConcrete.color = new Color(.23f, .255f, .27f);
            workshopConcrete.SetFloat("_Scale", 17);
            workshopConcrete.SetFloat("_Variation", .47f);
            workshopConcrete.SetFloat("_Glossiness", .38f);
            EditorUtility.SetDirty(workshopConcrete);
         }

        static void PreserveRainShader()
        {
            const string path = "Assets/Resources/RouteMaterials/Route Rain.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path)) return;
            var shader = Shader.Find("Particles/Standard Unlit");
            if (!shader) throw new InvalidOperationException("The Built-in rain particle shader is unavailable.");
            var material = new Material(shader) { name = "Route Rain", renderQueue = 3000 };
            material.SetFloat("_Mode", 2);
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_ALPHABLEND_ON");
            AssetDatabase.CreateAsset(material, path);
        }

        static Material Material(string name, Color color, float metal, float rough,
            string colorMap = null, string normalMap = null, Color emission = default, Shader shader = null)
        {
            string path = Assets + "/Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            mat = new Material(shader ? shader : Shader.Find("Standard")) { name = name };
            if (!shader)
            {
                mat.color = color;
                mat.SetFloat("_Metallic", metal);
                mat.SetFloat("_Glossiness", 1 - rough);
                if (colorMap != null) mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(colorMap);
                if (normalMap != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalMap));
                    mat.SetFloat("_BumpScale", .8f);
                }
                if (emission != default)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emission);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                }
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void BuildItems()
        {
            settings.items = new[]
            {
                Item(ItemKind.Lamp, "손전등", "F로 켜고 끈다. 복도에서 오래 켜 두면 위치가 드러날 수 있다."),
                Item(ItemKind.Battery, "배터리", "선택하고 Q를 눌러 손전등 배터리를 교체한다."),
                Item(ItemKind.Radio, "무전기", "Q를 누르면 관제를 호출한다."),
                Item(ItemKind.Relay, "예비 계전기", "운전석에 앉으면 계전기를 장착해 구동을 복구한다."),
                Item(ItemKind.Key, "정비실 열쇠", "잠긴 정비실에 사용할 수 있다."),
                Item(ItemKind.Record, "점검 기록", "‘신호 0번이 켜지면 뒷길을 쓸 것.’")
            };
        }

        static HorrorItem Item(ItemKind kind, string label, string description)
        {
            var item = GetOrCreate<HorrorItem>($"{Assets}/Items/{kind}.asset");
            item.kind = kind;
            item.label = label;
            item.description = description;
            EditorUtility.SetDirty(item);
            return item;
        }

        static void BuildEvents()
        {
            settings.events = new[]
            {
                Event(HorrorEffect.Flicker, "객실 조명 이상", 235, 720, 13, .85f, 1, 5, true, false, false, "객실등이 한 번 꺼졌다 켜졌다."),
                Event(HorrorEffect.PhantomStation, "기록에 없는 역 방송", 350, 955, 31, .67f, 2, 8, false, false, false, "방송 · 다음 역은 신호 0번입니다."),
                Event(HorrorEffect.Silhouette, "터널 끝의 형체", 470, 1015, 62, .53f, 3, 4, false, false, false, "전방 조명 아래 무언가 서 있다."),
                Event(HorrorEffect.Footsteps, "빈 객실의 발소리", 700, 1040, 73, .58f, 3, 5, true, false, false, "뒤쪽 객실에서 발소리가 났다."),
                Event(HorrorEffect.PowerDip, "순간 전력 저하", 850, 1015, 82, .64f, 4, 5, false, false, false, "계기판 전력이 불안정하다."),
                Event(HorrorEffect.Radio, "관제 통신 두절", 470, 1040, 67, .50f, 3, 7, false, false, false, "관제 응답이 끊겼다."),
                Event(HorrorEffect.Door, "객실 출입문 오작동", 1020, 1030, 110, .48f, 4, 5, false, true, true, "정차한 열차의 문이 혼자 열렸다."),
                Event(HorrorEffect.ChangedTunnel, "비상 표지 변화", 1020, 1030, 105, .70f, 3, 7, false, true, true, "돌아오는 길의 비상 표지 번호가 달라졌다.")
            };
        }

        static HorrorEvent Event(HorrorEffect kind, string label, float from, float to, float earliest, float chance,
            int intensity, float duration, bool repeat, bool stop, bool exploring, string text)
        {
            var item = GetOrCreate<HorrorEvent>($"{Assets}/Events/{kind}.asset");
            item.effect = kind; item.label = label; item.startDistance = from; item.endDistance = to;
            item.earliestSecond = earliest; item.probability = chance; item.intensity = intensity;
            item.duration = duration; item.cooldown = intensity >= 3 ? 45 : 29; item.repeat = repeat;
            item.requiresStopped = stop; item.exploringOnly = exploring; item.message = text;
            EditorUtility.SetDirty(item);
            return item;
        }

        static AudioMixer MakeMixer()
        {
            string path = Assets + "/Signal Zero.mixer";
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
            if (mixer) return mixer;
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly =>
                assembly.GetType("UnityEditor.Audio.AudioMixerController")).FirstOrDefault(candidate => candidate != null)
                ?? throw new InvalidOperationException("Unity AudioMixer editor is unavailable.");
            const BindingFlags common = BindingFlags.Public | BindingFlags.NonPublic;
            mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", common | BindingFlags.Static)
                .Invoke(null, new object[] { path });
            var master = type.GetProperty("masterGroup", common | BindingFlags.Instance).GetValue(mixer);
            var create = type.GetMethod("CreateNewGroup", common | BindingFlags.Instance);
            var parent = type.GetMethod("AddChildToParent", common | BindingFlags.Instance);
            foreach (HorrorBus bus in Enum.GetValues(typeof(HorrorBus)))
            {
                if (bus == HorrorBus.Master) continue;
                var group = create.Invoke(mixer, new object[] { bus.ToString(), false });
                parent.Invoke(mixer, new[] { group, master });
            }
            EditorUtility.SetDirty((Object)master);
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
            return mixer;
        }

        static HorrorTrain CopyTrain()
        {
            Scene active = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(MainScene);
            bool close = !scene.isLoaded;
            if (close) scene = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Additive);
            if (!scene.isLoaded) throw new IOException("Cannot open the original train scene.");
            var drive = scene.GetRootGameObjects().Select(g => g.GetComponent<OidoDrive>()).Single(d => d);
            SceneManager.SetActiveScene(active);
            GameObject copy = Object.Instantiate(drive.consist.gameObject);
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            copy.name = "4054 | Signal Zero";
            var source = drive.consist.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var dest = copy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var doors = drive.doorCars.Select(r => dest[Array.IndexOf(source, r)]).ToArray();
            if (doors.Length != drive.platformShapes.Length || doors.Length < 10 ||
                copy.GetComponentsInChildren<LODGroup>(true).Length != 10)
                throw new InvalidDataException("Expected all ten original 4054 cars and their door shapes.");
            var train = copy.AddComponent<HorrorTrain>();
            train.Configure(doors, drive.platformShapes, drive.cabEyeZ);
            var result = SavePrefab(copy, "4054 Horror Consist").GetComponent<HorrorTrain>();
            if (close) EditorSceneManager.CloseScene(scene, true);
            return result;
        }

        static GameObject SavePrefab(GameObject root, string label)
        {
            var asset = PrefabUtility.SaveAsPrefabAsset(root, Assets + "/Prefabs/" + label + ".prefab");
            Object.DestroyImmediate(root);
            if (!asset) throw new IOException("Cannot save " + label);
            return asset;
        }
    }
}

