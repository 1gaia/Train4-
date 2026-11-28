using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineFour.Oido.EditorTools
{
    public static class RouteScenePreviewCheck
    {
        const string Report="Library/VisualQuality/ScenePreview.txt";
        static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
        static string Hash(string file){using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file)));}
        [MenuItem("Tools/Line 4/Check Scene preview")]
        public static void Run(){
            Directory.CreateDirectory("Library/VisualQuality");File.WriteAllText(Report,"Checking edit-mode route preview.\n");
            RouteScenePreview.Clear();
            var scene=SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");
            Check(scene.IsValid()&&scene.isLoaded,"Open Oido_Run first");
            string sceneHash=Hash(scene.path);bool dirty=scene.isDirty;
            var roots=scene.GetRootGameObjects().Where(o=>o.name=="역세권 상가"||o.name=="Oido - Geumjeong"||o.name=="Geumjeong - Jinjeop").ToArray();
            var original=roots.SelectMany(o=>o.GetComponentsInChildren<Transform>(true)).ToArray();
            var poses=original.ToDictionary(t=>t,t=>(t.localPosition,t.localRotation,t.localScale,t.gameObject.activeSelf));
            var visibility=original.ToDictionary(t=>t.gameObject,t=>SceneVisibilityManager.instance.IsHidden(t.gameObject));
            var sourceMeshes=roots.SelectMany(o=>o.GetComponentsInChildren<MeshFilter>(true)).ToDictionary(f=>f,f=>f.sharedMesh);
            try{
                foreach(int section in new[]{0,4}){
                    RouteScenePreview.SetSection(section);var preview=RouteScenePreview.Root;var path=RouteScenePreview.PreviewPath;
                    Check(preview&&path!=null,"Preview failed to build");
                    var filters=preview.GetComponentsInChildren<MeshFilter>(true);
                    Check(filters.Length>40,"Missing station or city geometry");
                    Check(filters.Any(f=>f.name=="Provided catenary"),"Provided catenary missing");
                    Check(filters.Any(f=>f.name=="Track environment"),"Corridor missing");
                    Check(preview.GetComponentsInChildren<LODGroup>(true).Length>5,"Preview LODs missing");
                    foreach(var t in preview.GetComponentsInChildren<Transform>(true))
                        Check((t.gameObject.hideFlags&(HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild))==(HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild),"Preview object could be saved");
                    var track=filters.Where(f=>f.name.StartsWith("Track chunk ",StringComparison.Ordinal)).ToArray();
                    Check(track.Length>5,"Preview track is incomplete");
                    foreach(var chunk in new[]{track[0],track[track.Length/2],track[track.Length-1]}){
                        int number=int.Parse(chunk.name.Substring("Track chunk ".Length));
                        float from=path.GeneratedTrackStart+number*100;
                        var expected=TrackMesh.Build(path,from,Mathf.Min(path.TravelAt(TrackPath.SourceEnd),from+100),out var origin);
                        try{
                            Check(Vector3.Distance(chunk.transform.position,origin)<.001f,"Track origin differs from runtime");
                            Check(Vector3.Distance(chunk.sharedMesh.bounds.center,expected.bounds.center)<.001f&&Vector3.Distance(chunk.sharedMesh.bounds.size,expected.bounds.size)<.001f,"Track mesh differs from runtime");
                        }finally{UnityEngine.Object.DestroyImmediate(expected);}
                    }
                    if(section==0)Check(Vector3.Angle(path.Frame(0).Rotation*Vector3.forward,path.Frame(620).Rotation*Vector3.forward)>80,"Oido turn missing");
                    File.AppendAllText(Report,$"PASS section {section}: {track.Length} runtime-equivalent track chunks, {filters.Length} scenery meshes, catenary, LODs.\n");
                    RouteScenePreview.Clear();Check(!RouteScenePreview.Root,"Preview cleanup failed");
                    foreach(var pair in visibility)Check(SceneVisibilityManager.instance.IsHidden(pair.Key)==pair.Value,"Editor visibility was not restored");
                }
                foreach(var pair in poses){var t=pair.Key;var p=pair.Value;Check(t.localPosition==p.localPosition&&t.localRotation==p.localRotation&&t.localScale==p.localScale&&t.gameObject.activeSelf==p.activeSelf,"Original transform changed");}
                foreach(var pair in sourceMeshes)Check(pair.Key.sharedMesh==pair.Value,"Original mesh reference changed");
                Check(Hash(scene.path)==sceneHash,"Saved source scene changed");
                Check(scene.isDirty==dirty,"Preview changed the scene dirty state");
                File.AppendAllText(Report,"PASS cleanup restores visibility; source meshes, transforms, activation, saved scene and dirty state unchanged.\n");
                RouteScenePreview.SetSection(0);RouteScenePreview.FrameSection();
                Debug.Log("Scene preview checks passed. Oido curve is visible before Play.");
            }catch(Exception error){File.AppendAllText(Report,error.ToString());RouteScenePreview.Clear();throw;}
        }
    }
}
