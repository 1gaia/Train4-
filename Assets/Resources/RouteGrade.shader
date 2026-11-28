Shader "Hidden/LineFour/Route grade"
{
 Properties { _MainTex("Scene",2D)="white"{} }
 SubShader { Cull Off ZWrite Off ZTest Always
 Pass {
 CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 fixed4 frag(v2f_img i):SV_Target {
  float3 c=tex2D(_MainTex,i.uv).rgb;
  #ifdef UNITY_COLORSPACE_GAMMA
   c=GammaToLinearSpace(c);
  #endif
  c*=.9;
  c=saturate((c*(2.51*c+.03))/(c*(2.43*c+.59)+.14));
  #ifdef UNITY_COLORSPACE_GAMMA
   c=LinearToGammaSpace(c);
  #endif
  return float4(c,1);
 }
 ENDCG
 }
 }
}
