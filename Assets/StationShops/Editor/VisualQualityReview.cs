using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LineFour.Oido;
using Drive=LineFour.Oido.Line4Drive;

namespace LineFour.Streets
{
    [InitializeOnLoad] public static class VisualQualityReview
    {
        static readonly float[] Samples={0,300,2805,3080};
        static readonly string[] Labels={"Oido","Curve","StreetJoin","Gojan"};
        static int sample,frame,warming;
        static double start;
        static Drive drive;
        static VisualQualityReview()=>EditorApplication.update+=Tick;
        public static void Baseline()=>Begin("Before");
        public static void After()=>Begin("After");
        static void Begin(string label){
            var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");
            if(!scene.IsValid()||!scene.isLoaded)EditorSceneManager.OpenScene("Assets/Scene/Oido_Run.unity");
            sample=0;frame=warming=0;drive=null;
            Directory.CreateDirectory("Library/VisualQuality");
            File.WriteAllText("Library/VisualQuality/"+label+".txt","Unity "+Application.unityVersion+"\n");
            SessionState.SetString("VisualQualityReview",label);
            SessionState.SetBool("VisualQualityReviewBackground",Application.runInBackground);
            EditorApplication.isPlaying=true;
        }
        static void Tick(){
            string label=SessionState.GetString("VisualQualityReview","");
            if(label.Length==0||!EditorApplication.isPlaying)return;
            Application.runInBackground=true;
            if(Time.frameCount<30)return;
            try{
                if(LineFour.Oido.EditorTools.RouteScenePreview.Root)throw new InvalidDataException("Editor preview leaked into Play mode");
                if(!drive)drive=UnityEngine.Object.FindAnyObjectByType<Drive>();
                if(frame==0){
                    drive.BeginRun();drive.run.Distance=Samples[sample];drive.run.Speed=0;
                    drive.run.Target=sample<2?1:6;
                    start=Time.realtimeSinceStartupAsDouble;frame=Time.frameCount;return;
                }
                if(warming==0){
                    if(Time.frameCount-frame<30)return;
                    warming=1;start=Time.realtimeSinceStartupAsDouble;frame=Time.frameCount;return;
                }
                // Editor updates continue when the Game view is unfocused. Wait for
                // actual game frames so train placement and visibility have settled.
                if(Time.realtimeSinceStartupAsDouble-start<1.2||Time.frameCount-frame<30)return;
                drive.GetComponent<RouteAtmosphere>().Apply(150,RouteWeather.Clear,30);
                var path=CurveRoute.Path;
                float at=path.TravelAt(Samples[sample]);
                var center=path.AtTravel(at);
                double measuredFps=(Time.frameCount-frame)/(Time.realtimeSinceStartupAsDouble-start);
                if(label=="After"){
                    float grid=Mathf.Round(at/3)*3;float source=path.SourceAt(grid);
                    var type=typeof(TrackMesh).Assembly.GetType("LineFour.Oido.TrackPath");
                    var layout=(RouteSurfaceLayout)type.GetField("SurfaceLayout",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(path);
                    foreach(bool east in new[]{false,true}){
                        Vector3 expected=path.Frame(source).Position;
                        expected.y-=path.ElevationAt(source);
                        expected+=path.Frame(source).Rotation*Vector3.right*layout.GroundEdge(source,east);
                        expected.y=RouteSurfaceLayout.GroundHeight(source);
                        var grounds=UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(f=>f.name.EndsWith("_Ground")&&f.sharedMesh&&f.sharedMesh.isReadable);
                        float error=grounds.SelectMany(f=>f.sharedMesh.vertices.Select(f.transform.TransformPoint)).Min(p=>Vector3.Distance(p,expected));
                        if(error>.05f)throw new InvalidDataException("Rendered street/terrain border error "+error+" at "+Labels[sample]);
                        File.AppendAllText("Library/VisualQuality/"+label+".txt",Labels[sample]+" ground edge "+(east?"E":"W")+": "+(error*1000).ToString("F2")+"mm\n");
                    }
                }
                var point=center.Point(sample==3?-32:-25,sample==3?4:24);
                var aim=path.AtTravel(at-80).Point(2.65f,sample==3?-1:0);
                var camera=drive.cabCamera;
                camera.transform.SetPositionAndRotation(point,Quaternion.LookRotation(aim-point));
                Shot(camera,"Library/VisualQuality/"+label+Labels[sample]+".png");
                if(label=="After"&&sample==3){
                    drive.BeginRun();drive.GetComponent<RouteAtmosphere>().Apply(450,RouteWeather.Clear,30);
                    Shot(camera,"Library/VisualQuality/AfterNightCab.png");
                }
                if(sample==0)File.AppendAllText("Library/VisualQuality/"+label+".txt",SystemInfo.graphicsDeviceName+"\n");
                int active=UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r=>r.enabled&&r.gameObject.activeInHierarchy);
                File.AppendAllText("Library/VisualQuality/"+label+".txt",Labels[sample]+": "+active+" active renderers, "+measuredFps.ToString("F1")+" editor FPS; "+(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576)+" MB allocated.\n");
                sample++;frame=warming=0;
                if(sample==Samples.Length){
                    CheckService();
                    SessionState.EraseString("VisualQualityReview");
                    Application.runInBackground=SessionState.GetBool("VisualQualityReviewBackground",false);
                    File.AppendAllText("Library/VisualQuality/"+label+".txt","PASS all four views rendered after at least 30 game frames; service and screen-door checks passed.\n");
                    if(Application.isBatchMode)EditorApplication.Exit(0);else EditorApplication.isPlaying=false;
                }
            }catch(Exception e){File.AppendAllText("Library/VisualQuality/"+label+".txt",e.ToString());Debug.LogException(e);SessionState.EraseString("VisualQualityReview");Application.runInBackground=SessionState.GetBool("VisualQualityReviewBackground",false);if(Application.isBatchMode)EditorApplication.Exit(1);else EditorApplication.isPlaying=false;}
        }
        static void CheckService(){
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var doors=(PlatformScreenDoors[])typeof(Drive).GetField("screenDoors",flags).GetValue(drive);
            foreach(int station in new[]{0,5,6}){
                var run=new LineFour.Oido.RunState{Target=station,Distance=RouteSchedule.Stops[station]};
                run.Service();run.Step(2,false,false,false);
                if(run.Phase!=DoorPhase.Boarding)throw new InvalidDataException("Opening failed at "+station);
                run.Step(3.1f,false,false,false);run.Service();run.Step(2,false,false,false);
                if(run.Doors||run.Served!=station||run.Target!=station+1)throw new InvalidDataException("Service failed at "+station);
                if(station>=doors.Length||!doors[station])throw new InvalidDataException("Missing screen doors at "+station);
                var door=doors[station];
                var leaves=(Transform[])typeof(PlatformScreenDoors).GetField("frontLeaves",flags).GetValue(door);
                // Imported stations combine the forty leaves into one moving mesh.
                if(leaves.Length==0||leaves.Any(leaf=>!leaf))throw new InvalidDataException("Missing moving platform leaves at "+station);
                var before=leaves[0].position;
                door.SetOpening(.75f,CurveRoute.Heading(RouteSchedule.Stops[station])*Vector3.forward);
                if(Mathf.Abs(Vector3.Distance(before,leaves[0].position)-.66f)>.002f)throw new InvalidDataException("Screen door slide failed at "+station);
                door.SetOpening(0,Vector3.forward);
            }
            if(drive.doorCars.Length!=30||drive.platformShapes.Length!=30)throw new InvalidDataException("Train door bindings changed");
        }
        static void Shot(Camera camera,string path){
            var rt=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGBHalf);var active=RenderTexture.active;
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            File.WriteAllBytes(path,image.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=active;
            RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
