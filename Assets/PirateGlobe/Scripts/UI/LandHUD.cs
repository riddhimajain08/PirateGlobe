using System.Linq;
using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// HUD while on foot: status panel, health and items, prompts, stealth status, guard detection
    /// markers, enemy bars, telegraphs, land radar, dialogue, shop, item-get banner, weapon strip,
    /// and Hywel's boss bar in the arena.
    /// </summary>
    public class LandHUD : MonoBehaviour
    {
        SeaRadar radar;
        Camera cam;
        Texture2D white, panelBg;
        GUIStyle title, body, small, prompt, center, big, world, rowBtn, dlgName, dlgText;

        public void Init(Camera cam)
        {
            this.cam = cam;
            radar = new SeaRadar();
        }

        void Update()
        {
            var lp = LandPlayer.I;
            if (PirateState.I == null || PirateState.I.Mode != GameMode.Land || lp == null || lp.InArena) return;
            if (Time.frameCount % 2 == 0 && Guards.I != null) radar.DrawLand(LandWorld.I, Guards.I, lp, Time.time);
        }

        void Styles()
        {
            if (title != null) return;
            white = Texture2D.whiteTexture;
            panelBg = new Texture2D(1, 1); panelBg.SetPixel(0, 0, new Color(0, 0, 0, .5f)); panelBg.Apply();
            var btnHover = new Texture2D(1, 1); btnHover.SetPixel(0, 0, new Color(1, 1, 1, .15f)); btnHover.Apply();
            title = new GUIStyle { fontSize = 26, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            body = new GUIStyle { fontSize = 19, wordWrap = true, normal = { textColor = new Color(.92f, .94f, 1f) } };
            small = new GUIStyle(body) { fontSize = 17 };
            prompt = new GUIStyle { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            center = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter };
            big = new GUIStyle(prompt) { fontSize = 40 };
            world = new GUIStyle { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            rowBtn = new GUIStyle { fontSize = 19, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 8, 8), wordWrap = true,
                normal = { textColor = Color.white }, hover = { background = btnHover, textColor = new Color(1f, .9f, .6f) } };
            dlgName = new GUIStyle(title) { normal = { textColor = new Color(1f, .85f, .45f) } };
            dlgText = new GUIStyle(body) { fontSize = 22 };
        }

        void OnGUI()
        {
            var st = PirateState.I;
            var lp = LandPlayer.I;
            if (st == null || st.Mode != GameMode.Land || lp == null || lp.Body == null) return;
            if (GameFlow.I != null && !GameFlow.I.Playing) return;
            if (Cutscene.Active) return;
            Styles();
            GUI.depth = 2;
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float W = Screen.width / s, H = 1080;
            var lw = LandWorld.I;
            var settings = GameFlow.I != null ? GameFlow.I.Settings : new GameSettings();

            // status panel
            var o = lw.Island;
            string where = lp.InArena ? "Hywel's Lava Pit" : o != null ? o.name + (st.Captured.Contains(lw.IslandIndex) ? " (yours)" : "") : "";
            var W0 = Weapons.Current;
            GUILayout.BeginArea(new Rect(20, 70, 820, settings.hints ? 165 : 100), new GUIStyle { normal = { background = panelBg }, padding = new RectOffset(16, 16, 12, 12) });
            GUILayout.Label(where, title);
            GUILayout.Label($"Gold {st.Money} · Maps {st.MapsOwned} · Crew {st.Crew} · {W0.name}" + (W0.ranged ? $" ({st.PistolAmmo} shots)" : ""), small);
            if (settings.hints)
            {
                GUILayout.Label("WASD move · mouse look · click attack · F strong · right-click block / parry · Space jump · Q roll · C crouch", small);
                GUILayout.Label("Tab lock on · 1-9 or wheel: weapons · H bandage · J rum · E interact · Esc menu", small);
            }
            GUILayout.EndArea();

            // health + items (bottom-left)
            GUILayout.BeginArea(new Rect(20, H - 120, 330, 100), new GUIStyle { normal = { background = panelBg }, padding = new RectOffset(16, 16, 10, 10) });
            GUILayout.Label($"You · {Mathf.CeilToInt(st.Hp)} / {PirateState.MaxHp}", body);
            var r = GUILayoutUtility.GetRect(298, 14);
            GUI.color = new Color(1, 1, 1, .2f); GUI.DrawTexture(r, white);
            GUI.color = PG.Hex(0xe2483d); GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(st.Hp / PirateState.MaxHp), r.height), white);
            GUI.color = Color.white;
            GUILayout.Label($"Bandages {st.Bandages} (H) · Rum {st.Rums} (J)", small);
            GUILayout.EndArea();

            // radar
            if (settings.radar && !lp.InArena)
            {
                const float RS = 240;
                GUI.DrawTexture(new Rect(W - RS - 20, H - RS - 20, RS, RS), radar.Tex);
            }

            var root = lp.CurrentRoot;
            // guards: detection markers, bars, telegraphs
            bool danger = false;
            if (!lp.InArena && Guards.I != null)
            {
                foreach (var g in Guards.I.Live)
                {
                    var head = root.TransformPoint(g.Pos + Vector3.up * (g.isBoss ? 5.2f : 3.8f));
                    if (lw.Cinder && !g.isBoss && (g.state != Alert.Patrol || g.aw > .05f))
                    {
                        bool al = g.state == Alert.Alert, se = g.state == Alert.Search;
                        var c = al ? PG.Hex(0xe63a2a) : se ? PG.Hex(0x7aa6d8) : PG.Hex(0xf2b632);
                        Meter(head + root.up * .8f, al ? "!" : "?", c, al || se ? 1 : Mathf.Clamp01(g.aw));
                    }
                    if (g.isBoss || g.hp < g.maxHp || g.state == Alert.Alert || !lw.Cinder) Bar(head, g.hp, g.maxHp, g.isBoss ? 0xc0392b : 0xe2483d, g.isBoss ? 120 : 60);
                    if (g.cst == CState.Windup && g.token)
                    {
                        WorldLabel(head + root.up * .5f, g.heavy ? "⚠" : "!", g.heavy ? new Color(1, .1f, .1f) : new Color(1f, .25f, .2f), 44);
                        if (g.heavy) danger = true;
                    }
                    if (g == lp.LockTarget) WorldLabel(head + root.up * .5f, "▼", Color.white, 26);
                }
                if (lw.Cinder)
                {
                    string ss = Guards.I.StealthStatus(out var sc);
                    if (ss.Length > 0)
                    {
                        var rs = new Rect((W - 320) / 2, 66, 320, 40);
                        GUI.color = new Color(0, 0, 0, .5f); GUI.DrawTexture(rs, white);
                        GUI.color = sc; GUI.DrawTexture(new Rect(rs.x, rs.y + rs.height - 3, rs.width, 3), white);
                        GUI.color = Color.white;
                        var cs2 = new GUIStyle(prompt) { fontSize = 20, normal = { textColor = sc } };
                        GUI.Label(rs, ss, cs2);
                    }
                }
            }

            // arena: Hywel's boss bar and danger warnings
            if (lp.InArena && HywelArena.I != null)
            {
                var A = HywelArena.I;
                if (A.FightOn && A.BossAlive)
                {
                    // boss bar along the bottom of the screen, souls-style
                    float bw = Mathf.Min(900, W - 760), bx = (W - bw) / 2, by = H - 120;
                    GUI.Label(new Rect(bx, by - 38, bw, 34), "Hywel, Head Pirate", new GUIStyle(prompt) { fontSize = 26, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(1f, .85f, .55f) } });
                    GUI.color = new Color(0, 0, 0, .7f); GUI.DrawTexture(new Rect(bx, by, bw, 16), white);
                    GUI.color = new Color(1, .9f, .6f, .8f); GUI.DrawTexture(new Rect(bx, by, bw * A.Trail / HywelArena.MaxHp, 16), white);
                    GUI.color = PG.Hex(0xc4141f); GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Max(0, A.Hp) / HywelArena.MaxHp, 16), white);
                    GUI.color = new Color(0, 0, 0, .7f); GUI.DrawTexture(new Rect(bx + bw * .2f, by + 22, bw * .6f, 8), white);
                    GUI.color = A.Stunned ? Color.white : PG.Hex(0xf2b632);
                    GUI.DrawTexture(new Rect(bx + bw * .2f, by + 22, bw * .6f * Mathf.Clamp01(A.Posture / A.PostureMax), 8), white);
                    GUI.color = Color.white;
                    if (A.Danger) danger = true;
                    if (A.Stunned) ShadowLabel(new Rect(0, H - 230, W, 40), "DEATHBLOW! Attack now!", new GUIStyle(prompt) { normal = { textColor = new Color(1, .35f, .25f) } });
                }
            }
            if (danger && Mathf.PingPong(Time.time * 4, 1) > .3f)
                ShadowLabel(new Rect(0, 210, W, 40), "⚠ DANGER · dodge with Q", new GUIStyle(prompt) { fontSize = 28, normal = { textColor = new Color(1, .3f, .2f) } });

            // floating combat text
            foreach (var ft in lp.Texts)
            {
                var c = ft.color; c.a = 1 - ft.t;
                WorldLabel(ft.worldPos + root.up * ft.t * .8f, ft.text, c, 26);
            }

            // prompt
            if (!lp.UIOpen && lp.Prompt.Length > 0) ShadowLabel(new Rect(0, H - 180, W, 40), lp.Prompt, prompt);

            // weapon strip
            if (lp.StripTime > 0)
            {
                var owned = st.Owned.OrderBy(x => x).ToList();
                float x = (W - owned.Count * 190) / 2;
                for (int i = 0; i < owned.Count; i++)
                {
                    var rr = new Rect(x + i * 190, H - 250, 180, 40);
                    GUI.color = owned[i] == st.CurWeapon ? new Color(.95f, .71f, .2f, .9f) : new Color(0, 0, 0, .55f);
                    GUI.DrawTexture(rr, white);
                    GUI.color = Color.white;
                    var w = Weapons.All[owned[i]];
                    GUI.Label(rr, $"{i + 1}. {w.name}" + (w.ranged ? $" ({st.PistolAmmo})" : ""), new GUIStyle(center) { fontSize = 17, normal = { textColor = owned[i] == st.CurWeapon ? Color.black : Color.white } });
                }
            }

            // dialogue
            if (lp.Talking != null && !lp.ShopOpen && lp.ItemGetTitle == null)
            {
                var rr = new Rect((W - 900) / 2, H - 290, 900, 150);
                GUI.color = new Color(0, 0, 0, .75f); GUI.DrawTexture(rr, white); GUI.color = Color.white;
                GUILayout.BeginArea(new Rect(rr.x + 20, rr.y + 14, rr.width - 40, rr.height - 24));
                GUILayout.Label(lp.Talking.name, dlgName);
                GUILayout.Label(lp.Talking.lines[Mathf.Min(lp.TalkLine, lp.Talking.lines.Length - 1)], dlgText);
                GUILayout.FlexibleSpace();
                GUILayout.Label("E: continue · Esc: close", small);
                GUILayout.EndArea();
            }

            // shop
            if (lp.ShopOpen && lp.ItemGetTitle == null)
            {
                var rows = lp.ShopRows();
                float hgt = 120 + rows.Count * 48;
                var rr = new Rect((W - 900) / 2, (H - hgt) / 2, 900, hgt);
                GUI.color = new Color(.04f, .07f, .1f, .92f); GUI.DrawTexture(rr, white); GUI.color = Color.white;
                GUILayout.BeginArea(new Rect(rr.x + 20, rr.y + 14, rr.width - 40, rr.height - 24));
                GUILayout.Label((lw.Cinder ? "Brann's Arms" : "Trading Post") + $" · Gold: {st.Money}", dlgName);
                for (int i = 0; i < rows.Count; i++)
                    if (GUILayout.Button($"{i + 1}. {rows[i].label}", rowBtn)) lp.ShopPick(i);
                GUILayout.FlexibleSpace();
                GUILayout.Label("Click an item or press 1-9 · E or Esc to close", small);
                GUILayout.EndArea();
            }

            // item get banner
            if (lp.ItemGetTitle != null)
            {
                float k = Mathf.Clamp01(lp.ItemGetTime / .4f);
                GUI.color = new Color(0, 0, 0, .55f * k); GUI.DrawTexture(new Rect(0, 0, W, H), white); GUI.color = Color.white;
                var rr = new Rect((W - 800) / 2, H * .38f, 800, 200);
                GUI.color = new Color(.1f, .08f, .03f, .9f * k); GUI.DrawTexture(rr, white);
                GUI.color = new Color(1, .82f, .35f, k); GUI.DrawTexture(new Rect(rr.x, rr.y, rr.width, 4), white); GUI.DrawTexture(new Rect(rr.x, rr.yMax - 4, rr.width, 4), white);
                GUI.color = Color.white;
                GUI.Label(new Rect(rr.x, rr.y + 30, rr.width, 60), lp.ItemGetTitle, new GUIStyle(big) { normal = { textColor = new Color(1, .9f, .55f, k) } });
                GUI.Label(new Rect(rr.x + 40, rr.y + 100, rr.width - 80, 50), lp.ItemGetDesc, new GUIStyle(center) { fontSize = 21 });
                if (lp.ItemGetTime > .9f) GUI.Label(new Rect(rr.x, rr.y + 155, rr.width, 30), "Press E or click to continue", new GUIStyle(center) { fontSize = 17, fontStyle = FontStyle.Italic });
            }

            if (lp.HitFlash > 0)
            {
                GUI.color = new Color(.8f, 0, 0, lp.HitFlash * .6f);
                GUI.DrawTexture(new Rect(0, 0, W, H), white);
                GUI.color = Color.white;
            }
        }

        // ---------------------------------------------------------------- helpers

        bool ToScreen(Vector3 pos, out Vector2 p)
        {
            var sp = cam.WorldToScreenPoint(pos);
            float s = Screen.height / 1080f;
            p = new Vector2(sp.x / s, (Screen.height - sp.y) / s);
            return sp.z > 0 && sp.z < 120;
        }

        void Bar(Vector3 pos, float v, float max, int hex, float w)
        {
            if (!ToScreen(pos, out var p)) return;
            GUI.color = new Color(1, 1, 1, .5f); GUI.DrawTexture(new Rect(p.x - w / 2 - 1, p.y - 13, w + 2, 10), white);
            GUI.color = new Color(0, 0, 0, .7f); GUI.DrawTexture(new Rect(p.x - w / 2, p.y - 12, w, 8), white);
            GUI.color = PG.Hex(hex); GUI.DrawTexture(new Rect(p.x - w / 2, p.y - 12, w * Mathf.Clamp01(v / max), 8), white);
            GUI.color = Color.white;
        }

        void Meter(Vector3 pos, string mark, Color c, float fill)
        {
            if (!ToScreen(pos, out var p)) return;
            GUI.color = new Color(0, 0, 0, .55f); GUI.DrawTexture(new Rect(p.x - 16, p.y - 34, 32, 34), white);
            GUI.color = new Color(c.r, c.g, c.b, .85f); GUI.DrawTexture(new Rect(p.x - 16, p.y - 34 * fill, 32, 34 * fill), white);
            GUI.color = Color.white;
            world.fontSize = 26;
            world.normal.textColor = Color.white;
            GUI.Label(new Rect(p.x - 16, p.y - 34, 32, 34), mark, world);
        }

        void WorldLabel(Vector3 pos, string text, Color c, int size)
        {
            if (!ToScreen(pos, out var p)) return;
            world.fontSize = size;
            var r = new Rect(p.x - 150, p.y - 25, 300, 50);
            world.normal.textColor = new Color(0, 0, 0, c.a * .7f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, world);
            world.normal.textColor = c;
            GUI.Label(r, text, world);
        }

        static void ShadowLabel(Rect r, string text, GUIStyle style)
        {
            var sh = new GUIStyle(style) { normal = { textColor = new Color(0, 0, 0, .6f) } };
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, sh);
            GUI.Label(r, text, style);
        }
    }
}
