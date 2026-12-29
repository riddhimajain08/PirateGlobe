ARISA, ANIME LOOK FOR UNITY (URP 17, Unity 6)

QUICK START
1. Import Arisa_Anime.unitypackage. Let it finish compiling.
2. Drag Assets/ArisaAnime/Arisa_Anime.prefab into a scene. She faces +Z and is about 2 m tall with the hat.
3. Give her Animator a humanoid controller. Any humanoid animation works.
4. Optional glow: add an empty object > Volume > Global, profile = Lighting/Anime_PostProcess, and tick
   Post Processing on the camera.

LIGHTING
- One directional light is the sun. The shader reads its direction and colour. It must be the brightest one.
- Shadows on her from other things need the sun's Shadow Type = Soft. Without it her own shading still works.
- PC: Forward+, HDR on, 2048 shadow map, soft shadows, 4 cascades. Mobile: Forward, 1024, 1 cascade.
- Anti-aliasing: SMAA on the camera, or MSAA 4x in the URP asset. It matters for the outlines.
- Baked light: she reads light probes or Adaptive Probe Volumes. On static objects the shader reads lightmaps.
- Too dark or too bright? Change "Sun" and "Sky and baked light" on the four materials, not the light.

TUNING (material, plain names in the Inspector)
- First / Deep shadow: where, softness, colour. Low softness = harder comic edge.
- Textures/Arisa_Ramp.png: shadow colours. Rows from the bottom: cloth, gold, white cloth, black cloth, leather,
  skin, hair, other. Then the same eight for night. Paint it in any image editor.
- Face shadow softness, Hair ring height, Rim light, Gold bands, Outline width in mm.
- "Force night colours": 0 = automatic, from how bright the sun is.

USING THE SHADER ON OTHER CHARACTERS
- Shader: Anime/Character Toon. Kind = Cloth, Skin, Hair or Eyes.
- Name the model file ending in "_Anime". The importer script then adds smooth outline normals.
- Vertex colours: red = contact shadow (white = none), green = outline width, blue = 1 on the face only.
- Light map: red shine, green painted shadow (.5 = none), blue gloss (on faces: face shadow map), alpha = ramp row / 8.
- Eyes material: turn off the passes SRPDefaultUnlit, ShadowCaster, DepthOnly, DepthNormalsOnly (copy Arisa_Eyes).

CREDIT
Arisa model by Dai Yong Xiang, CC BY. Cloth, leather and wool grain from polyhaven.com (CC0), metal grain from ambientcg.com (CC0).
