using UnityEngine;

namespace LineFour.Oido
{
    [RequireComponent(typeof(Camera))]
    public sealed class RouteImageGrade : MonoBehaviour
    {
        void OnRenderImage(RenderTexture source,RenderTexture target)
        {
            var style=RouteVisualStyle.Load();
            if(style&&style.Grade)Graphics.Blit(source,target,style.Grade);
            else Graphics.Blit(source,target);
        }
    }
}
