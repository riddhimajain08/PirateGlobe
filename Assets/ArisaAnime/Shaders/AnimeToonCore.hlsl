#ifndef ANIME_TOON_CORE_INCLUDED
#define ANIME_TOON_CORE_INCLUDED
// Anime character shading for URP (Forward and Forward+).
//
// Mesh data (written on import by AnimeModelPostprocessor):
//   COLOR.r contact shadow   COLOR.g outline width   COLOR.b 1 = face
//   TANGENT  smooth normal, for the outline.   Face: points to her right
//   NORMAL   normal.                           Face: points out of her face
//   UV3      Face only: the real normal, as (right, up, forward)
// Light map (ILM):  r shine   g painted shadow, .5 = none   b gloss, or the face shadow map   a ramp row
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_LightMap); SAMPLER(sampler_LightMap);
TEXTURE2D(_RampMap); SAMPLER(sampler_RampMap);

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
half4 _BaseColor, _Shadow1Color, _Shadow2Color, _SpecularColor, _MetalDark, _MetalLight, _RimColor, _RingColor, _OutlineTint;
half _Cutoff, _Shadow1, _Shadow1Soft, _Shadow2, _Shadow2Soft, _RampStrength, _PaintedShadow, _ContactShadow, _CastShadow, _FaceSoft;
half _SpecularStrength, _SpecularSoft, _MetalStrength;
half _RimStrength, _RimWidth, _RimSoft, _RimShadowSide;
half _RingStrength, _RingShift, _RingView;
half _LightStrength, _AmbientStrength, _MinimumLight, _MaximumLight, _Night, _BackDarken;
half _OutlineWidth, _OutlineMinPixels, _OutlineMaxPixels;
CBUFFER_END

struct Attributes
{
    float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0;
    float2 staticLightmapUV : TEXCOORD1; float2 dynamicLightmapUV : TEXCOORD2; float3 faceNormal : TEXCOORD3; half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct Basis { half3 normal, smoothNormal, right, forward; half face; };

Basis GetBasis(Attributes v)
{
    Basis b; half3 n = TransformObjectToWorldNormal(v.normalOS), t = SafeNormalize(TransformObjectToWorldDir(v.tangentOS.xyz));
    b.face = step(.5, v.color.b); b.forward = n; b.right = t;
    half3 up = cross(n, t); // Unity is left-handed: forward x right = up
    half3 real = SafeNormalize(t * v.faceNormal.x + up * v.faceNormal.y + n * v.faceNormal.z);
    b.normal = b.face > .5 ? real : n; b.smoothNormal = b.face > .5 ? real : t;
    return b;
}
half4 BaseSample(float2 uv) { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor; }
void Clip(half a, float4 positionCS)
{
#if defined(_ALPHATEST_ON)
    clip(a - _Cutoff);
#endif
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(positionCS);
#endif
}
// How bright the scene is on her: the sun plus the sky, squeezed so she is never black and never burnt out.
half3 SceneLight(half3 sun, half3 sky)
{
    half3 l = sun * _LightStrength + sky * _AmbientStrength;
    half m = max(l.r, max(l.g, l.b)), k = clamp(m, _MinimumLight, _MaximumLight);
    return m > 1e-3 ? l * (k / m) : k.xxx;
}
half AutoNight(half3 sun) { return saturate(max(_Night, 1 - saturate(Luminance(sun) * 2.2))); }
#endif
