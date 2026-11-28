using UnityEngine;

namespace LineFour.Oido
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class AuthoredRailSection : MonoBehaviour
    {
        [SerializeField] float startSource;
        [SerializeField] float endSource;

        internal bool TryGetRange(TrackPath path, out Vector2 range)
        {
            range = default;
            if (!isActiveAndEnabled || endSource <= startSource || !GetComponent<MeshRenderer>().enabled) return false;
            var mesh = GetComponent<MeshFilter>().sharedMesh;
            if (!mesh || mesh.vertexCount == 0) return false;
            range = new Vector2(path.TravelAt(startSource), path.TravelAt(endSource));
            return range.y > range.x;
        }
    }
}
