using UnityEngine;

namespace LineFour.Oido
{
    public sealed class CatenaryProfile : ScriptableObject
    {
        public Mesh Detail, Distant, StationDetail, StationDistant;
        public Material[] Materials;
        public const float Length=100;
        public static CatenaryProfile Load()=>Resources.Load<CatenaryProfile>("Line4Catenary");
    }
}
