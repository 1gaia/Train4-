using UnityEngine;

namespace LineFour.Oido
{
    // Rendering datum only. Railway coordinates and elevation are never changed.
    public sealed class StationGroundProfile:ScriptableObject
    {
        public float[] Datum=new float[9];
        static StationGroundProfile instance;
        static bool loaded;
        public static StationGroundProfile Load(){if(!loaded){instance=Resources.Load<StationGroundProfile>("StationGroundProfile");loaded=true;}return instance;}
        public static void ResetCache(){loaded=false;instance=null;}
        public static bool TryDatum(int station,out float value){var profile=Load();value=0;if(!profile||station<0||station>=profile.Datum.Length)return false;value=profile.Datum[station];return true;}
        public static float UndercroftWeight(float source){
            if(!Load())return 0;
            float weight=0;
            foreach(int station in new[]{1,8}){
                float stop=RouteSchedule.Stops[station];
                float outside=Mathf.Max(0,stop-250-source,source-stop-55);
                weight=Mathf.Max(weight,1-Mathf.SmoothStep(0,1,outside/60));
            }
            return weight;
        }
    }
}
