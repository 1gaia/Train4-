using UnityEngine;

namespace LineFour.Oido
{
    public sealed class RouteVisualStyle : ScriptableObject
    {
        public Material Concrete, Ballast, Rail, Sleeper, Ground, Wire, Asphalt, Street, Grade;
        public Material[] TrackMaterials=>new[]{Concrete,Ballast,Rail,Sleeper,Ground,Wire,Asphalt};
        public static RouteVisualStyle Load()=>Resources.Load<RouteVisualStyle>("RouteVisualStyle");
    }
}
