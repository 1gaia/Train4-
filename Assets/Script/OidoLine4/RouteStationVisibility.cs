using System;
using System.Collections.Generic;
using UnityEngine;

namespace LineFour.Oido
{
    public sealed class RouteStationVisibility : MonoBehaviour
    {
        sealed class Station { internal GameObject Root; internal Bounds Bounds; }
        readonly List<Station> stations=new List<Station>();
        Line4Drive drive;
        Vector3 previous=new Vector3(float.PositiveInfinity,0,0);
        void Start(){
            drive=GetComponent<Line4Drive>();
            foreach(var root in gameObject.scene.GetRootGameObjects())
            foreach(var t in root.GetComponentsInChildren<Transform>(true)){
                if(!t.gameObject.activeSelf)continue;
                if(!Array.Exists(RouteSchedule.Ids,id=>t.name.StartsWith(id+" ",StringComparison.Ordinal)))continue;
                var renderers=t.GetComponentsInChildren<MeshRenderer>(true);
                bool first=true;var bounds=new Bounds();
                foreach(var r in renderers){if(!r.enabled)continue;if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);}
                if(!first)stations.Add(new Station{Root=t.gameObject,Bounds=bounds});
            }
        }
        void LateUpdate(){
            if(!drive)return;
            var camera=drive.cabCamera;var position=camera.transform.position;
            if((position-previous).sqrMagnitude<25)return;
            previous=position;
            float range=camera.farClipPlane+60;
            foreach(var station in stations){
                bool visible=station.Bounds.SqrDistance(position)<range*range;
                if(station.Root.activeSelf!=visible)station.Root.SetActive(visible);
            }
        }
    }
}
