using UnityEngine;

namespace PirateGlobe
{
    /// <summary>Textures the prototype drew on a canvas at runtime.</summary>
    public static class ProcTextures
    {
        static Texture2D puffAtlas, softDot;

        /// <summary>Three soft cloud puffs side by side (384 x 128), like puffTex() in the prototype.</summary>
        public static Texture2D PuffAtlas()
        {
            if (puffAtlas != null) return puffAtlas;
            const int S = 128;
            var alpha = new float[S * 3 * S];
            var rnd = new System.Random(5);
            for (int k = 0; k < 3; k++)
                for (int n = 0; n < 9; n++)
                {
                    double a = rnd.NextDouble() * 6.283, d = rnd.NextDouble() * 26;
                    float cx = 64 + (float)(System.Math.Cos(a) * d), cy = 64 + (float)(System.Math.Sin(a) * d * .6);
                    float r = 22 + (float)rnd.NextDouble() * 18;
                    for (int y = 0; y < S; y++)
                        for (int x = 0; x < S; x++)
                        {
                            float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                            if (dist >= r) continue;
                            float src = .55f * (1f - dist / r);
                            int idx = y * S * 3 + k * S + x;
                            alpha[idx] = src + alpha[idx] * (1f - src);
                        }
                }
            puffAtlas = new Texture2D(S * 3, S, TextureFormat.RGBA32, true) { name = "CloudPuffs", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[alpha.Length];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1, 1, 1, alpha[i]);
            puffAtlas.SetPixels(px);
            puffAtlas.Apply(true);
            return puffAtlas;
        }

        /// <summary>One puff on its own (for smoke particles).</summary>
        public static Texture2D Puff()
        {
            var atlas = PuffAtlas();
            var t = new Texture2D(128, 128, TextureFormat.RGBA32, true) { name = "Puff", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(atlas.GetPixels(0, 0, 128, 128));
            t.Apply(true);
            return t;
        }

        /// <summary>Small round soft dot (stars, rain drops).</summary>
        public static Texture2D SoftDot()
        {
            if (softDot != null) return softDot;
            const int S = 16;
            softDot = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                    softDot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d * d)));
                }
            softDot.Apply();
            return softDot;
        }
    }
}
