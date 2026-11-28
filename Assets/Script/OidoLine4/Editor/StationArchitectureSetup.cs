using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace LineFour.Oido.EditorTools
{
    public static class StationArchitectureSetup
    {
        const string RootName="Station architecture 2026";
        const string Folder="Assets/OidoLine4/StationArchitecture";
        const string MaterialFolder=Folder+"/Materials";
        const string MeshFolder=Folder+"/Meshes";
        const string Report="Library/StationArchitectureReview/Applied.txt";
        [Serializable] sealed class ExportFile{public Model[] stations;}
        [Serializable] sealed class Model{public string station,output,status;public int station_index;public float normalized_ground_height;public bool ground_datum_applicable;public Anchor[] support_anchors;public Slab[] platform_slabs;public Pair[] lod_pairs;}
        [Serializable] sealed class Anchor{public string name,material;public float[] low,high,size;}
        [Serializable] sealed class Slab{public string name;public float[] low,high;}
        [Serializable] sealed class Pair{public string near,far;}
        [Serializable] sealed class PaletteFile{public PaletteEntry[] entries;}
        [Serializable] sealed class PaletteEntry{public string name;public float[] rgba;}
        static Dictionary<string,Color> palette;
        static readonly string[] Codes={"0433","0510","0352","0388","0559","0049","0529","0586","0275"};
        static readonly string[] PlatformLevels={"1F","2F","1F","1F","2F","2F","2F","1F","2F"};
        static readonly string[] HallLevels={"Upper concourse; official 2F/3F conflict","1F","2F","2F","1F","1F","1F","2F","1F"};
        static readonly Dictionary<string,Material> paints=new Dictionary<string,Material>();
        internal static Color AuthoredColor(string name,Color fallback){
            if(palette==null){
                var file=JsonUtility.FromJson<PaletteFile>(File.ReadAllText("Assets/Blender/StationArchitecture/StationMaterialPalette.json"));
                palette=file.entries.ToDictionary(e=>e.name,e=>new Color(e.rgba[0],e.rgba[1],e.rgba[2],e.rgba[3]));
            }
            return palette.TryGetValue(name,out var color)?color:fallback;
        }
        [MenuItem("Tools/Line 4/Restore station procedural base colours")]
        public static void RestoreMaterialColors(){
            palette=null;int restored=0;
            foreach(string guid in AssetDatabase.FindAssets("t:Material",new[]{MaterialFolder})){
                var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));if(HasImageTexture(material))continue;
                var color=AuthoredColor(material.name,material.color);color.a=material.color.a;
                if(color==material.color)continue;material.color=color;EditorUtility.SetDirty(material);restored++;
            }
            AssetDatabase.SaveAssets();Debug.Log($"Restored {restored} station material colours from protected Blender sources.");
        }
        static Vector3 V(float[] a)=>new Vector3(a[0],a[1],a[2]);
        static void EnsureFolder(string folder){if(AssetDatabase.IsValidFolder(folder))return;string parent=Path.GetDirectoryName(folder).Replace('\\','/');EnsureFolder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(folder));}
        public static void ApplyBatch(){
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");if(!scene.IsValid()||!scene.isLoaded)EditorSceneManager.OpenScene("Assets/Scene/Oido_Run.unity");
            try{Apply();if(Application.isBatchMode)EditorApplication.Exit(0);}catch(Exception error){Debug.LogException(error);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }

        [MenuItem("Tools/Line 4/Improve first nine station architecture")]
        public static void Apply(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play first");
            bool preview=RouteScenePreview.Enabled;int section=RouteScenePreview.Section;RouteScenePreview.Original();
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("Open Oido_Run first");
            EnsureFolder(MaterialFolder);EnsureFolder(MeshFolder);Directory.CreateDirectory("Library/StationArchitectureReview");
            File.WriteAllText(Report,"Applying researched architecture, one station at a time.\n");
            var data=JsonUtility.FromJson<ExportFile>(File.ReadAllText("Assets/Blender/StationArchitecture/StationArchitectureExport.json"));
            if(data.stations.Length!=9)throw new InvalidDataException("Nine station exports required");
            var drive=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Line4Drive>(true)).Single();
            var serialized=new SerializedObject(drive);var doorArray=serialized.FindProperty("screenDoors");doorArray.arraySize=Mathf.Max(doorArray.arraySize,9);
            var grounds=AssetDatabase.LoadAssetAtPath<StationGroundProfile>("Assets/Resources/StationGroundProfile.asset");
            if(!grounds){grounds=ScriptableObject.CreateInstance<StationGroundProfile>();AssetDatabase.CreateAsset(grounds,"Assets/Resources/StationGroundProfile.asset");}
            if(grounds.Datum==null||grounds.Datum.Length!=9)grounds.Datum=new float[9];
            paints.Clear();palette=null;
            try{
                foreach(var model in data.stations.OrderBy(s=>s.station_index)){
                    int i=model.station_index;float stop=RouteSchedule.Stops[i];
                    var station=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name.StartsWith(RouteSchedule.Ids[i]+" ",StringComparison.Ordinal));
                    if(i<3&&station.Find(PrecisionRouteSetup.RootName))continue;
                    var previous=station.Find(RootName);if(previous)previous.name=RootName+" (replacing)";
                    var root=new GameObject(RootName);Undo.RegisterCreatedObjectUndo(root,"Improve station architecture");root.transform.SetParent(station,false);
                    var info=root.AddComponent<StationArchitectureInfo>();info.Station=i;info.PlatformLevel=PlatformLevels[i];info.ConcourseLevel=HallLevels[i];info.Reference="https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_"+Codes[i]+".png";info.GroundRelativeToModel=i==1||i==8;
                    Transform front,rear;
                    if(i==0){
                        var oldDoor=(PlatformScreenDoors)doorArray.GetArrayElementAtIndex(0).objectReferenceValue;
                        var oldSettings=new SerializedObject(oldDoor);
                        front=CombineLeaves(oldSettings.FindProperty("frontLeaves"),root.transform,"PSD_Front",i);
                        rear=CombineLeaves(oldSettings.FindProperty("rearLeaves"),root.transform,"PSD_Rear",i);
                        CombineOpposite(station,root.transform);
                        foreach(var r in station.GetComponentsInChildren<MeshRenderer>(true)){
                            if(r.transform.IsChildOf(root.transform)||!r.enabled)continue;
                            if(r.name.StartsWith("Rails",StringComparison.Ordinal)||r.name.StartsWith("Catenary",StringComparison.Ordinal)){r.enabled=false;continue;}
                            r.sharedMaterials=r.sharedMaterials.Select(Paint).ToArray();
                            r.shadowCastingMode=r.name.Contains("PSD")||r.name.Contains("Departure_")||r.name.Contains("Opposite_")?ShadowCastingMode.Off:ShadowCastingMode.On;
                            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                        }
                        grounds.Datum[i]=-.42f;
                    }else{
                        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(model.output);if(!prefab)throw new FileNotFoundException(model.output);
                        var importer=(ModelImporter)AssetImporter.GetAtPath(model.output);if(!importer.isReadable){importer.isReadable=true;importer.addCollider=false;importer.importAnimation=false;importer.SaveAndReimport();prefab=AssetDatabase.LoadAssetAtPath<GameObject>(model.output);}
                        var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);PrefabUtility.UnpackPrefabInstance(obj,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);obj.transform.SetParent(root.transform,false);Normalize(obj.transform);obj.transform.position+=Vector3.forward*stop;
                        foreach(var filter in obj.GetComponentsInChildren<MeshFilter>(true)){
                            var renderer=filter.GetComponent<MeshRenderer>();renderer.sharedMaterials=renderer.sharedMaterials.Select(Paint).ToArray();
                            renderer.shadowCastingMode=filter.name.StartsWith("PSD_",StringComparison.Ordinal)?ShadowCastingMode.Off:ShadowCastingMode.On;
                            MetricUV(filter,i);
                        }
                        front=obj.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="PSD_Front");rear=obj.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="PSD_Rear");
                        SetLODs(obj.transform,model);
                        if(i==3)KeepAnsanBrick(station,root.transform);
                        foreach(var renderer in station.GetComponentsInChildren<MeshRenderer>(true)){
                            if(renderer.transform.IsChildOf(root.transform)||renderer.name=="Stop10")continue;
                            Undo.RecordObject(renderer,"Replace obsolete station geometry");renderer.enabled=false;
                            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                        }
                        grounds.Datum[i]=i>=4&&i<=6?-.42f:i==3?0:model.normalized_ground_height;
                    }
                    var controller=root.AddComponent<PlatformScreenDoors>();var settings=new SerializedObject(controller);
                    SetLeaf(settings.FindProperty("frontLeaves"),front);SetLeaf(settings.FindProperty("rearLeaves"),rear);settings.ApplyModifiedProperties();doorArray.GetArrayElementAtIndex(i).objectReferenceValue=controller;
                    var near=new StationStructureMesh();var far=new StationStructureMesh();
                    AddConnections(near,far,model,i,stop);
                    if(i==2||i==3||i==7)FillPlatformFoundations(near,far,model,grounds.Datum[i],stop);
                    if(i==3){
                        float[] centers=model.platform_slabs.Where(s=>s.low[0]<1||s.low[0]>6).Select(s=>(s.low[0]+s.high[0])*.5f).GroupBy(x=>Mathf.RoundToInt(x*10)).Select(g=>g.First()).OrderBy(x=>x).ToArray();
                        var crossing=AnsanUpperConcourse.Build(stop,centers);
                        MakeMesh(root.transform,"Ansan upper concourse",crossing,StructurePaints(),i);
                    }
                    AddDetailLOD(root.transform,near,far,i);
                    if(previous)Undo.DestroyObjectImmediate(previous.gameObject);
                    File.AppendAllText(Report,$"{i} {RouteSchedule.Names[i]}: platform {PlatformLevels[i]}, hall {HallLevels[i]}, render-ground {grounds.Datum[i]:F3}m; source platform 1.265m retained.\n");
                }
                serialized.ApplyModifiedProperties();EditorUtility.SetDirty(grounds);StationGroundProfile.ResetCache();AssetDatabase.SaveAssets();
                // Re-bake the existing seeded city at the corrected ground datum.
                AssetDatabase.StartAssetEditing();try{LineFour.Streets.StationShopBuilder.Build();}finally{AssetDatabase.StopAssetEditing();}
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save architecture scene");
                File.AppendAllText(Report,"PASS nine station architecture applied; route and platform heights preserved.\n");
            }finally{if(preview)RouteScenePreview.SetSection(section,!Application.isBatchMode);}
        }

        internal static void Normalize(Transform model){
            var all=model.GetComponentsInChildren<Transform>(true);var origin=all.Single(t=>t.name=="GameOrigin");
            Vector3 forward=all.Single(t=>t.name=="TrackForward").position-origin.position,up=all.Single(t=>t.name=="TrackUp").position-origin.position;var left=all.Single(t=>t.name=="TrackLeft");
            model.rotation=Quaternion.Inverse(Quaternion.LookRotation(forward,up))*model.rotation;model.localScale/=forward.magnitude;
            if((left.position-origin.position).x>0)model.localScale=Vector3.Scale(model.localScale,new Vector3(-1,1,1));
            model.position-=origin.position;
        }
        internal static void SetLeaf(SerializedProperty field,Transform leaf){field.arraySize=1;field.GetArrayElementAtIndex(0).objectReferenceValue=leaf;}
        static Transform CombineLeaves(SerializedProperty leaves,Transform parent,string name,int station){
            var sources=Enumerable.Range(0,leaves.arraySize).Select(i=>((Transform)leaves.GetArrayElementAtIndex(i).objectReferenceValue).GetComponent<MeshFilter>()).ToArray();
            return CombineFilters(sources,parent,name,station);
        }
        static Transform CombineFilters(MeshFilter[] sources,Transform parent,string name,int station){
            var materials=sources.SelectMany(f=>f.GetComponent<MeshRenderer>().sharedMaterials).Distinct().ToArray();
            var submeshes=new List<Mesh>();var counts=new List<CombineInstance>();
            try{
                foreach(var material in materials){
                    var parts=new List<CombineInstance>();
                    foreach(var f in sources){var paints=f.GetComponent<MeshRenderer>().sharedMaterials;for(int sub=0;sub<paints.Length;sub++)if(paints[sub]==material)parts.Add(new CombineInstance{mesh=f.sharedMesh,subMeshIndex=sub,transform=parent.worldToLocalMatrix*f.transform.localToWorldMatrix});}
                    var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(parts.ToArray(),true,true);submeshes.Add(mesh);counts.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.identity});
                }
                var combined=new Mesh{indexFormat=IndexFormat.UInt32,name=name};combined.CombineMeshes(counts.ToArray(),false,false);
                var obj=MakeMesh(parent,name,combined,materials.Select(Paint).ToArray(),station);
                foreach(var f in sources){var renderer=f.GetComponent<MeshRenderer>();renderer.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);}
                return obj.transform;
            }finally{foreach(var mesh in submeshes)Object.DestroyImmediate(mesh);}
        }
        static void CombineOpposite(Transform station,Transform root){
            var sources=station.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name.StartsWith("Opposite_",StringComparison.Ordinal)).ToArray();
            if(sources.Length!=80)throw new InvalidDataException("Expected 80 fixed Oido opposite door leaves, got "+sources.Length);
            var previous=root.Find("PSD_FixedOpposite");CombineFilters(sources,root,"PSD_FixedOpposite",0);
            if(previous)Object.DestroyImmediate(previous.gameObject);
        }
        public static void RefreshHandaeapAndOido(){
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");if(!scene.IsValid()||!scene.isLoaded)scene=EditorSceneManager.OpenScene("Assets/Scene/Oido_Run.unity");
            bool preview=RouteScenePreview.Enabled;int section=RouteScenePreview.Section;RouteScenePreview.Original();paints.Clear();palette=null;
            try{
                var transforms=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
                var station=transforms.Single(t=>t.name.StartsWith(RouteSchedule.Ids[7]+" ",StringComparison.Ordinal));var root=station.Find(RootName);
                var old=root.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="GameOrigin").parent;
                var data=JsonUtility.FromJson<ExportFile>(File.ReadAllText("Assets/Blender/StationArchitecture/StationArchitectureExport.json"));var model=data.stations.Single(m=>m.station_index==7);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(model.output);var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                PrefabUtility.UnpackPrefabInstance(obj,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);obj.transform.SetParent(root,false);Normalize(obj.transform);obj.transform.position+=Vector3.forward*RouteSchedule.Stops[7];
                foreach(var filter in obj.GetComponentsInChildren<MeshFilter>(true)){
                    var renderer=filter.GetComponent<MeshRenderer>();renderer.sharedMaterials=renderer.sharedMaterials.Select(Paint).ToArray();
                    renderer.shadowCastingMode=filter.name.StartsWith("PSD_",StringComparison.Ordinal)?ShadowCastingMode.Off:ShadowCastingMode.On;MetricUV(filter,7);
                }
                SetLODs(obj.transform,model);var settings=new SerializedObject(root.GetComponent<PlatformScreenDoors>());
                foreach(string leaf in new[]{"frontLeaves","rearLeaves"})SetLeaf(settings.FindProperty(leaf),obj.GetComponentsInChildren<Transform>(true).Single(t=>t.name==(leaf=="frontLeaves"?"PSD_Front":"PSD_Rear")));
                settings.ApplyModifiedProperties();Object.DestroyImmediate(old.gameObject);
                var oido=transforms.Single(t=>t&&t.name.StartsWith(RouteSchedule.Ids[0]+" ",StringComparison.Ordinal));CombineOpposite(oido,oido.Find(RootName));
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save refreshed station meshes");
                Debug.Log("Restored Handaeap footbridge and combined 80 fixed Oido PSD leaves; route data unchanged.");
            }finally{if(preview)RouteScenePreview.SetSection(section,!Application.isBatchMode);}
        }
        static void MetricUV(MeshFilter filter,int station){
            if(filter.GetComponent<MeshRenderer>().sharedMaterials.Any(HasImageTexture))return;
            var original=filter.sharedMesh;var clone=Object.Instantiate(original);var positions=clone.vertices;var normals=clone.normals;var uv=new Vector2[positions.Length];
            for(int i=0;i<positions.Length;i++){
                var p=filter.transform.TransformPoint(positions[i]);var n=filter.transform.TransformDirection(normals[i]);
                uv[i]=Mathf.Abs(n.y)>.65f?new Vector2(p.x,p.z):Mathf.Abs(n.x)>Mathf.Abs(n.z)?new Vector2(p.z,p.y):new Vector2(p.x,p.y);
            }
            clone.uv=uv;clone.RecalculateTangents();filter.sharedMesh=Store(clone,$"S{station}_{filter.name}");
        }
        static void SetLODs(Transform model,Model spec){
            var all=model.GetComponentsInChildren<Transform>(true);
            foreach(var pair in spec.lod_pairs){
                var a=all.SingleOrDefault(t=>t.name==pair.near);var b=all.SingleOrDefault(t=>t.name==pair.far);if(!a||!b)continue;
                var group=new GameObject("Architecture LOD "+pair.near).transform;group.SetParent(model,false);a.SetParent(group,true);b.SetParent(group,true);
                var lod=group.gameObject.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.12f,a.GetComponentsInChildren<Renderer>(true)),new LOD(.001f,b.GetComponentsInChildren<Renderer>(true))});lod.fadeMode=LODFadeMode.None;lod.RecalculateBounds();lod.size=25;
            }
        }
        static void AddConnections(StationStructureMesh near,StationStructureMesh far,Model model,int station,float stop){
            foreach(var anchor in model.support_anchors??Array.Empty<Anchor>()){
                string material=(anchor.material??"").ToLowerInvariant();if(material.Contains("glass")||material.Contains("window"))continue;
                var low=V(anchor.low)+Vector3.forward*stop;var high=V(anchor.high)+Vector3.forward*stop;
                float width=anchor.size[0]+.12f,depth=anchor.size[1]+.12f;
                foreach(var point in new[]{low,high}){
                    near.Box(point,new Vector3(width,.035f,depth),1);far.Box(point,new Vector3(width,.035f,depth),1);
                    foreach(float dx in new[]{-.36f,.36f})foreach(float dz in new[]{-.36f,.36f})near.Cylinder(point+new Vector3(width*dx,.018f,depth*dz),point+new Vector3(width*dx,.047f,depth*dz),.012f,1,8);
                }
                if(low.y>=1.265f&&low.y-1.265f<.16f){var p=new Vector3(low.x,(low.y+1.265f)*.5f,low.z);var size=new Vector3(width,Mathf.Max(.02f,low.y-1.265f),depth);near.Box(p,size,0);far.Box(p,size,0);}
                if(high.y<.85f&&low.y<0&&model.platform_slabs!=null){
                    var slab=model.platform_slabs.FirstOrDefault(s=>high.x>s.low[0]&&high.x<s.high[0]&&high.z-stop>s.low[2]&&high.z-stop<s.high[2]);
                    if(slab!=null&&slab.low[1]-high.y>0&&slab.low[1]-high.y<1.5f){float top=slab.low[1];var center=new Vector3(high.x,(top+high.y)*.5f,high.z);var size=new Vector3(anchor.size[0],top-high.y,anchor.size[1]);near.Box(center,size,0);far.Box(center,size,0);}
                }
            }
        }
        static void FillPlatformFoundations(StationStructureMesh near,StationStructureMesh far,Model model,float ground,float stop){
            foreach(var slab in model.platform_slabs??Array.Empty<Slab>()){
                var a=V(slab.low);var b=V(slab.high);float bottom=ground-.17f,top=a.y+.005f;if(top<=bottom)continue;
                var p=new Vector3((a.x+b.x)*.5f,(bottom+top)*.5f,stop+(a.z+b.z)*.5f);var size=new Vector3(b.x-a.x-.08f,top-bottom,b.z-a.z);
                near.Box(p,size,0);far.Box(p,size,0);
            }
        }
        static Material[] StructurePaints()=>new[]{Solid("Structural concrete",new Color(.48f,.49f,.46f),0,.15f),Solid("Structural steel",new Color(.28f,.38f,.36f),.65f,.28f),Solid("Pale cladding",new Color(.65f,.66f,.62f),.05f,.25f),Solid("Ansan brick",new Color(.34f,.16f,.12f),0,.2f,2),Glass("Concourse glazing",new Color(.19f,.31f,.29f,.36f)),Solid("Roof standing seam",new Color(.35f,.38f,.37f),.35f,.22f,3)};
        static void AddDetailLOD(Transform root,StationStructureMesh near,StationStructureMesh far,int station){
            var nearMesh=near.Build("Structural connections near");var farMesh=far.Build("Structural connections far");
            if(nearMesh.vertexCount==0){Object.DestroyImmediate(nearMesh);Object.DestroyImmediate(farMesh);return;}
            var a=MakeMesh(root,"Structural connections near",nearMesh,StructurePaints(),station);var b=MakeMesh(a.transform,"Structural connections far",farMesh,StructurePaints(),station);
            var lod=a.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.09f,new[]{a.GetComponent<Renderer>()}),new LOD(.001f,new[]{b.GetComponent<Renderer>()})});lod.fadeMode=LODFadeMode.None;lod.RecalculateBounds();lod.size=25;
        }
        static void KeepAnsanBrick(Transform station,Transform parent){
            const string path="Assets/Blender/StationArchitecture/AnsanBrick_Architecture.fbx";
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);if(!importer)throw new FileNotFoundException(path);
            if(!importer.isReadable){importer.isReadable=true;importer.addCollider=false;importer.importAnimation=false;importer.SaveAndReimport();}
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,station.gameObject.scene);
            PrefabUtility.UnpackPrefabInstance(obj,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);obj.transform.SetParent(parent,false);Normalize(obj.transform);obj.transform.position+=Vector3.forward*RouteSchedule.Stops[3];
            foreach(var f in obj.GetComponentsInChildren<MeshFilter>(true)){f.GetComponent<MeshRenderer>().sharedMaterials=f.GetComponent<MeshRenderer>().sharedMaterials.Select(Paint).ToArray();MetricUV(f,3);}
        }
        static Mesh Store(Mesh mesh,string name){
            mesh.name=name;string path=MeshFolder+"/"+name+".asset";var stored=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(stored){EditorUtility.CopySerialized(mesh,stored);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(stored);return stored;}
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static GameObject MakeMesh(Transform parent,string name,Mesh mesh,Material[] materials,int station){
            if(mesh.vertexCount==0){Object.DestroyImmediate(mesh);return new GameObject(name);}
            var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));obj.transform.SetParent(parent,false);obj.GetComponent<MeshFilter>().sharedMesh=Store(mesh,$"S{station}_{name}");
            var renderer=obj.GetComponent<MeshRenderer>();renderer.sharedMaterials=materials.Take(obj.GetComponent<MeshFilter>().sharedMesh.subMeshCount).ToArray();renderer.shadowCastingMode=name.StartsWith("PSD_")?ShadowCastingMode.Off:ShadowCastingMode.On;return obj;
        }
        static Material Paint(Material source){
            string name=Regex.Replace(source.name,@"\.\d{3}$","");if(paints.TryGetValue(name,out var existing))return existing;
            string low=name.ToLowerInvariant();var color=source.HasProperty("_Color")?source.color:Color.gray;
            if(!HasImageTexture(source))color=AuthoredColor(name,color);
            Material paint;
            if(HasImageTexture(source)){
                string path=MaterialFolder+"/"+name+".mat";paint=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!paint){paint=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(paint,path);}paint.shader=Shader.Find("Standard");paint.mainTexture=source.mainTexture;paint.color=color;paint.SetFloat("_Glossiness",.15f);EditorUtility.SetDirty(paint);
            }
            else if(low.Contains("glass"))paint=Glass(name,new Color(color.r,color.g,color.b,.42f));
            else{
                bool metal=low.Contains("steel")||low.Contains("galvanized");int pattern=low.Contains("brick")?2:low.EndsWith("tile")||low.Contains("paving")?1:low.Contains("roof")?3:0;
                paint=Solid(name,color,metal?.68f:0,metal?.3f:.17f,pattern);
                if(low.Contains("light")||low.Contains("display")){paint.EnableKeyword("_EMISSION");if(paint.HasProperty("_EmissionColor"))paint.SetColor("_EmissionColor",color*.25f);}
            }
            paints[name]=paint;return paint;
        }
        static bool HasImageTexture(Material material)=>material&&material.HasProperty("_MainTex")&&material.mainTexture&&AssetDatabase.GetAssetPath(material.mainTexture).StartsWith("Assets/",StringComparison.Ordinal);
        static Material Solid(string name,Color color,float metallic,float gloss,int pattern=0){
            string path=MaterialFolder+"/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);var shader=Shader.Find("LineFour/Station architectural surface");
            if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException("Architectural shader failed");
            if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,path);}material.shader=shader;material.color=color;material.SetFloat("_Metallic",metallic);material.SetFloat("_Glossiness",gloss);material.SetFloat("_Pattern",pattern);material.enableInstancing=true;EditorUtility.SetDirty(material);return material;
        }
        static Material Glass(string name,Color color){
            string path=MaterialFolder+"/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);if(!material){material=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(material,path);}
            material.color=color;material.SetFloat("_Mode",3);material.SetInt("_SrcBlend",(int)BlendMode.One);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);material.SetInt("_ZWrite",0);material.SetOverrideTag("RenderType","Transparent");material.DisableKeyword("_ALPHABLEND_ON");material.EnableKeyword("_ALPHAPREMULTIPLY_ON");material.SetFloat("_Glossiness",.62f);material.renderQueue=3000;material.enableInstancing=true;EditorUtility.SetDirty(material);return material;
        }
    }
}
