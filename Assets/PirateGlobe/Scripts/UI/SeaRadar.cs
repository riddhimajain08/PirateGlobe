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
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        public SeaRadar()
        {
            Tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "Radar", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        public void Draw(GlobeWorld world, ShipSailing ship, SeaCombat combat, PirateState st, float time)
        {
            var p = ship.P;
            var h = ship.H;
            var x = Vector3.Cross(p, h); // points to the ship's right in Unity
            const float sc = RR / 200f;

            for (int i = 0; i < px.Length; i++) px[i] = Clear;
            FillCircle(C, C, RR, new Color(12 / 255f, 38 / 255f, 62 / 255f, .85f));
            StrokeCircle(C, C, RR * .33f, 1.5f, new Color(1, 1, 1, .13f));
            StrokeCircle(C, C, RR * .66f, 1.5f, new Color(1, 1, 1, .13f));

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
            StrokeCircle(C, C, RR + 2, 5, rim, false);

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
            for (int i = 0; i < px.Length; i++) px[i] = Clear;
            FillCircle(C, C, RR, new Color(12 / 255f, 38 / 255f, 62 / 255f, .85f));
            StrokeCircle(C, C, RR * .33f, 1.5f, new Color(1, 1, 1, .13f));
            StrokeCircle(C, C, RR * .66f, 1.5f, new Color(1, 1, 1, .13f));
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
            StrokeCircle(C, C, RR + 2, 5, rim, false);
            Tex.SetPixels32(px);
            Tex.Apply(false);
        }

        static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1);

        // ---------------------------------------------------------------- tiny rasteriser (canvas coords, y down)

        void Blend(int x, int y, Color c, bool clip = true)
        {
            if (x < 0 || y < 0 || x >= S || y >= S) return;
            if (clip)
            {
                float dx = x + .5f - C, dy = y + .5f - C;
                if (dx * dx + dy * dy > RR * RR) return;
            }
            int i = (S - 1 - y) * S + x;
            var d = px[i];
            float a = c.a, da = d.a / 255f;
            float oa = a + da * (1 - a);
            if (oa <= 0) return;
            float r = (c.r * a + d.r / 255f * da * (1 - a)) / oa;
            float g = (c.g * a + d.g / 255f * da * (1 - a)) / oa;
            float b = (c.b * a + d.b / 255f * da * (1 - a)) / oa;
            px[i] = new Color32((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), (byte)(oa * 255));
        }

        void FillCircle(float cx, float cy, float r, Color c)
        {
            int x0 = Mathf.FloorToInt(cx - r - 1), x1 = Mathf.CeilToInt(cx + r + 1);
            int y0 = Mathf.FloorToInt(cy - r - 1), y1 = Mathf.CeilToInt(cy + r + 1);
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(S - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(S - 1, x1); x++)
                {
                    float dx = x + .5f - cx, dy = y + .5f - cy;
                    float cover = Mathf.Clamp01(r + .5f - Mathf.Sqrt(dx * dx + dy * dy));
                    if (cover <= 0) continue;
                    var cc = c;
                    cc.a *= cover;
                    Blend(x, y, cc);
                }
        }

        void StrokeCircle(float cx, float cy, float r, float w, Color c, bool clip = true)
        {
            int x0 = Mathf.FloorToInt(cx - r - w), x1 = Mathf.CeilToInt(cx + r + w);
            int y0 = Mathf.FloorToInt(cy - r - w), y1 = Mathf.CeilToInt(cy + r + w);
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(S - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(S - 1, x1); x++)
                {
                    float dx = x + .5f - cx, dy = y + .5f - cy;
                    float cover = Mathf.Clamp01(w / 2 + .5f - Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - r));
                    if (cover <= 0) continue;
                    var cc = c;
                    cc.a *= cover;
                    Blend(x, y, cc, clip);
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
            int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
            int y0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
            float Edge(Vector2 p0, Vector2 p1, Vector2 q) => (p1.x - p0.x) * (q.y - p0.y) - (p1.y - p0.y) * (q.x - p0.x);
            float area = Edge(a, b, c);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var q = new Vector2(x + .5f, y + .5f);
                    float w0 = Edge(b, c, q), w1 = Edge(c, a, q), w2 = Edge(a, b, q);
                    bool inside = area > 0 ? (w0 >= 0 && w1 >= 0 && w2 >= 0) : (w0 <= 0 && w1 <= 0 && w2 <= 0);
                    if (inside) Blend(x, y, col);
                }
        }
    }
}
