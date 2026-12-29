using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Material for Cinder Maw's ground: the IslandGround shader with five Poly Haven PBR sets
    /// (CC0, polyhaven.com, 1K) loaded from Assets/Resources/PG/PolyHaven.
    /// Layer order matches IslandTerrain.L_JUNGLE .. L_SAND.
    /// </summary>
    public static class IslandGround
    {
        public const string Shader = "PirateGlobe/IslandGround";

        /// <summary>Poly Haven asset per layer, with the average colour of its albedo (sRGB 0..255, measured).</summary>
        static readonly (string asset, Color32 mean)[] Layers =
        {
            ("forest_ground_04",   new Color32(108, 88, 69, 255)),   // jungle slopes
            ("dark_rock_02",       new Color32(58, 51, 45, 255)),    // rim cliffs, gorge
            ("moon_footprints_02", new Color32(134, 128, 122, 255)), // ash cone and caldera floor
            ("burned_ground_01",   new Color32(97, 84, 74, 255)),    // old lava flow, town ground
            ("gravel_stones",      new Color32(82, 78, 75, 255)),    // black sand beach
        };

        static Material mat;

        public static Material Get()
        {
            if (mat != null) return mat;
            mat = PGMat.Make("IslandGround", Shader);
            int missing = 0;
            for (int i = 0; i < Layers.Length; i++)
            {
                string a = Layers[i].asset, p = "PG/PolyHaven/" + a + "/" + a;
                var d = Resources.Load<Texture2D>(p + "_diff_1k");
                var n = Resources.Load<Texture2D>(p + "_nor_gl_1k");
                var o = Resources.Load<Texture2D>(p + "_arm_1k");
                if (d == null || n == null || o == null) missing++;
                if (d != null) mat.SetTexture("_D" + i, d);
                if (n != null) mat.SetTexture("_N" + i, n);
                if (o != null) mat.SetTexture("_A" + i, o);
                // the shader samples in linear space, so compare against the linear average
                Color m = ((Color)Layers[i].mean).linear;
                float lum = .2126f * m.r + .7152f * m.g + .0722f * m.b;
                mat.SetVector("_M" + i, new Vector4(m.r, m.g, m.b, lum));
            }
            if (missing > 0)
            {
                Debug.LogWarning($"[PirateGlobe] IslandGround: {missing} Poly Haven texture set(s) missing, using plain colours.");
                mat.SetFloat("_Detail", 0);
            }
            return mat;
        }
    }
}
