using UnityEngine;

namespace LineFour.Oido
{
    public sealed class StationArchitectureInfo:MonoBehaviour
    {
        public int Station;
        public string PlatformLevel,ConcourseLevel,Reference;
        public bool GroundRelativeToModel;
        public string Note="Dimensions calibrated to supplied model, not surveyed measurements.";
    }
}
