using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGlobe
{
    /// <summary>
    /// On-screen HUD drawn with IMGUI: status panel, hull/ammo bars, radar, aiming reticle,
    /// enemy health bars, bribe demand, prompts, toasts and screen fades.
    /// Laid out like the prototype; the full menus come in stage 7.
    /// </summary>
    public class SeaHUD : MonoBehaviour
    {
        static SeaHUD instance;
        string toast;
        float toastTime, fade, fadeTarget;

        GlobeWorld world;
        ShipSailing ship;
        SkyWeather sky;
        PirateState st;
        SeaRadar radar;
        Camera cam;
        Texture2D white, reticle;
        GUIStyle title, body, small, prompt, toastStyle, panel, demandStyle;

        public static void Toast(string message)
        {
            if (instance == null) return;
            instance.toast = message;
            instance.toastTime = 3.5f;
        }

        /// <summary>Fade the screen to black (1) or back (0).</summary>
        public static void FadeTo(float target)
        {
            if (instance != null) instance.fadeTarget = target;
        }

        public void Init(GlobeWorld world, ShipSailing ship, SkyWeather sky)
        {
            instance = this;
            this.world = world;
            this.ship = ship;
            this.sky = sky;
            st = PirateState.I;
            radar = new SeaRadar();
            cam = Camera.main;
        }

        void Update()
        {
            toastTime -= Time.deltaTime;
            fade = Mathf.MoveTowards(fade, fadeTarget, Time.deltaTime / .35f);
            if (st != null && st.Mode == GameMode.Sea && SeaCombat.I != null && Time.frameCount % 2 == 0)
                radar.Draw(world, ship, SeaCombat.I, st, Time.time);
        }

        void MakeStyles()
        {
            white = Texture2D.whiteTexture;
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0, 0, 0, .45f));
            bg.Apply();
            panel = new GUIStyle { normal = { background = bg }, padding = new RectOffset(16, 16, 12, 12) };
            title = new GUIStyle { fontSize = 26, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            body = new GUIStyle { fontSize = 19, wordWrap = true, normal = { textColor = new Color(.92f, .94f, 1f) } };
            small = new GUIStyle(body) { fontSize = 17 };
            prompt = new GUIStyle { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            toastStyle = new GUIStyle(prompt) { fontSize = 26, normal = { background = bg, textColor = new Color(1f, .95f, .8f) }, padding = new RectOffset(20, 20, 10, 10) };
            demandStyle = new GUIStyle(toastStyle) { fontSize = 21, wordWrap = true, normal = { background = bg, textColor = Color.white } };

            // aiming reticle: white ring with a cross (tinted red when a ship is under it)
            const int R = 64;
            reticle = new Texture2D(R, R, TextureFormat.RGBA32, false);
            for (int y = 0; y < R; y++)
                for (int x = 0; x < R; x++)
                {
                    float dx = x + .5f - R / 2f, dy = y + .5f - R / 2f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(2.2f - Mathf.Abs(d - 28));
                    float cross = (Mathf.Abs(dx) < 1.6f && Mathf.Abs(dy) < 10) || (Mathf.Abs(dy) < 1.6f && Mathf.Abs(dx) < 10) ? 1 : 0;
                    reticle.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(ring, cross)));
                }
            reticle.Apply();
        }

        void OnGUI()
        {
            if (ship == null || st == null) return;
            if (panel == null) MakeStyles();
            GUI.depth = 1;
            float s = Screen.height / 1080f;
            var baseMatrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            GUI.matrix = baseMatrix;
            float W = Screen.width / s, H = 1080f;
            bool playing = GameFlow.I == null || GameFlow.I.Playing;

            if (Cutscene.Active || (Cutscene.I != null && Cutscene.I.Bars > 0)) DrawCutscene(W, H);
            else if (playing)
            {
                if (st.Mode == GameMode.Sea) DrawSea(W, H, s);
                else if (st.Mode == GameMode.Board) DrawBoard(W, H, s);
                // objective line (top centre)
                if (GameFlow.I != null && GameFlow.I.Objective.Length > 0)
                {
                    var obj = "◆ " + GameFlow.I.Objective;
                    var os = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter, wordWrap = false, normal = { background = panel.normal.background, textColor = new Color(1f, .93f, .75f) }, padding = new RectOffset(16, 16, 6, 6) };
                    var size = os.CalcSize(new GUIContent(obj));
                    GUI.Label(new Rect((W - size.x) / 2, 20, size.x, size.y), obj, os);
                }
            }

            GUI.matrix = baseMatrix;
            if (!playing && fade <= 0.001f) return;
            if (toastTime > 0 && !string.IsNullOrEmpty(toast) && !Cutscene.Active)
            {
                var size = toastStyle.CalcSize(new GUIContent(toast));
                GUI.Label(new Rect((W - size.x) / 2, 168, size.x, size.y), toast, toastStyle);
            }
            if (fade > 0.001f)
            {
                GUI.color = new Color(0, 0, 0, fade);
                GUI.DrawTexture(new Rect(0, 0, W, H), white);
                GUI.color = Color.white;
            }
        }

        // ---------------------------------------------------------------- cutscenes

        void DrawCutscene(float W, float H)
        {
            float k = Cutscene.I.Bars, bar = 120 * k;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, W, bar), white);
            GUI.DrawTexture(new Rect(0, H - bar, W, bar), white);
            GUI.color = Color.white;
            if (!Cutscene.Active) return;
            string who = Cutscene.I.Who, text = Cutscene.I.Text;
            if (!string.IsNullOrEmpty(text))
            {
                var whoSt = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter, fontSize = 20, normal = { textColor = new Color(1f, .82f, .45f) } };
                var txtSt = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter, fontSize = 26, normal = { textColor = Color.white } };
                if (!string.IsNullOrEmpty(who)) GUI.Label(new Rect(0, H - 112, W, 28), who, whoSt);
                GUI.Label(new Rect(W * .1f, H - 84, W * .8f, 50), text, txtSt);
            }
            GUI.Label(new Rect(0, H - 30, W - 20, 24), "Click: next shot · Space: skip", new GUIStyle(small) { alignment = TextAnchor.MiddleRight, normal = { textColor = new Color(1, 1, 1, .6f) } });
        }

        // ---------------------------------------------------------------- at sea

        void DrawSea(float W, float H, float s)
        {
            var combat = SeaCombat.I;
            string where = ship.ShoreAvailable ? "Near " + world.Islands[world.Current].name : "Open sea";
            string stars = new string('★', st.Wanted) + new string('☆', 5 - st.Wanted);
            GUILayout.BeginArea(new Rect(20, 70, 720, 210), panel);
            GUILayout.Label(where, title);
            GUILayout.Label($"Captured {st.Captured.Count} of {PG.N}", body);
            GUILayout.Label($"Infamy {st.Infamy:0.0} · Wanted {stars}" + (st.Wanted > 0 ? $" ({Mathf.FloorToInt(st.CalmTime)}/30s hidden)" : ""), small);
            GUILayout.Label($"Gold {st.Money} · Maps {st.MapsOwned} · Fleet {(combat != null ? combat.Fleet.Count : 0)} · {sky.TimeOfDay}, {WeatherLabel(sky.Mode)}", small);
            GUILayout.Label("W/S sail · A/D steer · mouse aim + click/Space fire · B board · V camera", small);
            GUILayout.EndArea();

            // hull + ammo (bottom-left)
            DrawBars(20, H - 130, "Hull", ship.Hull, ShipSailing.MaxHull, true);

            // radar (bottom-right)
            const float RS = 240;
            if (GameFlow.I == null || GameFlow.I.Settings.radar) GUI.DrawTexture(new Rect(W - RS - 20, H - RS - 20, RS, RS), radar.Tex);

            if (combat == null) return;

            // enemy health bars
            var camPos = cam.transform.position;
            foreach (var e in combat.Marines) EnemyBar(e, 11 * e.sc, e.mhp, e.mode == ShipMode.Chase ? 0xe2483d : 0xf2b632, camPos);
            foreach (var e in combat.Merchants) EnemyBar(e, 11, 2, 0x6fc1ff, camPos);
            foreach (var e in combat.Pirates) EnemyBar(e, 11 * e.sc, e.mhp, 0xc0392b, camPos);
            foreach (var e in combat.Fleet) EnemyBar(e, 10, e.mhp, 0x9b59b6, camPos);

            // bribe demand
            if (combat.DemandShip != null)
            {
                string msg = $"A marine wants a bribe: {combat.DemandCost} gold (P) · or surrender an island (U) · or flee · 1 star in {Mathf.CeilToInt(combat.DemandTime)}s";
                var r = new Rect((W - 900) / 2, 82, 900, 64);
                GUI.color = PG.Hex(0xf2b632);
                GUI.DrawTexture(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), white);
                GUI.color = Color.white;
                GUI.Label(r, msg, demandStyle);
            }

            // reticle at the mouse
            var mouse = Mouse.current;
            if (mouse != null && !st.Busy)
            {
                var mp = mouse.position.ReadValue();
                float x = mp.x / s, y = (Screen.height - mp.y) / s;
                GUI.color = combat.AimLocked ? new Color(1, .3f, .3f) : Color.white;
                GUI.DrawTexture(new Rect(x - 22, y - 22, 44, 44), reticle);
                GUI.color = Color.white;
            }

            string msg2 = "";
            if (ship.SunkTimer > 0) msg2 = "Your ship was sunk. Back at the start.";
            else if (ship.ShoreAvailable)
            {
                var o = world.Islands[world.Current];
                msg2 = o.treasure && st.MapsOwned <= 0 ? $"Treasure island {o.name} (need a map to land)"
                     : $"Press E to go ashore on {o.name}" + (o.friendly ? " (trading post)" : o.treasure ? " (treasure)" : "");
            }
            else if (combat.Pirates.Any(p => p.d < 14 && p.hp > 0)) msg2 = "Press B to board the pirate ship";
            if (msg2.Length > 0) ShadowLabel(new Rect(0, H - 210, W, 40), msg2, prompt);
        }

        void EnemyBar(SeaShip e, float height, int max, int hex, Vector3 camPos)
        {
            if (e.m == null) return;
            var pos = e.Top(height);
            if ((pos - camPos).sqrMagnitude > 130 * 130) return;
            Bar(pos, e.hp, max, hex);
        }

        void Bar(Vector3 worldPos, float v, float max, int hex)
        {
            var sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0) return;
            float s = Screen.height / 1080f;
            float x = sp.x / s - 30, y = (Screen.height - sp.y) / s - 12;
            GUI.color = new Color(1, 1, 1, .5f);
            GUI.DrawTexture(new Rect(x - 1, y - 1, 62, 10), white);
            GUI.color = new Color(0, 0, 0, .7f);
            GUI.DrawTexture(new Rect(x, y, 60, 8), white);
            GUI.color = PG.Hex(hex);
            GUI.DrawTexture(new Rect(x, y, 60 * Mathf.Clamp01(v / max), 8), white);
            GUI.color = Color.white;
        }

        void DrawBars(float x, float y, string label, float v, float max, bool ammo)
        {
            GUILayout.BeginArea(new Rect(x, y, 300, 110), panel);
            GUILayout.Label($"{label} {Mathf.Max(0, v)} / {max}", body);
            var r = GUILayoutUtility.GetRect(268, 14);
            GUI.color = new Color(1, 1, 1, .2f);
            GUI.DrawTexture(r, white);
            GUI.color = PG.Hex(0xe2483d);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v / max), r.height), white);
            GUI.color = Color.white;
            if (ammo)
            {
                GUILayout.Label("Cannonballs", small);
                var a = GUILayoutUtility.GetRect(268, 14);
                float w = (a.width - 5 * 6) / PirateState.MaxAmmo;
                for (int i = 0; i < PirateState.MaxAmmo; i++)
                {
                    GUI.color = i < st.Ammo ? PG.Hex(0xf2b632) : new Color(1, 1, 1, .2f);
                    GUI.DrawTexture(new Rect(a.x + i * (w + 6), a.y, w, a.height), white);
                }
                GUI.color = Color.white;
            }
            GUILayout.EndArea();
        }

        // ---------------------------------------------------------------- boarding

        void DrawBoard(float W, float H, float s)
        {
            var b = Boarding.I;
            GUILayout.BeginArea(new Rect(20, 20, 760, 132), panel);
            GUILayout.Label("Boarding action", title);
            GUILayout.Label("WASD move · mouse look · Left-click fast attack (x3 combo) · F strong attack · Shift sprint", small);
            GUILayout.Label("Hold right-click block (tap = parry) · Space jump · Q dodge roll · Middle-click / Tab lock on", small);
            GUILayout.EndArea();
            if (b == null || b.Player == null) return;

            DrawBars(20, H - 100, $"You · {st.Money}g", b.PlayerHp, Boarding.PlayerMaxHp, false);
            // your crew (bottom-left, above your bar)
            for (int i = 0; i < b.Allies.Count; i++)
            {
                var a = b.Allies[i];
                var r = new Rect(20, H - 160 - i * 50, 300, 42);
                GUI.Label(new Rect(r.x + 4, r.y, r.width, 22), a.Alive ? $"{a.name}  {Mathf.CeilToInt(a.hp)}/{a.maxHp}" : $"{a.name}  (down)", small);
                GUI.color = new Color(0, 0, 0, .6f);
                GUI.DrawTexture(new Rect(r.x + 4, r.y + 24, 220, 8), white);
                GUI.color = PG.Hex(0x4cc26a);
                GUI.DrawTexture(new Rect(r.x + 4, r.y + 24, 220 * Mathf.Clamp01(a.hp / a.maxHp), 8), white);
                GUI.color = Color.white;
            }

            foreach (var a in b.Allies)
                if (a.Alive) Bar(a.t.position + Vector3.up * 2.4f, a.hp, a.maxHp, 0x4cc26a);
            foreach (var e in b.Enemies)
            {
                if (!e.Alive) continue;
                var head = e.t.position + Vector3.up * 2.6f * e.t.localScale.y;
                Bar(head, e.hp, e.maxHp, 0xe2483d);
                // telegraph: a red "!" over anyone winding up an attack on you
                if (e.state == Boarding.FState.Windup && e.target == b.Player)
                    WorldLabel(head + Vector3.up * .45f, "!", new Color(1f, .25f, .2f), 44);
                if (e == b.LockTarget) WorldLabel(head + Vector3.up * .45f, "▼", Color.white, 26);
            }
            foreach (var ft in b.Texts)
            {
                var c = ft.color;
                c.a = 1 - ft.t;
                WorldLabel(ft.worldPos + Vector3.up * ft.t * .8f, ft.text, c, 26);
            }
            if (b.Player.hitFlash > 0)
            {
                GUI.color = new Color(.8f, 0, 0, b.Player.hitFlash * .6f);
                GUI.DrawTexture(new Rect(0, 0, W, H), white);
                GUI.color = Color.white;
            }
        }

        GUIStyle worldText;

        void WorldLabel(Vector3 pos, string text, Color c, int size)
        {
            var sp = cam.WorldToScreenPoint(pos);
            if (sp.z <= 0) return;
            float s = Screen.height / 1080f;
            if (worldText == null) worldText = new GUIStyle { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            worldText.fontSize = size;
            var r = new Rect(sp.x / s - 150, (Screen.height - sp.y) / s - 25, 300, 50);
            worldText.normal.textColor = new Color(0, 0, 0, c.a * .7f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, worldText);
            worldText.normal.textColor = c;
            GUI.Label(r, text, worldText);
        }

        static void ShadowLabel(Rect r, string text, GUIStyle style)
        {
            var sh = new GUIStyle(style) { normal = { textColor = new Color(0, 0, 0, .6f) } };
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, sh);
            GUI.Label(r, text, style);
        }

        static string WeatherLabel(SkyWeather.Weather w) =>
            w == SkyWeather.Weather.Fog ? "fog" : w == SkyWeather.Weather.Storm ? "storm" : "clear";
    }
}
