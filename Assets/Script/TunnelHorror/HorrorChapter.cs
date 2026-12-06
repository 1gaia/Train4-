using System.Linq;
using LineFour.Oido;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using OidoDrive = LineFour.Oido.Line4Drive;

namespace LineFour.Horror
{
    public sealed partial class HorrorChapter : MonoBehaviour
    {
        [SerializeField] HorrorChapterSettings settings;
        [SerializeField] Camera chapterCamera;

        const int IntroStation = 16;
        const int BreakerFlag = 1;
        const int DoorFlag = 2;
        const int RecorderFlag = 4;
        const int ChangedMarkerFlag = 8;

        enum Phase { Menu, Loading, Prelude, Fiction, Lost }
        Phase phase;
        ChapterStage stage;
        Scene introScene;
        OidoDrive introDrive;
        Transform world, service;
        HorrorTrain train;
        HorrorTunnel tunnel;
        HorrorInput input;
        HorrorPlayer player;
        HorrorCreature creature;
        HorrorAudio sound;
        HorrorEventManager events;
        readonly Inventory inventory = new Inventory();
        readonly RaycastHit[] interactionHits = new RaycastHit[12];
        Transform seatProxy, exitProxy;
        HorrorInteractable door, signalLamp, activeTarget;
        GameObject silhouette, flippedSign;
        HorrorCheckpoint checkpoint;
        string status = "", introMessage = "";
        float statusUntil, started, elapsed, introStart, dockAt, creatureCue, lastCheckpoint;
        int flags, seed;
        bool reduceFlashing, paused, debug, pending, waitingForIntro, leavingTrain, falseStation, firstAnomaly;
        Font font;
        GUIStyle label, heading, button, subtle, itemStyle;
        Texture2D pixel;

        public void Configure(HorrorChapterSettings data, Camera camera)
        { settings = data; chapterCamera = camera; }

        void Awake()
        {
            if (!UniqueSettings()) { enabled = false; return; }
            seed = System.Environment.TickCount;
            input = new HorrorInput();
            checkpoint = HorrorCheckpoint.Read(settings.endDistance);
            reduceFlashing = PlayerPrefs.GetInt("TunnelHorror.ReducedFlashes", 1) != 0;
            FindIntroduction();
            DisplayIntroduction(false);
            PrepareMenu();
        }

        bool UniqueSettings()
        {
            if (settings && chapterCamera && settings.trainPrefab && settings.creaturePrefab &&
                settings.servicePrefabricated && settings.sections?.Length > 0 && settings.events?.Length > 0 &&
                settings.items?.Length == 6) return true;
            Debug.LogError("TunnelHorror scene lacks its chapter setup.");
            return false;
        }

        void PrepareMenu()
        {
            chapterCamera.enabled = true;
            chapterCamera.backgroundColor = new Color(.012f, .024f, .042f);
            chapterCamera.transform.position = new Vector3(0, 2200, 0);
            chapterCamera.transform.rotation = Quaternion.identity;
            chapterCamera.GetComponent<AudioListener>().enabled = true;
            phase = Phase.Menu;
            input.Mode(null);
            SetCursor(false);
        }

        void BeginNew()
        {
            if (pending) return;
            pending = true;
            firstAnomaly = false;
            phase = Phase.Loading;
            introMessage = "인덕원역으로 이동 중";
            chapterCamera.enabled = false;
            chapterCamera.GetComponent<AudioListener>().enabled = false;
            if (introScene.IsValid() && introScene.isLoaded)
            {
                IntroductionLoaded(null);
                return;
            }
            var load = SceneManager.LoadSceneAsync("Oido_Run", LoadSceneMode.Additive);
            if (load != null) load.completed += IntroductionLoaded;
            else FailedIntroduction("Oido_Run 씬을 불러올 수 없습니다.");
        }

        void IntroductionLoaded(AsyncOperation ignored)
        {
            if (!this) return;
            FindIntroduction();
            if (!introDrive)
            {
                if (introScene.IsValid() && introScene.isLoaded) SceneManager.UnloadSceneAsync(introScene);
                FailedIntroduction("인덕원 운행을 초기화하지 못했습니다.");
                return;
            }
            DisplayIntroduction(true);
            waitingForIntro = true;
            TryStartIntroduction();
        }

        void TryStartIntroduction()
        {
            if (!introDrive || !introDrive.TryGetComponent<CurveRoute>(out _)) return;
            waitingForIntro = false;
            introDrive.BeginHorrorIntroduction();
            introStart = CurveRoute.Path.TravelAt(RouteSchedule.Stops[IntroStation]);
            introMessage = "인덕원 · 출발 준비";
            phase = Phase.Prelude;
            pending = false;
        }

        void FailedIntroduction(string reason)
        {
            waitingForIntro = pending = false;
            PrepareMenu();
            Tell(reason, 8);
        }

        void FindIntroduction()
        {
            introScene = SceneManager.GetSceneByName("Oido_Run");
            introDrive = introScene.IsValid() && introScene.isLoaded
                ? introScene.GetRootGameObjects().Select(root => root.GetComponent<OidoDrive>()).FirstOrDefault(d => d)
                : null;
        }

        void DisplayIntroduction(bool show)
        {
            if (!introDrive) return;
            introDrive.enabled = show;
            introDrive.cabCamera.gameObject.SetActive(show);
        }

        void CrossIntoTunnel(float incomingSpeed)
        {
            pending = true;
            phase = Phase.Loading;
            introMessage = "관제 신호 응답 없음";
            DisplayIntroduction(false);
            ReleaseIntroduction(() =>
            {
                BuildWorld(226, Mathf.Clamp(incomingSpeed, 5, 11));
                Save();
                pending = false;
                Tell("방금 지나온 신호기의 번호가 바뀌었다.", 7);
            });
        }

        void ReleaseIntroduction(System.Action continuation)
        {
            if (!introScene.IsValid() || !introScene.isLoaded) { continuation(); return; }
            SceneManager.SetActiveScene(gameObject.scene);
            var unload = SceneManager.UnloadSceneAsync(introScene);
            if (unload == null) { continuation(); return; }
            unload.completed += _ =>
            {
                if (!this) return;
                introScene = default;
                introDrive = null;
                var release = Resources.UnloadUnusedAssets();
                release.completed += _ => { if (this) continuation(); };
            };
        }

        void BuildWorld(float distance, float speed)
        {
            WorldLighting();
            world = new GameObject("Signal zero | Chapter 01").transform;
            world.SetParent(transform, false);
            tunnel = new HorrorTunnel(world, settings);
            stage = ChapterStage.Approach;
            train = Instantiate(settings.trainPrefab, world);
            train.Prepare();
            train.SetDistance(tunnel.Line, distance, speed);
            tunnel.Show(distance);

            var f = tunnel.Line.At(settings.stopDistance);
            service = Instantiate(settings.servicePrefabricated, f.Position, f.Rotation, world).transform;
            foreach (var control in service.GetComponentsInChildren<HorrorInteractable>(true))
            {
                if (control.kind == InteractionKind.Door && control.locked) door = control;
                if (control.kind == InteractionKind.Light) signalLamp = control;
            }
            flippedSign = FindChild(service, "Changed marker");
            if (flippedSign) flippedSign.SetActive(false);

            var model = Instantiate(settings.creaturePrefab, world).transform;
            creature = new HorrorCreature(model, service, settings.obstructionMask);
            silhouette = Instantiate(settings.creaturePrefab, world);
            silhouette.name = "Distant presence";
            silhouette.SetActive(false);

            var outer = MakeProxy("Boarding point", InteractionKind.Board, "열차에 탑승", service);
            outer.transform.localPosition = new Vector3(2.53f, 2.38f, HorrorTrain.ExitZ);
            outer.transform.localScale = new Vector3(.55f, 1.82f, 1.96f);

            seatProxy = MakeProxy("Drive seat", InteractionKind.Seat, "운전석에 앉기", world).transform;
            seatProxy.localScale = new Vector3(1.21f, 1.5f, .31f);
            exitProxy = MakeProxy("Side door", InteractionKind.Exit, "오른쪽 출입문", world).transform;
            exitProxy.localScale = new Vector3(.37f, 1.82f, 1.86f);
            RefreshProxies();

            chapterCamera.enabled = true;
            chapterCamera.GetComponent<AudioListener>().enabled = true;
            player = new HorrorPlayer(chapterCamera, input, train);
            sound = new HorrorAudio(world, settings);
            events = new HorrorEventManager(settings.events, seed);
            inventory.Reset();
            inventory.Add(settings.Item(ItemKind.Lamp));
            inventory.Add(settings.Item(ItemKind.Radio));
            dockAt = creatureCue = 0;
            elapsed = 0;
            flags = 0;
            leavingTrain = false;
            started = Time.unscaledTime;
            stage = ChapterStage.Approach;
            phase = Phase.Fiction;
            paused = false;
            SetCursor(true);
            player.Animate(0, true);
        }

        static GameObject FindChild(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)?.gameObject;

        static HorrorInteractable MakeProxy(string name, InteractionKind kind, string prompt, Transform parent)
        {
            var go = new GameObject(name, typeof(BoxCollider), typeof(HorrorInteractable));
            go.layer = HorrorLayers.Interactable;
            go.transform.SetParent(parent, false);
            go.GetComponent<BoxCollider>().isTrigger = true;
            var interactable = go.GetComponent<HorrorInteractable>();
            interactable.kind = kind;
            interactable.label = prompt;
            return interactable;
        }

        void RefreshProxies()
        {
            var seat = train.CabinPose(new Vector3(0, 2.47f, train.CabDoor - .05f));
            seatProxy.SetPositionAndRotation(seat.position, seat.rotation);
            var exit = train.CabinPose(new Vector3(1.33f, 2.38f, HorrorTrain.ExitZ));
            exitProxy.SetPositionAndRotation(exit.position, exit.rotation);
        }

        void WorldLighting()
        {
            chapterCamera.clearFlags = CameraClearFlags.SolidColor;
            chapterCamera.backgroundColor = new Color(.014f, .022f, .032f);
            chapterCamera.farClipPlane = 238;
            chapterCamera.allowHDR = true;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.021f, .038f, .055f);
            RenderSettings.fogDensity = .0125f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.21f, .235f, .29f);
            RenderSettings.ambientIntensity = .64f;
            RenderSettings.reflectionIntensity = .36f;
        }

        void Update()
        {
            if (waitingForIntro) TryStartIntroduction();
            if (phase == Phase.Prelude)
            {
                float distance = CurveRoute.Path.TravelAt(introDrive.run.Distance) - introStart;
                if (distance >= 105 && !firstAnomaly)
                {
                    firstAnomaly = true;
                    introMessage = "관제 호출  …  신호 응답 없음";
                }
                if (!pending && distance >= 265) CrossIntoTunnel(introDrive.run.Speed);
                return;
            }
            if (phase != Phase.Fiction) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                paused = !paused;
                input.Mode(paused || leavingTrain ? null : player.Mode == PlayerMode.Cab);
                SetCursor(!paused);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Keyboard.current?.f3Key.wasPressedThisFrame == true)
            {
                debug = !debug;
                input.Mode(debug || paused || leavingTrain ? null : player.Mode == PlayerMode.Cab);
                SetCursor(!debug && !paused);
            }
            if (debug) return;
#endif
            if (paused || stage == ChapterStage.Complete) return;
            Tick(Mathf.Min(Time.deltaTime, .07f));
        }

        void Tick(float dt)
        {
            elapsed += dt;
            bool cab = player.Mode == PlayerMode.Cab;
            bool approaching = stage == ChapterStage.Approach;
            bool moving = approaching || stage == ChapterStage.Escape;
            if (moving)
            {
                if (approaching && dockAt == 0 && train.Distance > settings.stopDistance - 108)
                {
                    dockAt = elapsed;
                    Tell("구내 신호 이상 · 자동 감속. 정차 후 오른쪽 출입문을 사용한다.", 10);
                    sound.Play(HorrorAudio.Cue.Radio, player.Position, HorrorBus.Voice, .23f, false);
                }
                float limit = approaching ? settings.stopDistance : settings.endDistance;
                bool automatic = approaching && dockAt > 0 && !input.Brake.IsPressed() && !input.Emergency.IsPressed();
                train.Tick(tunnel.Line, dt, automatic || (cab && input.Power.IsPressed()), cab && input.Brake.IsPressed(),
                    cab && input.Emergency.IsPressed(), approaching ? 9.3f : 13f, limit, automatic);
                if (train.Distance >= limit)
                {
                    if (approaching) StopForFailure();
                    else Complete();
                }
            }

            var playing = events.Tick(elapsed, train.Distance, train.Speed < .05f, stage is ChapterStage.Search or ChapterStage.Repair);
            if (playing) React(playing);
            var current = events.Active;
            bool phantom = current && current.effect == HorrorEffect.Door && train.Speed < .05f && stage == ChapterStage.Search;
            train.StepDoors(dt, phantom);
            if (leavingTrain && train.DoorClear)
            {
                leavingTrain = false;
                player.Leave(service.TransformPoint(new Vector3(2.86f, 1.21f, HorrorTrain.ExitZ)), service.rotation);
                Tell("노란 유도선을 따라 정비 통로를 찾는다.", 5);
            }
            float light = current && current.effect == HorrorEffect.Flicker && !reduceFlashing
                ? .75f + Mathf.Sin(elapsed * Mathf.PI * 1.7f) * .22f : 1f;
            train.SetLighting(light);
            if (silhouette && silhouette.activeSelf && (!current || current.effect != HorrorEffect.Silhouette))
                silhouette.SetActive(false);
            if (falseStation && (!current || current.effect != HorrorEffect.PhantomStation)) falseStation = false;
            tunnel.Show(train.Distance, player.TrainOffset);
            if (moving) RefreshProxies();

            player.Animate(dt, inventory.Has(ItemKind.Lamp));
            if (player.Footstep)
                sound.Play(HorrorAudio.Cue.Step, player.Position, HorrorBus.Environment, .10f + player.Noise * .19f, true);
            if (cab && input.Stand.WasPressedThisFrame()) player.Stand();
            if (cab && input.CabUse.WasPressedThisFrame()) UseRadio();
            if (!cab)
            {
                DetectInteraction();
                if (input.Use.WasPressedThisFrame() && activeTarget) activeTarget.TryInteract(this);
                if (input.Select.ReadValue<float>() != 0)
                    inventory.Select(inventory.Selected - (int)Mathf.Sign(input.Select.ReadValue<float>()));
                if (input.UseSlot.WasPressedThisFrame()) UseItem();
            }
            else activeTarget = null;

            if (train.Distance < settings.stopDistance + 32)
            {
                bool outside = player.Mode == PlayerMode.Tunnel;
                creature.Tick(dt, player, stage is ChapterStage.Search or ChapterStage.Repair, !outside);
                if (outside && creature.Visible && elapsed > creatureCue)
                {
                    creatureCue = elapsed + UnityEngine.Random.Range(4, 8);
                    sound.Play(HorrorAudio.Cue.Creature, creature.Position, HorrorBus.Creature,
                        creature.Dangerous ? .36f : .18f, true);
                }
                if (creature.Caught || (outside && player.Position.y < -4)) Fail();
            }
            else if (creature.Visible) creature.Reset();
            sound.Advance(dt, train.Speed, chapterCamera.transform.position, service.TransformPoint(new Vector3(7, 2, -66)),
                player.Mode == PlayerMode.Tunnel, creature.Dangerous);
        }

        void StopForFailure()
        {
            stage = ChapterStage.Search;
            train.Condition.Fail();
            train.Condition.Doors = false;
            sound.Play(HorrorAudio.Cue.Alarm, player.Position, HorrorBus.Train, .27f, false);
            Tell("구동 전력 상실. 우측 정비 통로에 예비 계전기가 있다.", 12);
            Save();
        }

        void Complete()
        {
            stage = ChapterStage.Complete;
            train.Condition.Doors = false;
            Save();
            input.Mode(null);
            SetCursor(false);
        }

        void DetectInteraction()
        {
            activeTarget = null;
            const float distance = 2.16f;
            var ray = new Ray(chapterCamera.transform.position, chapterCamera.transform.forward);
            int count = Physics.RaycastNonAlloc(ray, interactionHits, distance, settings.interactionMask, QueryTriggerInteraction.Collide);
            float nearest = Physics.Raycast(ray, out var wall, distance, settings.obstructionMask, QueryTriggerInteraction.Ignore)
                ? wall.distance + .12f : distance;
            for (int i = 0; i < count; i++)
            {
                var hit = interactionHits[i];
                if (hit.distance > nearest || !hit.transform.TryGetComponent<HorrorInteractable>(out var candidate) ||
                    !CanTarget(candidate)) continue;
                activeTarget = candidate;
                nearest = hit.distance;
            }
        }

        bool CanTarget(HorrorInteractable item)
        {
            return player.Mode == PlayerMode.Inside ? item.kind is InteractionKind.Seat or InteractionKind.Exit :
                item.kind is not (InteractionKind.Seat or InteractionKind.Exit);
        }

        public bool Interact(HorrorInteractable item)
        {
            if (phase != Phase.Fiction || paused || !item || !CanTarget(item)) return false;
            switch (item.kind)
            {
                case InteractionKind.Seat:
                    if (stage == ChapterStage.Repair && inventory.Has(ItemKind.Relay)) RestoreTrain();
                    player.Sit();
                    Tell(stage == ChapterStage.Search ? "예비 계전기를 먼저 찾아야 한다." : "운전석 · W 가속, S 제동, C 일어서기", 4);
                    return true;
                case InteractionKind.Exit:
                    if (train.Speed > .05f || stage is not (ChapterStage.Search or ChapterStage.Repair))
                    {
                        Tell("지정된 정차 구간에서만 하차할 수 있다.", 3);
                        return false;
                    }
                    train.Condition.Doors = true;
                    leavingTrain = true;
                    input.Mode(null);
                    sound.Play(HorrorAudio.Cue.Relay, item.transform.position, HorrorBus.Train, .29f, true);
                    Tell("오른쪽 출입문이 열리는 중", 2);
                    return true;
                case InteractionKind.Board:
                    if (train.Speed > .05f || stage is not (ChapterStage.Search or ChapterStage.Repair)) return false;
                    train.Condition.Doors = false;
                    player.Board();
                    return true;
                case InteractionKind.Door:
                case InteractionKind.Locker:
                    if (item.locked && !inventory.Has(ItemKind.Key))
                    {
                        Tell("잠겨 있다. 비상함에 열쇠가 있었던 것 같다.", 4);
                        return false;
                    }
                    item.Switch();
                    if (item == door)
                    {
                        flags = item.Open ? flags | DoorFlag : flags & ~DoorFlag;
                        if (item.Open) creature.Wake();
                    }
                    sound.Play(HorrorAudio.Cue.Knock, item.transform.position, HorrorBus.Environment, .28f, true);
                    return true;
                case InteractionKind.Light:
                    item.Switch();
                    return true;
                case InteractionKind.Controls:
                    if ((flags & BreakerFlag) != 0) return false;
                    flags |= BreakerFlag;
                    if (signalLamp && signalLamp.lamp) signalLamp.lamp.enabled = true;
                    Tell("예비함 잠금 해제. 안쪽 선반에 계전기가 보인다.", 6);
                    sound.Play(HorrorAudio.Cue.Relay, item.transform.position, HorrorBus.Environment, .4f, true);
                    return true;
                case InteractionKind.Radio:
                    UseRadio();
                    return true;
                case InteractionKind.Monitor:
                    Tell(creature.Dangerous ? "CCTV · 통로에서 움직임 감지" : "CCTV · 02번 화면 신호 없음", 6);
                    return true;
                case InteractionKind.Recorder:
                    flags |= RecorderFlag;
                    Tell("점검 일지 · 신호 0번이 다시 켜지면 뒷길을 쓰라고 적혀 있다.", 9);
                    return true;
                case InteractionKind.Pickup:
                    if (item.item.kind == ItemKind.Relay && (flags & BreakerFlag) == 0)
                    {
                        Tell("예비함에 전력이 없다. 벽면 우회 스위치를 확인하자.", 5);
                        return false;
                    }
                    if (!inventory.Add(item.item)) return false;
                    if (item.item.kind == ItemKind.Relay) stage = ChapterStage.Repair;
                    item.gameObject.SetActive(false);
                    sound.Play(HorrorAudio.Cue.Confirm, player.Position, HorrorBus.UI, .30f, false);
                    Tell(item.item.label + " 획득", 4);
                    return true;
                default:
                    return false;
            }
        }

        void RestoreTrain()
        {
            inventory.Consume(ItemKind.Relay);
            train.Condition.Repair();
            train.Condition.Doors = false;
            stage = ChapterStage.Escape;
            player.Sit();
            sound.Play(HorrorAudio.Cue.Relay, player.Position, HorrorBus.Train, .4f, false);
            Save();
        }

        void UseRadio()
        {
            sound.Play(HorrorAudio.Cue.Radio, chapterCamera.transform.position, HorrorBus.Voice, .24f, false);
            Tell(train.Condition.Radio ? "관제 수신 대기 · 전방 비상 신호를 따라 이동" : "무전기에서 잡음만 들린다.", 5);
        }

        void UseItem()
        {
            if (!inventory.Current) return;
            switch (inventory.Current.kind)
            {
                case ItemKind.Battery:
                    if (player.Charge > .95f) { Tell("손전등에 전력이 충분하다.", 3); return; }
                    inventory.Consume(ItemKind.Battery);
                    player.SetCharge(1);
                    Tell("손전등 배터리 교체 완료", 3);
                    break;
                case ItemKind.Radio: UseRadio(); break;
                default: Tell(inventory.Current.description, 6); break;
            }
        }

        void React(HorrorEvent item)
        {
            if (!string.IsNullOrEmpty(item.message)) Tell(item.message, item.duration);
            Vector3 at = chapterCamera.transform.position;
            switch (item.effect)
            {
                case HorrorEffect.Flicker:
                    sound.Play(HorrorAudio.Cue.Relay, at, HorrorBus.Horror, .22f, true);
                    break;
                case HorrorEffect.PhantomStation:
                    falseStation = true;
                    sound.Voice(at + chapterCamera.transform.forward * 4);
                    break;
                case HorrorEffect.Silhouette:
                    var frame = tunnel.Line.At(train.Distance + 60);
                    silhouette.transform.SetPositionAndRotation(frame.Point(1.8f, 0), frame.Rotation);
                    silhouette.SetActive(true);
                    break;
                case HorrorEffect.Footsteps:
                    sound.Play(HorrorAudio.Cue.Step, at - chapterCamera.transform.forward * 6, HorrorBus.Horror, .48f, true);
                    break;
                case HorrorEffect.PowerDip:
                    train.Condition.SetPower(Mathf.Max(.42f, train.Condition.Power - .13f));
                    sound.Play(HorrorAudio.Cue.Relay, at, HorrorBus.Train, .38f, false);
                    break;
                case HorrorEffect.Radio:
                    train.Condition.Radio = false;
                    sound.Play(HorrorAudio.Cue.Radio, at, HorrorBus.Voice, .37f, false);
                    break;
                case HorrorEffect.Door:
                    sound.Play(HorrorAudio.Cue.Knock, at - chapterCamera.transform.forward * 5, HorrorBus.Horror, .33f, true);
                    break;
                case HorrorEffect.ChangedTunnel:
                    flags |= ChangedMarkerFlag;
                    if (flippedSign) flippedSign.SetActive(true);
                    SoundNearRoom(HorrorAudio.Cue.Knock);
                    break;
            }
        }

        void SoundNearRoom(HorrorAudio.Cue cue) =>
            sound.Play(cue, service.TransformPoint(new Vector3(11f, 2, -69)), HorrorBus.Horror, .36f, true);

        void Fail()
        {
            phase = Phase.Lost;
            input.Mode(null);
            SetCursor(false);
        }

        void Save()
        {
            if (train == null || player == null) return;
            checkpoint = new HorrorCheckpoint
            {
                stage = (int)stage, distance = train.Distance, power = train.Condition.Power, battery = player.Charge,
                time = elapsed, flags = flags, events = events.PlayedMask, playerMode = (int)player.Mode,
                radio = train.Condition.Radio, doors = train.Condition.Doors,
                playerOffset = player.Mode == PlayerMode.Tunnel ? service.InverseTransformPoint(player.Position) :
                    player.Mode == PlayerMode.Inside ? player.InteriorPosition : Vector3.zero,
                inventory = inventory.Items.Select(i => (int)i.kind).ToArray()
            };
            if (!settings.liveSave || checkpoint.Write()) lastCheckpoint = Time.unscaledTime;
        }

        void Resume()
        {
            if (checkpoint == null || pending) return;
            if (introScene.IsValid() && introScene.isLoaded)
            {
                pending = true;
                phase = Phase.Loading;
                introMessage = "체크포인트로 이동 중";
                DisplayIntroduction(false);
                ReleaseIntroduction(() =>
                {
                    pending = false;
                    RestoreCheckpoint();
                });
                return;
            }
            RestoreCheckpoint();
        }

        void RestoreCheckpoint()
        {
            var saved = checkpoint;
            ClearWorld();
            BuildWorld(saved.distance, 0);
            stage = (ChapterStage)saved.stage;
            flags = saved.flags;
            elapsed = saved.time;
            player.SetCharge(saved.battery);
            train.Condition.Restore(saved.power, stage is ChapterStage.Search or ChapterStage.Repair);
            train.Condition.Radio = saved.radio;
            train.Condition.Doors = saved.doors;
            events.Restore(saved.events, saved.time);
            inventory.Reset();
            foreach (int id in saved.inventory) inventory.Add(settings.Item((ItemKind)id));
            if (door) door.SetOpen((flags & DoorFlag) != 0);
            if (flippedSign) flippedSign.SetActive((flags & ChangedMarkerFlag) != 0);
            if (signalLamp && signalLamp.lamp && (flags & BreakerFlag) != 0) signalLamp.lamp.enabled = true;
            foreach (var pickup in service.GetComponentsInChildren<HorrorInteractable>())
                if (pickup.item && (inventory.Has(pickup.item.kind) || ((stage is ChapterStage.Escape or ChapterStage.Complete) && pickup.item.kind == ItemKind.Relay)))
                    pickup.gameObject.SetActive(false);
            if ((PlayerMode)saved.playerMode == PlayerMode.Tunnel && (stage is ChapterStage.Search or ChapterStage.Repair))
                player.Leave(service.TransformPoint(saved.playerOffset), service.rotation);
            else if ((PlayerMode)saved.playerMode == PlayerMode.Inside) player.RestoreInterior(saved.playerOffset);
            if (stage == ChapterStage.Complete) { input.Mode(null); SetCursor(false); }
            Tell("체크포인트에서 다시 시작", 4);
        }

        void ClearWorld()
        {
            tunnel?.Dispose();
            sound?.Dispose();
            if (world)
            {
                world.gameObject.SetActive(false);
                Destroy(world.gameObject);
            }
            player?.Dispose();
            world = null;
            tunnel = null;
            sound = null;
            player = null;
        }

        void ToMenu()
        {
            if (phase == Phase.Fiction) Save();
            ClearWorld();
            PrepareMenu();
        }

        void Tell(string value, float seconds)
        {
            status = value;
            statusUntil = Time.unscaledTime + seconds;
        }

        static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && phase == Phase.Fiction && stage != ChapterStage.Complete)
            {
                paused = true;
                input.Mode(null);
                SetCursor(false);
            }
        }

        void OnDestroy()
        {
            if (pixel) Destroy(pixel);
            ClearWorld();
            input?.Dispose();
            SetCursor(false);
        }

        void OnApplicationQuit()
        {
            if (phase == Phase.Fiction && settings && settings.liveSave) Save();
        }
    }
}

