Shader "DeadTide/DecalSplatter"
{
    Properties
    {
        _Color("Decal Tint", Color) = (0.36, 0.04, 0.03, 0.9)
        _IsBlood("Is Glossy Blood (1) or Matte Scorch (0)", Range(0, 1)) = 1
        _Spread("Spread Progress", Range(0.2, 1.5)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-1" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _IsBlood;
                float _Spread;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 color      : COLOR;
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.uv = input.uv;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float2 d = input.uv * 2.0 - 1.0;
                float ang = atan2(d.y, d.x);
                float streak = Noise2(float2(ang * 3.5, length(d) * 4.0));
                float r = length(d) / max(0.2, _Spread) + (streak - 0.5) * 0.25 * _IsBlood;
                float mask = smoothstep(0.95, 0.55, r);

                half3 col = _Color.rgb * input.color.rgb;
                if (_IsBlood > 0.5)
                {
                    // Wet glossy specular sheen on fresh blood pools
                    float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    Light mainLight = GetMainLight();
                    float3 halfVec = normalize(mainLight.direction + viewDir);
                    float spec = pow(saturate(dot(float3(0, 1, 0), halfVec)), 48.0) * 0.75;
                    col += mainLight.color * spec * mask;
                }

                half alpha = mask * _Color.a * input.color.a;
                col = MixFog(col, input.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
