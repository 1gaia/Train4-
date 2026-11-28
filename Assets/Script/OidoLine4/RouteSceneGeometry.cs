using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LineFour.Oido
{
    // Shared by the running route and the disposable Scene view preview.
    public static class RouteSceneGeometry
    {
        public static void PrepareLayout(TrackPath path, Scene source)
        {
            path.SurfaceLayout = new RouteSurfaceLayout(source);
            var ranges = new List<Vector2>();
            if (path.UsesPrecisionStations)
            {
                foreach (var root in source.GetRootGameObjects())
                foreach (var rail in root.GetComponentsInChildren<AuthoredRailSection>())
                    if (rail.TryGetRange(path, out var range)) ranges.Add(range);
            }
            path.RestoredRailRanges = ranges.ToArray();
        }
        public static Material[] Materials(TrackAlignment alignment)=>alignment.Materials;
        public static bool IsLegacyTrack(MeshFilter filter)=>
            (filter.name.StartsWith("Track_",StringComparison.Ordinal)||filter.name.StartsWith("Track ",StringComparison.Ordinal))&&filter.GetComponent<MeshRenderer>();
        public static bool IsLegacyCorridor(MeshFilter filter)=>
            (filter.name=="TunnelShared"||filter.name.StartsWith("Tunnel ",StringComparison.Ordinal)||
             filter.name=="Tunnel equipment"||filter.name=="Open railway"||
             filter.name.StartsWith("Wayside_",StringComparison.Ordinal)||filter.name.StartsWith("Wayside ",StringComparison.Ordinal))&&filter.GetComponent<MeshRenderer>();

        public static void TransformRoot(TrackPath path,Transform root){
            var outbound=path.OutboundTransform;
            root.SetPositionAndRotation(outbound.Position+outbound.Rotation*root.position,outbound.Rotation*root.rotation);
        }

        // Returns only newly allocated meshes; callers own their lifetime.
        public static Mesh Apply(TrackPath path,MeshFilter filter,bool followElevation,bool keepReadable=false)
        {
            var source=filter.sharedMesh;
            if(!source||!source.isReadable)return null;
            if (filter.TryGetComponent<MeshRenderer>(out var renderer) && !renderer.enabled)
            {
                var lod = filter.GetComponentInParent<LODGroup>();
                if (!lod || !lod.enabled) return null;
            }
            var localToWorld=filter.transform.localToWorldMatrix;
            var worldToLocal=filter.transform.worldToLocalMatrix;
            bool city=!followElevation;
            bool surface=city&&(filter.name.EndsWith("_Surface")||filter.name.EndsWith("_Ground"));
            float clipStart = float.NegativeInfinity;
            if (city && path.AuthoredEndSource > TrackPath.SourceStart && renderer)
            {
                clipStart = path.AuthoredEndSource;
                // Roads and ground can end at the handoff plane. A legacy building
                // block crossing it has no valid cut facade; the imported scene owns it.
                if (renderer.bounds.max.z <= clipStart ||
                    (path.Upgrade != null && !surface && renderer.bounds.min.z < clipStart))
                {
                    renderer.enabled = false;
                    return null;
                }
                if (renderer.bounds.min.z >= clipStart) clipStart = float.NegativeInfinity;
            }
            bool rearStreet=city&&filter.name.Contains("_Rear_",StringComparison.Ordinal);
            float centerZ=filter.transform.position.z;
            var frames=new Dictionary<(float,bool),(TrackFrame frame,float shift,float height)>();
            Vector3 MapScenery(Vector3 point){
                bool east=city&&point.x>TrackPath.ParallelOffset*.5f;
                var key=(point.z,east);
                if(!frames.TryGetValue(key,out var basis)){
                    basis.frame=path.SceneryFrame(point.z,followElevation);
                    basis.shift=city?(east?1:-1)*path.SurfaceLayout.Shift(point.z,east):0;
                    if(rearStreet)basis.shift+=(east?1:-1)*RouteSurfaceLayout.RearStreetAdjustment(point.z,east);
                    basis.height=surface?RouteSurfaceLayout.BuildingDatum(point.z)-RouteSurfaceLayout.BuildingDatum(centerZ):0;
                    if(city) basis.height += RouteSurfaceLayout.PrecisionGroundAdjustment(path, surface ? point.z : centerZ);
                    frames.Add(key,basis);
                }
                return basis.frame.Point(point.x+basis.shift,point.y+basis.height);
            }
            if (filter.TryGetComponent<AuthoredRailSection>(out _))
            {
                var rail = SceneryWarp.Warp(path, source, localToWorld, worldToLocal, MapScenery, 3);
                filter.sharedMesh = rail;
                if (!keepReadable) rail.UploadMeshData(true);
                return rail;
            }
            if(surface || float.IsFinite(clipStart)){
                var road=SceneryWarp.Warp(path,source,localToWorld,worldToLocal,MapScenery,3,clipStart);
                filter.sharedMesh=road;
                var style=RouteVisualStyle.Load();
                if(style && surface){
                    var paint=filter.name.EndsWith("_Ground")?style.Ground:style.Street;
                    if(paint)filter.GetComponent<MeshRenderer>().sharedMaterial=paint;
                }
                if(!keepReadable&&!filter.name.EndsWith("_Ground"))road.UploadMeshData(true);
                return road;
            }
            if(path.HasMappedTrack&&(filter.name.StartsWith("Tunnel ",StringComparison.Ordinal)||filter.name=="TunnelShared"||filter.name=="Open railway")){
                var corridor=SceneryWarp.Corridor(path,source,localToWorld,worldToLocal);
                filter.sharedMesh=corridor;return corridor;
            }
            var points=source.vertices;var sourceNormals=source.normals;
            var normalToWorld=localToWorld.inverse.transpose;
            var normals=new Vector3[points.Length];bool changed=false;
            for(int i=0;i<points.Length;i++){
                var world=localToWorld.MultiplyPoint3x4(points[i]);var curved=MapScenery(world);
                var normal=normalToWorld.MultiplyVector(sourceNormals.Length==points.Length?sourceNormals[i]:Vector3.up);
                normals[i]=localToWorld.transpose.MultiplyVector(SceneryWarp.MapNormal(world,normal,MapScenery)).normalized;
                if((world-curved).sqrMagnitude>.000001f)changed=true;
                points[i]=worldToLocal.MultiplyPoint3x4(curved);
            }
            if(!changed)return null;
            var mesh=UnityEngine.Object.Instantiate(source);mesh.name=source.name+" curved";
            mesh.vertices=points;mesh.normals=normals;
            if(mesh.uv.Length==points.Length)mesh.RecalculateTangents();
            mesh.RecalculateBounds();filter.sharedMesh=mesh;
            if(!keepReadable)mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
