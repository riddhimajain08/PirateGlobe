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

        // ---- Barren Island layout (Andaman Sea), matched to the 2019 satellite image: a big caldera
        // (about 2/3 of the island) inside a forested rim, gullied green outer slopes, a wide breach to the
        // west-northwest filled by a grey ash and lava plain, and a tall grey cone with fresh black lava beside it.
        /// <summary>z of the central cone (the volcano, crater glow and Hywel's arena sit under it).</summary>
        public const float CONE_Z = -165f;
        /// <summary>Radius of the caldera rim's crest.</summary>
        public const float RIM = 64f;

        /// <summary>0..1, how far (x, z) is inside the island's outline (round, a little longer north-south).</summary>
        public static float LandMask(float x, float z)
        {
            float a = Mathf.Atan2(z + 108, x);
            float r = Hyp(x / 124, (z + 108) / (z < -108 ? 150 : 166)) * (1 + .045f * Mathf.Sin(a * 5 + 1.3f) + .03f * Mathf.Sin(a * 9));
            return Mathf.Max(0, 1 - r * r * r);
        }

        /// <summary>0..1, the gap in the caldera rim, facing west-northwest. Local -z is north and +x is west
        /// (Unity is left-handed), so the breach points toward +x.</summary>
        public static float Breach(float x, float z)
        {
            float dv = Hyp(x, z - CONE_Z);
            return dv > 1 ? SStep(.4f, .75f, (x * .94f - (z - CONE_Z) * .34f) / dv) : 0;
        }

        /// <summary>0..1, the fresh black lava field just west of the cone.</summary>
        public static float Fresh(float x, float z) => (1 - SStep(9, 17, Hyp((x - 46) * .8f, z - CONE_Z + 6))) * SStep(32, 38, Hyp(x, z - CONE_Z));

        /// <summary>-1..1, the ridges and gullies running down the outer slopes.</summary>
        public static float Gully(float x, float z) => Mathf.Sin(Mathf.Atan2(z - CONE_Z, x) * 31 + NoiseF(x * 1.3f, z * 1.3f) * 3.5f);

        /// <summary>Signed distance from the rim crest (negative inside the caldera) and the rim's height profile 0..1.</summary>
        static float RimProfile(float x, float z, out float d)
        {
            d = Hyp(x, z - CONE_Z) - RIM;
            // steep inner wall, long outer slope down to the sea
            return d < 0 ? Mathf.Exp(-(d * d) / 128f) : Mathf.Exp(-(d * d) / 1800f);
        }

        /// <summary>
        /// Cinder Maw, shaped after Barren Island: town plaza at (0,0), sea and pier to the south (+z),
        /// caldera and cone to the north.
        /// </summary>
        public static float Hc(float x, float z, bool noCarve = false)
        {
            float m = LandMask(x, z), dv = Hyp(x, z - CONE_Z), br = Breach(x, z);
            float rim = RimProfile(x, z, out float d), edge = SStep(.15f, .55f, m);
            float h = m * (4 + NoiseF(x, z) * 3) - 1.4f;
            // forested rim, broken open to the west
            h += 30 * rim * (1 - .95f * br) * edge * (1 + .12f * NoiseF(x * 2, z * 2));
            // gullies down the outer slope
            if (d > 0) h += 3.2f * Gully(x, z) * Mathf.Min(1, d / 10) * rim * (1 - SStep(0, .45f, br)) * edge;
            // caldera floor, and the ash plain that spills out through the breach
            h += 6 * (1 - SStep(RIM - 6, RIM + 2, dv));
            if (br > 0) { float plain = Mathf.Max(1.2f, 7 - Mathf.Max(0, d) * .085f) * m * 1.25f; h = h * (1 - br * .85f) + plain * br * .85f; }
            // tall central cone and its crater
            h += 48 * Mathf.Pow(Mathf.Max(0, 1 - dv / 34), 1.2f);
            h -= Mathf.Max(0, 1 - dv / 8) * 15;
            // ridge over the tunnel
            h += 10 * Mathf.Exp(-(x * x) / 576 - ((z + 120) * (z + 120)) / 400);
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

        /// <summary>Ground texture layers for Cinder Maw (order of IslandGround's texture slots).</summary>
        public const int L_JUNGLE = 0, L_ROCK = 1, L_ASH = 2, L_BURNT = 3, L_SAND = 4;

        /// <summary>Ground colour and texture layer for Cinder Maw (gorge, path, plaza, cone, rim, lava flow, black beach, jungle).</summary>
        public static (int color, int layer) CinderGround(float hh, float x, float z)
        {
            float dv = Hyp(x, z - CONE_Z), pd = Mathf.Abs(x - PathX(z));
            if (Cdist(x, z) < .5f) return (0x3a3236, L_ROCK);
            if (z > -73 && z < -25 && pd < 3.2f) return (0x8a6a3e, L_JUNGLE);
            if (Hyp(x, z) < 32) return hh < .9f ? (0x6e665e, L_SAND) : (0xa89a7a, L_BURNT);
            if (dv < 8) return (0xd2531a, L_ASH);                    // glowing crater
            if (Fresh(x, z) > .5f && dv < RIM) return (0x1e1b1c, L_BURNT); // fresh black lava
            if (dv < 34) return (0x6a6460, L_ASH);                   // grey cone
            if (hh < .6f) return (0x3b3836, L_SAND);                 // black sand beach
            RimProfile(x, z, out float d);
            float br = Breach(x, z);
            if (br > .45f && d > -10)                                // ash plain and old flows in the breach
                return br > .6f && NoiseF(x * .8f + 7, z * .8f) > .35f ? (0x2a2624, L_BURNT) : (0x7a7068, L_ASH);
            if (d < -9) return (0x7a7068, L_ASH);                    // caldera floor
            if (d < -1) return (0x5a4e44, L_ROCK);                   // inner caldera wall
            if (Gully(x, z) > .35f) return (0x5f6e40, L_JUNGLE);     // drier ridges
            return (0x4a7a3c, L_JUNGLE);                             // forest
        }

        public static int CinderColor(float hh, float x, float z) => CinderGround(hh, x, z).color;
        public static int CinderLayer(float hh, float x, float z) => CinderGround(hh, x, z).layer;
    }
}
