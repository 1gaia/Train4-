using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace LineFour.Oido.EditorTools
{
    [InitializeOnLoad] public static class RouteScenePreview
    {
        const string RootName="실제 노선 미리보기 (자동 생성)";
        static string Key=>"LineFour.ScenePreview."+Application.dataPath;
        static readonly string[] Sections=RouteSchedule.Names.Take(RouteSchedule.Names.Length-1)
            .Select((s,i)=>s+" → "+RouteSchedule.Names[i+1]).ToArray();
        static readonly List<Mesh> meshes=new List<Mesh>();
        static readonly List<GameObject> hidden=new List<GameObject>();
        static GameObject preview;
        static RailwayTrack railway;
        static double pending=-1;
        static bool building;
        public static bool Enabled=>EditorPrefs.GetBool(Key,true);
        public static int Section=>Mathf.Clamp(EditorPrefs.GetInt(Key+".Section",0),0,Sections.Length-1);
        public static GameObject Root=>preview;
        public static TrackPath PreviewPath{get;private set;}

        static RouteScenePreview(){
            SceneView.duringSceneGui+=DrawControls;
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.ExitingEditMode||state==PlayModeStateChange.ExitingPlayMode)Clear();
                if(state==PlayModeStateChange.EnteredEditMode)Invalidate();
            };
            AssemblyReloadEvents.beforeAssemblyReload+=Clear;
            EditorApplication.quitting+=Clear;
            EditorSceneManager.sceneOpened+=(scene,mode)=>Invalidate();
            EditorSceneManager.sceneClosing+=(scene,removing)=>Clear();
            Undo.undoRedoPerformed+=Invalidate;
            EditorApplication.delayCall+=Invalidate;
        }
        public static void Invalidate(){pending=EditorApplication.timeSinceStartup+.6;}
        static void Tick(){
            if(Application.isBatchMode)return;
            if(pending<0||EditorApplication.timeSinceStartup<pending||building||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            pending=-1;
            if(Enabled)Rebuild();else Clear();
        }
        [MenuItem("Tools/Line 4/Preview mapped route in Scene")]
        public static void Show(){SetSection(Section);FrameSection();}
        [MenuItem("Tools/Line 4/Show original straight layout")]
        public static void Original(){EditorPrefs.SetBool(Key,false);Clear();SceneView.RepaintAll();}
        public static void SetSection(int section,bool rebuild=true){
            EditorPrefs.SetBool(Key,true);EditorPrefs.SetInt(Key+".Section",Mathf.Clamp(section,0,Sections.Length-1));
            pending=-1;if(rebuild)Rebuild();
        }
        public static void Rebuild(){
            if(building||EditorApplication.isPlayingOrWillChangePlaymode)return;
            Clear();
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");
            if(!scene.IsValid()||!scene.isLoaded||!Enabled)return;
            var alignment=Resources.Load<TrackAlignment>("OidoAlignment");
            if(!alignment)return;
            building=true;
            try{
                PreviewPath=alignment.Build();RouteSceneGeometry.PrepareLayout(PreviewPath,scene);
                preview=new GameObject(RootName){hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild|HideFlags.NotEditable};
                SceneManager.MoveGameObjectToScene(preview,scene);
                float from=RouteSchedule.Stops[Section]-280,to=RouteSchedule.Stops[Section+1]+170;
                foreach(var sourceRoot in scene.GetRootGameObjects()){
                    bool city=sourceRoot.name=="역세권 상가";
                    bool route=sourceRoot.name=="Oido - Geumjeong"||sourceRoot.name=="Geumjeong - Jinjeop";
                    if(!city&&!route)continue;
                    CopyScenery(sourceRoot,city,from,to);
                    // Hide only the editor view. GameObject activation and saved data stay intact.
                    foreach(var t in sourceRoot.GetComponentsInChildren<Transform>(true))
                        if(!SceneVisibilityManager.instance.IsHidden(t.gameObject))hidden.Add(t.gameObject);
                    SceneVisibilityManager.instance.Hide(sourceRoot,true);
                }
                railway=new RailwayTrack(PreviewPath,preview.transform,RouteSceneGeometry.Materials(alignment));
                float a=PreviewPath.TravelAt(from),b=PreviewPath.TravelAt(to);
                railway.ShowAround(PreviewPath.SourceAt((a+b)*.5f),(b-a)*.5f);
                foreach(var t in preview.GetComponentsInChildren<Transform>(true)){
                    t.gameObject.hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild|HideFlags.NotEditable;
                    foreach(var f in t.GetComponents<MeshFilter>())if(f.sharedMesh&&!AssetDatabase.Contains(f.sharedMesh))
                        f.sharedMesh.hideFlags=HideFlags.DontSave;
                }
                SceneView.RepaintAll();
            }catch(Exception error){Clear();Debug.LogException(error);}
            finally{building=false;}
        }

        static void CopyScenery(GameObject sourceRoot,bool city,float from,float to){
            var transforms=new Dictionary<Transform,Transform>();
            var renderers=new Dictionary<Renderer,Renderer>();
            Transform CopyTransform(Transform source){
                if(transforms.TryGetValue(source,out var existing))return existing;
                var item=new GameObject(source.name);item.hideFlags=preview.hideFlags;
                var parent=source==sourceRoot.transform?preview.transform:CopyTransform(source.parent);
                item.transform.SetParent(parent,false);
                item.transform.localPosition=source.localPosition;item.transform.localRotation=source.localRotation;item.transform.localScale=source.localScale;
                item.SetActive(source.gameObject.activeSelf);
                item.layer=source.gameObject.layer;transforms.Add(source,item.transform);return item.transform;
            }
            var filters=new List<MeshFilter>();
            foreach(var source in sourceRoot.GetComponentsInChildren<MeshFilter>(true)){
                if(!source.gameObject.activeInHierarchy)continue;
                if(!source.sharedMesh||!source.TryGetComponent<MeshRenderer>(out var renderer))continue;
                if(!renderer.enabled){var lod=source.GetComponentInParent<LODGroup>();if(!lod||!lod.enabled)continue;}
                if(RouteSceneGeometry.IsLegacyCorridor(source)||(!city&&RouteSceneGeometry.IsLegacyTrack(source)))continue;
                // Read source renderer bounds before any deformation, in authored chainage.
                var bounds=renderer.bounds;if(bounds.max.z<from||bounds.min.z>to)continue;
                var target=CopyTransform(source.transform).gameObject;
                var filter=target.AddComponent<MeshFilter>();filter.sharedMesh=source.sharedMesh;
                var copy=target.AddComponent<MeshRenderer>();EditorUtility.CopySerialized(renderer,copy);
                if(source.TryGetComponent<AuthoredRailSection>(out var rail))
                    EditorUtility.CopySerialized(rail,target.AddComponent<AuthoredRailSection>());
                filters.Add(filter);renderers.Add(renderer,copy);
            }
            if(filters.Count==0)return;
            foreach(var pair in transforms.ToArray()){
                var source=pair.Key.GetComponent<LODGroup>();if(!source)continue;
                var copy=pair.Value.gameObject.AddComponent<LODGroup>();
                var levels=source.GetLODs().Select(l=>new LOD(l.screenRelativeTransitionHeight,l.renderers.Where(r=>r&&renderers.ContainsKey(r)).Select(r=>renderers[r]).ToArray()){fadeTransitionWidth=l.fadeTransitionWidth}).ToArray();
                copy.SetLODs(levels);copy.fadeMode=source.fadeMode;copy.animateCrossFading=source.animateCrossFading;
                copy.size=source.size;
            }
            foreach(var filter in filters){
                var mesh=RouteSceneGeometry.Apply(PreviewPath,filter,!city);
                if(mesh)meshes.Add(mesh);
            }
            var root=transforms[sourceRoot.transform];RouteSceneGeometry.TransformRoot(PreviewPath,root);
            foreach(var lod in root.GetComponentsInChildren<LODGroup>(true)){float size=lod.size;lod.RecalculateBounds();lod.size=city?25:size;}
        }

        public static void Clear(){
            railway?.Dispose();railway=null;
            if(preview)Object.DestroyImmediate(preview);preview=null;
            foreach(var mesh in meshes)if(mesh)Object.DestroyImmediate(mesh);meshes.Clear();
            SceneVisibilityManager.instance.Show(hidden.Where(source=>source).ToArray(),false);
            hidden.Clear();PreviewPath=null;
        }
        public static void FrameSection(){
            var view=SceneView.lastActiveSceneView;if(!view)return;
            var path=PreviewPath??Resources.Load<TrackAlignment>("OidoAlignment").Build();
            float a=path.TravelAt(RouteSchedule.Stops[Section]-80),b=path.TravelAt(RouteSchedule.Stops[Section+1]+35);
            var bounds=new Bounds(path.AtTravel(a).Position,Vector3.one);
            for(float s=a;s<=b;s+=10)bounds.Encapsulate(path.AtTravel(s).Position);
            var direction=path.AtTravel(b).Position-path.AtTravel(a).Position;
            float yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg-25;
            view.in2DMode=false;view.LookAt(bounds.center,Quaternion.Euler(30,yaw,0),Mathf.Max(bounds.size.x,bounds.size.z)*.72f,false,true);
        }
        static void DrawControls(SceneView view){
            if(EditorApplication.isPlayingOrWillChangePlaymode||!SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity").isLoaded)return;
            Handles.BeginGUI();GUILayout.BeginArea(new Rect(10,10,360,100),GUI.skin.box);
            bool enabled=GUILayout.Toggle(Enabled,"실제 노선 미리보기");
            if(enabled!=Enabled){EditorPrefs.SetBool(Key,enabled);Invalidate();}
            using(new EditorGUI.DisabledScope(!enabled)){
                int selected=EditorGUILayout.Popup("구간",Section,Sections);
                if(selected!=Section){EditorPrefs.SetInt(Key+".Section",selected);Invalidate();}
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("구간 보기"))FrameSection();
                if(GUILayout.Button("새로고침"))Invalidate();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();Handles.EndGUI();
        }
    }

    sealed class RoutePreviewAssetChanges:AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] previous){
            if(imported.Concat(deleted).Concat(moved).Any(p=>p=="Assets/Resources/OidoAlignment.asset"||p=="Assets/Resources/Line4MappedTrack.csv"||p=="Assets/Resources/Line4Elevation.json"||p=="Assets/Resources/Line4Structures.json"||p=="Assets/Resources/Line4Catenary.asset"||p=="Assets/Resources/Line4PrecisionTrack.csv"||p=="Assets/Resources/Line4PrecisionRoute.json"))RouteScenePreview.Invalidate();
        }
    }
}
