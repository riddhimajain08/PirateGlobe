// Port of the prototype's ocean shader: animated noise waves, fresnel sky reflection,
// sun glint, foam on crests, muted colour grade and distance haze.
// Globals (_PG_*) are set every frame by SkyWeather.cs.
Shader "PirateGlobe/GlobeOcean"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.0588, 0.3529, 0.5490, 1)
        _Shallow ("Shallow", Color) = (0.1843, 0.6078, 0.7686, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Deep;
            half4 _Shallow;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float _PG_Time;
            float3 _PG_SunDir;
            float3 _PG_Haze;
            float3 _PG_Zen;
            float _PG_DayLight; // 1 = full day, ~0.15 = night (set by SkyWeather)

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nOS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(i.positionOS.xyz);
                o.nOS = normalize(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                return o;
            }

            float hash3(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(hash3(i), hash3(i + float3(1, 0, 0)), f.x),
                         lerp(hash3(i + float3(0, 1, 0)), hash3(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(hash3(i + float3(0, 0, 1)), hash3(i + float3(1, 0, 1)), f.x),
                         lerp(hash3(i + float3(0, 1, 1)), hash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float ht(float3 p)
            {
                float t = _PG_Time;
                return vnoise(p * 0.35 + float3(t * 0.6, 0, t * 0.4))
                     + 0.5 * vnoise(p * 0.95 + float3(-t * 0.9, t * 0.5, 0))
                     + 0.25 * vnoise(p * 2.2 + float3(t * 1.2, t, t * 0.8));
            }

            // The prototype did its colour maths in gamma space; do the same so it looks alike.
            float3 ToGamma(float3 c) { return pow(max(c, 0.0), 1.0 / 2.2); }
            float3 ToLinear(float3 c) { return pow(max(c, 0.0), 2.2); }

            half4 frag(Varyings i) : SV_Target
            {
                float3 hazeG = ToGamma(_PG_Haze), zenG = ToGamma(_PG_Zen);
                float3 deepG = ToGamma(_Deep.rgb), shallowG = ToGamma(_Shallow.rgb);
                float3 n = normalize(i.nOS);
                float3 v = _WorldSpaceCameraPos - i.posWS;
                float dist = length(v);
                v /= dist;

                // wave normal from the noise gradient, fading out with distance
                float k = 0.55 * (1.0 - smoothstep(30.0, 250.0, dist));
                float e = 0.12;
                float h0 = ht(i.posWS);
                float3 g = float3(ht(i.posWS + float3(e, 0, 0)) - h0,
                                  ht(i.posWS + float3(0, e, 0)) - h0,
                                  ht(i.posWS + float3(0, 0, e)) - h0) / e;
                float3 n2 = normalize(n - k * (g - dot(g, n) * n));

                float c = max(dot(v, n2), 0.0);
                float F = 0.04 + 0.96 * pow(abs(1.0 - c), 5.0);
                float3 r = reflect(-v, n2);
                float3 sky = lerp(hazeG, zenG, pow(saturate(dot(r, n)), 0.55));
                float d = max(dot(n2, _PG_SunDir), 0.0);
                float3 body = lerp(deepG, shallowG, 0.2 + 0.8 * d);

                // foam caps on wave crests
                float foam = smoothstep(0.62, 0.85, h0);
                body = lerp(body, float3(0.85, 0.92, 0.95), foam * 0.45);
                body *= lerp(0.15, 1.0, saturate(_PG_DayLight)); // darker water at night and in storms

                // sun glint
                float spec = pow(max(dot(r, _PG_SunDir), 0.0), 220.0) * 2.2;
                float3 col = lerp(body, sky, F) + float3(1.0, 0.9, 0.75) * spec;

                // muted colour grade + distance haze
                float lum = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(col, lum.xxx, 0.15);
                col = lerp(col, hazeG * float3(0.9, 0.93, 1.0), smoothstep(50.0, 450.0, dist) * 0.55);
                return half4(ToLinear(col), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex dvert
            #pragma fragment dfrag
            float4 dvert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half dfrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
