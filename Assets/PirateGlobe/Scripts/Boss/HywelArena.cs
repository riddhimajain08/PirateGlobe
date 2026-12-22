using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// The lava arena under Cinder Maw and Hywel, the head pirate (entered through the hole in the cave).
    /// Hywel telegraphs four attacks: slash, smash (red ring), sweep (big red ring) and a dashing lunge
    /// (red flash, can't be blocked - dodge it). Parries break his posture; a broken posture opens him to a
    /// deathblow. Below half health the lava erupts around you. Knock him off the edge and he's done;
    /// fall in yourself and the fight restarts. Win: the chest, Hywel's Hook, and Cinder Maw is yours.
    /// Ported from the LAVA ARENA / HYWEL / CHEST / VICTORY sections of the prototype.
    /// </summary>
    [DefaultExecutionOrder(150)] // after SkyWeather, so the arena's lighting wins
    public class HywelArena : MonoBehaviour
    {
        public static HywelArena I { get; private set; }

        public const float PR = 30f, Spawn = 19f;
        public const float MaxHp = 36f;
        static readonly Vector3 Origin = new Vector3(0, -6000, 0);

        public Transform Root { get; private set; }
        public bool FightOn { get; private set; }
        public float Hp { get; private set; }
        public float Trail { get; private set; }
        public float Posture { get; private set; }
        public float PostureMax { get; private set; } = 140;
        public bool Stunned => stun > 0;
        public bool BossAlive => boss != null && boss.gameObject.activeSelf && Hp > 0 && !dead;
        public Vector3 BossLocal => boss != null ? boss.localPosition : Vector3.zero;
        public float LavaSink { get; private set; }
        public bool Danger => dng > 0;
        public Transform BossT => boss;

        PGAssets assets;
        LandPlayer lp;
        PirateState st;
        Transform boss, hook, ring, chestG, chestLid, chestRewards, flagG, flagCloth;
        Animator bossAnim;
        Material lavaMat, ringMat;
        Light sunLight;

        enum HS { Idle, Wind, Dash, Rec }
        HS hs;
        string kind;
        float hsT, wd, cd, stun, postT, dng, erupt, fall, lie, trailHold, lavaT;
        bool p2, dead, fell, dashHit, chestActive, chestOpened, busy;
        int combo;
        Vector3 dashDir;
        float chestT, chestOT;

        class Eruption { public Vector3 p; public float t; public GameObject warn, plume; public Material wm, pm; public bool hit; }
        readonly List<Eruption> eruptions = new List<Eruption>();
        readonly List<(GameObject g, bool on)> pickups = new List<(GameObject, bool)>();

        public void Init(PGAssets assets, Light sun)
        {
            I = this;
            this.assets = assets;
            sunLight = sun;
            st = PirateState.I;
            Build();
            Root.gameObject.SetActive(false);
        }

        // ================================================================ build

        void Build()
        {
            Root = new GameObject("LavaArena").transform;
            Root.position = Origin;

            lavaMat = PGMat.Make("FlatUnlit", PGMat.FlatUnlitShader);
            lavaMat.SetColor("_BaseColor", PG.Hex(0xff7020));
            Parts.Add(Root, MeshKit.Cylinder(104, 104, .2f, 56), lavaMat, new Vector3(0, -2.4f, 0), default, "Lava");
            Parts.Lit(Root, MeshKit.Cylinder(PR, PR + 3, 3.4f, 56), 0x4a4248, new Vector3(0, -1.72f, 0));
            Parts.Lit(Root, MeshKit.Cylinder(PR, PR, .02f, 56), 0x3a3438, new Vector3(0, .01f, 0));
            void FloorRing(float r0, float r1, int c, float y) => Parts.Glow(Root, MeshKit.Ring(r0, r1, 56), c, new Vector3(0, y, 0), new Vector3(Mathf.PI / 2, 0, 0));
            FloorRing(PR - 2.2f, PR - .1f, 0xff4a14, .04f);
            FloorRing(15, 15.5f, 0x8a7a6a, .03f);
            FloorRing(8, 8.4f, 0x8a7a6a, .03f);
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * 6.283f, x = Mathf.Cos(a) * (PR - 1.2f), z = Mathf.Sin(a) * (PR - 1.2f);
                Parts.Lit(Root, MeshKit.Box(.5f, 2.2f, .5f), 0x2a2024, new Vector3(x, 1.1f, z));
                Parts.Glow(Root, MeshKit.Sphere(.55f, 10, 8), 0xff7a20, new Vector3(x, 2.6f, z));
            }

            // cavern shell: dark at the top, glowing red near the lava
            var b = new MeshBuilder();
            const int WS = 36, HS2 = 24;
            Vector3 P(int ii, int jj)
            {
                float th = jj * Mathf.PI / HS2, ph = ii * Mathf.PI * 2f / WS;
                return new Vector3(Mathf.Cos(ph) * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(ph) * Mathf.Sin(th)) * 115f;
            }
            Color Col(Vector3 v)
            {
                float y = v.y + 40, t = Mathf.Clamp01((-y + 30) / 110f);
                return new Color(.07f + t * .55f, .04f + t * .2f, .04f + t * .06f).linear;
            }
            for (int j = 0; j < HS2; j++)
                for (int i = 0; i < WS; i++)
                {
                    var a = P(i, j); var bb = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1);
                    var mid = -(a + bb + c + d);
                    b.Tri(a, bb, c, mid, Col(a), Col(bb), Col(c));
                    b.Tri(a, c, d, mid, Col(a), Col(c), Col(d));
                }
            Parts.Add(Root, b.ToMesh("Cavern"), PGMat.Unlit(Color.white), new Vector3(0, 40, 0), default, "Cavern");
            for (int i = 0; i < 26; i++)
            {
                float a = Random.value * 6.283f, r = 15 + Random.value * 80, h = 8 + Random.value * 16;
                var y = Mathf.Sqrt(Mathf.Max(1, 115 * 115 - r * r)) + 40 - h * .5f - 4;
                Parts.Lit(Root, MeshKit.Cone(1.8f + Random.value * 2.2f, h, 7), 0x2a2226, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), new Vector3(Mathf.PI, 0, 0));
            }

            // health flasks
            foreach (var q in new[] { new Vector2(-15, 9), new Vector2(15, 9) })
            {
                var g = Parts.Group(Root, "HealthFlask", new Vector3(q.x, 0, q.y));
                Parts.Glow(g, MeshKit.Cylinder(.34f, .44f, .9f, 12), 0xb02020, new Vector3(0, 1.5f, 0));
                Parts.Lit(g, MeshKit.Cylinder(.14f, .14f, .4f, 8), 0x3a2410, new Vector3(0, 2.15f, 0));
                Parts.Glow(g, MeshKit.Ring(.9f, 1.15f, 28), 0xff5050, new Vector3(0, .06f, 0), new Vector3(Mathf.PI / 2, 0, 0));
                pickups.Add((g.gameObject, true));
            }

            // telegraph ring under Hywel
            ringMat = PGMat.Particle(Texture2D.whiteTexture, new Color(1, .19f, .06f, .5f));
            ring = Parts.Add(Root, MeshKit.Ring(.93f, 1f, 56), ringMat, Vector3.zero, new Vector3(Mathf.PI / 2, 0, 0), "AttackRing").transform;
            Parts.Add(ring, MeshKit.Ring(0f, .93f, 56), ringMat, Vector3.zero, default, "Fill");
            ring.gameObject.SetActive(false);

            // Hywel: the captain model, huge, in a dark red coat, with his hook
            var go = CombatKit.Spawn(assets != null ? assets.captain : null, Root, assets, 0x5a1a1a, true, 2.5f);
            go.name = "Hywel";
            boss = go.transform;
            bossAnim = go.GetComponentInChildren<Animator>();
            hook = CombatKit.SpawnWeapon(Weapons.Prefab(Weapons.Hook, assets), Root, 2.2f * CombatKit.HumanScale);

            // victory flag
            Parts.Lit(Root, MeshKit.Cylinder(.18f, .22f, 13, 10), 0x3a2410, new Vector3(-10, 6.5f, 3));
            Parts.Lit(Root, MeshKit.Sphere(.38f, 10, 8), 0xc9a14a, new Vector3(-10, 13.2f, 3));
            flagG = Parts.Group(Root, "VictoryFlag", new Vector3(-10, 1.4f, 3));
            flagCloth = Parts.Lit(flagG, MeshKit.Box(4.4f, 2.75f, .05f), 0x1f56b8, new Vector3(2.3f, 0, 0)).transform;
            Parts.Glow(flagCloth, MeshKit.Sphere(.5f, 10, 8), 0xffffff, new Vector3(0, .1f, .05f));
            flagG.gameObject.SetActive(false);

            BuildChest();
        }

        void BuildChest()
        {
            chestG = Parts.Group(Root, "Chest", new Vector3(0, 0, 3));
            if (assets != null && assets.treasureChest != null)
            {
                var m = ShipSailing.FitModel(assets.treasureChest, 2.6f, 0, 0);
                m.SetParent(chestG, false);
                chestLid = null;
            }
            else
            {
                Parts.Lit(chestG, MeshKit.Box(2.4f, 1.1f, 1.5f), 0x6b4a2b, new Vector3(0, .55f, 0));
                foreach (float x in new[] { -.9f, .9f }) Parts.Lit(chestG, MeshKit.Box(.18f, 1.14f, 1.56f), 0xc9a14a, new Vector3(x, .57f, 0));
                chestLid = Parts.Group(chestG, "Lid", new Vector3(0, 1.1f, -.75f));
                Parts.Lit(chestLid, MeshKit.Box(2.4f, .4f, 1.56f), 0x7a5535, new Vector3(0, .2f, .78f));
            }
            chestRewards = Parts.Group(chestG, "Rewards", new Vector3(0, 1.5f, 0));
            Parts.Glow(chestRewards, MeshKit.Ring(.18f, .26f, 18), 0xf0c040, new Vector3(0, .3f, 0));         // key ring
            Parts.Glow(chestRewards, MeshKit.Box(.1f, .7f, .1f), 0xf0c040, new Vector3(0, -.15f, 0));          // key shaft
            Parts.Lit(chestRewards, MeshKit.Cylinder(.14f, .14f, .9f, 12), 0xe8d9a8, new Vector3(.9f, 0, 0), new Vector3(0, 0, Mathf.PI / 2)); // map
            var hk = CombatKit.SpawnWeapon(Weapons.Prefab(Weapons.Hook, assets), chestRewards, .9f);
            if (hk != null) hk.localPosition = new Vector3(-.9f, 0, 0);
            chestG.gameObject.SetActive(false);
        }

        // ================================================================ enter / leave

        public void Enter()
        {
            if (busy || Cutscene.Active) return;
            StartCoroutine(EnterRoutine());
        }

        IEnumerator EnterRoutine()
        {
            busy = true;
            lp = LandPlayer.I;
            st.Busy = true;
            SeaHUD.FadeTo(1);
            yield return new WaitForSeconds(.6f);
            Root.gameObject.SetActive(true);
            lp.InArena = true;
            lp.SetParentRoot();
            lp.Place(0, Spawn, Mathf.PI);
            chestActive = false;
            chestG.gameObject.SetActive(false);
            flagG.gameObject.SetActive(false);
            ResetFight();
            FightOn = false;
            yield return new WaitForSeconds(.45f);
            SeaHUD.FadeTo(0);
            st.Busy = false;
            busy = false;
            IntroScene();
        }

        void Leave()
        {
            StartCoroutine(LeaveRoutine());
        }

        IEnumerator LeaveRoutine()
        {
            busy = true;
            st.Busy = true;
            SeaHUD.FadeTo(1);
            yield return new WaitForSeconds(.6f);
            FightOn = false;
            ClearEruptions();
            lp.InArena = false;
            lp.SetParentRoot();
            lp.Place(LandWorld.Hole.x, LandWorld.Hole.y + 4, 0);
            Root.gameObject.SetActive(false);
            yield return new WaitForSeconds(.4f);
            SeaHUD.FadeTo(0);
            st.Busy = false;
            busy = false;
            SeaHUD.Toast("You climb back out. Cinder Maw is yours.");
        }

        void ResetFight()
        {
            Hp = Trail = MaxHp;
            Posture = 0;
            PostureMax = 140;
            stun = dng = fall = lie = 0;
            dead = fell = p2 = false;
            hs = HS.Idle;
            hsT = 0;
            cd = 2;
            erupt = 3;
            combo = 0;
            boss.gameObject.SetActive(true);
            if (hook != null) hook.gameObject.SetActive(true);
            boss.localPosition = new Vector3(0, 0, -9);
            boss.localRotation = Quaternion.identity;
            ring.gameObject.SetActive(false);
            ClearEruptions();
            for (int i = 0; i < pickups.Count; i++) { pickups[i].g.SetActive(true); pickups[i] = (pickups[i].g, true); }
        }

        /// <summary>After you're beaten (or fall in): back to the start of the fight.</summary>
        public void Respawn()
        {
            LavaSink = 0;
            lavaT = 0;
            lp.Place(0, Spawn, Mathf.PI);
            ResetFight();
            FightOn = true;
            SeaHUD.Toast("Hywel recovers. The fight begins again.");
        }

        public bool Blocked(float ox, float oz, float nx, float nz)
        {
            float dn = Mathf.Sqrt(nx * nx + nz * nz), dc = Mathf.Sqrt(ox * ox + oz * oz);
            if (dn > PR - 1.4f && dn > dc) return true;
            if (BossAlive)
            {
                float bn = new Vector2(nx - boss.localPosition.x, nz - boss.localPosition.z).magnitude;
                float bo = new Vector2(ox - boss.localPosition.x, oz - boss.localPosition.z).magnitude;
                if (bn < 4.4f && bn < bo) return true;
            }
            return false;
        }

        /// <summary>Called while you're being knocked back: off the edge means the lava.</summary>
        public void CheckEdge(Vector3 p)
        {
            if (lavaT > 0) return;
            if (new Vector2(p.x, p.z).magnitude > PR) StartCoroutine(LavaDeath());
        }

        IEnumerator LavaDeath()
        {
            lavaT = 1.4f;
            SeaHUD.Toast("You fell into the lava!");
            CombatKit.Blood(Root.TransformPoint(lp.LocalPos + Vector3.up), 2f);
            float t = 0;
            while (t < 1.1f) { t += Time.deltaTime; LavaSink = Mathf.Min(5, t * 6); if (t > .5f) SeaHUD.FadeTo(1); yield return null; }
            st.Hp = PirateState.MaxHp;
            Respawn();
            SeaHUD.FadeTo(0);
        }

        public bool NearChest(Vector3 p) => chestActive && !chestOpened && !Cutscene.Active && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(chestG.localPosition.x, chestG.localPosition.z)) < 5;

        // ================================================================ cutscenes

        void IntroScene()
        {
            var b = boss.localPosition;
            var pp = lp.LocalPos;
            var bl = new Vector3(b.x, 6.2f, b.z);
            Cutscene.I.Play(new List<Cutscene.Shot>
            {
                Cutscene.LandShot(3.4f, new Vector3(b.x + 16, 2.4f, b.z + 22), new Vector3(b.x + 9, 4, b.z + 14), bl, bl, "Another gull dives into my nest.", "HYWEL, HEAD PIRATE", Root),
                Cutscene.LandShot(2.8f, new Vector3(pp.x + 2.2f, 2.6f, pp.z + 6), new Vector3(pp.x + 1.6f, 2.4f, pp.z + 4.5f), new Vector3(b.x, 5, b.z), new Vector3(b.x, 5, b.z), "Nobody leaves my lava.", "HYWEL", Root),
                Cutscene.LandShot(2.8f, new Vector3(b.x + 4, 6.8f, b.z + 11), new Vector3(b.x + 2.5f, 7, b.z + 8), new Vector3(b.x, 6.6f, b.z), new Vector3(b.x, 6.6f, b.z), "Come. Let me hang you on my hook.", "HYWEL", Root),
            }, () => FightOn = true);
        }

        void VictoryScene()
        {
            var b = boss.localPosition;
            var c = new Vector3(0, 0, 3);
            var pf = new Vector3(-10, 0, 3);
            var flagShot = new Cutscene.Shot
            {
                d = 4.4f, text = "Your flag rises over Cinder Maw.", who = "VICTORY",
                f = u =>
                {
                    flagG.gameObject.SetActive(true);
                    flagG.localPosition = new Vector3(-10, 1.4f + u * 9.4f, 3);
                    return (Root.TransformPoint(new Vector3(pf.x + 8 - u, 2.2f + u * 6, pf.z + 9)), Root.TransformPoint(new Vector3(pf.x, 3 + u * 8, pf.z)), Root.up);
                }
            };
            Cutscene.I.Play(new List<Cutscene.Shot>
            {
                Cutscene.LandShot(3.2f, new Vector3(b.x + 7, 1.3f, b.z + 9), new Vector3(b.x + 5, 1.7f, b.z + 6.5f), new Vector3(b.x, 1, b.z), new Vector3(b.x, 1, b.z),
                    fell ? "The head pirate sinks into his own lava." : "The head pirate lies defeated.", "HYWEL", Root),
                Cutscene.LandOrbit(3.6f, c, 7, 4.5f, 2.6f, 3.4f, .4f, 1.5f, 2.2f, "The pirate lord's treasure: a key, a map, and his hook.", "", Root),
                flagShot,
                Cutscene.LandOrbit(3.4f, Vector3.zero, 24, 28, 11, 16, 2.4f, 3.4f, 2, "Cinder Maw is yours.", "ISLAND CAPTURED", Root),
            }, () =>
            {
                IslandCapture.Capture(Object.FindAnyObjectByType<GlobeWorld>().CinderIndex, true);
                Leave();
            });
        }

        // ================================================================ fight

        /// <summary>Your swing or shot in the arena.</summary>
        public void PlayerHit(Vector3 from, Vector3 fwd, float reach, float arc, float dmg, bool strong, float knock, bool ranged = false)
        {
            if (!BossAlive || fall > 0) return;
            var to = boss.localPosition - from; to.y = 0;
            if (to.magnitude > reach + 3 || (!ranged && Vector3.Angle(fwd, to) > arc + 15) || (ranged && Vector3.Angle(fwd, to) > 26)) return;
            var head = Root.TransformPoint(boss.localPosition + Vector3.up * 8f);
            if (stun > 0 && !ranged)
            {
                Hp -= 6;
                stun = 0;
                Posture = 0;
                CombatKit.Blood(head, 3f);
                lp.Float(head, "DEATHBLOW!", new Color(1f, .3f, .2f));
            }
            else
            {
                Hp -= dmg;
                Posture = Mathf.Min(PostureMax, Posture + (ranged ? 10 : 14 * dmg));
                postT = 0;
                CheckStun();
                CombatKit.Blood(head, 1.6f);
            }
            trailHold = .55f;
            if (Hp <= 0) BossDied();
            else if (knock > 1 && !dead) Push(knock);
        }

        void CheckStun()
        {
            if (Posture >= PostureMax && stun <= 0)
            {
                stun = 2.5f;
                Posture = PostureMax;
                hs = HS.Idle;
                ring.gameObject.SetActive(false);
                dng = 0;
                SeaHUD.Toast("Hywel's guard breaks! Deathblow: attack now!");
            }
        }

        /// <summary>A big knockback (the hook) can throw Hywel into his own lava.</summary>
        void Push(float dist)
        {
            var p = boss.localPosition;
            var dir = p - lp.LocalPos; dir.y = 0;
            dir = dir.sqrMagnitude > .01f ? dir.normalized : Vector3.forward;
            float left = dist;
            while (left > 0 && fall <= 0)
            {
                float stp = Mathf.Min(.5f, left);
                left -= stp;
                p += dir * stp;
                if (new Vector2(p.x, p.z).magnitude > PR - 2) { fall = 1.3f; SeaHUD.Toast("Hywel is knocked into the lava!"); break; }
            }
            boss.localPosition = p;
            hs = HS.Rec;
            hsT = 0;
            cd = 1.2f;
            ring.gameObject.SetActive(false);
            dng = 0;
        }

        void BossDied()
        {
            dead = true;
            Hp = 0;
            stun = 0;
            Posture = 0;
            dng = 0;
            ring.gameObject.SetActive(false);
            ClearEruptions();
            CombatKit.Blood(Root.TransformPoint(boss.localPosition + Vector3.up * 4), 4f);
            SeaHUD.Toast("Hywel falls!");
            chestActive = true;
            chestOpened = false;
            chestT = chestOT = 0;
            chestG.gameObject.SetActive(true);
            chestG.localScale = Vector3.one * .01f;
            chestRewards.gameObject.SetActive(false);
            if (chestLid != null) chestLid.localRotation = Quaternion.identity;
        }

        public void OpenChest()
        {
            if (!chestActive || chestOpened) return;
            chestOpened = true;
            chestOT = 0;
            chestRewards.gameObject.SetActive(true);
            st.Money += 400;
            st.LordKeys++;
            st.MapFrags++;
            st.Owned.Add(Weapons.Hook);
            lp.Equip(Weapons.Hook, true);
            StartCoroutine(AfterChest());
        }

        IEnumerator AfterChest()
        {
            yield return new WaitForSeconds(.3f);
            SeaHUD.Toast("Hywel's Hook, a Pirate Lord's Key, a map fragment and 400 gold!");
            yield return new WaitForSeconds(1.9f);
            VictoryScene();
        }

        void Hit(string k)
        {
            if (st.Mode != GameMode.Land || dead || stun > 0 || lavaT > 0) return;
            float r, dmg, kb; bool un;
            switch (k)
            {
                case "slash": r = 7.6f; dmg = 1; kb = 4.5f; un = false; break;
                case "smash": r = 7.2f; dmg = 2; kb = 5; un = false; break;
                case "lunge": r = 5.4f; dmg = 2; kb = 7; un = true; break;
                default: r = 10.5f; dmg = 1; kb = 13; un = false; break; // sweep
            }
            var dv = lp.LocalPos - boss.localPosition; dv.y = 0;
            if (dv.magnitude > r) return;
            bool parried = lp.TakeHit(boss.localPosition, dmg, un, kb);
            if (parried)
            {
                Posture = Mathf.Min(PostureMax, Posture + 26);
                postT = 0;
                CheckStun();
            }
        }

        void StartAttack(float d)
        {
            float r = Random.value;
            if (d > 8.5f) kind = r < .55f ? "lunge" : "sweep";
            else kind = r < .34f ? "slash" : r < .62f ? "smash" : r < .82f ? "sweep" : "lunge";
            wd = (kind == "slash" ? .8f : kind == "smash" ? 1.25f : kind == "lunge" ? 1f : 1.15f) * (p2 ? .82f : 1f) * 1.15f; // a little slower than the original
            hs = HS.Wind;
            hsT = 0;
            if (kind == "sweep" || kind == "smash")
            {
                float R = kind == "sweep" ? 10.5f : 7.2f;
                ring.gameObject.SetActive(true);
                ring.localScale = Vector3.one * R;
            }
        }

        void Update()
        {
            if (lp == null || !lp.InArena || !Root.gameObject.activeSelf) return;
            float dt = Time.deltaTime;
            lavaT = Mathf.Max(0, lavaT - dt);
            if (lavaT <= 0) LavaSink = 0;
            lavaMat.SetColor("_BaseColor", new Color(1, .62f + .12f * Mathf.Sin(Time.time / .6f), .35f) * PG.Hex(0xffb060));

            // flasks
            for (int i = 0; i < pickups.Count; i++)
            {
                var (g, on) = pickups[i];
                if (!on) continue;
                g.transform.Rotate(0, dt * 100, 0);
                if (st.Hp < PirateState.MaxHp && !Cutscene.Active && Vector2.Distance(new Vector2(lp.LocalPos.x, lp.LocalPos.z), new Vector2(g.transform.localPosition.x, g.transform.localPosition.z)) < 2)
                {
                    pickups[i] = (g, false);
                    g.SetActive(false);
                    st.Hp = Mathf.Min(PirateState.MaxHp, st.Hp + 4);
                    SeaHUD.Toast("Health flask! +4 health");
                }
            }

            // boss bar trail
            if (trailHold > 0) trailHold -= dt; else if (Trail > Hp) Trail = Mathf.Max(Hp, Trail - 45f / 100f * MaxHp * dt);
            if (Trail < Hp) Trail = Hp;

            UpdateEruptions(dt);
            UpdateChest(dt);
            if (ring.gameObject.activeSelf)
            {
                ring.localPosition = new Vector3(boss.localPosition.x, .12f, boss.localPosition.z);
                ringMat.SetColor("_BaseColor", new Color(1, .19f, .06f, .25f + .25f * Mathf.Abs(Mathf.Sin(Time.time / .09f))));
            }
            if (FightOn && !Cutscene.Active) BossAI(dt);
            else CombatKit.SetAnimSpeed(bossAnim, 0);
        }

        void MoveBoss(Vector3 d)
        {
            var n = boss.localPosition + d;
            if (new Vector2(n.x, n.z).magnitude < PR - 7) boss.localPosition = n;
        }

        void BossAI(float dt)
        {
            if (!boss.gameObject.activeSelf) return;
            if (dead)
            {
                lie = Mathf.Min(1, lie + dt * 1.4f);
                boss.localRotation = Quaternion.Euler(0, boss.localEulerAngles.y, 0) * Quaternion.Euler(-lie * 85f, 0, 0);
                CombatKit.SetAnimSpeed(bossAnim, 0);
                return;
            }
            if (fall > 0)
            {
                fall -= dt;
                boss.localPosition += Vector3.down * dt * 5;
                boss.localRotation *= Quaternion.Euler(dt * 90, 0, 0);
                if (fall <= 0) { fell = true; BossDied(); boss.gameObject.SetActive(false); if (hook != null) hook.gameObject.SetActive(false); }
                return;
            }
            // posture slowly recovers when he isn't being pressed
            postT += dt;
            if (stun > 0) { stun -= dt; if (stun <= 0) Posture = 0; CombatKit.SetAnimSpeed(bossAnim, 0); return; }
            if (postT > 1.2f) Posture = Mathf.Max(0, Posture - 8 * dt);
            if (!p2 && Hp <= MaxHp * .5f) { p2 = true; PostureMax = 110; SeaHUD.Toast("Hywel roars! The lava answers him."); }
            if (p2) { erupt -= dt; if (erupt <= 0 && hs != HS.Dash) { erupt = 2.8f + Random.value * 1.6f; SpawnEruption(); } }

            var to = lp.LocalPos - boss.localPosition; to.y = 0;
            float d = Mathf.Max(.01f, to.magnitude);
            var dir = to / d;
            cd -= dt;
            float spd = p2 ? 4.4f : 3.4f, mv = 0;
            switch (hs)
            {
                case HS.Idle:
                    Face(dir, dt, 8);
                    if (d > 7.2f) { MoveBoss(dir * spd * dt); mv = spd; }
                    else if (d < 3) { MoveBoss(-dir * spd * .5f * dt); mv = 1.5f; }
                    if (cd <= 0 && d < 12) StartAttack(d);
                    break;
                case HS.Wind:
                    hsT += dt;
                    if (hsT < wd * .65f) Face(dir, dt, 8);
                    if (kind == "lunge") dng = wd - hsT + .35f;
                    if (hsT >= wd)
                    {
                        if (kind == "lunge") { hs = HS.Dash; hsT = 0; dashDir = boss.forward; dashHit = false; }
                        else { Hit(kind); hs = HS.Rec; hsT = 0; ring.gameObject.SetActive(false); }
                    }
                    break;
                case HS.Dash:
                    hsT += dt;
                    MoveBoss(Root.InverseTransformDirection(dashDir) * 34 * dt);
                    mv = 8;
                    if (!dashHit && d < 5.4f) { dashHit = true; Hit("lunge"); }
                    if (hsT >= .34f) { hs = HS.Rec; hsT = 0; dng = 0; }
                    break;
                case HS.Rec:
                    hsT += dt;
                    if (hsT > .55f)
                    {
                        hs = HS.Idle;
                        if (p2 && combo < 1 && Random.value < .5f) { combo++; cd = .25f; }
                        else { combo = 0; cd = p2 ? 1.2f + Random.value * .7f : 1.9f + Random.value; }
                    }
                    break;
            }
            dng = Mathf.Max(0, dng - (kind == "lunge" ? 0 : dt));
            CombatKit.SetAnimSpeed(bossAnim, mv);
        }

        void Face(Vector3 dir, float dt, float rate)
        {
            if (dir.sqrMagnitude < .001f) return;
            boss.localRotation = Quaternion.RotateTowards(boss.localRotation, Quaternion.LookRotation(dir), rate * Mathf.Rad2Deg * dt);
        }

        void LateUpdate()
        {
            if (lp == null || !lp.InArena) return;
            // dark, red-lit cavern: overrides the outdoor sky settings while you're down here
            RenderSettings.fogColor = PG.Hex(0x2a0a05);
            RenderSettings.fogStartDistance = 40;
            RenderSettings.fogEndDistance = 190;
            var amb = new Color(.45f, .2f, .14f);
            Shader.SetGlobalColor("_PG_Ambient", amb);
            RenderSettings.ambientLight = amb;
            if (sunLight != null) { sunLight.intensity = .35f; sunLight.color = PG.Hex(0xff7a40); sunLight.transform.rotation = Quaternion.Euler(70, 30, 0); }
            Camera.main.backgroundColor = PG.Hex(0x140604);

            if (!boss.gameObject.activeSelf) return;
            float ang = -35f;
            if (hs == HS.Wind) ang = Mathf.Lerp(-35f, kind == "smash" ? -175f : -150f, Mathf.Clamp01(hsT / wd));
            else if (hs == HS.Rec) ang = Mathf.Lerp(-150f, -15f, Mathf.Clamp01(hsT / .2f));
            else if (hs == HS.Dash) ang = -90f;
            if (stun > 0 || dead) ang = -5f;
            CombatKit.PoseArm(boss, bossAnim, hook, ang, false);
        }

        // ---------------------------------------------------------------- eruptions and chest

        void SpawnEruption()
        {
            Vector3 p;
            if (Random.value < .55f) { float a = Random.value * 6.283f, r = Random.value * 5; p = lp.LocalPos + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); }
            else { float a = Random.value * 6.283f, r = 12 + Random.value * 13; p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); }
            float dd = new Vector2(p.x, p.z).magnitude;
            if (dd > PR - 3) p *= (PR - 3) / dd;
            p.y = 0;
            var wm = PGMat.Particle(Texture2D.whiteTexture, new Color(1, .23f, .06f, .5f));
            var warn = Parts.Add(Root, MeshKit.Cylinder(3.6f, 3.6f, .02f, 28), wm, p + Vector3.up * .08f, default, "EruptionWarning");
            eruptions.Add(new Eruption { p = p, warn = warn, wm = wm });
        }

        void ClearEruptions()
        {
            foreach (var e in eruptions)
            {
                if (e.warn != null) Destroy(e.warn);
                if (e.plume != null) Destroy(e.plume);
                if (e.wm != null) Destroy(e.wm);
                if (e.pm != null) Destroy(e.pm);
            }
            eruptions.Clear();
        }

        void UpdateEruptions(float dt)
        {
            for (int i = eruptions.Count - 1; i >= 0; i--)
            {
                var e = eruptions[i];
                e.t += dt;
                if (e.t < 1.3f) { e.wm.SetColor("_BaseColor", new Color(1, .23f, .06f, .3f + .35f * Mathf.Abs(Mathf.Sin(e.t * 9)))); continue; }
                if (e.plume == null)
                {
                    e.wm.SetColor("_BaseColor", new Color(1, .82f, .38f, .6f));
                    e.pm = PGMat.Particle(Texture2D.whiteTexture, new Color(1, .54f, .13f, .85f));
                    e.plume = Parts.Add(Root, MeshKit.Cylinder(2.4f, 3.4f, 1, 16), e.pm, e.p + Vector3.up * .5f, default, "Plume");
                    var dv = lp.LocalPos - e.p; dv.y = 0;
                    if (!e.hit && dv.magnitude < 3.8f && lavaT <= 0) { e.hit = true; lp.TakeHit(e.p, 1, true, 6); }
                }
                float k = (e.t - 1.3f) / .55f;
                float sy = 1 + k * 14;
                e.plume.transform.localScale = new Vector3(1, sy, 1);
                e.plume.transform.localPosition = e.p + Vector3.up * sy * .5f;
                e.pm.SetColor("_BaseColor", new Color(1, .54f, .13f, Mathf.Max(0, .85f - k * .85f)));
                if (k >= 1)
                {
                    Destroy(e.warn); Destroy(e.plume); Destroy(e.wm); Destroy(e.pm);
                    eruptions.RemoveAt(i);
                }
            }
        }

        void UpdateChest(float dt)
        {
            if (!chestActive) return;
            chestT += dt;
            chestG.localScale = Vector3.one * Mathf.Min(1, chestT * 1.5f);
            if (!chestOpened) return;
            chestOT += dt;
            if (chestLid != null) chestLid.localRotation = Quaternion.Euler(-Mathf.Min(1.9f, chestOT * 2.4f) * Mathf.Rad2Deg, 0, 0);
            chestRewards.localPosition = new Vector3(0, 1.5f + Mathf.Min(3.2f, chestOT * 1.6f), 0);
            chestRewards.Rotate(0, dt * 90, 0);
        }
    }
}
