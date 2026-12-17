Shader "DeadTide/SkyscraperFacade"
{
    Properties
    {
        _BaseColor("Concrete Mullion Color", Color) = (0.64, 0.69, 0.78, 1)
        _GlassColor("Curtain Glass Color", Color) = (0.20, 0.36, 0.56, 1)
        _SkyReflectColor("Sky Reflection Tint", Color) = (0.58, 0.80, 1.0, 1)
        _WarmWindowColor("Warm Window HDR", Color) = (2.1, 1.55, 0.82, 1)
        _CoolWindowColor("Cool Office HDR", Color) = (0.85, 1.65, 2.2, 1)
        _NightFactor("Lit Window Intensity", Range(0, 1)) = 0.22
        _FloorHeight("Story Height (m)", Float) = 3.8
        _BayWidth("Window Bay Width (m)", Float) = 2.6
        _Smoothness("Glass Smoothness", Range(0, 1)) = 0.88
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _GlassColor;
            float4 _SkyReflectColor;
            float4 _WarmWindowColor;
            float4 _CoolWindowColor;
            float _NightFactor;
            float _FloorHeight;
            float _BayWidth;
            float _Smoothness;
        CBUFFER_END

        float Hash21(float2 p)
        {
            p = frac(p * float2(234.34, 435.345));
            p += dot(p, p + 34.23);
            return frac(p.x * p.y);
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
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 nWS = normalize(input.normalWS);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Project facade onto vertical wall axes or rooftop
                float isRoof = step(0.75, abs(nWS.y));
                float uAxis = abs(nWS.x) > 0.5 ? input.positionWS.z : input.positionWS.x;
                float vAxis = input.positionWS.y;

                float colCoord = uAxis / max(0.5, _BayWidth);
                float rowCoord = vAxis / max(0.5, _FloorHeight);
                float2 cell = floor(float2(colCoord, rowCoord));
                float2 cellUV = frac(float2(colCoord, rowCoord));

                // Horizontal floor spandrels & vertical curtain-wall mullions
                float mullionX = step(cellUV.x, 0.14) + step(0.86, cellUV.x);
                float spandrelY = step(cellUV.y, 0.24);
                float isFrame = saturate(max(mullionX, spandrelY));
                float isWindow = (1.0 - isFrame) * (1.0 - isRoof);

                float rnd = Hash21(cell + floor(input.positionWS.xz * 0.08));
                float litMask = step(lerp(0.82, 0.28, _NightFactor), rnd);
                half3 windowEmissive = lerp(_CoolWindowColor.rgb, _WarmWindowColor.rgb, step(0.45, frac(rnd * 7.3))) * litMask * isWindow * (0.25 + _NightFactor * 1.15);

                float fresnel = pow(1.0 - saturate(dot(nWS, viewDir)), 3.0);
                half3 glassAlbedo = lerp(_GlassColor.rgb, _SkyReflectColor.rgb, 0.25 + 0.55 * fresnel);
                half3 albedo = isRoof > 0.5 ? _BaseColor.rgb * 0.65 : lerp(glassAlbedo, _BaseColor.rgb, isFrame);

                // Slight vertical architectural shading gradient
                albedo *= saturate(0.78 + saturate(input.positionWS.y * 0.012) * 0.32);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = viewDir;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = lerp(0.55, 0.15, isFrame);
                surfaceData.smoothness = lerp(_Smoothness, 0.28, isFrame);
                surfaceData.occlusion = lerp(1.0, 0.85, isFrame);
                surfaceData.emission = windowEmissive + _SkyReflectColor.rgb * fresnel * isWindow * 0.28;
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
