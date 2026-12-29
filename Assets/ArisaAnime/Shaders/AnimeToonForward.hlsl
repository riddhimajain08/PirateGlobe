#ifndef ANIME_TOON_FORWARD_INCLUDED
#define ANIME_TOON_FORWARD_INCLUDED
struct Varyings
{
    float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 normalWS : TEXCOORD2; // w = fog
    half4 color : TEXCOORD3; half3 forward : TEXCOORD4; half3 right : TEXCOORD5;
    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);
#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion : TEXCOORD7;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
};
Varyings ToonVertex(Attributes v)
{
    Varyings o = (Varyings)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    Basis b = GetBasis(v); o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
    o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.normalWS = half4(b.normal, ComputeFogFactor(o.positionCS.z)); o.color = v.color; o.forward = b.forward; o.right = b.right;
    OUTPUT_LIGHTMAP_UV(v.staticLightmapUV, unity_LightmapST, o.staticLightmapUV);
#ifdef USE_APV_PROBE_OCCLUSION
    OUTPUT_SH4(o.positionWS, b.normal, GetWorldSpaceNormalizeViewDir(o.positionWS), o.vertexSH, o.probeOcclusion);
#else
    OUTPUT_SH4(o.positionWS, b.normal, GetWorldSpaceNormalizeViewDir(o.positionWS), o.vertexSH, 0);
#endif
    return o;
}
half3 Ramp(half u, half row, half night)
{
    half y = (row + .5) / 16;
    half3 a = SAMPLE_TEXTURE2D_LOD(_RampMap, sampler_RampMap, float2(u, y), 0).rgb, b = SAMPLE_TEXTURE2D_LOD(_RampMap, sampler_RampMap, float2(u, y + .5), 0).rgb;
    return lerp(a, b, night);
}
half4 ToonFragment(Varyings i, half facing : VFACE) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half4 base = BaseSample(i.uv); Clip(base.a, i.positionCS);
    bool isFace = false;
#if defined(_KIND_SKIN) || defined(_KIND_EYES)
    isFace = i.color.b > .5;
#endif
    half side = facing > 0 ? 1 : -1;
    half3 N = normalize(i.normalWS.xyz) * side, V = GetWorldSpaceNormalizeViewDir(i.positionWS);

    // ---- light from URP: main light with its shadow map, probes or lightmaps, screen AO
    InputData d = (InputData)0; d.positionWS = i.positionWS; d.normalWS = N; d.viewDirectionWS = V; d.positionCS = i.positionCS;
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); d.fogCoord = i.normalWS.w; d.shadowMask = half4(1, 1, 1, 1);
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
#elif defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    d.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
#endif
#if !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
  #ifdef USE_APV_PROBE_OCCLUSION
    half3 sky = SAMPLE_GI(i.vertexSH, GetAbsolutePositionWS(i.positionWS), N, V, i.positionCS.xy, i.probeOcclusion, d.shadowMask);
  #else
    half3 sky = SAMPLE_GI(i.vertexSH, GetAbsolutePositionWS(i.positionWS), N, V, i.positionCS.xy, 0, d.shadowMask);
  #endif
#elif defined(LIGHTMAP_ON)
    half3 sky = SAMPLE_GI(i.staticLightmapUV, i.vertexSH, N); d.shadowMask = SAMPLE_SHADOWMASK(i.staticLightmapUV);
#else
    // soft, even sky light: mostly the average, a little direction
    half3 sky = lerp(half3(unity_SHAr.w, unity_SHAg.w, unity_SHAb.w), SampleSHPixel(i.vertexSH, N), .35);
#endif
    Light sun = GetMainLight(d.shadowCoord, i.positionWS, d.shadowMask);
    half cast = lerp(1, smoothstep(.15, .85, sun.shadowAttenuation * sun.distanceAttenuation), _CastShadow);
    half ssao = 1;
#if defined(_SCREEN_SPACE_OCCLUSION) && !defined(_KIND_EYES)
    ssao = SampleAmbientOcclusion(d.normalizedScreenSpaceUV);
#endif
    half night = AutoNight(sun.color); half3 L = sun.direction, light = SceneLight(sun.color, sky);

#if defined(_KIND_EYES)
    half eyeLit = smoothstep(-.35, .25, dot(i.forward, L)) * lerp(1, cast, .6);
    half3 eye = base.rgb * light * lerp(lerp(half3(.80, .78, .90), half3(.62, .64, .84), night), 1, eyeLit);
    return half4(MixFog(eye, i.normalWS.w), base.a);
#else
    half4 ilm = SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, i.uv); half row = clamp(floor(ilm.a * 8), 0, 7);
    half contact = lerp(1, smoothstep(.10, .80, i.color.r), _ContactShadow) * lerp(1, ssao, .5);
    half NdL = dot(N, L), NdV = saturate(dot(N, V)), lit1, lit2;

    // ---- two shadow bands: a soft first shadow, a tighter deep one
    half x = NdL * .5 + .5 + (ilm.g - .5) * _PaintedShadow - (1 - contact) * .45;
    lit1 = smoothstep(_Shadow1 - _Shadow1Soft, _Shadow1 + _Shadow1Soft, x) * cast;
    lit2 = smoothstep(_Shadow2 - _Shadow2Soft, _Shadow2 + _Shadow2Soft, x);
  #if defined(_KIND_SKIN)
    if (isFace && ilm.a > 0)
    {
        // face shadow map: at which light angle does this spot fall into shadow. Smooth in every direction, no nose or lip triangles.
        half lf = dot(L, i.forward), lr = dot(L, i.right), len = max(1e-3, sqrt(lf * lf + lr * lr));
        half angle = acos(clamp(lf / len, -1, 1)) * INV_PI;
        float2 fuv = float2(lr > 0 ? i.uv.x : .5 - i.uv.x, i.uv.y);
        half edge = SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, fuv).b;
        half inFace = step(i.uv.x, .5) * step(.0, dot(N, i.forward)); // eye whites and mouth just follow
        half fl = smoothstep(-_FaceSoft, _FaceSoft, edge - angle);
        lit1 = inFace > .5 ? fl : smoothstep(-.2, .3, lf / len); lit1 *= lerp(1, cast, .25); lit2 = 1;
        lit1 = lerp(lit1, lit1 * smoothstep(-.95, -.55, -abs(dot(L, normalize(cross(i.forward, i.right)))) ), .5);
    }
  #endif
    half u = lit2 * .45 + lit1 * .55;
    half3 ramp = lerp(1, Ramp(clamp(u, .01, .99), row, night), _RampStrength);
    half3 tint = lerp(lerp(_Shadow2Color.rgb, _Shadow1Color.rgb, lit2), 1, lit1);
    half3 albedo = base.rgb * (facing > 0 ? 1 : _BackDarken), c = albedo * ramp * tint;

    // ---- gold: bands of dark and light that slide over it as the view turns, like painted metal
    half metal = row == 1 ? 1 : 0; half3 H = SafeNormalize(L + V); half NdH = saturate(dot(N, H));
    if (metal > 0)
    {
        half3 nv = TransformWorldToViewNormal(N); half m = saturate(nv.y * .42 + nv.x * .22 + .5);
        half dark = smoothstep(.30, .52, m), band = smoothstep(.62, .68, m) * (1 - smoothstep(.76, .82, m));
        half3 g = lerp(albedo * _MetalDark.rgb, albedo, dark) + _MetalLight.rgb * (band * .55 + smoothstep(.90, .96, m) * .30);
        c = lerp(c, g * lerp(ramp * tint, 1, .45), _MetalStrength);
    }
    // ---- stepped highlight
    half gloss = exp2(3 + 5 * ilm.b);
  #if defined(_KIND_SKIN)
    if (isFace) gloss = 24;
  #endif
    half s = pow(NdH, gloss), spec = smoothstep(.5 - _SpecularSoft, .5 + _SpecularSoft, s) * ilm.r * _SpecularStrength * lerp(.15, 1, lit1);
  #if !defined(_KIND_HAIR)
    c += _SpecularColor.rgb * lerp(albedo, 1, .35) * spec * (metal > 0 ? 1.4 : 1);
  #else
    // ---- hair: the painted ring of light slides along the strands with the view
    half3 up = SafeNormalize(TransformObjectToWorldDir(float3(0, 1, 0)));
    float2 ruv = float2(i.uv.x, i.uv.y + _RingShift - dot(V, up) * _RingView);
    half ring = i.uv.x < .5 ? SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, ruv).r : 0;
    ring = smoothstep(.12, .55, ring) * smoothstep(.15, .75, NdV) * lerp(.30, 1, lit1);
    c += _RingColor.rgb * ring * _RingStrength;
  #endif
    // ---- rim light, strongest on the lit side
    half rim = smoothstep(1 - _RimWidth - _RimSoft, 1 - _RimWidth + _RimSoft, 1 - NdV) * lerp(_RimShadowSide, 1, saturate(NdL * .8 + .4)) * contact * step(0, facing);
  #if defined(_KIND_SKIN)
    rim *= isFace ? .45 : 1;
  #endif
    c += _RimColor.rgb * lerp(albedo, 1, .25) * rim * _RimStrength;
    c *= light;

    // ---- lamps, fires, muzzle flashes: stepped too
  #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = d; uint count = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint k = 0; k < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); k++)
    { Light a = GetAdditionalLight(k, i.positionWS, d.shadowMask); c += albedo * a.color * a.distanceAttenuation * a.shadowAttenuation * smoothstep(.0, .25, dot(N, a.direction)) * .6; }
    #endif
    LIGHT_LOOP_BEGIN(count)
        Light a = GetAdditionalLight(lightIndex, i.positionWS, d.shadowMask);
        half at = saturate(a.distanceAttenuation), st = smoothstep(.02, .10, at) * .35 + smoothstep(.10, .9, at) * .65;
        half wrap = isFace ? smoothstep(-.4, .5, dot(i.forward, a.direction)) : smoothstep(-.05, .22, dot(N, a.direction));
        c += albedo * min(a.color, 3) * st * a.shadowAttenuation * lerp(.18, 1, wrap) * .55;
    LIGHT_LOOP_END
  #endif
    return half4(MixFog(c, i.normalWS.w), 1);
#endif
}
#endif
