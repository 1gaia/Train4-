Shader "LineFour/Route surface metres"
{
 Properties { _Color("Albedo",Color)=(.3,.3,.3,1) _Scale("Grain per metre",Float)=12 _Variation("Variation",Range(0,1))=.2 _Glossiness("Smoothness",Range(0,1))=.12 _Metallic("Metallic",Range(0,1))=0 }
 SubShader {
 Tags { "RenderType"="Opaque" }
 CGPROGRAM
 #pragma surface surf Standard fullforwardshadows
 #pragma target 3.0
 #include "UnityCG.cginc"
 struct Input { float3 worldPos; };
 fixed4 _Color;float _Scale,_Variation,_Glossiness,_Metallic;
 float hash(float3 p){p=frac(p*.1031);p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
 float noise(float3 p){float3 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),f.x),lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),f.x),f.y),lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),f.x),lerp(hash(i+float3(0,1,1)),hash(i+1),f.x),f.y),f.z);}
 void surf(Input IN,inout SurfaceOutputStandard o){
  float3 p=IN.worldPos;
  float filter=saturate(1-length(fwidth(p))*_Scale*.55);
  float detail=lerp(.5,noise(p*_Scale),filter);
  float broad=noise(p*.23);
  o.Albedo=_Color.rgb*(1+_Variation*((detail-.5)*1.5+(broad-.5)*.5));
  o.Smoothness=_Glossiness;o.Metallic=_Metallic;o.Occlusion=1;
 }
 ENDCG
 }
 Fallback "Standard"
}
