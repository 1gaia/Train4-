using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using LineFour.Oido;
using LineFour.Oido.EditorTools;
using Drive=LineFour.Oido.Line4Drive;

namespace LineFour.Streets
{
    [InitializeOnLoad] public static class StationArchitectureReview
    {
        const string Folder="Library/StationArchitectureReview";
        static readonly string[] Views={"Exterior","Ground","Platform","Cab"};
        static int station,view,stage,frame;
        static double started;
        static Drive drive;
        static RenderTexture target;
        static RenderTexture previousTarget;
        static StationArchitectureReview(){EditorApplication.update+=Tick;}
        public static void Baseline()=>Begin("Before");
        public static void RestoreColorsAndReview(){StationArchitectureSetup.RestoreMaterialColors();After();}
        public static void FinishAndReview(){StationArchitectureSetup.RefreshHandaeapAndOido();After();}
        public static void After(){
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");if(!scene.IsValid()||!scene.isLoaded)UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scene/Oido_Run.unity");
            try{StationArchitectureVerification.Run();Begin("After");}catch(Exception error){Debug.LogException(error);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }
        static void Tick(){
            const string request="Library/StationArchitecture.request";
            if(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&File.Exists(request)){
                string command;
                try{command=File.ReadAllText(request).Trim();File.Delete(request);}catch(IOException){return;}
                try{
                    if(command=="audit")Audit();
                    else if(command=="before")Begin("Before");
                    else if(command=="after")Begin("After");
                    else if(command=="precision")Begin("Precision");
                    else if(command=="restoration")UnityModelRestoration.ApplyAndReview();
                    else if(command=="apply")typeof(StationArchitectureReview).Assembly.GetType("LineFour.Oido.EditorTools.StationArchitectureSetup",true).GetMethod("Apply").Invoke(null,null);
                    else throw new InvalidDataException("Unknown architecture command "+command);
                    File.WriteAllText("Library/StationArchitecture.command.txt",command+" started/completed");
                }catch(Exception error){File.WriteAllText("Library/StationArchitecture.command.txt",error.ToString());Debug.LogException(error);}
            }
            string label=SessionState.GetString("StationArchitectureReview","");
            if(label.Length==0||!EditorApplication.isPlaying)return;
            bool precision=label=="Precision"||label=="Restoration";
            Application.runInBackground=true;
            if(Time.frameCount<30)return;
            try{
                if(RouteScenePreview.Root)throw new InvalidDataException("Editor preview leaked into Play");
                if(!drive)drive=UnityEngine.Object.FindAnyObjectByType<Drive>();
                if(!drive)return;
                if(!target){previousTarget=drive.cabCamera.targetTexture;target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGBHalf);target.Create();drive.cabCamera.targetTexture=target;}
                if(stage==0){
                    PositionTrain(RouteSchedule.Stops[station]);view=0;frame=Time.frameCount;stage=1;return;
                }
                if(stage==1){
                    if(Time.frameCount-frame<30)return;
                    if(label=="After")CheckLODBounds();
                    if(precision&&station==0){drive.run.Service();stage=4;return;}
                    SetView();frame=Time.frameCount;stage=2;return;
                }
                if(stage==4){
                    if(drive.run.DoorTravel<.18f)return;
                    for(int i=0;i<drive.doorCars.Length;i++){
                        if(drive.doorCars[i].GetBlendShapeWeight(1-drive.platformShapes[i])<=0||
                            drive.doorCars[i].GetBlendShapeWeight(drive.platformShapes[i])!=0)
                            throw new InvalidDataException("Oido T04 must open on the right only.");
                    }
                    PositionTrain(RouteSchedule.Stops[0]);stage=5;frame=Time.frameCount;return;
                }
                if(stage==5){
                    if(Time.frameCount-frame<10)return;
                    File.AppendAllText($"{Folder}/{label}.txt","PASS Oido T04 opened coach doors on the right.\n");
                    if(label=="Restoration")ReviewRestoredParts();
                    SetView();frame=Time.frameCount;stage=2;return;
                }
                if(stage==2){
                    if(Time.frameCount-frame<30)return;
                    frame=Time.frameCount;started=Time.realtimeSinceStartupAsDouble;stage=3;return;
                }
                if(Time.frameCount-frame<60||Time.realtimeSinceStartupAsDouble-started<.8)return;
                double fps=(Time.frameCount-frame)/(Time.realtimeSinceStartupAsDouble-started);
                Shot($"{Folder}/{label}/{station:00}_{Views[view]}.png");
                var root=FindStation(station);
                int renderers=root.GetComponentsInChildren<MeshRenderer>(true).Count(r=>r.enabled&&r.gameObject.activeInHierarchy);
                File.AppendAllText($"{Folder}/{label}.txt",$"{station} {RouteSchedule.Names[station]} {Views[view]}: {fps:F1} FPS, {renderers} active station renderers, {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576} MB allocated.\n");
                view++;
                if(view<4){SetView();frame=Time.frameCount;stage=2;return;}
                station++;stage=0;
                if(precision&&station==4){
                    ReviewPrecisionStrip(label);CheckDoors();
                    File.AppendAllText($"{Folder}/{label}.txt","PASS three replacement stations and Ansan arrival, with 3 authored rail views.\n");
                    End();return;
                }
                if(station<9)return;
                if(label=="After")CheckDoors();
                File.AppendAllText($"{Folder}/{label}.txt","PASS 9 stations × 4 views at 1920×1080; editor measurements, not a standalone build guarantee.\n");
                End();
            }catch(Exception error){File.AppendAllText($"{Folder}/{label}.txt",error.ToString());Debug.LogException(error);End(true);}
        }
        static Transform FindStation(int index)=>SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity").GetRootGameObjects()
            .Where(r=>r.name=="Oido - Geumjeong"||r.name=="Geumjeong - Jinjeop")
            .SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name.StartsWith(RouteSchedule.Ids[index]+" ",StringComparison.Ordinal));
        public static void Audit(){
            Directory.CreateDirectory(Folder);RouteScenePreview.Clear();
            using(var report=new StreamWriter(Folder+"/Current.txt",false)){
                for(int i=0;i<9;i++){
                    var root=FindStation(i);report.WriteLine($"\n{i} {root.name}");
                    foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true)){
                        if(!filter.sharedMesh)continue;var renderer=filter.GetComponent<MeshRenderer>();if(!renderer||!renderer.enabled)continue;
                        report.WriteLine($"{filter.name}: {AssetDatabase.GetAssetPath(filter.sharedMesh)} vertices={filter.sharedMesh.vertexCount}, bounds={renderer.bounds}, active={filter.gameObject.activeInHierarchy}");
                    }
                }
            }
            RouteScenePreview.Invalidate();
        }
        public static void Begin(string label){
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");
            if(!scene.IsValid()||!scene.isLoaded)UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scene/Oido_Run.unity");
            RouteScenePreview.Clear();
            Directory.CreateDirectory(Folder+"/"+label);
            File.WriteAllText($"{Folder}/{label}.txt",$"Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceName}, camera target 1920×1080.\n");
            // Measure in the authored straight-route frame. Rotated world AABBs of a
            // long curved station include large empty corners outside the forecourt.
            for(int i=0;i<9;i++){
                float left=-10,roof=5;
                foreach(var renderer in FindStation(i).GetComponentsInChildren<MeshRenderer>(true)){
                    if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer.name.Contains("Ground")||renderer.name.Contains("Landscape"))continue;
                    left=Mathf.Min(left,renderer.bounds.min.x);roof=Mathf.Max(roof,renderer.bounds.max.y);
                }
                SessionState.SetFloat("StationReviewLeft"+i,left);SessionState.SetFloat("StationReviewRoof"+i,roof);
            }
            SessionState.SetString("StationArchitectureReview",label);SessionState.SetBool("StationArchitectureBackground",Application.runInBackground);
            station=view=stage=frame=0;drive=null;Application.runInBackground=true;
            EditorApplication.isPlaying=true;
        }
        static void PositionTrain(float source){
            drive.enabled=true;drive.BeginRun();drive.run.Target=station;drive.run.Served=station-1;drive.run.Distance=source;drive.run.Speed=0;
            drive.run.Missed=drive.run.Complete=false;drive.run.Phase=DoorPhase.Closed;drive.run.DoorTravel=drive.run.Dwell=0;
            var atmosphere=drive.GetComponent<RouteAtmosphere>();atmosphere.enabled=false;atmosphere.Apply(150,RouteWeather.Clear,30);
        }
        static void SetView(){
            var path=CurveRoute.Path;float stop=RouteSchedule.Stops[station];
            if(view==3){PositionTrain(stop-130);return;}
            drive.enabled=false;
            float ground=RouteSurfaceLayout.BuildingDatum(stop)-path.ElevationAt(stop);
            if(path.UsesPrecisionStations&&station==3)ground+=path.ElevationAt(stop);
            var reference=CurveRoute.AtOffset(stop,-110);
            float left=SessionState.GetFloat("StationReviewLeft"+station,-20),roof=SessionState.GetFloat("StationReviewRoof"+station,8);
            Vector3 eye,aim;
            if(view==0){eye=CurveRoute.AtOffset(stop,-20).Point(left-3,ground+Mathf.Max(10,(roof-ground)*.6f+2));aim=reference.Point(2.65f,(ground+roof)*.5f);}
            else if(view==1){eye=CurveRoute.AtOffset(stop,-75).Point(left-2.5f,ground+1.75f);aim=CurveRoute.AtOffset(stop,-105).Point(-2,ground+2.2f);}
            else{float x=path.UsesPrecisionStations&&station==0?2.65f:-4.7f;eye=CurveRoute.AtOffset(stop,-60).Point(x,2.92f);aim=CurveRoute.AtOffset(stop,-115).Point(x,2.92f);}
            drive.cabCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
        }
        static void ReviewRestoredParts(){
            var route=drive.gameObject.scene.GetRootGameObjects().Single(r=>r.name=="Oido - Geumjeong");
            var sections=route.GetComponentsInChildren<AuthoredRailSection>(true);
            if(sections.Length!=3)throw new InvalidDataException("Expected three restored rail sections in Play.");
            foreach(var section in sections){
                var rail=section.GetComponent<MeshFilter>();
                if(section.transform.parent!=route.transform||!section.gameObject.activeInHierarchy||!rail.sharedMesh||
                   rail.sharedMesh.vertexCount==0||!rail.GetComponent<MeshRenderer>().enabled)
                    throw new InvalidDataException("Restored station rail missing or affected by station visibility.");
            }
            var car=drive.consist.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Car_4454");
            var part=car.Find(UnityModelRestoration.PantoName);
            var renderer=part?part.GetComponent<MeshRenderer>():null;
            if(!renderer||!renderer.enabled||part.localScale!=Vector3.one||
                car.GetComponent<LODGroup>().GetLODs().Any(l=>!l.renderers.Contains(renderer)))
                throw new InvalidDataException("Roof part or LOD binding missing on 4454.");
            if(drive.consist.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length!=30)
                throw new InvalidDataException("Original car LOD count changed.");
            var center=renderer.bounds.center;
            var eye=center+CurveRoute.Heading(drive.run.Distance)*new Vector3(-5,1.7f,4);
            drive.cabCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(center-eye));
            Shot($"{Folder}/Restoration/Pantograph.png");
            File.AppendAllText($"{Folder}/Restoration.txt","PASS three source rail sections and 30 original car renderers. Donor is active in every car LOD at unit scale.\n");
        }
        static void ReviewPrecisionStrip(string label){
            var path=CurveRoute.Path;
            if(!path.UsesPrecisionStations)throw new InvalidDataException("Precision railway is not active.");
            var strip=GameObject.Find("Authored Singil–Ansan rails");
            if(!strip||strip.GetComponentsInChildren<MeshRenderer>().Length<20)throw new InvalidDataException("Missing supplied rail meshes in Play.");
            float a=path.PrecisionRailStart,b=path.PrecisionRailEnd;
            var curve=drive.GetComponent<CurveRoute>();
            drive.enabled=false;
            if(label=="Restoration")drive.consist.gameObject.SetActive(false);
            foreach(var sample in new[]{(a-16,"SingilJoin"),((a+b)*.5f,"BridgeRun"),(b-20,"AnsanJoin")}){
                var eye=path.AtTravel(sample.Item1).Point(-6.4f,4.8f);var aim=path.AtTravel(sample.Item1+26).Point(2.65f,0);
                curve.ShowTrack(path.SourceAt(sample.Item1),drive.cabCamera.farClipPlane);
                drive.cabCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                Shot($"{Folder}/{label}/{sample.Item2}.png");
            }
            if(label=="Restoration")drive.consist.gameObject.SetActive(true);
            File.AppendAllText($"{Folder}/{label}.txt",$"PASS supplied rail strip visible in Play, height rise {path.ElevationAt(RouteSchedule.Stops[3]):F3}m.\n");
        }
        static void CheckLODBounds(){
            foreach(var lod in FindStation(station).GetComponentsInChildren<LODGroup>(true)){
                if(!lod.enabled)continue;
                var renderers=lod.GetLODs().SelectMany(l=>l.renderers).Where(r=>r).Distinct().ToArray();if(renderers.Length==0)continue;
                var bounds=renderers[0].bounds;foreach(var renderer in renderers.Skip(1))bounds.Encapsulate(renderer.bounds);
                if(Vector3.Distance(lod.transform.TransformPoint(lod.localReferencePoint),bounds.center)>.05f)throw new InvalidDataException("LOD reference did not follow mapped station: "+lod.name);
            }
        }
        static void Shot(string path){
            var previous=RenderTexture.active;Texture2D image=null;
            try{drive.cabCamera.Render();RenderTexture.active=target;image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{RenderTexture.active=previous;if(image)UnityEngine.Object.DestroyImmediate(image);}
        }
        static void CheckDoors(){
            var flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var doors=(PlatformScreenDoors[])typeof(Drive).GetField("screenDoors",flags).GetValue(drive);
            for(int i=0;i<9;i++){
                if(i>=doors.Length||!doors[i])throw new InvalidDataException("Missing PSD controller "+i);
                var front=(Transform[])typeof(PlatformScreenDoors).GetField("frontLeaves",flags).GetValue(doors[i]);
                if(front.Length==0||front.Any(t=>!t))throw new InvalidDataException("Missing PSD leaf "+i);
                var position=front[0].position;doors[i].SetOpening(.75f,CurveRoute.Heading(RouteSchedule.Stops[i])*Vector3.forward);
                if(Mathf.Abs(Vector3.Distance(position,front[0].position)-.66f)>.003f)throw new InvalidDataException("PSD travel "+i);
                doors[i].SetOpening(0,Vector3.forward);
            }
        }
        static void End(bool failed=false){
            if(drive){drive.enabled=true;drive.cabCamera.targetTexture=previousTarget;drive.GetComponent<RouteAtmosphere>().enabled=true;}
            if(target){target.Release();UnityEngine.Object.DestroyImmediate(target);}target=null;
            SessionState.EraseString("StationArchitectureReview");Application.runInBackground=SessionState.GetBool("StationArchitectureBackground",false);
            if(Application.isBatchMode)EditorApplication.Exit(failed?1:0);else EditorApplication.isPlaying=false;
        }
    }
}
