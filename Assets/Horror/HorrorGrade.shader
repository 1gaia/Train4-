Shader "LineFour/Signal Zero Grade"
{
    Properties { _MainTex ("Scene", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float3 Highlight(float3 c) { return max(c - .58, 0); }
            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 color = tex2D(_MainTex, i.uv).rgb;
                float2 px = _MainTex_TexelSize.xy * 4;
                float3 bloom = Highlight(tex2D(_MainTex, i.uv + float2(px.x, 0)).rgb);
                bloom += Highlight(tex2D(_MainTex, i.uv - float2(px.x, 0)).rgb);
                bloom += Highlight(tex2D(_MainTex, i.uv + float2(0, px.y)).rgb);
                bloom += Highlight(tex2D(_MainTex, i.uv - float2(0, px.y)).rgb);
                color = color + bloom * .048;
                color = color / (1 + max(color - .5, 0) * .39);
                float2 center = (i.uv - .5) * float2(1.12, 1);
                color *= 1 - .44 * dot(center, center);
                return float4(color, 1);
            }
            ENDCG
        }
    }
}
