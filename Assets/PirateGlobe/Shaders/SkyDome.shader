// Sky gradient anchored to the true horizon of the globe. The dome follows the camera.
Shader "PirateGlobe/SkyDome"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "RenderPipeline"="UniversalPipeline" "PreviewType"="Skybox" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float3 _PG_SkyUp;
            float _PG_SkyHz;
            float3 _PG_Haze;
            float3 _PG_Zen;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.dir = i.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = saturate((dot(normalize(i.dir), _PG_SkyUp) - _PG_SkyHz) / (1.0 - _PG_SkyHz));
                // blend in gamma space like the prototype
                float3 h = pow(max(_PG_Haze, 0.0), 1.0 / 2.2), z = pow(max(_PG_Zen, 0.0), 1.0 / 2.2);
                return half4(pow(lerp(h, z, pow(t, 0.6)), 2.2), 1);
            }
            ENDHLSL
        }
    }
}
