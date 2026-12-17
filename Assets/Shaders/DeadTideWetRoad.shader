Shader "DeadTide/WetRoad"
{
    Properties
    {
        _BaseMap("Color Map", 2D) = "gray" {}
        _BumpMap("Normal Map", 2D) = "bump" {}
        _OrmMap("ORM (R:AO G:Rough B:Metal)", 2D) = "white" {}
        _Tint("Color Tint", Color) = (1, 1, 1, 1)
        _Tiling("World Tiling", Vector) = (0.111, 0.055, 0, 0)
        _Wetness("Road Wetness", Range(0, 1)) = 0.35
        _RainAmount("Rain Ripples", Range(0, 1)) = 0
        _MacroBreakup("Macro Variation", Range(0, 0.5)) = 0.16
        _BaseSmoothness("Max Smoothness", Range(0, 1)) = 0.92
        _ShowLaneLines("Show Highway Lane Markings", Float) = 1
        _RoadHalfWidth("Road Half Width", Float) = 5.7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_OrmMap);  SAMPLER(sampler_OrmMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float4 _Tiling;
            float _Wetness;
            float _RainAmount;
            float _MacroBreakup;
            float _BaseSmoothness;
            float _ShowLaneLines;
            float _RoadHalfWidth;
        CBUFFER_END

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

        float2 RainRippleNormal(float2 worldXZ, float t)
        {
            float2 g = floor(worldXZ * 1.4);
            float2 f = frac(worldXZ * 1.4) - 0.5;
            float rnd = Hash21(g);
            float phase = frac(t * 1.35 + rnd);
            float dist = length(f);
            float ring = sin((dist - phase * 0.45) * 42.0) * exp(-dist * 7.0) * (1.0 - phase);
            float2 dir = dist > 0.001 ? f / dist : float2(0, 0);
            return dir * ring * 0.22;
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vni = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.normalWS = vni.normalWS;
                output.tangentWS = float4(vni.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 worldUV = input.positionWS.xz * _Tiling.xy;
                half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, worldUV).rgb * _Tint.rgb;
                half3 orm = SAMPLE_TEXTURE2D(_OrmMap, sampler_OrmMap, worldUV).rgb;
                float3 tNorm = normalize(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, worldUV).xyz * 2.0 - 1.0);

                // Macro breakup & puddle map
                float macro = Noise2D(input.positionWS.xz * 0.09);
                baseCol *= (1.0 - _MacroBreakup * 0.5 + macro * _MacroBreakup);

                float puddleNoise = Noise2D(input.positionWS.xz * 0.14 + 7.2);
                float puddle = smoothstep(0.68 - _Wetness * 0.42, 0.78 - _Wetness * 0.42, puddleNoise) * saturate(_Wetness * 1.4);

                if (_ShowLaneLines > 0.5)
                {
                    float ax = abs(input.positionWS.x);
                    float hw = max(3.5, _RoadHalfWidth);
                    float fwX = max(0.015, fwidth(ax));

                    // Double yellow centerlines & white outer shoulder lines + dashed lane lines
                    float centerStripes = 1.0 - smoothstep(0.045, 0.045 + fwX, abs(ax - 0.15));
                    float shoulderLine = 1.0 - smoothstep(0.065, 0.065 + fwX, abs(ax - (hw - 0.48)));
                    float dashPattern = step(frac(input.positionWS.z / 7.5), 0.48);
                    float laneDash = (1.0 - smoothstep(0.05, 0.05 + fwX, abs(ax - hw * 0.52))) * dashPattern;

                    // Subtle dark tire wear bands along traffic lanes
                    float wear = exp(-pow((ax - hw * 0.27) * 1.4, 2.0)) + exp(-pow((ax - hw * 0.74) * 1.4, 2.0));
                    baseCol *= (1.0 - saturate(wear) * 0.14);

                    float paintFade = (1.0 - puddle * 0.45) * (0.78 + 0.22 * macro);
                    baseCol = lerp(baseCol, half3(0.95, 0.74, 0.14), centerStripes * 0.92 * paintFade);
                    baseCol = lerp(baseCol, half3(0.88, 0.90, 0.92), saturate(shoulderLine + laneDash) * 0.85 * paintFade);
                }

                // Darken wet asphalt slightly and boost smoothness for Unity 6.7 SSR
                baseCol *= lerp(1.0, 0.58, puddle);
                float smoothness = lerp(1.0 - orm.g, _BaseSmoothness, puddle);

                float3 nWS = normalize(input.normalWS);
                float3 bitangent = cross(nWS, input.tangentWS.xyz) * input.tangentWS.w;
                float3 surfaceNormal = normalize(mul(tNorm, float3x3(input.tangentWS.xyz, bitangent, nWS)));
                surfaceNormal = normalize(lerp(surfaceNormal, nWS, puddle * 0.85));

                if (_RainAmount > 0.01 && puddle > 0.05)
                {
                    float2 rip = RainRippleNormal(input.positionWS.xz, _Time.y) * _RainAmount * puddle;
                    surfaceNormal = normalize(surfaceNormal + float3(rip.x, 0, rip.y));
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = surfaceNormal;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(surfaceNormal);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = baseCol;
                surfaceData.metallic = orm.b * 0.25;
                surfaceData.smoothness = saturate(smoothness);
                surfaceData.occlusion = orm.r;
                surfaceData.alpha = 1.0;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, input.fogFactor);
                return col;
            }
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
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 posWS : TEXCOORD1; };
            V DNV(A a)
            {
                V v;
                VertexPositionInputs vpi = GetVertexPositionInputs(a.positionOS.xyz);
                v.positionCS = vpi.positionCS;
                v.posWS = vpi.positionWS;
                v.normalWS = TransformObjectToWorldNormal(a.normalOS);
                return v;
            }
            half4 DNF(V v) : SV_Target
            {
                float puddleNoise = Noise2D(v.posWS.xz * 0.14 + 7.2);
                float puddle = smoothstep(0.68 - _Wetness * 0.42, 0.78 - _Wetness * 0.42, puddleNoise) * saturate(_Wetness * 1.4);
                return half4(NormalizeNormalPerPixel(v.normalWS), lerp(0.25, _BaseSmoothness, puddle));
            }
            ENDHLSL
        }
    }
}
