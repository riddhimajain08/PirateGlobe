// Island ground: the FlatLit look (vertex colours, flat faces, main light + ambient + fog) with
// Poly Haven PBR detail on top. Each face picks ONE of five texture layers (uv.x = 0..4), so the
// low-poly facets stay crisp and only one set of maps is sampled per pixel.
// The texture only modulates the vertex colour (its brightness relative to its own average), so the
// game's palette still decides the colour; _Detail = 0 gives back the plain FlatLit look.
Shader "PirateGlobe/IslandGround"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _Detail ("Texture detail", Range(0, 1)) = .85
        _TexColor ("Texture colour (0 = brightness only)", Range(0, 1)) = .35
        _NormalStrength ("Normal strength", Range(0, 2)) = .8
        _Tiling ("Tiles per metre", Float) = .16
        _FadeDist ("Detail fade distance", Float) = 140
        _D0 ("Jungle albedo", 2D) = "grey" {}
        _D1 ("Rock albedo", 2D) = "grey" {}
        _D2 ("Ash albedo", 2D) = "grey" {}
        _D3 ("Burnt albedo", 2D) = "grey" {}
        _D4 ("Sand albedo", 2D) = "grey" {}
        [Normal] _N0 ("Jungle normal", 2D) = "bump" {}
        [Normal] _N1 ("Rock normal", 2D) = "bump" {}
        [Normal] _N2 ("Ash normal", 2D) = "bump" {}
        [Normal] _N3 ("Burnt normal", 2D) = "bump" {}
        [Normal] _N4 ("Sand normal", 2D) = "bump" {}
        _A0 ("Jungle AO/rough/metal", 2D) = "white" {}
        _A1 ("Rock AO/rough/metal", 2D) = "white" {}
        _A2 ("Ash AO/rough/metal", 2D) = "white" {}
        _A3 ("Burnt AO/rough/metal", 2D) = "white" {}
        _A4 ("Sand AO/rough/metal", 2D) = "white" {}
        _M0 ("Jungle mean (linear rgb, lum)", Vector) = (.5,.5,.5,.5)
        _M1 ("Rock mean", Vector) = (.5,.5,.5,.5)
        _M2 ("Ash mean", Vector) = (.5,.5,.5,.5)
        _M3 ("Burnt mean", Vector) = (.5,.5,.5,.5)
        _M4 ("Sand mean", Vector) = (.5,.5,.5,.5)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_D0); TEXTURE2D(_D1); TEXTURE2D(_D2); TEXTURE2D(_D3); TEXTURE2D(_D4);
        TEXTURE2D(_N0); TEXTURE2D(_N1); TEXTURE2D(_N2); TEXTURE2D(_N3); TEXTURE2D(_N4);
        TEXTURE2D(_A0); TEXTURE2D(_A1); TEXTURE2D(_A2); TEXTURE2D(_A3); TEXTURE2D(_A4);
        SAMPLER(sampler_D0); // one shared sampler (repeat, trilinear) for all 15 maps
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Detail, _TexColor, _NormalStrength;
            float _Tiling, _FadeDist, _Cull;
            float4 _M0, _M1, _M2, _M3, _M4;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half3 _PG_Ambient;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                nointerpolation float layer : TEXCOORD2;
                half4 color : COLOR;
                float fog : TEXCOORD3;
                float dist : TEXCOORD4;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionOS = i.positionOS.xyz;
                o.normalOS = i.normalOS;
                o.layer = i.uv.x;
                o.color = i.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.dist = distance(p.positionWS, GetCameraPositionWS());
                return o;
            }

            void SampleLayer(int l, float2 uv, float2 dx, float2 dy, out half3 alb, out half4 nrm, out half ao, out float4 mean)
            {
                // a face uses one layer, so this branch is the same for every pixel of a face
                if (l == 0)      { alb = SAMPLE_TEXTURE2D_GRAD(_D0, sampler_D0, uv, dx, dy).rgb; nrm = SAMPLE_TEXTURE2D_GRAD(_N0, sampler_D0, uv, dx, dy); ao = SAMPLE_TEXTURE2D_GRAD(_A0, sampler_D0, uv, dx, dy).r; mean = _M0; }
                else if (l == 1) { alb = SAMPLE_TEXTURE2D_GRAD(_D1, sampler_D0, uv, dx, dy).rgb; nrm = SAMPLE_TEXTURE2D_GRAD(_N1, sampler_D0, uv, dx, dy); ao = SAMPLE_TEXTURE2D_GRAD(_A1, sampler_D0, uv, dx, dy).r; mean = _M1; }
                else if (l == 2) { alb = SAMPLE_TEXTURE2D_GRAD(_D2, sampler_D0, uv, dx, dy).rgb; nrm = SAMPLE_TEXTURE2D_GRAD(_N2, sampler_D0, uv, dx, dy); ao = SAMPLE_TEXTURE2D_GRAD(_A2, sampler_D0, uv, dx, dy).r; mean = _M2; }
                else if (l == 3) { alb = SAMPLE_TEXTURE2D_GRAD(_D3, sampler_D0, uv, dx, dy).rgb; nrm = SAMPLE_TEXTURE2D_GRAD(_N3, sampler_D0, uv, dx, dy); ao = SAMPLE_TEXTURE2D_GRAD(_A3, sampler_D0, uv, dx, dy).r; mean = _M3; }
                else             { alb = SAMPLE_TEXTURE2D_GRAD(_D4, sampler_D0, uv, dx, dy).rgb; nrm = SAMPLE_TEXTURE2D_GRAD(_N4, sampler_D0, uv, dx, dy); ao = SAMPLE_TEXTURE2D_GRAD(_A4, sampler_D0, uv, dx, dy).r; mean = _M4; }
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // flat face normal (each triangle has its own vertices, so this is constant per face)
                float3 nO = normalize(i.normalOS);
                nO = IS_FRONT_VFACE(face, nO, -nO); // the cave roof is drawn from both sides
                float3 a = abs(nO);
                // planar projection along the face's main axis: ground from above, cliffs from the side
                float2 uv; float3 T, B;
                if (a.y >= a.x && a.y >= a.z) { uv = i.positionOS.xz; T = float3(1, 0, 0); B = float3(0, 0, 1); }
                else if (a.x >= a.z)          { uv = i.positionOS.zy; T = float3(0, 0, 1); B = float3(0, 1, 0); }
                else                          { uv = i.positionOS.xy; T = float3(1, 0, 0); B = float3(0, 1, 0); }
                uv *= _Tiling;
                float2 dx = ddx(uv), dy = ddy(uv);

                half3 tex; half4 nrmRaw; half ao; float4 mean;
                SampleLayer((int)round(i.layer), uv, dx, dy, tex, nrmRaw, ao, mean);

                // detail fades out with distance, back to the plain low-poly colours
                half k = _Detail * saturate(1 - i.dist / _FadeDist);

                half lum = dot(tex, half3(.2126, .7152, .0722));
                half3 ratio = lerp(lum.xxx / max(mean.w, 1e-3), tex / max(mean.rgb, 1e-3), _TexColor);
                half3 albedo = _BaseColor.rgb * i.color.rgb * lerp(1, ratio, k);

                half3 tn = UnpackNormalScale(nrmRaw, _NormalStrength * k);
                T = normalize(T - nO * dot(T, nO));
                B = normalize(B - nO * dot(B, nO) - T * dot(B, T));
                float3 nPert = normalize(tn.x * T + tn.y * B + tn.z * nO);
                float3 n = TransformObjectToWorldNormal(nPert);

                Light l = GetMainLight();
                half ndl = saturate(dot(n, l.direction));
                half occ = lerp(1, ao, k);
                half3 c = albedo * (_PG_Ambient * occ + l.color * ndl);
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex dvert
            #pragma fragment dfrag
            float4 dvert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half dfrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
