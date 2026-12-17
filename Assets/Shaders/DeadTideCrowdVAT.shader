Shader "DeadTide/CrowdVAT"
{
    Properties
    {
        _BaseMap("Albedo Texture", 2D) = "white" {}
        _BumpMap("Normal Map", 2D) = "bump" {}
        _VatPosTex("VAT Position Texture", 2D) = "black" {}
        _VatNormTex("VAT Normal Texture", 2D) = "bump" {}
        _HasBaseMap("Has Base Map", Float) = 0
        _HasNormalMap("Has Normal Map", Float) = 0
        _HasVat("Has VAT", Float) = 1
        _VatDims("VAT Width, Rows, TotalHeight, InvWidth", Vector) = (1856, 4, 380, 0.00053879)
        _AnimParams("FrameA, FrameB, Frac, Unused", Vector) = (0, 0, 0, 0)
        _BlendParams("PrevFrameA, PrevFrameB, PrevFrac, Weight", Vector) = (0, 0, 0, 0)
        _FxParams("ActivePart, HitFlashOrChar, SeveredMask, GoreAmount", Vector) = (1, 0, 0, 0)
        _TintColor("Instance Tint", Color) = (0.18, 0.45, 0.92, 1)
        _RimColor("Sky Rim Color", Color) = (0.45, 0.62, 0.95, 1)
        _RimStrength("Sky Rim Strength", Range(0, 2)) = 0.85
        _SubsurfaceColor("Subsurface Scatter", Color) = (0.75, 0.25, 0.18, 1)
        _GoreEnabled("Gore Enabled", Float) = 1
        _FreezeAmount("Freeze Amount", Range(0, 1)) = 0
        _Smoothness("Base Smoothness", Range(0, 1)) = 0.35
        _TintStrength("Textured Uniform Tint Strength", Range(0, 1)) = 0
        _TintUvHalf("Restrict Tint to UV.x < 0.5", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
        TEXTURE2D(_VatPosTex);    SAMPLER(sampler_VatPosTex);
        TEXTURE2D(_VatNormTex);   SAMPLER(sampler_VatNormTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _VatDims;
            float4 _RimColor;
            float4 _SubsurfaceColor;
            float _HasBaseMap;
            float _HasNormalMap;
            float _HasVat;
            float _RimStrength;
            float _GoreEnabled;
            float _FreezeAmount;
            float _Smoothness;
            float _TintStrength;
            float _TintUvHalf;
        CBUFFER_END

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _AnimParams)
            UNITY_DEFINE_INSTANCED_PROP(float4, _BlendParams)
            UNITY_DEFINE_INSTANCED_PROP(float4, _FxParams)
            UNITY_DEFINE_INSTANCED_PROP(float4, _TintColor)
        UNITY_INSTANCING_BUFFER_END(Props)

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
            float4 meta       : TEXCOORD1; // x: partId, y: groupId, z: tintWeight, w: vertexIndex
            float4 color      : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        void SampleVatFrame(float vIdx, float frame, out float3 pos, out float3 norm)
        {
            uint iv = (uint)(vIdx + 0.5);
            uint iw = max(1u, (uint)(_VatDims.x + 0.5));
            uint irows = max(1u, (uint)(_VatDims.y + 0.5));
            uint ifr = (uint)(frame + 0.5);
            uint col = iv % iw;
            uint rowInFrame = iv / iw;
            uint yPix = ifr * irows + rowInFrame;
            float2 uvVat = float2(((float)col + 0.5) / max(1.0, _VatDims.x), ((float)yPix + 0.5) / max(1.0, _VatDims.z));
            pos = SAMPLE_TEXTURE2D_LOD(_VatPosTex, sampler_VatPosTex, uvVat, 0).xyz;
            norm = normalize(SAMPLE_TEXTURE2D_LOD(_VatNormTex, sampler_VatNormTex, uvVat, 0).xyz * 2.0 - 1.0);
        }

        void EvaluateVatPose(Attributes input, out float3 posOS, out float3 normOS, out float isGun, out float isCulled)
        {
            float4 anim = UNITY_ACCESS_INSTANCED_PROP(Props, _AnimParams);
            float4 blend = UNITY_ACCESS_INSTANCED_PROP(Props, _BlendParams);
            float4 fx = UNITY_ACCESS_INSTANCED_PROP(Props, _FxParams);

            float partId = input.meta.x;
            float groupId = input.meta.y;
            float vIdx = input.meta.w;

            isGun = partId > 0.5 ? 1.0 : 0.0;
            float activePart = fx.x;
            int severedMask = (int)(fx.z + 0.5);
            int grpBit = 1 << (int)(groupId + 0.5);

            bool wrongGun = (partId > 0.5) && (abs(partId - activePart) > 0.5);
            bool severed = (_GoreEnabled > 0.5) && ((severedMask & grpBit) != 0);
            isCulled = (wrongGun || severed) ? 1.0 : 0.0;

            if (_HasVat > 0.5 && isCulled < 0.5)
            {
                float3 pA, pB, nA, nB;
                SampleVatFrame(vIdx, anim.x, pA, nA);
                SampleVatFrame(vIdx, anim.y, pB, nB);
                posOS = lerp(pA, pB, anim.z);
                normOS = normalize(lerp(nA, nB, anim.z));

                if (blend.w > 0.001)
                {
                    float3 bpA, bpB, bnA, bnB;
                    SampleVatFrame(vIdx, blend.x, bpA, bnA);
                    SampleVatFrame(vIdx, blend.y, bpB, bnB);
                    posOS = lerp(posOS, lerp(bpA, bpB, blend.z), blend.w);
                    normOS = normalize(lerp(normOS, lerp(bnA, bnB, blend.z), blend.w));
                }
            }
            else
            {
                posOS = isCulled > 0.5 ? float3(0, -999, 0) : input.positionOS.xyz;
                normOS = input.normalOS;
            }
        }

        float Hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.zyx + 31.32);
            return frac((p.x + p.y) * p.z);
        }

        float Noise3D(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = Hash31(i + float3(0, 0, 0));
            float n100 = Hash31(i + float3(1, 0, 0));
            float n010 = Hash31(i + float3(0, 1, 0));
            float n110 = Hash31(i + float3(1, 1, 0));
            float n001 = Hash31(i + float3(0, 0, 1));
            float n101 = Hash31(i + float3(1, 0, 1));
            float n011 = Hash31(i + float3(0, 1, 1));
            float n111 = Hash31(i + float3(1, 1, 1));
            float nx00 = lerp(n000, n100, f.x);
            float nx10 = lerp(n010, n110, f.x);
            float nx01 = lerp(n001, n101, f.x);
            float nx11 = lerp(n011, n111, f.x);
            return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 tangentWS   : TEXCOORD3;
                float4 color       : COLOR;
                float3 restPos     : TEXCOORD4;
                float4 fxPacked    : TEXCOORD5; // x: isGun, y: hitOrChar, z: goreAmt, w: groupId
                float  fogFactor   : TEXCOORD6;
                float3 tintRgb     : TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posOS, normOS;
                float isGun, isCulled;
                EvaluateVatPose(input, posOS, normOS, isGun, isCulled);

                VertexPositionInputs vpi = GetVertexPositionInputs(posOS);
                VertexNormalInputs vni = GetVertexNormalInputs(normOS, input.tangentOS);

                float4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _TintColor);
                float4 fx = UNITY_ACCESS_INSTANCED_PROP(Props, _FxParams);

                output.positionCS = isCulled > 0.5 ? float4(0, 0, -2, 1) : vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.normalWS = vni.normalWS;
                output.tangentWS = float4(vni.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = float4(lerp(input.color.rgb, tint.rgb, input.meta.z), 1.0);
                output.restPos = input.positionOS.xyz;
                output.fxPacked = float4(isGun, fx.y, fx.w, input.meta.y);
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                output.tintRgb = tint.rgb;
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 nWS = normalize(input.normalWS * (facing >= 0 ? 1.0 : -1.0));
                float isGun = input.fxPacked.x;
                float hitOrChar = input.fxPacked.y;
                float goreAmt = input.fxPacked.z * _GoreEnabled;

                half3 albedo = input.color.rgb;
                if (_HasBaseMap > 0.5 && isGun < 0.5)
                {
                    albedo *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                    if (_TintStrength > 0.001)
                    {
                        float uvMask = (_TintUvHalf > 0.5) ? step(input.uv.x, 0.5) : 1.0;
                        float lum = dot(albedo, half3(0.299, 0.587, 0.114));
                        albedo = lerp(albedo, input.tintRgb * (0.45 + lum * 1.15), _TintStrength * uvMask);
                    }
                }

                // Backface interior gore when limb is severed
                float bloodMask = 0.0;
                if (facing < 0 && _GoreEnabled > 0.5)
                {
                    albedo = half3(0.32, 0.015, 0.012);
                    bloodMask = 1.0;
                }
                else if (goreAmt > 0.01)
                {
                    float bn = Noise3D(input.restPos * 9.0) * 0.62 + Noise3D(input.restPos * 27.0 + 4.0) * 0.38;
                    bloodMask = smoothstep(1.02 - goreAmt * 0.62, 1.08 - goreAmt * 0.62, bn);
                    albedo = lerp(albedo, half3(0.14, 0.008, 0.006), bloodMask * 0.92);
                }

                // Hit flash / char / freeze tint
                if (hitOrChar >= 0.0)
                {
                    albedo = lerp(albedo, half3(1.0, 0.85, 0.78), saturate(hitOrChar));
                }
                else
                {
                    albedo = lerp(albedo, half3(0.045, 0.038, 0.032), saturate(-hitOrChar));
                }
                albedo = lerp(albedo, half3(0.55, 0.88, 1.0), _FreezeAmount * 0.45);

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                if (_HasNormalMap > 0.5 && isGun < 0.5)
                {
                    float3 bitangent = cross(nWS, input.tangentWS.xyz) * input.tangentWS.w;
                    float3 tNorm = normalize(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv).xyz * 2.0 - 1.0);
                    nWS = normalize(mul(tNorm, float3x3(input.tangentWS.xyz, bitangent, nWS)));
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = isGun > 0.5 ? 0.55 : 0.08;
                surfaceData.smoothness = lerp(lerp(_Smoothness, 0.62, isGun), 0.85, bloodMask);
                surfaceData.occlusion = 1.0;
                surfaceData.alpha = 1.0;

                float rim = pow(1.0 - saturate(dot(nWS, viewDirWS)), 3.0);
                float upMask = nWS.y * 0.5 + 0.5;
                half3 rimGlow = _RimColor.rgb * rim * (0.35 + 0.65 * upMask) * _RimStrength;
                half3 sss = _SubsurfaceColor.rgb * saturate(1.0 - isGun) * 0.08 * (_GoreEnabled > 0.5 ? 1.0 : 0.4);
                half3 freezeGlow = half3(0.25, 0.72, 1.0) * rim * _FreezeAmount;
                surfaceData.emission = rimGlow + sss + freezeGlow;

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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVert(Attributes input)
            {
                ShadowVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 posOS, normOS;
                float isGun, isCulled;
                EvaluateVatPose(input, posOS, normOS, isGun, isCulled);

                float3 posWS = TransformObjectToWorld(posOS);
                float3 normWS = TransformObjectToWorldNormal(normOS);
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

                output.positionCS = isCulled > 0.5 ? float4(0, 0, -2, 1) : posCS;
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #pragma multi_compile_instancing

            struct DepthNormVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthNormVaryings DepthNormVert(Attributes input)
            {
                DepthNormVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 posOS, normOS;
                float isGun, isCulled;
                EvaluateVatPose(input, posOS, normOS, isGun, isCulled);
                VertexPositionInputs vpi = GetVertexPositionInputs(posOS);
                output.positionCS = isCulled > 0.5 ? float4(0, 0, -2, 1) : vpi.positionCS;
                output.normalWS = TransformObjectToWorldNormal(normOS);
                return output;
            }

            half4 DepthNormFrag(DepthNormVaryings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), _Smoothness);
            }
            ENDHLSL
        }
    }
}
