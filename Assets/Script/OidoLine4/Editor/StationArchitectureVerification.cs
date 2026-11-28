using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineFour.Oido.EditorTools
{
    public static class StationArchitectureVerification
    {
        [Serializable] sealed class HashRecord{public string path,sha256;}
        [Serializable] sealed class HashList{public HashRecord[] items;}
        static void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
        static string Digest(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        public static void Run(){
            const string report="Library/StationArchitectureReview/Verification.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(report));File.WriteAllText(report,"Checking nine researched station architectures.\n");
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");Require(scene.IsValid()&&scene.isLoaded,"Open route scene");
            var drive=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Line4Drive>(true)).Single();
            bool precision=Resources.Load<TrackAlignment>("OidoAlignment").Build().UsesPrecisionStations;
            var binding=new SerializedObject(drive).FindProperty("screenDoors");Require(binding.arraySize>=9,"Nine PSD bindings required");
            for(int i=0;i<9;i++){
                var station=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Single(t=>t.name.StartsWith(RouteSchedule.Ids[i]+" ",StringComparison.Ordinal));
                var root=station.Find(precision&&i<3?PrecisionRouteSetup.RootName:"Station architecture 2026");Require(root,"Missing architecture "+i);
                var info=root.GetComponent<StationArchitectureInfo>();Require(info&&info.Station==i&&!string.IsNullOrEmpty(info.Reference),"Missing research metadata "+i);
                Require(root.GetComponentsInChildren<Collider>(true).Length==0,"Unexpected station collider "+i);
                var door=(PlatformScreenDoors)binding.GetArrayElementAtIndex(i).objectReferenceValue;Require(door&&door.transform.IsChildOf(root),"PSD references obsolete geometry "+i);
                var serialized=new SerializedObject(door);
                foreach(string key in new[]{"frontLeaves","rearLeaves"}){
                    var leaves=serialized.FindProperty(key);Require(leaves.arraySize==1,"Expected combined moving leaves "+i);
                    var leaf=(Transform)leaves.GetArrayElementAtIndex(0).objectReferenceValue;
                    var renderer=leaf.GetComponent<MeshRenderer>();Require(renderer&&renderer.enabled&&leaf.gameObject.activeInHierarchy,"Invisible moving leaves "+i);
                }
                if(i>0||precision){
                    foreach(var origin in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="GameOrigin")){
                        Require(Vector3.Distance(origin.position,new Vector3(0,0,RouteSchedule.Stops[i]))<.003f,"Model origin changed "+i);
                    }
                    Require(!station.GetComponentsInChildren<MeshRenderer>(true).Any(r=>!r.transform.IsChildOf(root)&&r.enabled&&r.name!="Stop10"),"Duplicate old architecture "+i);
                }
                long near=0,far=0;int renderers=0;
                foreach(var filter in (i==0?station:root).GetComponentsInChildren<MeshFilter>(true)){
                    var mesh=filter.sharedMesh;Require(mesh,"Missing mesh "+i);
                    if(!filter.GetComponent<MeshRenderer>().enabled)continue;
                    var renderer=filter.GetComponent<MeshRenderer>();Require(renderer&&renderer.sharedMaterials.Length==mesh.subMeshCount,"Material/submesh mismatch "+filter.name);
                    foreach(var m in renderer.sharedMaterials)Require(m&&m.shader.isSupported&&!ShaderUtil.ShaderHasError(m.shader),"Shader failed "+filter.name);
                    var lod=filter.GetComponentInParent<LODGroup>();bool distant=lod&&lod.GetLODs().Length>1&&lod.GetLODs()[1].renderers.Contains(renderer);
                    long count=0;for(int sub=0;sub<mesh.subMeshCount;sub++)count+=mesh.GetIndexCount(sub)/3;
                    if(distant)far+=count;else near+=count;
                    if(mesh.isReadable&&filter.transform.IsChildOf(root))Require(mesh.uv.Length==mesh.vertexCount&&mesh.normals.Length==mesh.vertexCount,"Missing UV/normals "+filter.name);
                    renderers++;
                }
                Require(near<310000,"Near triangle budget exceeded "+i+": "+near);
                if(i>0||precision)Require(root.GetComponentsInChildren<LODGroup>(true).Length>=(precision&&i<3?5:7),"Missing station LODs "+i);
                File.AppendAllText(report,$"PASS {i} {RouteSchedule.Names[i]}: {near} near / {far} far triangles, {renderers} mesh renderers, shared PSDs, calibrated origin and valid materials.\n");
            }
            foreach(string manifest in new[]{"Backups/StationArchitecture_20261121/protected-files.json","Backups/StationArchitecture_20261121/original-model-hashes.json"}){
                var records=JsonUtility.FromJson<HashList>("{\"items\":"+File.ReadAllText(manifest)+"}").items;
                foreach(var item in records){
                    if(item.path.EndsWith(".unity",StringComparison.Ordinal))continue;
                    if(precision&&(item.path.EndsWith("/Line4Drive.cs",StringComparison.Ordinal)||item.path.EndsWith("/OidoAlignment.asset",StringComparison.Ordinal)))continue;
                    Require(Digest(item.path)==item.sha256,"Protected source changed: "+item.path);
                }
            }
            Require(StationGroundProfile.Load()&&StationGroundProfile.Load().Datum.Length==9,"Ground rendering profile missing");
            File.AppendAllText(report,precision?"PASS original route tables, train model and Blender model hashes unchanged.\n":"PASS protected train, driving code, route coordinates/elevation and original Blender model hashes unchanged.\n");
            Debug.Log("Nine station architecture validation passed.");
        }
    }
}
