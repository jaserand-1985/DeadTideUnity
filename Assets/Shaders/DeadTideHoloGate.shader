Shader "DeadTide/HoloGate"
{
    Properties
    {
        _BaseColor("Panel Tint", Color) = (0.18, 0.56, 1.0, 0.48)
        _EdgeColor("Neon Edge HDR", Color) = (0.7, 1.8, 3.0, 1.0)
        _BoostColor("Gold Boost HDR", Color) = (3.2, 2.3, 0.45, 1.0)
        _Boosted("Boosted", Range(0, 1)) = 0
        _HitPulse("Hit Ripple", Range(0, 1)) = 0
        _Progress("Flip Progress", Range(0, 1)) = 0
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _EdgeColor;
                float4 _BoostColor;
                float _Boosted;
                float _HitPulse;
                float _Progress;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vpi = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vpi.positionCS;
                output.positionWS = vpi.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float fresnel = pow(1.0 - abs(dot(normalize(input.normalWS), viewDir)), 2.2);

                float border = max(smoothstep(0.42, 0.495, abs(uv.x - 0.5)), smoothstep(0.39, 0.495, abs(uv.y - 0.5)));
                float scan = 0.85 + 0.15 * sin(uv.y * 90.0 - _Time.y * 8.0);
                float progBar = (uv.y < 0.08 && uv.x < _Progress) ? 1.0 : 0.0;

                float distC = length(uv - 0.5);
                float ripple = sin(distC * 32.0 - _Time.y * 14.0) * 0.5 + 0.5;

                half3 frameCol = lerp(_EdgeColor.rgb, _BoostColor.rgb, _Boosted);
                half3 bodyCol = _BaseColor.rgb * scan;
                bodyCol += frameCol * (border * 1.45 + fresnel * 0.45 + _HitPulse * ripple * 0.8 + progBar);

                half alpha = saturate(_BaseColor.a + border * 0.45 + _HitPulse * 0.25 + progBar * 0.4);
                bodyCol = MixFog(bodyCol, input.fogFactor);
                return half4(bodyCol, alpha);
            }
            ENDHLSL
        }
    }
}
