using UnityEngine;
using System.Collections.Generic;

namespace LineFour.Oido
{
    internal static class RailwayCorridor
    {
        const float Step=3, PoleSpacing=40, WireHeight=5.67f;
        static Vector2[] Rectangle(float left,float right,float bottom,float top)=>new[]{
            new Vector2(left,bottom),new Vector2(right,bottom),new Vector2(right,top),new Vector2(left,top)};

        internal static Mesh Build(TrackPath path,float from,float to,bool proceduralCatenary=true)
        {
            var builder=new TrackMesh.Builder(path.AtTravel(from).Position);
            var edges=new List<float>{from};edges.AddRange(path.Structures.Boundaries(from,to));edges.Add(to);
            var layout=path.SurfaceLayout??new RouteSurfaceLayout(default);
            for(int section=1;section<edges.Count;section++){
                float start=edges[section-1],end=edges[section];
                var kind=path.Structures.AtTravel((start+end)*.5f);
                var samples=RouteMeshSampling.Rows(start,end,Step);
                var frames=new TrackFrame[samples.Length];
                var ground=new TrackFrame[samples.Length];
                var left=new float[samples.Length];var right=new float[samples.Length];
                for(int i=0;i<samples.Length;i++){
                    frames[i]=path.AtTravel(samples[i]);ground[i]=GroundFrame(path,samples[i]);
                    float source=path.SourceAt(samples[i]);
                    left[i]=layout.GroundEdge(source,false);right[i]=layout.GroundEdge(source,true);
                }
                void Sweep(Vector2[] profile,int material)=>builder.Sweep(frames,profile,0,material,samples);
                if(kind==TrackStructure.Tunnel){
                    Sweep(Rectangle(-11,16.3f,-.85f,-.66f),0);
                    Sweep(Rectangle(-11,-10.58f,-.66f,7.8f),0);
                    Sweep(Rectangle(15.88f,16.3f,-.66f,7.8f),0);
                    Sweep(Rectangle(-11,16.3f,7.5f,7.8f),0);
                    foreach(float side in new[]{-10.24f,15.54f}){
                        Sweep(Rectangle(side-.12f,side+.12f,1.6f,1.69f),2);
                        Sweep(Rectangle(side-.12f,side+.12f,2.15f,2.24f),2);
                    }
                }else{
                    // One owner for the land between the street foundation edges.
                    // Both edges use the same field as the street mesh deformation.
                    var innerLeft=new float[samples.Length];var innerRight=new float[samples.Length];var lift=new float[samples.Length];
                    for(int i=0;i<samples.Length;i++){
                        innerLeft[i]=-11.5f;innerRight[i]=16.5f;
                        float source=path.SourceAt(samples[i]);
                        float relative=path.ElevationAt(source)-RouteSurfaceLayout.BuildingDatum(path,source)-.42f;
                        lift[i]=RouteSurfaceLayout.GroundDepth*Mathf.SmoothStep(0,1,Mathf.Clamp01(relative));
                        if(kind==TrackStructure.Ground&&StationGroundProfile.Load()&&relative>1){
                            float open=StationGroundProfile.UndercroftWeight(source);
                            float bank=Mathf.Max(0,path.ElevationAt(source)-RouteSurfaceLayout.BuildingDatum(path,source)-.66f+RouteSurfaceLayout.GroundDepth);
                            lift[i]=Mathf.Lerp(bank,lift[i],open);
                            innerLeft[i]=Mathf.Lerp(-3.65f,innerLeft[i],open);innerRight[i]=Mathf.Lerp(8.95f,innerRight[i],open);
                        }
                    }
                    builder.Ribbon(ground,left,innerLeft,-RouteSurfaceLayout.GroundDepth,4,samples,null,lift);
                    builder.Ribbon(ground,innerLeft,innerRight,-RouteSurfaceLayout.GroundDepth,4,samples,lift,lift);
                    builder.Ribbon(ground,innerRight,right,-RouteSurfaceLayout.GroundDepth,4,samples,lift,null);
                    if(kind==TrackStructure.Bridge){
                        bool elevated=path.ElevatedAt(path.SourceAt((start+end)*.5f));
                        Sweep(elevated?Rectangle(-2,7.3f,-1.35f,-.66f):Rectangle(-11,16.3f,-1.35f,-.66f),0);
                        foreach(float side in elevated?new[]{-1.8f,7.1f}:new[]{-10.8f,16.1f}){
                            if(elevated&&AtModeledViaduct(path,(start+end)*.5f))continue;
                            Sweep(Rectangle(side-.12f,side+.12f,-.66f,.45f),0);
                            Sweep(Rectangle(side-.035f,side+.035f,1.1f,1.16f),2);
                        }
                    }else{
                        foreach(float side in new[]{-12f,17f}){
                            Sweep(Rectangle(side-.13f,side+.13f,-.68f,.22f),0);
                            Sweep(Rectangle(side-.035f,side+.035f,1.12f,1.18f),2);
                        }
                    }
                }
                // Existing front and rear streets continue through block alleys and
                // district boundaries. Their floor stays independent of railway grades.
                foreach(bool east in new[]{false,true})foreach(float rear in new[]{0f,46f}){
                    var road=new TrackFrame[samples.Length];
                    for(int i=0;i<road.Length;i++){
                        float source=path.SourceAt(samples[i]);
                        float center=22+rear+layout.Shift(source,east);
                        if(rear>0)center+=RouteSurfaceLayout.RearStreetAdjustment(source,east);
                        float across=east?TrackPath.ParallelOffset+center:-center;
                        var g=ground[i];
                        road[i]=new TrackFrame(g.Point(across,0),g.Rotation);
                    }
                    builder.Sweep(road,east?Rectangle(-8.3f,-4.75f,-.175f,-.12f):Rectangle(4.75f,8.3f,-.175f,-.12f),0,6,samples);
                }
                if(proceduralCatenary)foreach(float wire in new[]{0f,TrackPath.ParallelOffset}){
                    var contact=new TrackFrame[samples.Length];var messenger=new TrackFrame[samples.Length];
                    for(int i=0;i<samples.Length;i++){
                        contact[i]=WireFrame(path,samples[i],wire,false);
                        messenger[i]=WireFrame(path,samples[i],wire,true);
                    }
                    builder.Sweep(contact,Rectangle(-.009f,.009f,-.009f,.009f),0,5,samples);
                    if(kind!=TrackStructure.Tunnel)builder.Sweep(messenger,Rectangle(-.008f,.008f,-.008f,.008f),0,5,samples);
                }
            }
            if(proceduralCatenary)for(int i=Mathf.CeilToInt(from/8);i<Mathf.CeilToInt(to/8);i++){
                float distance=i*8;
                if(path.Structures.AtTravel(distance)==TrackStructure.Tunnel)continue;
                foreach(float wire in new[]{0f,TrackPath.ParallelOffset}){
                    Vector3 bottom=WirePosition(path,distance,wire,false),top=WirePosition(path,distance,wire,true);
                    var frame=new TrackFrame((bottom+top)*.5f,Quaternion.identity);
                    builder.Box(frame,Vector3.zero,new Vector3(.012f,top.y-bottom.y,.012f),5);
                }
            }
            for(int i=Mathf.CeilToInt(from/PoleSpacing);i<Mathf.CeilToInt(to/PoleSpacing);i++){
                float at=i*PoleSpacing;var kind=path.Structures.AtTravel(at);var frame=path.AtTravel(at);
                if(kind==TrackStructure.Tunnel)continue;
                if(proceduralCatenary&&!AtPlatform(path,at)){
                    float pole=kind==TrackStructure.Bridge?8.5f:10.2f;
                    builder.Box(frame,new Vector3(pole,3.3f,0),new Vector3(.2f,7.9f,.2f),2);
                    builder.Box(frame,new Vector3((pole-1.4f)*.5f,6.75f,0),new Vector3(pole+1.4f,.16f,.18f),2);
                }
                if(kind!=TrackStructure.Bridge)continue;
                if(path.ElevatedAt(path.SourceAt(at))){
                    if(AtModeledViaduct(path,at)||frame.Position.y<2)continue;
                    Vector3 forward=frame.Rotation*Vector3.forward;forward.y=0;
                    var upright=new TrackFrame(frame.Position,Quaternion.LookRotation(forward));
                    float bottom=-.68f-frame.Position.y,top=-1.85f;
                    builder.Box(upright,new Vector3(2.65f,-1.6f,0),new Vector3(9.3f,.5f,2.3f),0);
                    builder.Box(upright,new Vector3(2.65f,(bottom+top)*.5f,0),new Vector3(1.5f,top-bottom,1.5f),0);
                }else if(!AtPlatform(path,at)){
                    builder.Box(frame,new Vector3(2.65f,-1.6f,0),new Vector3(10.8f,.5f,2.3f),0);
                    builder.Box(frame,new Vector3(2.65f,-5.5f,0),new Vector3(1.5f,7.5f,1.5f),0);
                }
            }
            var mesh=builder.Finish();mesh.name="Continuous railway corridor and streets";return mesh;
        }
        internal static TrackFrame GroundFrame(TrackPath path,float travel){
            float source=path.SourceAt(travel);var flat=path.PlanFrame(source);
            Vector3 position=flat.Position;position.y+=RouteSurfaceLayout.BuildingDatum(path,source);
            Vector3 forward=flat.Rotation*Vector3.forward;
            float length=path.PlanTravelAt(source+.25f)-path.PlanTravelAt(source-.25f);
            forward.y+=(RouteSurfaceLayout.BuildingDatum(path,source+.25f)-RouteSurfaceLayout.BuildingDatum(path,source-.25f))/Mathf.Max(.01f,length);
            return new TrackFrame(position,Quaternion.LookRotation(forward));
        }
        static Vector3 WirePosition(TrackPath path,float at,float wire,bool messenger){
            int span=Mathf.FloorToInt(at/PoleSpacing);float t=(at-span*PoleSpacing)/PoleSpacing;
            float stagger=(span%2==0?.2f:-.2f);
            Vector3 a=path.AtTravel(span*PoleSpacing).Point(wire+stagger,WireHeight);
            Vector3 b=path.AtTravel((span+1)*PoleSpacing).Point(wire-stagger,WireHeight);
            return Vector3.Lerp(a,b,t)+Vector3.up*(messenger?.95f-.12f*4*t*(1-t):0);
        }
        static TrackFrame WireFrame(TrackPath path,float at,float wire,bool messenger)=>
            new TrackFrame(WirePosition(path,at,wire,messenger),Quaternion.LookRotation(WirePosition(path,at+.05f,wire,messenger)-WirePosition(path,at-.05f,wire,messenger)));
        static bool AtPlatform(TrackPath path,float distance){
            int section=Mathf.Max(0,TrackPath.Section(path.SourceAt(distance))),next=Mathf.Min(section+1,RouteSchedule.Stops.Length-1);
            return distance-path.TravelAt(RouteSchedule.Stops[section])<35||path.TravelAt(RouteSchedule.Stops[next])-distance<235;
        }
        static bool AtModeledViaduct(TrackPath path,float distance){
            float source=path.SourceAt(distance);
            for(int station=4;station<=6;station++)if(source>RouteSchedule.Stops[station]-265&&source<RouteSchedule.Stops[station]+65)return true;
            return false;
        }
    }
}
