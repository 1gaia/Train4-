Shader "LineFour/Station architectural surface"
{
    Properties
    {
        _MainTex ("Surface (UV in metres)", 2D) = "white" {}
        _Color ("Colour", Color) = (1,1,1,1)
        [Enum(Grain,0,Tile,1,Brick,2,MetalSeam,3)] _Pattern ("Surface pattern", Float) = 0
        _TileSize ("Tile size (metres)", Float) = 0.6
        _Scale ("Grain frequency per metre", Float) = 20
        _Variation ("Colour variation", Range(0,1)) = 0.15
        _Glossiness ("Smoothness", Range(0,1)) = 0.2
        _Metallic ("Metallic", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        float _Pattern, _TileSize, _Scale, _Variation;
        half _Glossiness, _Metallic;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
        };

        float Hash3(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float Noise2(float2 p)
        {
            float2 cell = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = Hash3(float3(cell, 0));
            float b = Hash3(float3(cell + float2(1,0), 0));
            float c = Hash3(float3(cell + float2(0,1), 0));
            float d = Hash3(float3(cell + float2(1,1), 0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float Noise3(float3 p)
        {
            float3 cell = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = lerp(Hash3(cell), Hash3(cell + float3(1,0,0)), f.x);
            float b = lerp(Hash3(cell + float3(0,1,0)), Hash3(cell + float3(1,1,0)), f.x);
            float c = lerp(Hash3(cell + float3(0,0,1)), Hash3(cell + float3(1,0,1)), f.x);
            float d = lerp(Hash3(cell + float3(0,1,1)), Hash3(cell + float3(1,1,1)), f.x);
            return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
        }

        // Integral of a periodic pulse. Integrating over the fwidth footprint
        // preserves a 3 mm joint's coverage even when it becomes subpixel.
        float PulseIntegral(float position, float spacing, float width)
        {
            float cell = (position + width * 0.5) / spacing;
            return floor(cell) * width + min(frac(cell) * spacing, width);
        }

        float Joint(float coordinate, float spacing, float width, float footprint)
        {
            spacing = max(spacing, 0.01);
            width = min(width, spacing * 0.25);
            float filterWidth = max(footprint, 0.00001);
            float phase = (frac(coordinate / spacing + 0.5) - 0.5) * spacing;
            float coverage = (PulseIntegral(phase + filterWidth * 0.5, spacing, width)
                - PulseIntegral(phase - filterWidth * 0.5, spacing, width)) / filterWidth;
            float unresolved = smoothstep(spacing * 0.35, spacing * 1.25, filterWidth);
            return saturate(lerp(coverage, width / spacing, unresolved));
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 metres = IN.uv_MainTex;
            float2 dx = ddx(metres), dy = ddy(metres);
            float2 footprint = max(fwidth(metres), float2(0.00001, 0.00001));
            float pixelMetres = max(length(dx), length(dy));
            float frequency = max(_Scale, 0.01);
            float grainFade = 1.0 - smoothstep(0.25, 0.75, pixelMetres * frequency);
            float grain = (Noise2(metres * frequency) - 0.5) * 2.0 * grainFade;

            // Broad colour changes use world coordinates, so adjacent exported
            // chunks do not restart a low-frequency colour patch at their UV seam.
            float broad = (Noise3(IN.worldPos * 0.12) - 0.5) * 2.0;
            float joint = 0.0;
            float relief = 0.00018;
            float jointDepth = 0.0;
            float jointDarkening = 0.0;

            if (_Pattern > 0.5 && _Pattern < 1.5)
            {
                float size = max(_TileSize, 0.01);
                float x = Joint(metres.x, size, 0.003, footprint.x);
                float y = Joint(metres.y, size, 0.003, footprint.y);
                joint = 1.0 - (1.0 - x) * (1.0 - y);
                relief = 0.00007;
                jointDepth = 0.00035;
                jointDarkening = 0.24;
            }
            else if (_Pattern > 1.5 && _Pattern < 2.5)
            {
                const float brickLength = 0.24;
                const float courseHeight = 0.065;
                float offset = frac(floor(metres.y / courseHeight) * 0.5) * brickLength;
                // Measure derivatives before the alternating row offset: the
                // discontinuous half-brick shift is not part of a pixel's size.
                float x = Joint(metres.x + offset, brickLength, 0.003, footprint.x);
                x = lerp(x, 0.003 / brickLength, smoothstep(0.4, 1.0, footprint.y / courseHeight));
                float y = Joint(metres.y, courseHeight, 0.003, footprint.y);
                joint = 1.0 - (1.0 - x) * (1.0 - y);
                relief = 0.00020;
                jointDepth = 0.00040;
                jointDarkening = 0.16;
            }
            else if (_Pattern > 2.5)
            {
                joint = Joint(metres.x, 0.6, 0.004, footprint.x);
                relief = 0.00004;
                jointDepth = -0.00055;
                jointDarkening = 0.28;
            }

            fixed4 baseColour = tex2D(_MainTex, metres) * _Color;
            float colourChange = broad * saturate(_Variation) * 0.32 + grain * 0.012;
            o.Albedo = saturate(baseColour.rgb * (1.0 + colourChange) * (1.0 - joint * jointDarkening));
            o.Metallic = saturate(_Metallic);
            o.Smoothness = saturate(_Glossiness + grain * 0.018 - joint * 0.055);
            o.Occlusion = 1.0 - joint * 0.025;
            o.Alpha = baseColour.a;

            // Convert the filtered height's screen derivatives to slopes in the
            // metre UV basis. The exporter supplies matching mesh tangents.
            float height = grain * relief - joint * jointDepth;
            float hx = ddx(height), hy = ddy(height);
            float determinant = dx.x * dy.y - dx.y * dy.x;
            float2 slope = 0.0;
            if (abs(determinant) > 1e-12)
                slope = float2(hx * dy.y - hy * dx.y, hy * dx.x - hx * dy.x) / determinant;
            float closeFade = 1.0 - smoothstep(0.003, 0.04, pixelMetres);
            slope = clamp(slope, -0.12, 0.12) * closeFade;
            o.Normal = normalize(float3(-slope, 1.0));
        }
        ENDCG
    }
    FallBack "Standard"
}
