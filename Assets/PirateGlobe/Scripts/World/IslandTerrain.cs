using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Island ground height, ported from the prototype (Hgen, Hc, cdist ...).
    /// Coordinates are local to an island: x/z across its surface, height up.
    /// Used both to build the ground meshes and to stop the ship sailing onto land.
    /// </summary>
    public static class IslandTerrain
    {
        /// <summary>Radius of a generic island.</summary>
        public const float RI = 80f;
        /// <summary>Floor height of the carved gorge / cave on Cinder Maw.</summary>
        public const float FLOORY = 4.2f;

        static float Hyp(float a, float b) => Mathf.Sqrt(a * a + b * b);

        /// <summary>How far the planet curves away below a flat island plane.</summary>
        public static float DropAt(float x, float z)
        {
            float r = Mathf.Min(Hyp(x, z), PG.R * .95f);
            return PG.R - Mathf.Sqrt(PG.R * PG.R - r * r);
        }

        public static float SStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        public static float NoiseF(float x, float z) =>
            Mathf.Sin(x * .05f + 1) * Mathf.Cos(z * .045f) * .5f
            + Mathf.Sin(x * .11f + z * .09f) * .25f
            + Mathf.Sin(z * .17f - x * .05f) * .12f;

        /// <summary>Generic island: a noisy hill with a flat landing area to the south.</summary>
        public static float Hgen(float x, float z)
        {
            float r = Hyp(x, z) / RI, m = Mathf.Max(0, 1 - r * r * r);
            float h = m * (7 + NoiseF(x, z) * 7) - 1.4f;
            float d = Hyp(x, z + 35);
            if (d < 26) { float t = 1 - SStep(16, 26, d); h = h * (1 - t) + 5.5f * t; }
            return h;
        }

        /// <summary>Signed distance to Cinder Maw's carved gorge, tunnel and arena (negative inside).</summary>
        public static float Cdist(float x, float z)
        {
            float dx = Mathf.Abs(x) - 6, dz = Mathf.Max(-130 - z, z + 70);
            return Mathf.Min(Hyp(Mathf.Max(dx, 0), Mathf.Max(dz, 0)) + Mathf.Min(Mathf.Max(dx, dz), 0), Hyp(x, z + 142) - 14);
        }

        /// <summary>Only the roofed part: tunnel + arena.</summary>
        public static float CdCave(float x, float z)
        {
            float dx = Mathf.Abs(x) - 6, dz = Mathf.Max(-130 - z, z + 111);
            return Mathf.Min(Hyp(Mathf.Max(dx, 0), Mathf.Max(dz, 0)) + Mathf.Min(Mathf.Max(dx, dz), 0), Hyp(x, z + 142) - 14);
        }

        /// <summary>The winding jungle path.</summary>
        public static float PathX(float z) => 7 * Mathf.Sin(z * .17f);

        /// <summary>
        /// Cinder Maw: town plaza at (0,0), sea and pier to the south (+z), volcano to the north.
        /// </summary>
        public static float Hc(float x, float z, bool noCarve = false)
        {
            float r = Hyp(x, z + 85) / 140, m = Mathf.Max(0, 1 - r * r * r);
            float h = m * (5 + NoiseF(x, z) * 4) - 1.4f;
            float dv = Hyp(x, z + 165);
            h += 42 * Mathf.Pow(Mathf.Max(0, 1 - dv / 75), 1.6f);
            h -= Mathf.Max(0, 1 - dv / 13) * 14;
            h += 14 * Mathf.Exp(-(x * x) / 576 - ((z + 120) * (z + 120)) / 400);
            float dt = Hyp(x, z);
            if (dt < 42) { float t = 1 - SStep(30, 42, dt); h = h * (1 - t) + 2.4f * t; }
            if (z > -73 && z < -25)
            {
                float w = 1 - SStep(2, 5, Mathf.Abs(x - PathX(z)));
                h = h * (1 - w * .7f) + 3.8f * w * .7f;
            }
            if (!noCarve)
            {
                float sd = Cdist(x, z);
                if (sd < 3) { float t = 1 - SStep(0, 3, sd); h = h * (1 - t) + FLOORY * t; }
            }
            return h;
        }

        public static float H(float x, float z, bool cinder) => cinder ? Hc(x, z) : Hgen(x, z);

        static float zs = float.NaN;
        /// <summary>Where Cinder Maw's south shore meets the sea (pier start).</summary>
        public static float ZS
        {
            get
            {
                if (float.IsNaN(zs))
                {
                    float v = 90;
                    while (v > 0 && Hc(0, v) < .5f) v -= 1;
                    zs = v;
                }
                return zs;
            }
        }

        /// <summary>Ship berth beside the Cinder Maw pier (x, z).</summary>
        public static Vector2 Berth => new Vector2(8, ZS + 18);

        /// <summary>Ground colours for a generic island.</summary>
        public static int GenColor(float hh) => hh < .9f ? 0xe2cf8f : hh < 7 ? 0x4aa655 : 0x6f7a5a;

        /// <summary>Ground colours for Cinder Maw (gorge, path, plaza, volcano, lava, beach, jungle).</summary>
        public static int CinderColor(float hh, float x, float z)
        {
            float dv = Hyp(x, z + 165), pd = Mathf.Abs(x - PathX(z));
            if (Cdist(x, z) < .5f) return 0x3a3236;
            if (z > -73 && z < -25 && pd < 3.2f) return 0x8a6a3e;
            if (Hyp(x, z) < 32) return hh < .9f ? 0xd8c9a0 : 0xa89a7a;
            if (dv < 46 || hh > 16) return dv < 16 ? 0xd2531a : 0x2d2a30;
            if (hh < .9f) return 0xe2cf8f;
            if (dv < 64) return 0x3c4a30;
            return 0x3f9a4a;
        }
    }
}
