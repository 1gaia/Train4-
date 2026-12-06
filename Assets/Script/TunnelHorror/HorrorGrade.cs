using UnityEngine;

namespace LineFour.Horror
{
    [RequireComponent(typeof(Camera))]
    public sealed class HorrorGrade : MonoBehaviour
    {
        [SerializeField] Material grade;
        public void Configure(Material material) => grade = material;

        void OnRenderImage(RenderTexture source, RenderTexture target)
        {
            if (grade) Graphics.Blit(source, target, grade);
            else Graphics.Blit(source, target);
        }
    }
}
