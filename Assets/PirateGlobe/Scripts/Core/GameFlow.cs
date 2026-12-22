using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGlobe
{
    [Serializable]
    public class SaveData
    {
        public long t;
        public int money, maps, pistolAmmo, lordKeys, mapFrags, bandages, rums, cur, crew;
        public float infamy;
        public int[] captured, looted, owned;
        public float[] p, h;
    }

    [Serializable]
    public class GameSettings
    {
        public bool lowQuality;
        public float fov = 60;
        public bool radar = true, hints = true;
    }

    /// <summary>
    /// Title screen, pause menu (Esc), 3 save slots with autosave every 25 s, settings, the objective
    /// line and the opening cutscene. Ported from the MENUS, SETTINGS, SAVE / LOAD, OBJECTIVES section.
    /// </summary>
    [DefaultExecutionOrder(210)]
    public class GameFlow : MonoBehaviour
    {
        public static GameFlow I { get; private set; }
        public enum State { Title, Play, Paused }

        public State S { get; private set; } = State.Title;
        public bool Playing => S == State.Play;
        public GameSettings Settings { get; private set; } = new GameSettings();
        public string Objective { get; private set; } = "";

        const int Slots = 3;
        GlobeWorld world;
        ShipSailing ship;
        Camera cam;
        PirateState st;
        string panel = "title", panelFrom = "title", slotMode = "load", msg = "";
        float msgT, saveT = 25, objT;
        int curSlot, armed;
        bool delArmed;
        GUIStyle titleSt, subSt, btnSt, primarySt, labelSt, boxSt, smallSt;
        Texture2D dim;

        public void Init(GlobeWorld world, ShipSailing ship, Camera cam)
        {
            I = this;
            this.world = world;
            this.ship = ship;
            this.cam = cam;
            st = PirateState.I;
            LoadSettings();
            ApplySettings();
        }

        // ================================================================ settings

        static string Dir => Application.persistentDataPath;
        static string SlotPath(int n) => Path.Combine(Dir, $"pirateglobe_slot{n}.json");

        void LoadSettings()
        {
            try { var j = PlayerPrefs.GetString("pg_settings", ""); if (j.Length > 0) Settings = JsonUtility.FromJson<GameSettings>(j); } catch { }
        }

        void ApplySettings()
        {
            cam.fieldOfView = Settings.fov;
            if (world.Clouds != null) world.Clouds.gameObject.SetActive(!Settings.lowQuality);
            try { PlayerPrefs.SetString("pg_settings", JsonUtility.ToJson(Settings)); PlayerPrefs.Save(); } catch { }
        }

        // ================================================================ saves

        static SaveData ReadSlot(int n)
        {
            try { return File.Exists(SlotPath(n)) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(SlotPath(n))) : null; }
            catch { return null; }
        }

        bool HasSave => Enumerable.Range(1, Slots).Any(n => ReadSlot(n) != null);

        public void SaveGame(bool quiet)
        {
            if (curSlot == 0) return;
            try
            {
                var d = new SaveData
                {
                    t = DateTime.Now.Ticks, money = st.Money, infamy = st.Infamy, maps = st.MapsOwned, pistolAmmo = st.PistolAmmo,
                    lordKeys = st.LordKeys, mapFrags = st.MapFrags, bandages = st.Bandages, rums = st.Rums, cur = st.CurWeapon, crew = st.Crew,
                    captured = st.Captured.ToArray(), looted = st.Looted.ToArray(), owned = st.Owned.ToArray(),
                    p = new[] { ship.P.x, ship.P.y, ship.P.z }, h = new[] { ship.H.x, ship.H.y, ship.H.z }
                };
                File.WriteAllText(SlotPath(curSlot), JsonUtility.ToJson(d));
                if (!quiet) Msg("Game saved");
            }
            catch { if (!quiet) Msg("Saving is not available here"); }
        }

        void ResetGame()
        {
            Time.timeScale = 1;
            if (Cutscene.Active) Cutscene.I.End();
            st.ResetAll();
            SeaCombat.I.ResetSea();
            if (LandPlayer.I != null) { LandPlayer.I.CloseUI(); LandPlayer.I.InArena = false; LandPlayer.I.HideBody(); LandPlayer.I.Equip(0, false); }
            if (HywelArena.I != null) HywelArena.I.Root.gameObject.SetActive(false);
            for (int i = 0; i < world.Islands.Count; i++) world.RefreshFlag(i);
            LandWorld.I?.RefreshFlags();
            ship.Spawn();
            ship.Hull = ShipSailing.MaxHull;
            ship.Speed = 0;
        }

        bool LoadGame(int n)
        {
            var s = ReadSlot(n);
            if (s == null) return false;
            ResetGame();
            st.Money = s.money; st.Infamy = s.infamy; st.MapsOwned = s.maps; st.PistolAmmo = s.pistolAmmo;
            st.LordKeys = s.lordKeys; st.MapFrags = s.mapFrags; st.Bandages = s.bandages; st.Rums = s.rums; st.Crew = s.crew;
            foreach (var i in s.captured ?? new int[0]) if (i >= 0 && i < world.Islands.Count) st.Captured.Add(i);
            foreach (var i in s.looted ?? new int[0]) st.Looted.Add(i);
            st.Owned.Clear();
            foreach (var i in s.owned ?? new[] { 0 }) st.Owned.Add(i);
            if (!st.Owned.Contains(0)) st.Owned.Add(0);
            LandPlayer.I?.Equip(st.Owned.Contains(s.cur) ? s.cur : 0, false);
            for (int i = 0; i < world.Islands.Count; i++) world.RefreshFlag(i);
            if (s.p != null && s.p.Length == 3) { ship.P = new Vector3(s.p[0], s.p[1], s.p[2]).normalized; ship.H = new Vector3(s.h[0], s.h[1], s.h[2]); ship.Place(); }
            ship.Snap = true;
            return true;
        }

        void StartGame(bool cont, int slot)
        {
            curSlot = slot;
            if (cont) { if (!LoadGame(slot)) ResetGame(); }
            else { ResetGame(); SaveGame(true); }
            S = State.Play;
            panel = "title";
            saveT = 25;
            objT = 0;
            SeaHUD.Toast(cont ? "Welcome back, captain" : "Sail to Cinder Maw. Follow the objective at the top.");
            if (!cont)
                Cutscene.I.Play(new List<Cutscene.Shot>
                {
                    Cutscene.SeaOrbit(4.8f, 70, 55, 22, 16, .3f, 1f, "The sea has no edges. Only horizons.", "PROLOGUE"),
                    Cutscene.SeaOrbit(4.8f, 34, 26, 9, 6, 1f, 1.9f, "Thirty islands. Each ruled by a pirate lord, each watched by the Marine fleet.", ""),
                    Cutscene.SeaOrbit(4.4f, 44, 30, 8, 10, 1.9f, 2.6f, "Sail to Cinder Maw. Take it. Make a name the Marines cannot ignore.", ""),
                });
        }

        void Pause()
        {
            S = State.Paused;
            panel = "pause";
            Time.timeScale = 0;
            SaveGame(true);
        }

        void Resume()
        {
            S = State.Play;
            Time.timeScale = 1;
        }

        void ToTitle()
        {
            SaveGame(true);
            Time.timeScale = 1;
            if (Cutscene.Active) Cutscene.I.End();
            if (st.Mode == GameMode.Land && LandPlayer.I != null) { LandPlayer.I.CloseUI(); LandPlayer.I.InArena = false; LandPlayer.I.HideBody(); if (HywelArena.I != null) HywelArena.I.Root.gameObject.SetActive(false); }
            st.Mode = GameMode.Sea;
            st.Busy = false;
            ship.Snap = true;
            S = State.Title;
            panel = "title";
        }

        void Msg(string m) { msg = m; msgT = 2.2f; }

        // ================================================================ update

        void Update()
        {
            msgT -= Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !Cutscene.Active)
            {
                if (S == State.Play)
                {
                    bool uiOpen = st.Mode == GameMode.Land && LandPlayer.I != null && LandPlayer.I.UIOpen;
                    if (!uiOpen && st.Mode != GameMode.Board && !st.Busy) Pause();
                }
                else if (S == State.Paused) { if (panel != "pause") panel = "pause"; else Resume(); }
                else if (panel != "title") panel = "title";
            }
            if (S != State.Play)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (S == State.Play)
            {
                saveT -= Time.deltaTime;
                if (saveT <= 0) { saveT = 25; if (st.Mode != GameMode.Board) SaveGame(true); }
                objT -= Time.deltaTime;
                if (objT <= 0) { objT = .5f; Objective = MakeObjective(); }
            }
        }

        void LateUpdate()
        {
            if (S != State.Title || Cutscene.Active) return;
            // title camera: slow orbit around your ship
            float a = Time.time * .1f;
            var p = ship.P; var h = ship.H; var x = Vector3.Cross(p, h);
            cam.transform.position = ship.transform.position + p * 16 + h * Mathf.Cos(a) * 55 + x * Mathf.Sin(a) * 55;
            cam.transform.rotation = Quaternion.LookRotation(ship.transform.position + p * 5 - cam.transform.position, p);
        }

        string MakeObjective()
        {
            int cin = world.CinderIndex;
            var lw = LandWorld.I;
            var o = lw != null ? lw.Island : null;
            bool land = st.Mode == GameMode.Land;
            if (st.Mode == GameMode.Board) return "Defeat the crew";
            if (!st.Captured.Contains(cin))
            {
                if (land && o != null && o.cinder)
                {
                    var lp = LandPlayer.I;
                    if (lp.InArena) return "Defeat Hywel, the head pirate";
                    float z = lp.LocalPos.z;
                    if (z > 30) return "Walk north into Cinder Port. Brann's shop (west side) sells weapons";
                    if (z > -24) return "Take the jungle path north. Press C to crouch and hide behind cover";
                    if (z > -112) return "Sneak past the guards (C) or fight through. Reach the cave at the volcano's foot";
                    return "Reach the hole at the end of the cave and press E";
                }
                if (land) return "Press E at your ship to sail again";
                return PG.SurfaceDist(ship.P, world.Cinder.n) < 260
                    ? "Sail to Cinder Port on the south coast and press E to dock"
                    : "Sail to Cinder Maw: follow the smoke column and the radar";
            }
            if (land && o != null && !st.Captured.Contains(lw.IslandIndex) && !o.friendly) return "Defeat the boss to capture " + o.name;
            return $"Capture the islands ({st.Captured.Count} / {PG.N}) · green = friendly shop, gold = treasure (needs a map)";
        }

        // ================================================================ menus (IMGUI)

        void Styles()
        {
            if (titleSt != null) return;
            dim = new Texture2D(1, 1); dim.SetPixel(0, 0, new Color(0, .03f, .07f, .72f)); dim.Apply();
            var panelBg = new Texture2D(1, 1); panelBg.SetPixel(0, 0, new Color(.05f, .09f, .14f, .92f)); panelBg.Apply();
            var btnBg = new Texture2D(1, 1); btnBg.SetPixel(0, 0, new Color(1, 1, 1, .1f)); btnBg.Apply();
            var btnHover = new Texture2D(1, 1); btnHover.SetPixel(0, 0, new Color(1, 1, 1, .22f)); btnHover.Apply();
            var prim = new Texture2D(1, 1); prim.SetPixel(0, 0, new Color(.95f, .71f, .2f, .95f)); prim.Apply();
            titleSt = new GUIStyle { fontSize = 58, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, .9f, .62f) } };
            subSt = new GUIStyle { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = new Color(.85f, .9f, 1f) } };
            labelSt = new GUIStyle { fontSize = 20, wordWrap = true, normal = { textColor = Color.white } };
            smallSt = new GUIStyle(labelSt) { fontSize = 17, normal = { textColor = new Color(.8f, .85f, .92f) } };
            boxSt = new GUIStyle { normal = { background = panelBg }, padding = new RectOffset(30, 30, 26, 26) };
            btnSt = new GUIStyle { fontSize = 22, alignment = TextAnchor.MiddleCenter, fixedHeight = 50, margin = new RectOffset(0, 0, 6, 6),
                normal = { background = btnBg, textColor = Color.white }, hover = { background = btnHover, textColor = Color.white }, active = { background = btnHover, textColor = Color.white } };
            primarySt = new GUIStyle(btnSt) { fontStyle = FontStyle.Bold, normal = { background = prim, textColor = new Color(.1f, .07f, .02f) }, hover = { background = prim, textColor = Color.black } };
        }

        void OnGUI()
        {
            if (S == State.Play) return;
            Styles();
            GUI.depth = -10;
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float W = Screen.width / s, H = 1080;
            if (S == State.Paused || panel != "title") GUI.DrawTexture(new Rect(0, 0, W, H), dim);
            float pw = panel == "controls" ? 900 : 560;
            GUILayout.BeginArea(new Rect((W - pw) / 2, panel == "title" ? 240 : 140, pw, 820));
            GUILayout.BeginVertical(boxSt);
            switch (panel)
            {
                case "title": TitlePanel(); break;
                case "pause": PausePanel(); break;
                case "slots": SlotsPanel(); break;
                case "controls": ControlsPanel(); break;
                case "settings": SettingsPanel(); break;
                case "about": AboutPanel(); break;
            }
            if (msgT > 0) GUILayout.Label(msg, subSt);
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        void Open(string p) { panelFrom = panel; panel = p; }

        void TitlePanel()
        {
            GUILayout.Label("PIRATE GLOBE", titleSt, GUILayout.Height(90));
            GUILayout.Label("Sail a world of thirty islands. Take them all.", subSt);
            GUILayout.Space(18);
            bool has = HasSave;
            if (has && GUILayout.Button("Load Game", primarySt)) { slotMode = "load"; armed = 0; Open("slots"); }
            if (GUILayout.Button("New Game", has ? btnSt : primarySt)) { slotMode = "new"; armed = 0; Open("slots"); }
            if (GUILayout.Button("Controls", btnSt)) Open("controls");
            if (GUILayout.Button("Settings", btnSt)) Open("settings");
            if (GUILayout.Button("About", btnSt)) Open("about");
            GUILayout.Space(8);
            GUILayout.Label("Esc pauses the game once you are sailing", smallSt);
        }

        void PausePanel()
        {
            GUILayout.Label("PAUSED", titleSt, GUILayout.Height(80));
            if (GUILayout.Button("Resume", primarySt)) Resume();
            if (GUILayout.Button("Save Game", btnSt)) { slotMode = "save"; armed = 0; Open("slots"); }
            if (GUILayout.Button("Load Game", btnSt)) { slotMode = "load"; armed = 0; Open("slots"); }
            if (GUILayout.Button("Controls", btnSt)) Open("controls");
            if (GUILayout.Button("Settings", btnSt)) Open("settings");
            if (GUILayout.Button("Quit to Title", btnSt)) ToTitle();
        }

        void SlotsPanel()
        {
            GUILayout.Label(slotMode == "load" ? "LOAD GAME" : slotMode == "save" ? "SAVE GAME" : "NEW GAME", titleSt, GUILayout.Height(80));
            GUILayout.Label(slotMode == "new" ? "Pick a slot for your new voyage" : slotMode == "save" ? "Pick a slot to save into" : "Pick a voyage to continue", subSt);
            GUILayout.Space(10);
            for (int n = 1; n <= Slots; n++)
            {
                var s = ReadSlot(n);
                string info = s != null ? $"Gold {s.money} · Captured {(s.captured ?? new int[0]).Length} / {PG.N} · {new DateTime(s.t):MMM d, HH:mm}" : "Empty";
                if (armed == n) info = "Overwrite? Click again";
                GUILayout.BeginHorizontal();
                GUI.enabled = !(slotMode == "load" && s == null);
                if (GUILayout.Button($"Slot {n}{(n == curSlot && S != State.Title ? " (current)" : "")}  ·  {info}", btnSt, GUILayout.Width(s != null ? 400 : 500))) PickSlot(n, s);
                GUI.enabled = true;
                if (s != null && GUILayout.Button(armed == -n ? "Sure?" : "Delete", btnSt))
                {
                    if (armed != -n) armed = -n;
                    else { armed = 0; try { File.Delete(SlotPath(n)); } catch { } }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(10);
            if (GUILayout.Button("Back", btnSt)) panel = panelFrom;
        }

        void PickSlot(int n, SaveData s)
        {
            if (slotMode == "load") { StartGame(true, n); return; }
            if (s != null && !(slotMode == "save" && n == curSlot) && armed != n) { armed = n; return; }
            armed = 0;
            if (slotMode == "new") { StartGame(false, n); return; }
            curSlot = n;
            SaveGame(false);
        }

        void ControlsPanel()
        {
            GUILayout.Label("CONTROLS", titleSt, GUILayout.Height(80));
            GUILayout.Label("<b>AT SEA</b>   W/S sail · A/D turn · mouse aim + click or Space fire cannons · E dock / go ashore · B board a pirate ship · V camera · P pay a bribe · U surrender an island", labelStRich());
            GUILayout.Space(8);
            GUILayout.Label("<b>ON LAND & BOARDING</b>   WASD move · mouse look · Shift sprint · C crouch (sneak, hide behind cover and in grass) · left-click fast attack (x3 combo) or shoot · F strong attack · hold right-click block (tap just before a hit to parry) · Space jump (attack in mid-air = double damage) · Q dodge roll · Tab / middle-click lock on · E talk, shop, doors, board your ship", labelStRich());
            GUILayout.Space(8);
            GUILayout.Label("<b>STEALTH</b>   Attack an unaware guard from behind for a silent takedown. Break a boss's guard with parries, then strike for a deathblow.", labelStRich());
            GUILayout.Space(8);
            GUILayout.Label("<b>ITEMS</b>   1-9 or mouse wheel pick a weapon · H bandage · J rum · shops: click an item or press its number", labelStRich());
            GUILayout.Space(10);
            if (GUILayout.Button("Back", btnSt)) panel = panelFrom;
        }

        GUIStyle rich;
        GUIStyle labelStRich() { if (rich == null) rich = new GUIStyle(labelSt) { richText = true }; return rich; }

        void SettingsPanel()
        {
            GUILayout.Label("SETTINGS", titleSt, GUILayout.Height(80));
            bool changed = false;
            if (GUILayout.Button("Quality: " + (Settings.lowQuality ? "Low (faster)" : "High"), btnSt)) { Settings.lowQuality = !Settings.lowQuality; changed = true; }
            GUILayout.Label($"Field of view: {Settings.fov:0}", labelSt);
            float f = GUILayout.HorizontalSlider(Settings.fov, 50, 100);
            if (Mathf.Abs(f - Settings.fov) > .01f) { Settings.fov = Mathf.Round(f); changed = true; }
            GUILayout.Space(10);
            if (GUILayout.Button("Radar: " + (Settings.radar ? "On" : "Off"), btnSt)) { Settings.radar = !Settings.radar; changed = true; }
            if (GUILayout.Button("Key hints: " + (Settings.hints ? "On" : "Off"), btnSt)) { Settings.hints = !Settings.hints; changed = true; }
            if (GUILayout.Button(delArmed ? "Click again to delete ALL saves" : "Delete all saves", btnSt))
            {
                if (!delArmed) delArmed = true;
                else { delArmed = false; for (int n = 1; n <= Slots; n++) try { File.Delete(SlotPath(n)); } catch { } Msg("Saves deleted"); }
            }
            if (changed) ApplySettings();
            if (GUILayout.Button("Back", btnSt)) { delArmed = false; panel = panelFrom; }
        }

        void AboutPanel()
        {
            GUILayout.Label("ABOUT", titleSt, GUILayout.Height(80));
            GUILayout.Label("A pirate sandbox: a seamless globe, thirty islands, Witcher-style sword fights, cannon battles, boarding, stealth, and a volcano boss.", subSt);
            GUILayout.Space(8);
            GUILayout.Label("Built in Unity from the Pirate Globe prototype. Your game saves automatically.", smallSt);
            GUILayout.Space(10);
            if (GUILayout.Button("Back", btnSt)) panel = panelFrom;
        }
    }
}
