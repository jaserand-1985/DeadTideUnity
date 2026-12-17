Shader "DeadTide/MoltenBoss"
{
    Properties
    {
        _BaseColor("Charred Basalt Color", Color) = (0.14, 0.11, 0.12, 1)
        _MagmaCoreColor("Magma Core HDR", Color) = (4.2, 1.45, 0.18, 1)
        _MagmaEdgeColor("Magma Edge HDR", Color) = (2.4, 0.35, 0.05, 1)
        _Scale("Crackle Scale", Float) = 2.8
        _FlowSpeed("Flow Speed", Float) = 0.75
        _Enrage("Enrage Glow", Range(0, 1)) = 0
        _HitFlash("Hit Flash", Range(0, 1)) = 0
        _FreezeAmount("Freeze Amount", Range(0, 1)) = 0
        _Smoothness("Rock Smoothness", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _MagmaCoreColor;
            float4 _MagmaEdgeColor;
            float _Scale;
            float _FlowSpeed;
            float _Enrage;
            float _HitFlash;
            float _FreezeAmount;
            float _Smoothness;
        CBUFFER_END

        float Hash3(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float ValueNoise(float3 x)
        {
            float3 i = floor(x);
            float3 f = frac(x);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(
                lerp(lerp(Hash3(i + float3(0,0,0)), Hash3(i + float3(1,0,0)), f.x),
                     lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x),
                     lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        float RidgedFbm(float3 p)
        {
            float sum = 0.0;
            float amp = 0.55;
            for (int k = 0; k < 3; k++)
            {
                float n = abs(ValueNoise(p) * 2.0 - 1.0);
                sum += (1.0 - n) * amp;
                p = p * 2.07 + 1.3;
                amp *= 0.5;
            }
            return sum;
        }
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 localPos   : TEXCOORD2;
                float4 color      : COLOR;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.localPos = input.positionOS.xyz;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 nWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 flowP = input.localPos * _Scale + float3(0, -_Time.y * _FlowSpeed, 0);
                float crack = RidgedFbm(flowP);
                float fissure = smoothstep(0.66 - _Enrage * 0.14, 0.92, crack);
                float spineMask = saturate(input.color.r * 1.4 - input.color.b);

                half3 basalt = lerp(_BaseColor.rgb, half3(0.45, 0.85, 1.0), _FreezeAmount * 0.55);
                basalt = lerp(basalt, half3(1, 0.85, 0.78), _HitFlash);

                half3 magma = lerp(_MagmaEdgeColor.rgb, _MagmaCoreColor.rgb, saturate(fissure + spineMask));
                magma *= (1.0 + _Enrage * 0.8) * (1.0 - _FreezeAmount * 0.75);
                float rim = pow(1.0 - saturate(dot(nWS, viewDirWS)), 2.5);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = basalt;
                surfaceData.metallic = 0.18;
                surfaceData.smoothness = lerp(_Smoothness, 0.78, _FreezeAmount);
                surfaceData.occlusion = 1.0;
                surfaceData.emission = magma * max(fissure, spineMask) + _MagmaEdgeColor.rgb * rim * 0.45;
                surfaceData.alpha = 1.0;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, input.fogFactor);
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex SV
            #pragma fragment SF
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; };
            V SV(A a)
            {
                V v;
                float3 posWS = TransformObjectToWorld(a.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(a.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                v.positionCS = posCS;
                return v;
            }
            half4 SF(V v) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex DNV
            #pragma fragment DNF
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V DNV(A a) { V v; v.positionCS = TransformObjectToHClip(a.positionOS.xyz); v.normalWS = TransformObjectToWorldNormal(a.normalOS); return v; }
            half4 DNF(V v) : SV_Target { return half4(NormalizeNormalPerPixel(v.normalWS), _Smoothness); }
            ENDHLSL
        }
    }
}
