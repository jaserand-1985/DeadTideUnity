Shader "DeadTide/AtmosphericSky"
{
    Properties
    {
        _SkyTop("Zenith Color", Color) = (0.12, 0.30, 0.58, 1)
        _SkyMid("Mid Sky Color", Color) = (0.36, 0.62, 0.91, 1)
        _SkyHorizon("Horizon Color", Color) = (0.84, 0.92, 1.0, 1)
        _SunDir("Sun Direction", Vector) = (-0.35, 0.52, 0.78, 0)
        _SunColor("Sun Glow HDR", Color) = (2.6, 2.2, 1.7, 1)
        _Lightning("Lightning Flash", Range(0, 3)) = 0
        _CloudDensity("Cloud Density", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" }
        Cull Front
        ZWrite Off

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SkyTop;
                float4 _SkyMid;
                float4 _SkyHorizon;
                float4 _SunDir;
                float4 _SunColor;
                float _Lightning;
                float _CloudDensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dirOS : TEXCOORD0; };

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
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += Noise2(p) * a;
                    p = p * 2.03 + 3.1;
                    a *= 0.5;
                }
                return v;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dirOS = normalize(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dirOS);
                float h = saturate(d.y);

                half3 sky = lerp(_SkyHorizon.rgb, _SkyMid.rgb, smoothstep(0.0, 0.28, h));
                sky = lerp(sky, _SkyTop.rgb, smoothstep(0.24, 0.85, h));

                float3 sunDir = normalize(_SunDir.xyz);
                float sunDot = saturate(dot(d, sunDir));
                float sunDisc = smoothstep(0.996, 0.9992, sunDot);
                float sunHalo = pow(sunDot, 12.0) * 0.45 + pow(sunDot, 64.0) * 0.9;
                sky += _SunColor.rgb * (sunDisc * 2.4 + sunHalo);

                if (d.y > 0.02)
                {
                    float2 cloudUV = d.xz / (d.y + 0.18) * 1.6 + float2(_Time.y * 0.015, _Time.y * 0.008);
                    float c = Fbm(cloudUV);
                    float cloudMask = smoothstep(1.0 - _CloudDensity * 0.68, 0.92, c) * smoothstep(0.02, 0.25, d.y);
                    half3 cloudLit = lerp(_SkyMid.rgb * 0.9, _SunColor.rgb * 0.75 + _SkyHorizon.rgb * 0.45, pow(sunDot, 3.0));
                    sky = lerp(sky, cloudLit, cloudMask * 0.65);
                }

                sky += half3(0.65, 0.78, 1.0) * _Lightning;
                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
