using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Heading-up radar drawn into a texture each frame: island and ship blips,
    /// marine view radii, flashing rim while wanted. Ported from drawRadar().
    /// </summary>
    public class SeaRadar
    {
        const int S = 300;
        const float C = 150, RR = 144;
        public readonly Texture2D Tex;
        readonly Color32[] px = new Color32[S * S];
        readonly Color32[] background;

        public SeaRadar()
        {
            Tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "Radar", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Prepare();
            // the disc and its two rings never change: paint them once and copy them each time
            FillCircle(C, C, RR, new Color(12 / 255f, 38 / 255f, 62 / 255f, .85f));
            StrokeCircle(C, C, RR * .33f, 1.5f, new Color(1, 1, 1, .13f));
            StrokeCircle(C, C, RR * .66f, 1.5f, new Color(1, 1, 1, .13f));
            background = (Color32[])px.Clone();
        }

        float next;
        /// <summary>True when it is time to repaint: 30 times a second is plenty for a radar.</summary>
        public bool Due()
        {
            float now = Time.unscaledTime;
            if (now < next) return false;
            next = now + 1f / 30f;
            return true;
        }

        public void Draw(GlobeWorld world, ShipSailing ship, SeaCombat combat, PirateState st, float time)
        {
            var p = ship.P;
            var h = ship.H;
            var x = Vector3.Cross(p, h); // points to the ship's right in Unity
            const float sc = RR / 200f;

            System.Array.Copy(background, px, px.Length);

            (float X, float Y, bool edge) Pt(Vector3 u)
            {
                float a = PG.SurfaceDist(u, p);
                var dv = PG.Tangent(u, p);
                float f = a * Vector3.Dot(dv, h), l = a * Vector3.Dot(dv, x);
                float m = Mathf.Sqrt(f * f + l * l), e = m > 190 ? 190 / m : 1;
                return (C + l * sc * e, C - f * sc * e, e < 1);
            }
            void Dot((float X, float Y, bool edge) P, float r, Color c) => FillCircle(P.X, P.Y, P.edge ? r * .65f : r, c);
            Color ModeColor(SeaShip s) => s.mode == ShipMode.Chase ? Rgb(226, 72, 61) : s.mode == ShipMode.Parley ? Rgb(242, 182, 50) : Rgb(90, 160, 255);

            float vr = combat.ViewRadius * sc;
            foreach (var s in combat.Marines)
            {
                var P = Pt(s.q);
                if (P.edge) continue;
                var c = ModeColor(s);
                FillCircle(P.X, P.Y, vr, new Color(c.r, c.g, c.b, .17f));
                StrokeCircle(P.X, P.Y, vr, 2, new Color(c.r, c.g, c.b, .7f));
            }
            for (int i = 0; i < world.Islands.Count; i++)
            {
                var o = world.Islands[i];
                var col = st.Captured.Contains(i) ? Rgb(42, 111, 219) : o.friendly ? Rgb(46, 204, 113)
                        : o.treasure ? (st.MapsOwned > 0 ? Rgb(241, 196, 15) : Rgb(119, 119, 119)) : Rgb(226, 72, 61);
                Dot(Pt(o.n), 8, col);
            }
            foreach (var s in combat.Merchants) Dot(Pt(s.q), 6, Rgb(240, 230, 200));
            foreach (var s in combat.Pirates) Dot(Pt(s.q), 6, s.mode == ShipMode.Chase ? Rgb(255, 51, 51) : Rgb(192, 57, 43));
            foreach (var s in combat.Fleet) Dot(Pt(s.q), 5, Rgb(155, 89, 182));
            foreach (var s in combat.Marines) Dot(Pt(s.q), 5 + s.sc * 2, ModeColor(s));

            // you: white arrow pointing up (heading-up radar)
            FillTriangle(new Vector2(C, C - 12), new Vector2(C + 8, C + 9), new Vector2(C, C + 4), Color.black, 2);
            FillTriangle(new Vector2(C, C - 12), new Vector2(C, C + 4), new Vector2(C - 8, C + 9), Color.black, 2);
            FillTriangle(new Vector2(C, C - 12), new Vector2(C + 8, C + 9), new Vector2(C, C + 4), Color.white, 0);
            FillTriangle(new Vector2(C, C - 12), new Vector2(C, C + 4), new Vector2(C - 8, C + 9), Color.white, 0);

            // rim: flashes red while wanted
            Color rim = new Color(0, 0, 0, .45f);
            if (st.Wanted > 0) rim = Color.Lerp(new Color(.6f, .1f, .1f, .9f), new Color(1f, .25f, .2f, 1f), Mathf.PingPong(time / .6f, 1));
            DrawRim(rim);

            Tex.SetPixels32(px);
            Tex.Apply(false);
        }

        /// <summary>Land radar: heading-up around you, guard vision cones coloured by state, cover and the hole.</summary>
        public void DrawLand(LandWorld lw, Guards guards, LandPlayer lp, float time)
        {
            const float R = 46f, sc = RR / R;
            var me = lp.LocalPos;
            float yaw = lp.Yaw, cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw);
            Vector2 T(float x, float z)
            {
                float dx = x - me.x, dz = z - me.z;
                return new Vector2(C + (dx * cs - dz * sn) * sc, C - (dx * sn + dz * cs) * sc);
            }
            System.Array.Copy(background, px, px.Length);
            bool alert = false;
            if (lw.Cinder)
            {
                var h = T(LandWorld.Hole.x, LandWorld.Hole.y);
                FillCircle(h.x, h.y, 6, Rgb(241, 196, 15));
                foreach (var c in lw.Covers)
                {
                    var q = T((c.x1 + c.x2) / 2, (c.z1 + c.z2) / 2);
                    FillCircle(q.x, q.y, 3, c.h > 1.6f ? new Color(.7f, .7f, .75f, .35f) : new Color(.47f, .78f, .47f, .4f));
                }
            }
            foreach (var g in guards.List)
            {
                if (!g.Alive) continue;
                var col = g.state == Alert.Alert ? Rgb(226, 72, 61) : g.state == Alert.Suspicious ? Rgb(242, 182, 50) : g.state == Alert.Search ? Rgb(240, 140, 40) : Rgb(90, 160, 255);
                if (g.state == Alert.Alert) alert = true;
                float rng = lp.Crouch ? 9 : 26;
                if (lp.Crouch && lw.InHide(me.x, me.z)) rng = 4;
                if (g.state == Alert.Alert) rng *= 1.5f;
                var o = T(g.Pos.x, g.Pos.z);
                var fill = new Color(col.r, col.g, col.b, .2f);
                if (g.state == Alert.Alert || !lw.Cinder) FillCircle(o.x, o.y, rng * sc, fill);
                else
                {
                    float f = g.Yaw;
                    for (int i = 0; i < 14; i++)
                    {
                        float a0 = f - .95f + 1.9f * i / 14, a1 = f - .95f + 1.9f * (i + 1) / 14;
                        var p0 = T(g.Pos.x + Mathf.Sin(a0) * rng, g.Pos.z + Mathf.Cos(a0) * rng);
                        var p1 = T(g.Pos.x + Mathf.Sin(a1) * rng, g.Pos.z + Mathf.Cos(a1) * rng);
                        FillTriangle(o, p0, p1, fill, 0);
                    }
                }
                FillCircle(o.x, o.y, 6, col);
            }
            if (guards.Boss.Alive) { var b = T(guards.Boss.Pos.x, guards.Boss.Pos.z); FillCircle(b.x, b.y, 8, Rgb(192, 57, 43)); }
            FillTriangle(new Vector2(C, C - 12), new Vector2(C + 8, C + 9), new Vector2(C, C + 4), Color.white, 0);
            FillTriangle(new Vector2(C, C - 12), new Vector2(C, C + 4), new Vector2(C - 8, C + 9), Color.white, 0);
            Color rim = new Color(0, 0, 0, .45f);
            if (alert) rim = Color.Lerp(new Color(.6f, .1f, .1f, .9f), new Color(1f, .25f, .2f, 1f), Mathf.PingPong(time / .6f, 1));
            DrawRim(rim);
            Tex.SetPixels32(px);
            Tex.Apply(false);
        }

        static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1);

        // ---------------------------------------------------------------- tiny rasteriser (canvas coords, y down)
        // Works in whole rows, clipped to the disc once per row, instead of testing every pixel of a box.

        readonly int[] rowMin = new int[S], rowMax = new int[S]; // the part of each row inside the disc
        int[] rimIndex;
        float[] rimCover;

        void Prepare()
        {
            for (int y = 0; y < S; y++)
            {
                rowMin[y] = S; rowMax[y] = -1;
                float dy = y + .5f - C;
                for (int x = 0; x < S; x++)
                {
                    float dx = x + .5f - C;
                    if (dx * dx + dy * dy > RR * RR) continue;
                    if (x < rowMin[y]) rowMin[y] = x;
                    rowMax[y] = x;
                }
            }
            var idx = new System.Collections.Generic.List<int>();
            var cov = new System.Collections.Generic.List<float>();
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = x + .5f - C, dy = y + .5f - C;
                    float cover = Mathf.Clamp01(3f - Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - (RR + 2)));
                    if (cover <= 0) continue;
                    idx.Add((S - 1 - y) * S + x);
                    cov.Add(cover);
                }
            rimIndex = idx.ToArray();
            rimCover = cov.ToArray();
        }

        void DrawRim(Color c)
        {
            for (int i = 0; i < rimIndex.Length; i++) Blend(rimIndex[i], c, c.a * rimCover[i]);
        }

        void Blend(int i, in Color c, float a)
        {
            var d = px[i];
            float keep = d.a * (1 / 255f) * (1 - a), oa = a + keep;
            if (oa <= 0) return;
            float k = 255f / oa, ca = a * k, da = keep / oa;
            px[i] = new Color32((byte)(c.r * ca + d.r * da), (byte)(c.g * ca + d.g * da), (byte)(c.b * ca + d.b * da), (byte)(oa * 255));
        }

        /// <summary>One colour over a stretch of a row (both ends included).</summary>
        void Span(int y, int x0, int x1, in Color c)
        {
            if (x0 < rowMin[y]) x0 = rowMin[y];
            if (x1 > rowMax[y]) x1 = rowMax[y];
            int i = (S - 1 - y) * S + x0;
            for (int x = x0; x <= x1; x++, i++) Blend(i, c, c.a);
        }

        /// <summary>The soft edge of a circle: how much of each pixel lies between the two radii.</summary>
        void Edge(int y, int x0, int x1, float cx, float dy, float inner, float outer, in Color c)
        {
            if (x0 < rowMin[y]) x0 = rowMin[y];
            if (x1 > rowMax[y]) x1 = rowMax[y];
            int i = (S - 1 - y) * S + x0;
            for (int x = x0; x <= x1; x++, i++)
            {
                float dx = x + .5f - cx, d = Mathf.Sqrt(dx * dx + dy * dy);
                float cover = Mathf.Min(1f, Mathf.Min(outer + .5f - d, d - inner + .5f));
                if (cover > 0) Blend(i, c, c.a * cover);
            }
        }

        void FillCircle(float cx, float cy, float r, Color c) => Ring(cx, cy, -10f, r, c);

        void StrokeCircle(float cx, float cy, float r, float w, Color c) => Ring(cx, cy, r - w / 2, r + w / 2, c);

        /// <summary>Everything between two radii, with soft edges (inner below 0 = a full disc).</summary>
        void Ring(float cx, float cy, float inner, float outer, Color c)
        {
            float far = outer + .5f, full = outer - .5f;
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - far)), y1 = Mathf.Min(S - 1, Mathf.CeilToInt(cy + far));
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + .5f - cy, dy2 = dy * dy;
                if (dy2 >= far * far || rowMax[y] < 0) continue;
                float h = Mathf.Sqrt(far * far - dy2);
                int l = Mathf.FloorToInt(cx - h - .5f), r = Mathf.CeilToInt(cx + h - .5f);
                if (inner < 0)
                {
                    // solid middle, soft ends
                    if (full > 0 && dy2 < full * full)
                    {
                        float m = Mathf.Sqrt(full * full - dy2);
                        int a = Mathf.CeilToInt(cx - m - .5f), b = Mathf.FloorToInt(cx + m - .5f);
                        if (a <= b) { Edge(y, l, a - 1, cx, dy, inner, outer, c); Span(y, a, b, c); Edge(y, b + 1, r, cx, dy, inner, outer, c); continue; }
                    }
                    Edge(y, l, r, cx, dy, inner, outer, c);
                }
                else
                {
                    // skip the empty middle
                    float hole = inner - .5f;
                    if (hole > 0 && dy2 < hole * hole)
                    {
                        float m = Mathf.Sqrt(hole * hole - dy2);
                        int a = Mathf.CeilToInt(cx - m - .5f), b = Mathf.FloorToInt(cx + m - .5f);
                        if (a <= b) { Edge(y, l, a - 1, cx, dy, inner, outer, c); Edge(y, b + 1, r, cx, dy, inner, outer, c); continue; }
                    }
                    Edge(y, l, r, cx, dy, inner, outer, c);
                }
            }
        }

        void FillTriangle(Vector2 a, Vector2 b, Vector2 c, Color col, float grow)
        {
            var center = (a + b + c) / 3f;
            if (grow > 0)
            {
                a += (a - center).normalized * grow;
                b += (b - center).normalized * grow;
                c += (c - center).normalized * grow;
            }
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0) (b, c) = (c, b); // always the same way round
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            for (int y = y0; y <= y1; y++)
            {
                float lo = -1e6f, hi = 1e6f, qy = y + .5f;
                if (Cut(a, b, qy, ref lo, ref hi) && Cut(b, c, qy, ref lo, ref hi) && Cut(c, a, qy, ref lo, ref hi) && lo <= hi)
                    Span(y, Mathf.Max(0, Mathf.CeilToInt(Mathf.Max(lo, -2f) - .5f)), Mathf.Min(S - 1, Mathf.FloorToInt(Mathf.Min(hi, S + 2f) - .5f)), col);
            }
        }

        /// <summary>Narrows a row to the inner side of one edge of a triangle. False = nothing left.</summary>
        static bool Cut(Vector2 p, Vector2 q, float y, ref float lo, ref float hi)
        {
            float ex = q.x - p.x, ey = q.y - p.y, k = ex * (y - p.y);
            if (ey == 0) return k >= 0;
            float x = p.x + k / ey;
            if (ey > 0) { if (x < hi) hi = x; } else if (x > lo) lo = x;
            return true;
        }
    }
}
