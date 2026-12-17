Shader "DeadTide/HoloGate"
{
    Properties
    {
        _BaseColor("Panel Tint", Color) = (0.14, 0.56, 1.0, 0.54)
        _EdgeColor("Neon Edge HDR", Color) = (0.65, 1.9, 3.4, 1.0)
        _BoostColor("Gold Boost HDR", Color) = (3.4, 2.4, 0.45, 1.0)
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
                float fresnel = pow(1.0 - abs(dot(normalize(input.normalWS), viewDir)), 2.0);

                // Plasma outer frame + corner bevel glow
                float borderX = smoothstep(0.41, 0.492, abs(uv.x - 0.5));
                float borderY = smoothstep(0.37, 0.492, abs(uv.y - 0.5));
                float border = max(borderX, borderY);
                float innerRim = max(smoothstep(0.37, 0.43, abs(uv.x - 0.5)), smoothstep(0.33, 0.39, abs(uv.y - 0.5))) - border;

                // Subtle holo grid + rising energy chevrons + scanline
                float2 grid = abs(frac(uv * float2(10.0, 6.0)) - 0.5);
                float gridLine = 1.0 - smoothstep(0.02, 0.08, min(grid.x, grid.y));
                float chevronPos = frac(uv.y * 3.0 - _Time.y * 1.15 - abs(uv.x - 0.5) * 1.4);
                float chevron = smoothstep(0.18, 0.04, abs(chevronPos - 0.5)) * (1.0 - abs(uv.x - 0.5) * 1.5);
                float scan = 0.88 + 0.12 * sin(uv.y * 95.0 - _Time.y * 9.0);

                // Flip progress bar at bottom & radial impact ripple when shot
                float progBar = (uv.y < 0.10 && uv.x < _Progress) ? 1.0 : 0.0;
                float distC = length((uv - 0.5) * float2(1.4, 1.0));
                float ringMask = smoothstep(0.16, 0.0, abs(distC - (1.0 - _HitPulse) * 0.55));
                float ripple = _HitPulse * (0.45 + 0.85 * ringMask);

                half3 frameCol = lerp(_EdgeColor.rgb, _BoostColor.rgb, _Boosted);
                half3 bodyCol = _BaseColor.rgb * scan * (0.88 + 0.22 * gridLine);
                bodyCol += frameCol * (border * 1.85 + innerRim * 0.45 + fresnel * 0.55 + chevron * 0.38 + ripple + progBar * 1.25);

                half alpha = saturate(_BaseColor.a + border * 0.52 + innerRim * 0.18 + _HitPulse * 0.30 + progBar * 0.42 + chevron * 0.10);
                bodyCol = MixFog(bodyCol, input.fogFactor);
                return half4(bodyCol, alpha);
            }
            ENDHLSL
        }
    }
}
