using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LineFour.Horror.Editor
{
    public static partial class BuildTunnelHorror
    {
        static GameObject MakeService()
        {
            var root = new GameObject("Signal Zero | Service platforms");
            var structure = Child(root.transform, "Concrete and platforms", Vector3.zero);
            const float platformTop = 1.16f;
            Box(structure, "Maintenance walkway", 4.56f, .58f, -58, 4.62f, platformTop, 176, workshopConcrete, true);
            Box(structure, "Service room foundation", 10.72f, .58f, -78, 7.72f, platformTop, 100, workshopConcrete, true);
            Box(structure, "Closed west platform", -4.7f, .58f, -48, 4.8f, platformTop, 166, workshopConcrete, true);
            Box(structure, "West platform safety line", -2.48f, 1.168f, -48, .16f, .013f, 164, yellow);
            Box(structure, "East platform safety line", 2.43f, 1.168f, -58, .18f, .014f, 174, yellow);
            for (int i = 0; i < 16; i++)
            {
                float z = i * -8.3f + 16;
                Box(structure, "Platform panel joint", -4.68f, 1.171f, z, 4.62f, .003f, .033f, settings.cable);
                Box(structure, "Edge drainage draw", 6.32f, 1.176f, z - .8f, .21f, .007f, 1.38f, settings.cable);
                Box(structure, "Concrete west pier", -6.45f, 2.83f, z, .48f, 3.37f, .49f, settings.darkConcrete, true);
                if (i % 2 == 0)
                    Box(structure, "West bench", -5.28f, 1.64f, z - 1.1f, .66f, .15f, 1.69f, iron, true);
            }
            for (int i = 0; i < 3; i++)
            {
                float z = -32 - i * 36;
                Box(structure, "Locked screen", -6.21f, 2.39f, z, .12f, 2.41f, 6, iron, true);
                Box(structure, "Frosted inspection window", -6.14f, 2.7f, z, .025f, 1.02f, 2.1f, settings.sign);
            }
            Label(structure, "PLATFORM 00", -6.11f, 3.34f, -32, .144f, 90, new Color(.79f, .89f, .94f));
            Label(structure, "CLOSED", -6.11f, 2.48f, -69, .117f, 90, new Color(.78f, .59f, .33f));

            var room = Child(root.transform, "Electrical maintenance", Vector3.zero);
            Box(room, "Far safety wall", 14.18f, 2.55f, -79.4f, .28f, 2.8f, 81.4f, workshopConcrete, true);
            Box(room, "Rear safety wall", 10.7f, 2.55f, -120.2f, 7.2f, 2.8f, .3f, workshopConcrete, true);
            Box(room, "Front safety wall", 10.7f, 2.55f, -41, 7.2f, 2.8f, .28f, workshopConcrete, true);
            Wall(room, -119.9f, -102.7f);
            Wall(room, -99.3f, -52.8f);
            Wall(room, -49.2f, -41.2f);
            Box(room, "Room ceiling", 10.72f, 4.29f, -80.5f, 7.34f, .21f, 79, workshopConcrete, true);
            Box(room, "Maintenance baseboard", 13.99f, 1.31f, -79.6f, .065f, .25f, 79, iron);
            Box(room, "Line pipe", 13.89f, 3.85f, -79.6f, .14f, .14f, 79, settings.cable);
            Box(room, "Spare line pipe", 13.68f, 3.66f, -79.6f, .11f, .11f, 79, settings.cable);
            for (int i = 0; i < 7; i++)
            {
                float z = -46 - i * 10.7f;
                Box(room, "Ceiling steel crossbar", 10.71f, 4.02f, z, 7.20f, .20f, .14f, iron);
                Box(room, "Bracket against wall", 13.84f, 2.9f, z, .38f, 3.17f, .14f, settings.cable);
                Box(room, "Cabinet housing", 13.51f, 2.03f, z + 1.2f, .72f, 1.72f, .86f, iron, true);
                Box(room, "Cabinet face", 13.135f, 2.03f, z + 1.2f, .05f, 1.61f, .77f, settings.lightHousing);
                Box(room, "Panel fastener", 13.10f, 2.05f, z + 1.42f, .035f, .07f, .14f, settings.rail);
            }

            var gate = MakeDoor(room, "정비실 열기", -102.55f, true);
            Label(room, "MAINTENANCE 01", 6.973f, 3.77f, -101, .14f, -90, Color.white);
            MakeDoor(room, "비상 통로 문 열기", -52.65f, false);
            Label(room, "SERVICE EXIT", 6.973f, 3.77f, -51, .135f, -90, new Color(.87f, .79f, .60f));
            Box(room, "Bypass equipment island", 9.30f, 1.91f, -82, 1.18f, 1.50f, 6.22f, iron, true);
            Box(room, "Equipment top", 9.30f, 2.69f, -82, 1.36f, .12f, 6.41f, settings.cable);
            Box(room, "Spare spool rack", 9.18f, 1.88f, -92, 1.17f, 1.47f, 2.1f, iron, true);
            Box(room, "Auxiliary bench", 12.72f, 1.88f, -63, 1.17f, .14f, 3.9f, iron, true);
            Box(room, "Under-desk shelf", 12.94f, 1.43f, -63, .70f, .11f, 3.12f, settings.cable);
            Box(room, "Recessed equipment cabinet", 13.50f, 2f, -113.7f, .94f, 1.66f, 1.9f, iron, true);
            Box(room, "Relay shelf", 12.82f, 1.92f, -113.69f, .53f, .12f, 1.77f, settings.darkConcrete);
            Box(room, "Battery shelf", 7.7f, 1.96f, -95.2f, .54f, .11f, 1.10f, iron);
            Box(structure, "Emergency key box", 6.23f, 2.14f, -105.0f, .32f, .77f, .86f, iron, true);
            Box(structure, "Emergency key shelf", 5.89f, 1.92f, -105.0f, .53f, .09f, 1.12f, yellow);
            Box(room, "CCTV console base", 9.72f, 1.77f, -59.3f, .82f, 1.22f, 1.62f, settings.cable, true);

            Fixture(room, 10.4f, 4.03f, -57, Warm, 10.4f, 2.25f);
            Fixture(room, 11.1f, 3.92f, -75, Cold, 12.6f, 1.46f);
            Fixture(room, 10.5f, 3.92f, -101, Warm, 12.5f, 2.2f);
            Fixture(room, 12.45f, 3.77f, -109.4f, Warm, 9.8f, 2.7f);
            Fixture(room, 11.9f, 3.88f, -114, Cold, 8.5f, 1.4f);
            Fixture(structure, 4.21f, 3.43f, -9, Cold, 15, 2.75f);
            Fixture(structure, 4.1f, 3.56f, -45, Cold, 12, 1.8f);
            Fixture(structure, 4.1f, 3.56f, -91, Warm, 13, 1.95f);
            Fixture(structure, -5.64f, 3.67f, -36, Cold, 14, 1);
            var emergency = Fixture(room, 12.6f, 3.29f, -111, Warm, 9.8f, 2.7f);
            emergency.enabled = false;

            var control = Control(room, InteractionKind.Controls, "예비 전원 스위치 켜기", 12.33f, 2.07f, -62.6f,
                .40f, .54f, .65f, iron);
            AddIndicator(control.transform, -.25f, .25f, .08f, red);
            Label(room, "AUXILIARY POWER", 12.06f, 2.58f, -62.6f, .096f, -90, Color.white);
            var lamp = Control(room, InteractionKind.Light, "작업등 켜기 / 끄기", 12.39f, 2.25f, -111.1f,
                .39f, .41f, .62f, settings.sign);
            lamp.lamp = emergency;
            Control(room, InteractionKind.Monitor, "CCTV 화면 보기", 9.35f, 2.5f, -59.28f, .22f, .48f, .89f, screen);
            Control(structure, InteractionKind.Radio, "비상 무전기 사용", 6.39f, 2.26f, -39.6f, .36f, .72f, .54f, settings.sign);
            Control(room, InteractionKind.Recorder, "벽에 붙은 점검 메모 읽기", 12.14f, 2.11f, -67.3f, .14f, .30f, .46f, yellow);
            Pickup(structure, ItemKind.Key, 5.86f, 2.02f, -105.04f, new Vector3(.29f, .07f, .39f), yellow);
            Pickup(room, ItemKind.Relay, 12.63f, 2.14f, -113.6f, new Vector3(.43f, .31f, .60f), settings.sign);
            Pickup(room, ItemKind.Battery, 8.04f, 2.08f, -95.2f, new Vector3(.19f, .15f, .26f), red);
            Pickup(room, ItemKind.Record, 12.37f, 2.02f, -64.17f, new Vector3(.29f, .035f, .36f), yellow);
            AddIndicator(gate.transform, .25f, .38f, .2f, red);
            var changed = Child(root.transform, "Changed marker", new Vector3(0, 0, 0));
            Label(changed, "00", 6.92f, 2.86f, -24, .24f, -90, new Color(1, .64f, .3f));
            changed.gameObject.SetActive(false);

            Box(structure, "Standing water", 5.46f, 1.178f, -79.0f, 1.1f, .009f, 4.1f, glass);
            var reflections = new GameObject("Maintenance reflection probe", typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
            reflections.transform.SetParent(room, false);
            reflections.transform.localPosition = new Vector3(11, 2.69f, -77);
            reflections.size = new Vector3(12, 4, 76);
            reflections.mode = ReflectionProbeMode.Realtime;
            reflections.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            reflections.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            reflections.resolution = 64;
            reflections.farClipPlane = 24;
            reflections.intensity = .6f;

            Reverb(structure, "Platform reverb", new Vector3(4.9f, 2.38f, -37), AudioReverbPreset.Hangar, 6, 21);
            Reverb(room, "Maintenance room reverb", new Vector3(11.4f, 2.45f, -80), AudioReverbPreset.Room, 5, 15);
            return SavePrefab(root, "Maintenance and Closed Platform");
        }

        static void Wall(Transform room, float a, float b)
        {
            Box(room, "Partition", 7.2f, 2.55f, (a + b) * .5f, .24f, 2.8f, b - a, workshopConcrete, true);
            Box(room, "Red service conduit", 7.03f, 3.71f, (a + b) * .5f, .095f, .095f, b - a, iron);
        }

        static HorrorInteractable MakeDoor(Transform room, string title, float z, bool locked)
        {
            var hinge = Child(room, title + " hinge", new Vector3(7.19f, 1.18f, z));
            Box(hinge, "Composite leaf", 0, 1.18f, 1.56f, .20f, 2.36f, 3.12f, iron, true);
            Box(hinge, "Reflective stripe", -.112f, 1.27f, 1.56f, .035f, .105f, 2.91f, yellow);
            Box(hinge, "Inspection pane", -.108f, 1.83f, 1.65f, .04f, .45f, .69f, screen);
            Box(hinge, "Handle", -.161f, 1.16f, 2.84f, .10f, .21f, .16f, settings.rail);
            var item = Control(room, InteractionKind.Door, title, 7.23f, 2.30f, z + 1.56f, .57f, 2.25f, 3.12f, null);
            item.movingPart = hinge;
            item.angle = 99;
            item.locked = locked;
            for (int i = 0; i < 2; i++)
                Box(room, "Jamb", 7.215f, 2.47f, z + i * 3.27f - .08f, .32f, 2.65f, .19f, settings.cable);
            Box(room, "Lintel", 7.21f, 3.71f, z + 1.51f, .39f, .27f, 3.44f, settings.cable);
            return item;
        }

        static void Reverb(Transform parent, string title, Vector3 position, AudioReverbPreset preset, float min, float max)
        {
            var zone = Child(parent, title, position).gameObject.AddComponent<AudioReverbZone>();
            zone.reverbPreset = preset;
            zone.minDistance = min;
            zone.maxDistance = max;
        }

        static GameObject MakeCreature()
        {
            var root = new GameObject("The walker's outline");
            var body = root.transform;
            var coat = Material("Absorbing carbon", new Color(.045f, .053f, .063f), .08f, .80f);
            var head = Material("Obscured head", new Color(.13f, .145f, .154f), .10f, .71f);
            Part(body, "Coat", PrimitiveType.Capsule, new Vector3(0, 1.20f, 0), new Vector3(.60f, .65f, .35f), coat);
            Part(body, "Hood", PrimitiveType.Sphere, new Vector3(.06f, 2.08f, .04f), new Vector3(.31f, .39f, .30f), coat);
            Part(body, "Face silhouette", PrimitiveType.Sphere, new Vector3(.073f, 2.044f, .13f), new Vector3(.18f, .22f, .07f), head);
            for (int side = -1; side <= 1; side += 2)
            {
                var limb = Part(body, "Sleeve", PrimitiveType.Capsule, new Vector3(.34f * side, 1.27f, .026f),
                    new Vector3(.14f, .54f, .15f), coat);
                limb.transform.localRotation = Quaternion.Euler(7, 0, -9 * side);
                Part(body, "Boot", PrimitiveType.Capsule, new Vector3(.13f * side, .51f, .01f), new Vector3(.19f, .52f, .19f), coat);
            }
            return SavePrefab(root, "Tunnel Presence");
        }

        static Transform Child(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 center, Vector3 size,
            Material material, bool solid = false)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = center;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj;
        }

        static GameObject Box(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz,
            Material material, bool solid = false) =>
            Part(parent, name, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(sx, sy, sz), material, solid);

        static void Label(Transform parent, string value, float x, float y, float z, float size, float yaw, Color color)
        {
            var node = Child(parent, value, new Vector3(x,y,z));
            node.localRotation = Quaternion.Euler(0, yaw + 180, 0);
            Box(node, "Enamel sign", 0, 0, .018f, Mathf.Max(.54f, value.Length * size * .74f),
                .32f, .025f, settings.sign);
            var label = node.gameObject.AddComponent<TextMesh>();
            label.text = value; label.fontSize = 64; label.characterSize = size * .22f; label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center; label.color = color;
        }

        static Light Fixture(Transform parent, float x, float y, float z, Color color, float reach, float intensity)
        {
            Box(parent, "Luminaire", x, y, z, .26f, .16f, 1.11f, settings.lightHousing);
            Box(parent, "Shock-proof diffuser", x, y - .093f, z, .16f, .052f, .87f, color.r > color.b ? yellow : settings.emergencyGlass);
            var light = Child(parent, "Area fill", new Vector3(x, y - .26f, z)).gameObject.AddComponent<Light>();
            light.type = LightType.Point; light.color = color; light.intensity = intensity; light.range = reach;
            light.shadows = LightShadows.None;
            return light;
        }

        static HorrorInteractable Control(Transform room, InteractionKind kind, string label, float x, float y, float z,
            float sx, float sy, float sz, Material material)
        {
            var root = Child(room, label, new Vector3(x, y, z));
            root.gameObject.layer = HorrorLayers.Interactable;
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(sx + .16f, sy + .12f, sz + .16f);
            collider.isTrigger = true;
            if (material) Box(root, "Housing", 0, 0, 0, sx, sy, sz, material);
            var interaction = root.gameObject.AddComponent<HorrorInteractable>();
            interaction.kind = kind; interaction.label = label;
            return interaction;
        }

        static void Pickup(Transform room, ItemKind kind, float x, float y, float z, Vector3 size, Material material)
        {
            var data = System.Array.Find(settings.items, item => item.kind == kind);
            var pickup = Control(room, InteractionKind.Pickup, data.label + " 집기",
                x, y, z, size.x, size.y, size.z, material);
            pickup.item = data;
            AddIndicator(pickup.transform, 0, size.y * .54f, 0, settings.emergencyGlass);
        }

        static void AddIndicator(Transform parent, float x, float y, float z, Material material) =>
            Box(parent, "Status LED", x, y, z, .055f, .029f, .06f, material);
    }
}
