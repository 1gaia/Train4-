using System.Collections.Generic;
using UnityEngine;

namespace LineFour.Oido
{
    public enum DoorPhase { Closed, Opening, Boarding, Closing }
    public sealed class RunState
    {
        public static readonly float[] Stops = RouteSchedule.Stops;
        public static readonly string[] Names = RouteSchedule.Names;
        public const float Tolerance=4;
        public const float MaxSpeed = 100f / 3.6f;
        const float OppositeStopOffset = 200f; // The supplied 10-car stop markers face opposite ends of the platform.
        public bool CurveBraking { get; private set; }
        internal bool[] ScreenDoorStops;
        float stopError;
        double travel;
        float lastDistance;
        TrackPath runningPath;
        public int Score, Misses, LastAccuracy;
        public float LastError;
        public string Receipt="첫 승하차 대기";
        public bool Missed;
        public float Distance, Speed, Dwell, DoorTravel;
        public int Target, Served = -1;
        public DoorPhase Phase;
        public bool Doors => Phase!=DoorPhase.Closed;
        public bool Complete;
        public int StartStation { get; private set; }
        public int EndStation { get; private set; } = Stops.Length - 1;
        public int Direction => EndStation < StartStation ? -1 : 1;
        public bool Reverse => Direction < 0;
        public int StopCount => Mathf.Abs(EndStation - StartStation) + 1;
        public int StopNumber => Mathf.Abs(Target - StartStation) + 1;

        internal float StopTravel(int station)
        {
            var path = CurveRoute.Path;
            float travelAtStop = path.TravelAt(Stops[station], Reverse);
            return Reverse ? travelAtStop - OppositeStopOffset : travelAtStop;
        }

        internal float StopSource(int station) => Reverse
            ? CurveRoute.Path.SourceAt(StopTravel(station), true) : Stops[station];

        public float Remaining => Direction * (StopTravel(Target) - CurveRoute.Path.TravelAt(Distance, Reverse));
        public bool InZone => Mathf.Abs(Remaining) <= Tolerance;
        public bool Stopped => Speed < 0.01f;

        internal void ConfigureService(int start, int end)
        {
            StartStation = start;
            EndStation = end;
            Served = -1;
            Score = Misses = LastAccuracy = 0;
            LastError = 0;
            Receipt = "첫 승하차 대기";
            Phase = DoorPhase.Closed;
            RestartSection();
        }

        public void Step(float dt, bool power, bool brake, bool emergency)
        {
            CurveBraking = false;
            if (Complete || Missed) return;
            if (Phase==DoorPhase.Opening) {
                DoorTravel=Mathf.Min(1,DoorTravel+dt/1.6f);
                if(DoorTravel>=1) { Phase=DoorPhase.Boarding; Score+=25;Receipt=Names[Target]+"  문 열기 +25"; }
                return;
            }
            if (Phase==DoorPhase.Boarding) { Dwell+=dt; return; }
            if (Phase==DoorPhase.Closing) {
                DoorTravel=Mathf.Max(0,DoorTravel-dt/1.8f);
                if(DoorTravel==0) {
                    Phase=DoorPhase.Closed; Served=Target;
                    LastError=stopError;
                    LastAccuracy=Mathf.RoundToInt(100*Mathf.Clamp01(1-Mathf.Abs(LastError)/Tolerance));
                    Score+=225+LastAccuracy;
                    Receipt=Names[Target]+"  승하차 +200  ·  정차 +"+LastAccuracy+"  ·  닫기 +25";
                    Complete = Target == EndStation;
                    if (!Complete) Target += Direction;
                }
                return;
            }
            if (Served<0 || (Stopped && InZone)) {Speed=0;return;}
            float previous = Speed;
            float acceleration = emergency ? -2.15f : brake ? -1.23f :
                power ? Mathf.Lerp(1.02f, 0.48f, Speed / MaxSpeed) : -0.09f;
            Speed = Mathf.Clamp(Speed + acceleration * dt, 0, MaxSpeed);
            var path = CurveRoute.Path;
            if (path != runningPath || Distance != lastDistance)
            {
                runningPath = path;
                travel = path.TravelAt(Distance, Reverse);
            }
            float predictedTravel = (float)(travel + Direction * (previous + Speed) * .5f * dt);
            if (CurveRoute.TryCurveLimitAtTravel(predictedTravel, out float toCurve, out int limitKmh, Reverse))
            {
                const float approachDeceleration = .8f;
                float limit = limitKmh / 3.6f;
                float allowed = Mathf.Sqrt(limit * limit + 2 * approachDeceleration * Mathf.Max(0, toCurve));
                CurveBraking = Speed > allowed;
                Speed = Mathf.Min(Speed, allowed);
            }
            travel += Direction * (previous + Speed) * .5f * dt;
            Distance = lastDistance = path.SourceAt((float)travel, Reverse);
            if (Remaining < -Tolerance) {
                Score-=100;Misses++;Missed=true;Speed=0;Receipt=Names[Target]+"  무정차 통과 −100";
            }
        }

        public void Service()
        {
            if (Complete || Missed || !Stopped || !InZone) return;
            if (Phase==DoorPhase.Closed) {
                stopError = -Remaining;
                if (Reverse) Distance = StopSource(Target);
                else if (ScreenDoorStops != null && Target < ScreenDoorStops.Length && ScreenDoorStops[Target])
                    Distance = Stops[Target];
                Phase=DoorPhase.Opening; Dwell=0; Speed=0;
            }
            else if (Phase==DoorPhase.Boarding && Dwell>=3) Phase=DoorPhase.Closing;
        }

        public void RestartSection()
        {
            if(Doors)return;
            if (Complete) { Served=-1; Score=Misses=LastAccuracy=0;LastError=0;Receipt="첫 승하차 대기"; }
            Target = Served < 0 ? StartStation : Served + Direction;
            Distance = StopSource(Served < 0 ? StartStation : Served);
            Speed = 0;
            if (Missed && Served >= 0)
                Distance = CurveRoute.Path.SourceAt(StopTravel(Target) - Direction * 24, Reverse);
            runningPath=null;
            Missed=false;
            DoorTravel=0; Dwell=0; Phase=DoorPhase.Closed; Complete=false;
        }
    }

    public sealed class Line4Drive : MonoBehaviour
    {
        const float CabEyeHeight = 2.89f;

        public Transform consist;
        public Camera cabCamera;
        public SkinnedMeshRenderer[] doorCars;
        public int[] platformShapes;
        public float cabEyeZ = -1.88f;
        public float[] passengerDoors;
        public Shader passengerFabric;
        [SerializeField] PlatformScreenDoors[] screenDoors = System.Array.Empty<PlatformScreenDoors>();
        [SerializeField] Vector2 longTunnelCameraRange;
        PlatformScreenDoors movingScreenDoors;
        Vector3 screenDoorDirection;
        PassengerFlow passengers;
        CurveRoute curve;
        RouteAudio routeAudio;
        public bool Opening { get; private set; }=true;
        float titleTime;
        static readonly (int Start, int End)[] Services = { (0, 50), (50, 0), (0, 23), (23, 3), (0, 47) };
        static readonly string[] ServiceLabels = System.Array.ConvertAll(Services, service => RunState.Names[service.End] + "행");
        static readonly string[] StationLabels = System.Array.ConvertAll(RouteSchedule.Ids, id =>
            id + "  " + RouteSchedule.Names[System.Array.IndexOf(RouteSchedule.Ids, id)]);
        static readonly string[] StationViewLabels = { "승강장", "상공" };
        int selectedService = -1;
        int selectedStart;
        GUIStyle serviceButton;
        GUIStyle stationSearchStyle;
        internal bool ViewingStation { get; private set; }
        int viewedStation;
        bool aerialStationView;
        bool horrorIntroduction, loadingHorror;
        Pose cameraBeforeStationView;
        string stationSearch = "";
        Vector2 stationScroll;
        readonly List<int> stationMatches = new List<int>();
        public readonly RunState run = new RunState();
        public int View { get; private set; }
        private Vector3 origin;
        private float normalFarClip;
        private Font font;
        private GUIStyle style;
        private AudioSource rolling, chime;
        private bool power, brake, emergency;
        private float yaw,pitch,lastDoorWeight=-1;
        private static readonly Color Ink = new Color(.035f,.09f,.13f,.95f);
        private static readonly Color Blue = new Color(.18f,.78f,.96f);
        private static readonly Color Pale = new Color(.72f,.83f,.87f);

        void Start()
        {
            origin = consist.position;
            normalFarClip = cabCamera.farClipPlane;
            run.ScreenDoorStops = new bool[screenDoors.Length];
            for (int i = 0; i < screenDoors.Length; i++)
                run.ScreenDoorStops[i] = screenDoors[i] != null;
            font = Font.CreateDynamicFontFromOSFont(new[] {"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR","Arial"}, 24);
            rolling = gameObject.AddComponent<AudioSource>(); chime = gameObject.AddComponent<AudioSource>();
            rolling.clip = MakeSound(false); rolling.loop = true; rolling.volume=0; rolling.Play();
            chime.clip = MakeSound(true); chime.volume=.3f;
            passengers=gameObject.AddComponent<PassengerFlow>();
            passengers.Prepare(passengerDoors,consist,passengerFabric);
            curve = gameObject.AddComponent<CurveRoute>();
            curve.Prepare(this);
            gameObject.AddComponent<RouteAtmosphere>();
            routeAudio = gameObject.AddComponent<RouteAudio>();
            UpdateCamera();
        }
        public void BeginRun()
        {
            if (!Opening) return;
            var service = Services[Mathf.Max(0, selectedService)];
            StartService(selectedService < 0 ? service.Start : selectedStart, service.End);
        }

        internal void BeginHorrorIntroduction()
        {
            horrorIntroduction = true;
            StartService(16, 17);
        }

        void StartService(int start, int end)
        {
            if (movingScreenDoors) movingScreenDoors.SetOpening(0, screenDoorDirection);
            movingScreenDoors = null;
            if (lastDoorWeight > 0)
            {
                for (int i = 0; i < doorCars.Length; i++)
                    doorCars[i].SetBlendShapeWeight(openingRight ? 1 - platformShapes[i] : platformShapes[i], 0);
            }
            lastDoorWeight = 0;
            power = brake = emergency = false;
            ViewingStation = false;
            run.ConfigureService(start, end);
            if (routeAudio) routeAudio.ResetForRun();
            consist.position = origin + Vector3.forward * run.Distance;
            curve.PlaceTrain(consist.position, run.Reverse);
            curve.ShowTrack(consist.position.z, cabCamera.farClipPlane);
            Opening = false;
            View = 1;
            yaw = pitch = 0;
            ReleaseMouse();
            UpdateCamera();
        }
        public void ReplayOpening()
        {
            if(!run.Complete)return;
            run.RestartSection();consist.position=origin;Opening=true;View=0;yaw=pitch=titleTime=0;
            selectedService = -1;
            UpdateCameraFarClip();
            curve.PlaceTrain(origin);
            curve.ShowTrack(origin.z, cabCamera.farClipPlane);
            ReleaseMouse();passengers.Display(run);
        }

        AudioClip MakeSound(bool bell)
        {
            const int rate = 22050;
            float[] samples = new float[rate];
            for (int i=0;i<rate;i++)
            {
                float t=(float)i/rate;
                if (bell) {
                    float local=t<.35f?t:t-.35f, hz=t<.35f?660:880;
                    samples[i]=.4f*Mathf.Sin(2*Mathf.PI*hz*local)*Mathf.Exp(-7*local)*Mathf.Clamp01(local*140);
                } else {
                    samples[i]=.34f*Mathf.Sin(2*Mathf.PI*68*t)+.12f*Mathf.Sin(2*Mathf.PI*136*t)
                        +.11f*Mathf.Sin(2*Mathf.PI*343*t)*Mathf.Pow(.5f+.5f*Mathf.Cos(2*Mathf.PI*4*t),12);
                }
            }
            var clip=AudioClip.Create(bell?"Platform chime":"Traction loop", rate,1,rate,false);
            clip.SetData(samples,0); return clip;
        }

        void Update()
        {
            if (ViewingStation)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) CloseStationView();
                return;
            }
            if (!horrorIntroduction && Input.GetKeyDown(KeyCode.M))
            {
                OpenStationView();
                return;
            }
            if(Opening) {
                titleTime+=Time.deltaTime;
                Vector3 eye=Vector3.Lerp(new Vector3(-6.8f,3.5f,6),new Vector3(-5.6f,3.25f,4),Mathf.PingPong(titleTime*.07f,1));
                cabCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(new Vector3(0,2,-4)-eye));
                if (selectedService >= 0 && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) BeginRun();
                passengers.Display(run); return;
            }
            if (Input.GetKeyDown(KeyCode.C)) CycleView();
            if (Input.GetKeyDown(KeyCode.F)) {yaw=pitch=0;orbitDistance=42;}
            if (Input.GetMouseButtonDown(1)) { Cursor.lockState=CursorLockMode.Locked; Cursor.visible=false; }
            if (!Input.GetMouseButton(1) || Input.GetKeyDown(KeyCode.Escape)) ReleaseMouse();
            else if (Cursor.lockState==CursorLockMode.Locked) {
                TurnView(Input.GetAxisRaw("Mouse X")*2.8f,-Input.GetAxisRaw("Mouse Y")*2.8f);
            }
            if (Input.GetKeyDown(KeyCode.R)) {
                if(run.Complete){ReplayOpening();return;}
                run.RestartSection();
            }
            if (Input.GetKeyDown(KeyCode.E)) {
                var was=run.Phase; run.Service(); if(was!=run.Phase) chime.Play();
            }
            if(View==2)Walk(new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0)),Time.deltaTime);
            if(View==0)orbitDistance=Mathf.Clamp(orbitDistance-Input.mouseScrollDelta.y*3,14,92);
            power=(View!=2 && Input.GetKey(KeyCode.W))||Input.GetKey(KeyCode.UpArrow);
            brake=(View!=2 && Input.GetKey(KeyCode.S))||Input.GetKey(KeyCode.DownArrow);
            emergency=Input.GetKey(KeyCode.Space);
            run.Step(Time.deltaTime,power,brake,emergency);
            float weight=100*Mathf.SmoothStep(0,1,run.DoorTravel);
            if(weight!=lastDoorWeight) {
                // Closing the last few millimeters can advance the target to the next station.
                if (weight > 0 && lastDoorWeight <= 0)
                {
                    movingScreenDoors = !run.Reverse && run.Target < screenDoors.Length ? screenDoors[run.Target] : null;
                    screenDoorDirection = CurveRoute.Heading(RunState.Stops[run.Target]) * Vector3.forward;
                    openingRight = !run.Reverse && CurveRoute.Path.PlatformOnRight(run.Target);
                }
                for (int i = 0; i < doorCars.Length; i++)
                    doorCars[i].SetBlendShapeWeight(openingRight ? 1 - platformShapes[i] : platformShapes[i], weight);
                if (movingScreenDoors) movingScreenDoors.SetOpening(weight / 100f, screenDoorDirection);
                if (weight == 0) movingScreenDoors = null;
                lastDoorWeight=weight;
            }
            consist.position=origin+Vector3.forward*run.Distance;
            curve.PlaceTrain(consist.position, run.Reverse);
            curve.ShowTrack(consist.position.z, cabCamera.farClipPlane);
            passengers.Display(run);
            rolling.volume=0;
            UpdateCamera();
        }

        Vector3 saloonEye=new Vector3(0,2.82f,-5.4f);
        bool openingRight;
        float orbitDistance=42;
        void Walk(Vector2 input,float dt)
        {
            Vector3 delta=Quaternion.Euler(0,180+yaw,0)*new Vector3(input.x,0,input.y);
            saloonEye+=Vector3.ClampMagnitude(delta,1)*dt*2.3f;
            saloonEye.z=Mathf.Clamp(saloonEye.z,-201.1f,-3.3f);
            float boundary=Mathf.Abs(Mathf.Repeat(-saloonEye.z+.24f,20.48f)-10.24f);
            float halfWidth=boundary>8.8f?.35f:.48f;
            saloonEye.x=Mathf.Clamp(saloonEye.x,-halfWidth,halfWidth);
        }

        void UpdateCamera()
        {
            if (ViewingStation) return;
            UpdateCameraFarClip();
            Vector3 nose=consist.position;
            if (View == 0)
            {
                curve.ResetLods();
                TrackFrame frame = CurveRoute.AtOffset(nose.z, -18, run.Reverse);
                Vector3 aim = frame.Point(nose.x, nose.y + 1.9f);
                Vector3 orbit = Quaternion.Euler(-Mathf.Clamp(39 + pitch, 10, 79), 20 + yaw, 0) * Vector3.forward * orbitDistance;
                orbit = frame.Rotation * orbit;
                cabCamera.transform.SetPositionAndRotation(aim + orbit, Quaternion.LookRotation(-orbit));
                return;
            }
            bool saloon = View == 2;
            Vector3 eye = saloon ? saloonEye : new Vector3(.36f, CabEyeHeight, cabEyeZ - .16f);
            Vector3 facing = saloon ? new Vector3(0, -.02f, -1) : new Vector3(0, -.13f, 1);
            Vector3 position = curve.CameraOnTrain(nose, eye, saloon, out Quaternion heading, run.Reverse);
            cabCamera.transform.SetPositionAndRotation(position, heading * Quaternion.LookRotation(facing) * Quaternion.Euler(pitch, yaw, 0));
        }

        void UpdateCameraFarClip()
        {
            // Keep the far end of the long authored bore visible from the cab on either track.
            const float tunnelFarClip = 750f;
            bool longTunnelView = !Opening && !ViewingStation && View == 1 &&
                run.Distance >= longTunnelCameraRange.x && run.Distance < longTunnelCameraRange.y;
            float distance = longTunnelView ? Mathf.Max(normalFarClip, tunnelFarClip) : normalFarClip;
            if (cabCamera.farClipPlane != distance) cabCamera.farClipPlane = distance;
        }
        public void TurnView(float horizontal,float vertical)
        {

            yaw=Mathf.Repeat(yaw+horizontal+180,360)-180;
            pitch=Mathf.Clamp(pitch+vertical,-75,75);
            UpdateCamera();
        }
        public void CycleView()
        {
            View=(View+1)%3; yaw=pitch=0; ReleaseMouse(); UpdateCamera();
        }
        void ReleaseMouse() { if(Cursor.lockState!=CursorLockMode.None) Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
        void OnApplicationFocus(bool focus) { if(!focus) ReleaseMouse(); }
        void OnDisable() { ReleaseMouse(); }

        void RectColor(float x,float y,float w,float h,Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.color=c; GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture); GUI.color=Color.white;
        }
        void Label(float x,float y,float w,float h,string msg,int size,Color color,bool bold=false)
        {
            style.fontSize=size; style.fontStyle=bold?FontStyle.Bold:FontStyle.Normal; style.normal.textColor=color;
            GUI.Label(new Rect(x,y,w,h),msg,style);
        }

        void OpenStationView()
        {
            ReleaseMouse();
            cameraBeforeStationView = new Pose(cabCamera.transform.position, cabCamera.transform.rotation);
            ViewingStation = true;
            viewedStation = Opening ? selectedStart : run.Target;
            aerialStationView = false;
            stationSearch = "";
            RefreshStationMatches();
            stationScroll.y = Mathf.Max(0, viewedStation * 30 - 60);
            ShowStation();
        }

        void CloseStationView()
        {
            ViewingStation = false;
            cabCamera.transform.SetPositionAndRotation(cameraBeforeStationView.position, cameraBeforeStationView.rotation);
            UpdateCameraFarClip();
            curve.ShowTrack(consist.position.z, cabCamera.farClipPlane);
        }

        int StationViewDestination()
        {
            int destination = Opening ? Services[Mathf.Max(0, selectedService)].End : run.EndStation;
            if (destination != viewedStation) return destination;
            int jinjeop = RouteSchedule.Stops.Length - 1;
            return viewedStation == jinjeop ? 0 : jinjeop;
        }

        internal static Pose StationCameraPose(TrackPath path, int station, bool aerial)
        {
            // Stops are at the front of the consist. Frame the platform near its middle.
            var center = path.AtTravel(path.TravelAt(RouteSchedule.Stops[station]) - 100f);
            float side = path.PlatformOnRight(station) ? 1 : -1;
            Vector3 eye = aerial ? center.Point(side * 62, 58) - center.Rotation * Vector3.forward * 44 :
                center.Point(side * 3.2f, 3.05f) - center.Rotation * Vector3.forward * 34;
            Vector3 target = aerial ? center.Point(0, 1.5f) : center.Point(side * 2.4f, 2.1f);
            return new Pose(eye, Quaternion.LookRotation(target - eye));
        }

        void ShowStation()
        {
            UpdateCameraFarClip();
            var pose = StationCameraPose(CurveRoute.Path, viewedStation, aerialStationView);
            cabCamera.transform.SetPositionAndRotation(pose.position, pose.rotation);
            curve.ShowTrack(RouteSchedule.Stops[viewedStation], cabCamera.farClipPlane);
        }

        void RefreshStationMatches()
        {
            stationMatches.Clear();
            string query = stationSearch.Trim();
            for (int i = 0; i < StationLabels.Length; i++)
            {
                if (StationLabels[i].IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    RouteSchedule.English[i].IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    stationMatches.Add(i);
            }
        }

        void DrawStationView(float h)
        {
            RectColor(24,22,310,h-46,Ink);
            Label(42,30,170,32,"역 둘러보기",21,Color.white,true);
            if (GUI.Button(new Rect(214,32,102,27), "돌아가기 · Esc", serviceButton))
            {
                CloseStationView();
                return;
            }
            Label(42,67,274,23,"역 이름 또는 역 번호",14,Pale);
            string query = GUI.TextField(new Rect(42,91,274,27), stationSearch, 40, stationSearchStyle);
            if (query != stationSearch)
            {
                stationSearch = query;
                stationScroll = Vector2.zero;
                RefreshStationMatches();
            }
            Label(42,123,274,24,StationLabels[viewedStation],17,Blue,true);
            int view = GUI.SelectionGrid(new Rect(42,151,274,30), aerialStationView ? 1 : 0, StationViewLabels, 2, serviceButton);
            if ((view == 1) != aerialStationView)
            {
                aerialStationView = view == 1;
                ShowStation();
            }
            if (stationMatches.Count == 0) Label(42,191,274,28,"검색 결과 없음",14,Pale);
            stationScroll = GUI.BeginScrollView(new Rect(42,191,274,h-295), stationScroll,
                new Rect(0,0,255,stationMatches.Count*30));
            for (int i = 0; i < stationMatches.Count; i++)
            {
                int station = stationMatches[i];
                if (GUI.Toggle(new Rect(0,i*30,255,27), station == viewedStation, StationLabels[station], serviceButton) &&
                    station != viewedStation)
                {
                    viewedStation = station;
                    ShowStation();
                }
            }
            GUI.EndScrollView();
            int destination = StationViewDestination();
            Label(42,h-97,274,25,RunState.Names[destination] + "행으로 새 운행",14,Pale);
            if (GUI.Button(new Rect(42,h-66,274,30), "이 역으로 열차 이동", serviceButton))
                StartService(viewedStation, destination);
        }

        static Rect StartButton(float h) => new Rect(56,h*.5f+146,365,48);
        void Title(float h)
        {
            float y=h*.5f-230;
            RectColor(26,y,444,451,Ink);RectColor(26,y,444,5,Blue);
            Label(56,y+26,375,28,"SEOUL METRO     /     LINE 04",16,Blue,true);
            Label(53,y+63,395,83,"4호선 운전실",48,Color.white,true);
            Label(56,y+132,375,24,"행선지를 선택하세요",16,Color.white,true);
            int service = GUI.SelectionGrid(new Rect(56,y+162,365,35), selectedService, ServiceLabels, ServiceLabels.Length, serviceButton);
            if (service >= 0 && service != selectedService)
            {
                selectedService = service;
                selectedStart = Services[service].Start;
            }
            RectColor(56,y+202,363,1,new Color(.27f,.39f,.44f));
            Label(56,y+213,375,29,"정차 표지 ±4 m 안에서 멈추세요.",17,Color.white,true);
            bool enabled = GUI.enabled;
            if (selectedService >= 0)
            {
                int destination = Services[selectedService].End;
                GUI.enabled = enabled && selectedStart > (destination == 0 ? 1 : 0);
                if (GUI.Button(new Rect(56,y+250,33,32), "‹", serviceButton))
                    selectedStart -= selectedStart - 1 == destination ? 2 : 1;
                GUI.enabled = enabled && selectedStart < (destination == RunState.Stops.Length - 1 ? destination - 1 : RunState.Stops.Length - 1);
                if (GUI.Button(new Rect(388,y+250,33,32), "›", serviceButton))
                    selectedStart += selectedStart + 1 == destination ? 2 : 1;
                GUI.enabled = enabled;
                Label(99,y+250,283,32,RunState.Names[selectedStart]+"  →  "+RunState.Names[destination],20,Color.white,true);
                Label(56,y+286,365,26,"출발역 변경    ·    "+(Mathf.Abs(destination-selectedStart)+1)+"개 역",15,Pale);
            }
            Label(56,y+324,385,27,"W 가속    S 제동    E 출입문    C 시점",15,Color.white);
            GUI.enabled = enabled && selectedService >= 0;
            if (GUI.Button(StartButton(h), "운행 시작  ·  Enter", serviceButton)) BeginRun();
            GUI.enabled = enabled;
        }
        void OnGUI()
        {
            if (!curve) return;
            if(style==null) style=new GUIStyle(GUI.skin.label){font=font,alignment=TextAnchor.MiddleLeft,padding=new RectOffset()};
            if (serviceButton == null) serviceButton = new GUIStyle(GUI.skin.button) { font = font, fontSize = 14 };
            if (stationSearchStyle == null) stationSearchStyle = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 15 };
            float s=Mathf.Min(Screen.width/1200f,Screen.height/680f), w=Screen.width/s, h=Screen.height/s;
            Matrix4x4 saved=GUI.matrix; GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));
            if (ViewingStation) DrawStationView(h);
            else if (!horrorIntroduction && GUI.Button(new Rect(w-185,h-135,161,30), "역 둘러보기 · M", serviceButton)) OpenStationView();
            else if (Opening && !loadingHorror && GUI.Button(new Rect(w-185,h-174,161,30), "터널 생존", serviceButton))
                OpenHorrorMode();
            else if (Opening) Title(h);
            else if (Event.current.type == EventType.Repaint) DrawDrivingHud(w, h);
            GUI.matrix=saved;
        }

        void OpenHorrorMode()
        {
            var load = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("TunnelHorror",
                UnityEngine.SceneManagement.LoadSceneMode.Additive);
            if (load == null) return;
            loadingHorror = true;
            load.completed += _ => { if (this) loadingHorror = false; };
        }

        void DrawDrivingHud(float w, float h)
        {
            float remaining=run.Remaining;
            RectColor(24,22,262,64,Ink); RectColor(24,22,5,64,Blue);
            Label(43,24,220,22,"SEOUL METRO   /   LINE 04",13,Blue,true);
            Label(43,44,235,34,RunState.Names[run.EndStation]+"행",22,Color.white,true);
            RectColor(24,94,382,64,Ink);
            Label(42,96,350,27,"운행 점수   "+run.Score.ToString("N0")+" 점",18,Blue,true);
            Label(42,124,355,28,run.Receipt,14,Pale);
            RectColor(w-360,22,336,64,Ink);
            Label(w-343,25,250,22,run.Complete?"운행 종료":(run.Served<0?"출발역":"정차역")+"   "+run.StopNumber+" / "+run.StopCount,13,Blue,true);
            Label(w-343,44,225,31,RunState.Names[run.Target],21,Color.white,true);
            Label(w-127,43,100,30,(Mathf.Abs(remaining)<12?remaining.ToString("0.00"):Mathf.RoundToInt(remaining).ToString())+" m",19,Pale);
            if(Mathf.Abs(remaining)<100){
                RectColor(w-360,91,336,53,Ink);
                Label(w-344,92,310,23,"정차 허용 ±4 m     목표 0.00 m",14,Pale,true);
                float x=w-192;RectColor(x-104,124,208,3,Pale);RectColor(x-35,121,70,8,Blue);
                RectColor(x-1,117,2,16,Color.white);
                RectColor(x-Mathf.Clamp(remaining,-12,12)*8.7f-2,116,4,19,Color.yellow);
            }
            string announcement = routeAudio ? routeAudio.ApproachStatus : null;
            if (!string.IsNullOrEmpty(announcement))
            {
                RectColor(w-360,151,336,34,Ink);
                Label(w-343,151,305,34,announcement,15,Blue,true);
            }
            if (!run.Complete && !run.Missed && CurveRoute.TryCurveLimit(run.Distance, out float toCurve, out int curveLimit, run.Reverse))
            {
                RectColor(24,166,292,58,Ink);
                Label(42,168,255,25,"곡선 구간   제한 " + curveLimit + " km/h",17,Color.yellow,true);
                string warning = toCurve <= 0 ? "곡선 통과 중 · 편성 통과까지 제한" :
                    "전방 " + Mathf.CeilToInt(toCurve) + " m · 서행 준비";
                Label(42,193,255,25,warning,14,Pale);
            }
            string action = run.Complete?"운행 완료   ·   R  다시 운전":
                run.Phase==DoorPhase.Opening?"승강장 쪽 문 열리는 중":
                run.Phase==DoorPhase.Closing?"문 닫히는 중":run.Doors?
                (run.Dwell<3?"승하차 중   "+Mathf.CeilToInt(3-run.Dwell)+"초":"E  문 닫고 승하차 완료"):
                run.Missed?"통과 −100   ·   R  재접근":
                run.InZone && run.Stopped?"정위치 정차   ·   E  문 열기":
                remaining <= run.Speed*run.Speed/2.46f+12?"정차 지점 접근   ·   S  제동":
                run.Served == run.StartStation && Mathf.Abs(run.Distance - run.StopSource(run.StartStation)) < 2 ? "W  길게 눌러 출발":"정차 표지 ±4 m 이내에 정차";
            RectColor(24,h-112,433,88,Ink); RectColor(24,h-112,433,3,Blue);
            Label(43,h-101,83,55,Mathf.RoundToInt(run.Speed*3.6f).ToString("00"),38,Color.white,true);
            Label(104,h-92,73,34,"km/h",15,Pale);
            Label(178,h-103,260,34,action,15,Color.white,true);
            Label(178,h-70,250,26,emergency?"비상 제동":run.Doors?"출입문 열림":run.CurveBraking?"곡선 속도 제한 작동":brake?"제동":power?"가속":"타행 / 대기",14,Blue);
            RectColor(43,h-44,113,4,new Color(.23f,.32f,.37f)); RectColor(43,h-44,113*run.Speed/RunState.MaxSpeed,4,Blue);
            RectColor(w-442,h-97,418,73,Ink);
            Label(w-425,h-94,397,31,View==2?"WASD 객실 이동    ↑ 가속    ↓ 제동    E 승하차":"W 가속     S 제동     Space 비상 제동     E 승하차",15,Color.white,true);
            Label(w-425,h-61,397,26,View==0?"우클릭 회전   휠 거리   F 초기화   C 운전석":"C 시점    우클릭 드래그 둘러보기    F 정면    R 재시작",14,Pale);
            if(run.Complete){
                float x=w*.5f-207,y=h*.5f-86;
                RectColor(x,y,414,172,Ink);
                Label(x+22,y+12,370,28,RunState.Names[run.EndStation]+" 종착   /   "+run.StopCount+"개 역 운행 완료",19,Blue,true);
                Label(x+22,y+49,365,61,run.Score.ToString("N0")+" 점",38,Color.white,true);
                Label(x+22,y+119,375,30,"통과 "+run.Misses+"회     R  새 운행",17,Pale);
            }
        }
    }
}
