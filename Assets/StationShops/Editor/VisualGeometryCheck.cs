using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using LineFour.Oido;
using Object=UnityEngine.Object;

namespace LineFour.Streets
{
    public static class VisualGeometryCheck
    {
        static void Check(bool pass,string message){if(!pass)throw new InvalidDataException(message);}
        [MenuItem("Tools/Line 4/Check route surface continuity")]
        public static void Run(){
            Directory.CreateDirectory("Library/VisualQuality");
            const string report="Library/VisualQuality/Geometry.txt";
            File.WriteAllText(report,"Checking current route geometry.\n");
            try{
                RouteUpgradeCheck.CheckTrackGeometry();RouteUpgradeCheck.CheckMappedTrack();
                RouteUpgradeCheck.CheckMappedStructures();RouteUpgradeCheck.CheckElevatedStations();RouteUpgradeCheck.CheckOidoStationTracks();
                var path=CurveRoute.Path;float maximum=0,normalError=0,uvError=0;
                foreach(float source in RouteSchedule.Stops.Concat(new[]{300f,470f,2100f,2805f,3900f})){
                    float edge=path.TravelAt(source)+17;
                    var a=TrackMesh.Build(path,edge-100,edge,out var oa);var b=TrackMesh.Build(path,edge,edge+100,out var ob);
                    try{
                        Check(a.uv.Length==a.vertexCount&&a.tangents.Length==a.vertexCount,"Missing metric UV or tangent data");
                        var center=path.AtTravel(edge);Vector3 tangent=center.Rotation*Vector3.forward;
                        var ap=a.vertices;var bp=b.vertices;var an=a.normals;var bn=b.normals;var au=a.uv;var bu=b.uv;
                        var aa=a.GetTriangles(2).Distinct().Where(i=>Mathf.Abs(Vector3.Dot(ap[i]+oa-center.Position,tangent))<.02f).ToArray();
                        var bb=b.GetTriangles(2).Distinct().Where(i=>Mathf.Abs(Vector3.Dot(bp[i]+ob-center.Position,tangent))<.02f).ToArray();
                        Check(aa.Length>0&&bb.Length>0,"Missing rail border rows");
                        foreach(int index in aa){
                            int best=bb.OrderBy(i=>(bp[i]+ob-ap[index]-oa).sqrMagnitude).ThenBy(i=>Vector3.SqrMagnitude(bn[i]-an[index])).First();
                            float error=Vector3.Distance(ap[index]+oa,bp[best]+ob);maximum=Mathf.Max(maximum,error);
                            // Coincident profile corners have two intentionally different face normals.
                            var candidates=bb.Where(i=>Vector3.Distance(ap[index]+oa,bp[i]+ob)<.02f);
                            float ne=candidates.Min(i=>Vector3.Distance(an[index],bn[i]));normalError=Mathf.Max(normalError,ne);
                            uvError=Mathf.Max(uvError,candidates.Min(i=>Vector2.Distance(au[index],bu[i])));
                        }
                        Check(a.vertices.All(p=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z)),"Invalid mesh coordinate");
                    }finally{Object.DestroyImmediate(a);Object.DestroyImmediate(b);}
                }
                Check(maximum<.02f,"Rail seam exceeds long-chainage float tolerance: "+maximum);
                Check(normalError<.01f&&uvError<.01f,"Discontinuous border normals/UV");
                var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scene/Oido_Run.unity");
                var layout=new RouteSurfaceLayout(scene);
                foreach(float source in RouteSchedule.Stops.Concat(new[]{310f,2805f,3375f})){
                    foreach(bool east in new[]{false,true}){
                        float raw=east?5.3f+RouteSurfaceLayout.InnerGroundEdge:-RouteSurfaceLayout.InnerGroundEdge;
                        float shifted=layout.CityPoint(new Vector3(raw,0,source)).x;
                        Check(Mathf.Abs(shifted-layout.GroundEdge(source,east))<.0001f,"Road/terrain border disagreement");
                        Check(Mathf.Abs(layout.Shift(source-.001f,east)-layout.Shift(source+.001f,east))<.01f,"Road width jumps");
                    }
                }
                var style=RouteVisualStyle.Load();Check(style&&style.TrackMaterials.All(m=>m&&m.shader.isSupported),"Route materials");
                foreach(var m in style.TrackMaterials.Concat(new[]{style.Street,style.Grade}))Check(!ShaderUtil.ShaderHasError(m.shader),"Shader error "+m.name);
                var catenary=CatenaryProfile.Load();Check(catenary&&catenary.Materials.All(m=>m),"Provided catenary profile missing");
                Check(catenary.Detail.subMeshCount==catenary.Materials.Length,"Catenary material slots");
                Check(catenary.Detail.triangles.Length>catenary.Distant.triangles.Length,"Catenary detail LOD");
                Check(catenary.StationDetail.bounds.max.y>5.6f,"Station wire height");
                float wireSeam=0;
                var wirePoints=catenary.Detail.vertices;
                for(int slot=0;slot<catenary.Materials.Length;slot++){
                    string name=catenary.Materials[slot].name;
                    if(!name.Contains("ContactWire")&&!name.Contains("MessengerWire"))continue;
                    var points=catenary.Detail.GetTriangles(slot).Distinct().Select(i=>wirePoints[i]).ToArray();
                    var begin=points.Where(p=>Mathf.Abs(p.z)<.03f).ToArray();
                    var finish=points.Where(p=>Mathf.Abs(p.z-100)<.03f).ToArray();
                    Check(begin.Length>0&&finish.Length>0,"Missing repeated wire endpoint: "+name);
                    foreach(var p in begin)wireSeam=Mathf.Max(wireSeam,finish.Min(q=>Vector2.Distance(new Vector2(p.x,p.y),new Vector2(q.x,q.y))));
                }
                Check(wireSeam<.025f,"Supplied wire module joint exceeds 25mm: "+wireSeam);
                var city=scene.GetRootGameObjects().Single(o=>o.name=="역세권 상가");
                var filters=city.GetComponentsInChildren<MeshFilter>(true);
                Check(filters.Count(f=>f.name.EndsWith("_Surface"))>100,"Street surfaces were not split");
                Check(city.GetComponentsInChildren<LODGroup>(true).Length>100,"Building LODs missing");
                File.AppendAllText(report,$"PASS 51 platform approaches, mapped curves/structures, 4 Oido tracks, grade checks; {maximum*1000:F3}mm maximum rail seam, {normalError:F6} normal error, {uvError:F6} UV error; {wireSeam*1000:F3}mm wire module endpoint mismatch; road/terrain contract; shaders; building/catenary LODs. Unity {Application.unityVersion}\n");
            }catch(Exception e){File.AppendAllText(report,e.ToString());throw;}
        }
    }
}
