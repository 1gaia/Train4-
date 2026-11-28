using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LineFour.Oido
{
    internal static class CatenaryMesh
    {
        static readonly TrackPath linear=new TrackPath(new[]{Vector3.zero,Vector3.forward*620});
        internal static Mesh Build(CatenaryProfile profile,TrackPath path,float from,float to,bool distant)
        {
            Vector3 origin=path.AtTravel(from).Position;
            var edges=new List<float>{from};edges.AddRange(path.Structures.Boundaries(from,to));
            foreach(float stop in RouteSchedule.Stops){
                foreach(float source in new[]{stop-235,stop+35}){
                    float at=path.TravelAt(source);if(at>from&&at<to)edges.Add(at);
                }
            }
            edges.Add(to);edges.Sort();
            var pieces=new List<Mesh>();
            var frames=new Dictionary<float,(TrackFrame frame,float spacing)>();
            Vector3 Point(Vector3 point){
                if(!frames.TryGetValue(point.z,out var entry)){
                    float travel=from+point.z;
                    entry=(path.AtTravel(travel),path.ParallelOffsetAtSource(path.SourceAt(travel)));
                    frames.Add(point.z,entry);
                }
                return entry.frame.Point(point.x+Mathf.Clamp01(point.x/TrackPath.ParallelOffset)*(entry.spacing-TrackPath.ParallelOffset),point.y);
            }
            for(int i=1;i<edges.Count;i++){
                float a=edges[i-1],b=edges[i];
                if(b-a<.001f||path.Structures.AtTravel((a+b)*.5f)==TrackStructure.Tunnel)continue;
                float source=path.SourceAt((a+b)*.5f);
                bool station=false;
                foreach(float stop in RouteSchedule.Stops)if(source>stop-235&&source<stop+35){station=true;break;}
                var mesh=station?(distant?profile.StationDistant:profile.StationDetail):(distant?profile.Distant:profile.Detail);
                float localStart=a-from,localEnd=b-from;
                var piece=SceneryWarp.Warp(linear,mesh,Matrix4x4.identity,Matrix4x4.Translate(-origin),
                    Point,3,
                    localStart<.001f && (path.AuthoredEndSource == TrackPath.SourceStart || from>path.GeneratedTrackStart+.001f) ? -.6f : localStart,localEnd);
                pieces.Add(piece);
            }
            if(pieces.Count==1)return pieces[0];
            if(pieces.Count==0)return new Mesh{name="Underground catenary omitted",subMeshCount=profile.Materials.Length};
            var result=new Mesh{name="Provided catenary curved",indexFormat=IndexFormat.UInt32};
            var positions=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();
            var faces=new List<int>[profile.Materials.Length];for(int i=0;i<faces.Length;i++)faces[i]=new List<int>();
            foreach(var piece in pieces){
                int first=positions.Count;positions.AddRange(piece.vertices);normals.AddRange(piece.normals);uv.AddRange(piece.uv);
                for(int material=0;material<faces.Length;material++)foreach(int index in piece.GetTriangles(material))faces[material].Add(first+index);
            }
            result.SetVertices(positions);result.SetNormals(normals);result.SetUVs(0,uv);result.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++)result.SetTriangles(faces[i],i,false);
            result.RecalculateBounds();result.RecalculateTangents();
            foreach(var mesh in pieces)Release(mesh);
            return result;
        }
        static void Release(Mesh mesh){if(Application.isPlaying)Object.Destroy(mesh);else Object.DestroyImmediate(mesh);}
    }
}
