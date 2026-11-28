Shader "LineFour/District surfaces"
{
 Properties { _MainTex("Original atlas",2D)="white"{} }
 SubShader {
 Tags { "RenderType"="Opaque" }
 CGPROGRAM
 #pragma surface surf Standard fullforwardshadows
 #pragma target 3.0
 sampler2D _MainTex;
 struct Input {float2 uv_MainTex;float3 worldPos;float4 color:COLOR;};
 void surf(Input IN,inout SurfaceOutputStandard o){
  float3 atlas=tex2D(_MainTex,IN.uv_MainTex).rgb;
  float grain=frac(sin(dot(floor(IN.worldPos.xz*18),float2(12.9898,78.233)))*43758.5453);
  grain=lerp(.5,grain,saturate(1-length(fwidth(IN.worldPos))*12));
  float3 floorColor=IN.color.r>.625?float3(.37,.36,.32):IN.color.r>.375?float3(.13,.14,.14):float3(.31,.32,.31);
  o.Albedo=IN.color.r>.125?floorColor*(.94+grain*.12):atlas;
  o.Smoothness=.12;
 }
 ENDCG
 }
 Fallback "Standard"
}
