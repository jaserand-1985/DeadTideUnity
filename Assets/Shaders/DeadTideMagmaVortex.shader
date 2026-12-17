Shader "DeadTide/MagmaVortex"
{
    Properties
    {
        _CoreColor("Inner Plasma HDR", Color) = (4.5, 2.8, 0.85, 1)
        _FlameColor("Outer Lava HDR", Color) = (3.2, 0.55, 0.08, 1)
        _Speed("Swirl Speed", Float) = 1.6
        _Intensity("Eruption Intensity", Range(0, 2)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+1" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _CoreColor;
                float4 _FlameColor;
                float _Speed;
                float _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vpi.positionCS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float t = _Time.y * _Speed;
                float2 swirlA = float2(uv.x * 6.0 + t * 0.65, uv.y * 3.0 - t * 1.45);
                float2 swirlB = float2(uv.x * 11.0 - t * 0.9, uv.y * 6.0 - t * 2.1);
                float n = abs(Noise2D(swirlA) * 2.0 - 1.0) * 0.6 + abs(Noise2D(swirlB) * 2.0 - 1.0) * 0.4;
                float streaks = saturate(1.0 - n * 1.35);

                // Soft vertical fade: intense molten base fading cleanly into embers above
                float baseMask = smoothstep(0.0, 0.14, uv.y) * pow(1.0 - saturate(uv.y), 1.35);
                float plasma = saturate(streaks * 0.85 + 0.35 * (1.0 - uv.y)) * baseMask;

                half3 col = lerp(_FlameColor.rgb, _CoreColor.rgb, smoothstep(0.35, 0.92, plasma)) * _Intensity;
                col = MixFog(col, input.fogFactor);
                return half4(col, saturate(plasma * 0.92));
            }
            ENDHLSL
        }
    }
}
