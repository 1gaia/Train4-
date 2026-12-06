using UnityEngine;

namespace LineFour.Horror
{
    public sealed partial class HorrorChapter
    {
        static readonly Color Ink = new Color(.027f, .061f, .091f, .95f);
        static readonly Color Pale = new Color(.80f, .89f, .91f);
        static readonly Color Quiet = new Color(.52f, .65f, .67f);
        static readonly Color Amber = new Color(.94f, .64f, .33f);
        static readonly Color Aqua = new Color(.35f, .78f, .83f);

        void EnsureGui()
        {
            if (label != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Noto Sans CJK KR", "Arial" }, 24);
            pixel = new Texture2D(1, 1) { name = "HUD pixel" };
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply(false, true);
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 17, wordWrap = true };
            heading = new GUIStyle(label) { fontStyle = FontStyle.Bold, fontSize = 46, wordWrap = false };
            subtle = new GUIStyle(label) { fontSize = 14 };
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 16, alignment = TextAnchor.MiddleCenter };
            itemStyle = new GUIStyle(button) { fontSize = 13 };
        }

        void OnGUI()
        {
            EnsureGui();
            Matrix4x4 original = GUI.matrix;
            float scale = Mathf.Max(.25f, Mathf.Min(Screen.width / 1280f, Screen.height / 720f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            if (phase == Phase.Menu) Menu(w, h);
            else if (phase == Phase.Loading)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    Fill(0, 0, w, h, Color.black);
                    Copy(w * .5f - 180, h * .5f, 360, 48, introMessage, Quiet);
                }
            }
            else if (phase == Phase.Prelude) Prelude(w, h);
            else if (phase == Phase.Lost) Outcome(w, h, false);
            else if (stage == ChapterStage.Complete) Outcome(w, h, true);
            else if (paused) Pause(w, h);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            else if (debug) DebugUi(w, h);
#endif
            else Hud(w, h);
            GUI.matrix = original;
        }

        void Menu(float w, float h)
        {
            float width = Mathf.Min(w - 40, 540);
            float x = (w - width) * .5f;
            float y = (h - 455) * .5f;
            Fill(x, y, width, 455, Ink);
            Fill(x, y, width, 3, Amber);
            Copy(x + 25, y + 23, width - 50, 27, "4호선 터널 생존   /   CHAPTER 01", Amber, subtle);
            Copy(x + 24, y + 53, width - 48, 65, "신호 0번", Pale, heading);
            Copy(x + 26, y + 128, width - 52, 54,
                "인덕원 출발 후 관제에서 신호 하나가 사라졌다.", Quiet);
            if (GUI.Button(new Rect(x + 25, y + 205, width - 50, 43), "새 챕터 · 인덕원 출발", button)) BeginNew();
            GUI.enabled = checkpoint != null;
            if (GUI.Button(new Rect(x + 25, y + 257, width - 50, 43), "체크포인트 이어하기", button)) Resume();
            GUI.enabled = true;
            FlashOption(new Rect(x + 25, y + 312, width - 50, 44));
            if (GUI.Button(new Rect(x + 25, y + 372, width - 50, 43), "정상 운행으로", button))
                SceneManagerBack();
            if (Time.unscaledTime < statusUntil) Copy(x + 26, y + 425, width - 52, 30, status, Amber, subtle);
        }

        void SceneManagerBack()
        {
            if (pending) return;
            pending = true;
            SetCursor(false);
            if (introScene.IsValid() && introScene.isLoaded && introDrive && introDrive.Opening)
            {
                chapterCamera.enabled = false;
                chapterCamera.GetComponent<AudioListener>().enabled = false;
                DisplayIntroduction(true);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(introScene);
                UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(gameObject.scene);
            }
            else UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Oido_Run");
        }

        void FlashOption(Rect box)
        {
            bool value = GUI.Toggle(box, reduceFlashing, "조명 깜빡임 줄이기", itemStyle);
            if (value == reduceFlashing) return;
            reduceFlashing = value;
            PlayerPrefs.SetInt("TunnelHorror.ReducedFlashes", value ? 1 : 0);
        }

        void Prelude(float w, float h)
        {
            Fill(22, h - 91, 332, 64, Ink);
            Copy(36, h - 84, 310, 25, introMessage, firstAnomaly ? Amber : Pale);
            Copy(36, h - 53, 310, 23, "E 승하차 · W 가속 · S 제동", Quiet, subtle);
            if (GUI.Button(new Rect(w - 179, 106, 150, 30), "챕터 메뉴로", itemStyle) && !pending)
            {
                pending = true;
                LeavePrelude();
            }
        }

        void LeavePrelude()
        {
            phase = Phase.Loading;
            introMessage = "챕터 메뉴로 이동 중";
            DisplayIntroduction(false);
            ReleaseIntroduction(() =>
            {
                firstAnomaly = pending = false;
                PrepareMenu();
            });
        }

        void Pause(float w, float h)
        {
            const float width = 360;
            float x = (w - width) * .5f, y = (h - 300) * .5f;
            Fill(x, y, width, 300, Ink);
            Copy(x + 21, y + 15, 315, 48, "일시정지", Pale, heading);
            if (GUI.Button(new Rect(x + 22, y + 80, 316, 43), "계속", button))
            {
                paused = false;
                input.Mode(leavingTrain ? null : player.Mode == PlayerMode.Cab);
                SetCursor(true);
            }
            FlashOption(new Rect(x + 22, y + 137, 316, 38));
            if (GUI.Button(new Rect(x + 22, y + 191, 316, 43), "챕터 메뉴로", button)) ToMenu();
        }

        void Outcome(float w, float h, bool won)
        {
            float x = w * .5f - 225, y = h * .5f - 151;
            Fill(0, 0, w, h, new Color(.014f, .032f, .049f, .89f));
            Fill(x, y, 450, 300, Ink);
            Copy(x + 23, y + 22, 404, 64, won ? "선로 복귀" : "신호 두절", won ? Aqua : Amber, heading);
            Copy(x + 24, y + 104, 408, 82, won
                ? "열차가 폐쇄 구간을 벗어났다. 관제에서 다시 응답이 들린다."
                : "열차로 돌아가는 길에서 신호가 끊겼다.", Pale);
            if (!won && GUI.Button(new Rect(x + 24, y + 186, 402, 42), "체크포인트로 돌아가기", button)) Resume();
            if (GUI.Button(new Rect(x + 24, y + 239, 402, 40), "챕터 메뉴", button)) ToMenu();
        }

        void Hud(float w, float h)
        {
            bool seated = player.Mode == PlayerMode.Cab;
            string task = stage switch
            {
                ChapterStage.Approach => dockAt == 0 ? "전방 신호를 따라 운행" : "정비 구간으로 감속 중",
                ChapterStage.Search => (flags & BreakerFlag) != 0 ? "예비함에서 계전기를 찾는다" :
                    inventory.Has(ItemKind.Key) ? "정비실의 벽면 스위치를 확인한다" : "우측 출입문 · 비상함에서 열쇠를 찾는다",
                ChapterStage.Repair => "계전기를 들고 열차 운전석으로 복귀",
                _ => "전방 비상 신호를 따라 폐쇄선을 벗어난다"
            };
            Fill(22, 20, 375, 80, Ink);
            Copy(36, 26, 338, 22, falseStation ? "정차 예정   /   신호 0번" : "폐쇄선   /   신호 0번", Amber, subtle);
            Copy(36, 52, 345, 39, task, Pale);
            if (lastCheckpoint > 0 && Time.unscaledTime - lastCheckpoint < 3)
                Copy(w - 172, 23, 150, 23, "체크포인트 저장됨", Quiet, subtle);
            if (seated)
            {
                Color electric = train.Condition.EmergencyLight ? Amber : Aqua;
                Fill(22, h - 92, 385, 68, Ink);
                Copy(36, h - 85, 350, 28, $"{train.Speed * 3.6f:00} km/h      전력 {train.Condition.Power:P0}      통신 {(train.Condition.Radio ? "연결" : "두절")}", electric);
                Copy(36, h - 52, 350, 24, "W 가속 · S 제동 · Space 비상제동 · C 일어서기", Quiet, subtle);
            }
            else
            {
                Fill(w * .5f - 1, h * .5f - 1, 3, 3, Pale);
                if (activeTarget)
                {
                    Fill(w * .5f - 128, h * .5f + 21, 256, 33, Ink);
                    Copy(w * .5f - 110, h * .5f + 24, 230, 29, $"E   {activeTarget.Prompt}", Pale);
                }
                float start = w * .5f - 263;
                for (int i = 0; i < Inventory.Capacity; i++)
                {
                    var rect = new Rect(start + i * 88, h - 66, 83, 36);
                    if (i < inventory.Items.Count)
                    {
                        Fill(rect.x, rect.y, rect.width, rect.height, i == inventory.Selected ? Amber : Ink);
                        Copy(rect.x + 7, rect.y + 3, rect.width - 12, rect.height - 5,
                            inventory.Items[i].label, i == inventory.Selected ? Ink : Pale, subtle);
                    }
                    else Fill(rect.x, rect.y, rect.width, rect.height, new Color(.035f, .070f, .09f, .63f));
                }
                Copy(start, h - 28, 565, 25,
                    $"F 손전등 {player.Charge:P0}   ·   Shift 달리기   ·   Ctrl 앉기   ·   휠 선택 / Q 사용", Quiet, subtle);
            }
            if (Time.unscaledTime < statusUntil)
            {
                float y = h - (seated ? 117 : 112);
                Fill(w * .5f - 258, y, 516, 36, Ink);
                Copy(w * .5f - 245, y + 3, 489, 33, status, Pale);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void DebugUi(float w, float h)
        {
            float x = (w - 440) * .5f, y = (h - 542) * .5f;
            Fill(x, y, 440, 542, Ink);
            Copy(x + 18, y + 12, 394, 40, $"F3 · {stage}   {train.Distance:F0} m   {creature.State}", Amber);
            Copy(x + 18, y + 48, 394, 23, $"이벤트 {events.Active?.label ?? "대기"} · 청크 {tunnel.Count} · 경과 {Time.unscaledTime - started:F0}초", Quiet, subtle);
            for (int i = 0; i < settings.events.Length; i++)
                if (GUI.Button(new Rect(x + 18, y + 77 + i * 32, 404, 28), settings.events[i].label, itemStyle))
                    React(events.Force(i, elapsed));
            float power = GUI.HorizontalSlider(new Rect(x + 130, y + 345, 285, 24), train.Condition.Power, 0, 1);
            if (power != train.Condition.Power) train.Condition.SetPower(power);
            Copy(x + 18, y + 335, 105, 28, $"전력 {power:P0}", Pale, subtle);
            if (GUI.Button(new Rect(x + 18, y + 369, 404, 33), "정비 구간으로 이동", itemStyle)) DebugDock();
            if (GUI.Button(new Rect(x + 18, y + 408, 404, 33), "괴생명체 배회 시작", itemStyle)) creature.Wake();
            if (GUI.Button(new Rect(x + 18, y + 447, 404, 33), "체크포인트 초기화", itemStyle))
            {
                if (settings.liveSave) HorrorCheckpoint.Erase();
                checkpoint = null;
            }
        }

        void DebugDock()
        {
            train.SetDistance(tunnel.Line, settings.stopDistance);
            tunnel.Show(train.Distance);
            player.Sit();
            RefreshProxies();
            StopForFailure();
            input.Mode(null);
        }
#endif

        void Copy(float x, float y, float w, float h, string text, Color color, GUIStyle style = null)
        {
            var old = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(new Rect(x, y, w, h), text, style ?? label);
            GUI.contentColor = old;
        }

        void Fill(float x, float y, float w, float h, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), pixel);
            GUI.color = old;
        }
    }
}
