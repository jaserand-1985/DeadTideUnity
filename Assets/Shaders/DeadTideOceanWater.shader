Shader "DeadTide/OceanWater"
{
    Properties
    {
        _DeepColor("Deep Water Color", Color) = (0.04, 0.19, 0.38, 1)
        _ShallowColor("Sunlit Water Color", Color) = (0.12, 0.48, 0.68, 1)
        _SkyColor("Sky Reflection Color", Color) = (0.58, 0.80, 1.0, 1)
        _SunColor("Sun Glint Color", Color) = (2.8, 2.5, 2.0, 1)
        _SunDir("Sun Direction", Vector) = (-0.35, 0.52, 0.78, 0)
        _WaveScale("Wave Scale", Float) = 0.085
        _WaveSpeed("Wave Speed", Float) = 0.55
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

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
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _SkyColor;
                float4 _SunColor;
                float4 _SunDir;
                float _WaveScale;
                float _WaveSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 41.3);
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

            float WaveHeight(float2 xz)
            {
                float t = _Time.y * _WaveSpeed;
                float h = Noise2D(xz * _WaveScale + float2(t * 0.8, t * 0.5)) * 0.65;
                h += Noise2D(xz * (_WaveScale * 2.3) + float2(-t * 1.1, t * 0.9)) * 0.35;
                return h;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 xz = input.positionWS.xz;
                float eps = 0.45;
                float h0 = WaveHeight(xz);
                float hx = WaveHeight(xz + float2(eps, 0));
                float hz = WaveHeight(xz + float2(0, eps));
                float3 nWS = normalize(float3((h0 - hx) * 1.85, 1.0, (h0 - hz) * 1.85));

                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float fresnel = pow(1.0 - saturate(dot(nWS, viewDir)), 3.2);

                half3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, h0 * 0.85);
                waterCol = lerp(waterCol, _SkyColor.rgb, saturate(0.18 + fresnel * 0.82));

                // Sparkling sun glints on wave crests
                float3 sunDir = normalize(_SunDir.xyz);
                float3 halfVec = normalize(sunDir + viewDir);
                float spec = pow(saturate(dot(nWS, halfVec)), 120.0) * 1.65;
                float crest = smoothstep(0.76, 0.96, h0) * 0.14;

                half3 col = waterCol + _SunColor.rgb * spec + crest;
                col = MixFog(col, input.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
