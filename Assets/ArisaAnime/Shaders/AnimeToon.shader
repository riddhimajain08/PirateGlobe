Shader "Anime/Character Toon"
{
    Properties
    {
        [Header(Textures)][MainTexture] _BaseMap("Colour", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _LightMap("Light map (shine, shadow, gloss or face, row)", 2D) = "gray" {}
        [NoScaleOffset] _RampMap("Shadow colour ramps (8 day, 8 night)", 2D) = "white" {}
        [KeywordEnum(Cloth, Skin, Hair, Eyes)] _Kind("Kind", Float) = 0
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Cut out", Float) = 0
        _Cutoff("Cut at", Range(0,1)) = .5
        [Header(Shadow bands)] _Shadow1("First shadow, where", Range(0,1)) = .48
        _Shadow1Soft("First shadow, softness", Range(.001,.5)) = .055
        _Shadow1Color("First shadow, colour", Color) = (1,1,1,1)
        _Shadow2("Deep shadow, where", Range(0,1)) = .25
        _Shadow2Soft("Deep shadow, softness", Range(.001,.5)) = .06
        _Shadow2Color("Deep shadow, colour", Color) = (1,1,1,1)
        _RampStrength("Ramp strength", Range(0,1)) = 1
        _PaintedShadow("Painted folds", Range(0,2)) = .8
        _ContactShadow("Contact shadow", Range(0,1)) = .8
        _CastShadow("Shadow maps", Range(0,1)) = 1
        _FaceSoft("Face shadow softness", Range(.001,.3)) = .035
        [Header(Highlight)] _SpecularColor("Colour", Color) = (1,.96,.90,1)
        _SpecularStrength("Strength", Range(0,3)) = .8
        _SpecularSoft("Softness", Range(.001,.5)) = .12
        [Header(Gold)] _MetalDark("Dark bands", Color) = (.52,.34,.36,1)
        _MetalLight("Light bands", Color) = (1,.90,.62,1)
        _MetalStrength("Strength", Range(0,1)) = .9
        [Header(Rim light)][HDR] _RimColor("Colour", Color) = (1,.97,.94,1)
        _RimStrength("Strength", Range(0,3)) = .55
        _RimWidth("Width", Range(0,1)) = .32
        _RimSoft("Softness", Range(.001,.5)) = .06
        _RimShadowSide("On the shadow side", Range(0,1)) = .25
        [Header(Hair ring)] _RingColor("Colour", Color) = (.55,.70,1,1)
        _RingStrength("Strength", Range(0,3)) = .7
        _RingShift("Height", Range(-1,1)) = 0
        _RingView("Slides with view", Range(0,1)) = .12
        [Header(Scene light)] _LightStrength("Sun", Range(0,3)) = .72
        _AmbientStrength("Sky and baked light", Range(0,3)) = .45
        _MinimumLight("Never darker than", Range(0,1)) = .30
        _MaximumLight("Never brighter than", Range(.5,4)) = 1.15
        _Night("Force night colours", Range(0,1)) = 0
        _BackDarken("Inside of cloth", Range(0,1)) = .55
        [Header(Outline)] _OutlineWidth("Width in mm", Range(0,10)) = 2.2
        _OutlineMinPixels("Thinnest, pixels", Range(0,4)) = .4
        _OutlineMaxPixels("Thickest, pixels", Range(0,8)) = 2.2
        _OutlineTint("Colour, times the surface", Color) = (.34,.22,.30,1)
        [Header(State)][Enum(UnityEngine.Rendering.CullMode)] _Cull("Hide faces", Float) = 2
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Blend from", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Blend to", Float) = 0
        [Toggle] _ZWrite("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "UniversalMaterialType"="SimpleLit" "IgnoreProjector"="True" }
        Pass
        {
            Name "Toon" Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull] ZWrite [_ZWrite] Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ToonVertex
            #pragma fragment ToonFragment
            #pragma shader_feature_local _KIND_CLOTH _KIND_SKIN _KIND_HAIR _KIND_EYES
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "AnimeToonCore.hlsl"
            #include "AnimeToonForward.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "Outline" Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "AnimeToonCore.hlsl"
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V2F OutlineVertex(Attributes v)
            {
                V2F o = (V2F)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                Basis b = GetBasis(v); float3 p = TransformObjectToWorld(v.positionOS.xyz); float4 c = TransformWorldToHClip(p);
                // width in the world, but held between a thinnest and thickest number of pixels
                float px = 2 * abs(c.w) / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y), w = clamp(_OutlineWidth * .001 * length(TransformObjectToWorldDir(float3(0,1,0), false)), _OutlineMinPixels * px, _OutlineMaxPixels * px) * v.color.g;
                p += b.smoothNormal * w; o.positionCS = TransformWorldToHClip(p);
                if (v.color.g < .02) o.positionCS = float4(0, 0, -10, 1); // no line here at all
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap); Light sun = GetMainLight();
                o.light = half4(SceneLight(sun.color, half3(unity_SHAr.w, unity_SHAg.w, unity_SHAb.w)), ComputeFogFactor(o.positionCS.z)); return o;
            }
            half4 OutlineFragment(V2F i) : SV_Target
            {
                half4 b = BaseSample(i.uv); Clip(b.a, i.positionCS);
                half m = max(b.r, max(b.g, b.b)); half3 c = b.rgb * lerp(b.rgb / max(m, .05), 1, .3) * _OutlineTint.rgb * i.light.rgb; // darker and richer version of the surface
                return half4(MixFog(c, i.light.a), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull] ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "AnimeToonCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V2F Vert(Attributes v)
            {
                V2F o; UNITY_SETUP_INSTANCE_ID(v); Basis b = GetBasis(v); float3 p = TransformObjectToWorld(v.positionOS.xyz), l = _LightDirection;
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                l = normalize(_LightPosition - p);
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, b.normal, l))); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o;
            }
            half4 Frag(V2F i) : SV_Target { Clip(BaseSample(i.uv).a, i.positionCS); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            Cull [_Cull] ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "AnimeToonCore.hlsl"
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V2F Vert(Attributes v) { V2F o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o; }
            half Frag(V2F i) : SV_Target { Clip(BaseSample(i.uv).a, i.positionCS); return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormalsOnly" }
            Cull [_Cull] ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "AnimeToonCore.hlsl"
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half3 n : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V2F Vert(Attributes v) { V2F o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.n = GetBasis(v).normal; return o; }
            half4 Frag(V2F i, half f : VFACE) : SV_Target
            {
                Clip(BaseSample(i.uv).a, i.positionCS); float3 n = normalize(i.n) * (f > 0 ? 1 : -1);
            #if defined(_GBUFFER_NORMALS_OCT)
                return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * .5 + .5)), 0);
            #else
                return half4(n, 0);
            #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "Meta" Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "AnimeToonCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct V2F { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V2F Vert(Attributes v) { V2F o; o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.staticLightmapUV, v.dynamicLightmapUV, unity_LightmapST, unity_DynamicLightmapST); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o; }
            half4 Frag(V2F i) : SV_Target { UnityMetaInput m = (UnityMetaInput)0; m.Albedo = BaseSample(i.uv).rgb; return UnityMetaFragment(m); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
