Shader "DeadTide/VfxFireSmoke"
{
    Properties
    {
        _FireHot("Fire Core HDR", Color) = (3.8, 2.4, 0.95, 1)
        _FireMid("Fire Mid HDR", Color) = (2.6, 0.65, 0.12, 1)
        _SmokeColor("Lit Smoke Color", Color) = (0.28, 0.30, 0.35, 1)
        _IsFire("Is Fire (1=Fire 0=Smoke)", Range(0, 1)) = 1
        _Age("Normalized Age", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FireHot;
                float4 _FireMid;
                float4 _SmokeColor;
                float _IsFire;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _Age)
            UNITY_INSTANCING_BUFFER_END(Props)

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
                float4 color      : COLOR;
                float  age        : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123); }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vpi.positionCS;
                output.uv = input.uv;
                output.color = input.color;
                output.age = UNITY_ACCESS_INSTANCED_PROP(Props, _Age);
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float2 centered = input.uv * 2.0 - 1.0;
                float dist = length(centered);
                float age = saturate(input.age);

                float n = Noise(input.uv * 4.2 + age * 2.5) * 0.65 + Noise(input.uv * 9.0 - age * 4.0) * 0.35;
                float shape = smoothstep(1.0, 0.2, dist + n * 0.35);
                float erode = smoothstep(age * 0.85, age * 0.85 + 0.25, n * shape);

                // Six-way-inspired top/sun hemisphere shading for volumetric smoke depth
                float topShade = saturate(0.55 + centered.y * 0.45);
                Light mainLight = GetMainLight();
                float lightAlign = saturate(dot(normalize(float3(centered.x, centered.y, 0.5)), mainLight.direction) * 0.5 + 0.5);

                half3 smoke = _SmokeColor.rgb * input.color.rgb * (0.45 + 0.55 * topShade) * (0.65 + 0.5 * lightAlign);
                half3 fire = lerp(_FireHot.rgb, _FireMid.rgb, saturate(age * 1.4 + dist * 0.5));
                half3 col = lerp(smoke, fire, _IsFire * (1.0 - age * 0.65));

                float alpha = saturate(shape * erode * input.color.a * (1.0 - age * age));
                col = MixFog(col, input.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
