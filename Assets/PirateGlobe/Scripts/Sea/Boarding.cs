using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGlobe
{
    /// <summary>
    /// Boarding: grapple a pirate ship (B, within ~14 m), fight its crew on deck, win the ship.
    /// Fights play like The Witcher 3: enemies circle and take turns (only one attacks you at a time),
    /// every attack is telegraphed, and you can dodge-roll, block, parry, fast or strong attack.
    /// Two of your crew fight beside you.
    ///
    /// Controls: WASD move (relative to the camera), mouse look, left-click fast attack (chain up to 3),
    /// Q strong attack, hold right-click block (tap just before a hit lands to parry), Space dodge roll,
    /// Shift sprint, middle-click or Tab lock on.
    /// </summary>
    public class Boarding : MonoBehaviour
    {
        public static Boarding I { get; private set; }

        public enum Team { Player, Ally, Enemy }
        public enum FState { Idle, Circle, Approach, Windup, Recover, Stagger, Down }

        public class Fighter
        {
            public Team team;
            public string name;
            public Transform t;
            public Animator anim;
            public Transform sword;
            public float hp, maxHp;
            public FState state;
            public float stateT, cd, dead, hitFlash, retarget, moveSpeed;
            public Fighter target;
            public bool token;
            public float circleDir = 1;
            public Quaternion deathRot;
            public bool Alive => hp > 0;
            public Vector3 Pos => t.localPosition;
        }

        public struct FloatText { public Vector3 worldPos; public string text; public float t; public Color color; }

        public readonly List<Fighter> Enemies = new List<Fighter>();
        public readonly List<Fighter> Allies = new List<Fighter>();
        public readonly List<FloatText> Texts = new List<FloatText>();
        public Fighter Player { get; private set; }
        public Fighter LockTarget { get; private set; }
        public int PlayerHp => Player != null ? Mathf.CeilToInt(Player.hp) : 0;
        public const int PlayerMaxHp = 10;

        // --- tuning (made forgiving on purpose)
        const float EnemyWindup = .65f;     // time you get to react to an attack
        const float EnemyRecover = .55f;
        const float ParryWindow = .3f;      // block this close before a hit lands = parry
        const float AllyWindup = .35f;
        const float RingDistance = 4.2f;    // enemies without a turn wait this far away
        static readonly string[] AllyNames = { "Bosun Reyes", "Gunner Mabry" };
        static readonly int[] AllyJacket = { 0x2f5d8c, 0x3f7a3a };

        static readonly Vector3 Origin = new Vector3(0, 5000, 0);
        const float DeckY = .23f;

        ShipSailing ship;
        Camera cam;
        PGAssets assets;
        PirateState st;
        Transform arena, actors;
        SeaShip target;
        bool ending, blockHeld, hardLock;
        float camYaw, blockStart = -9, playerAnimSpeed, jumpY, jumpV;
        bool atkAir;
        Vector3 camVel;

        // player action state
        enum Atk { None, Fast, Strong }
        Atk atk;
        float atkT, atkDur, atkHitAt, rollT, rollCd;
        int combo;
        bool atkResolved;
        Vector3 rollDir;

        public void Init(ShipSailing ship, Camera cam, PGAssets assets)
        {
            I = this;
            this.ship = ship;
            this.cam = cam;
            this.assets = assets;
            st = PirateState.I;
        }

        // ================================================================ start / end

        public void TryBoard()
        {
            if (st.Mode != GameMode.Sea || st.Busy) return;
            SeaShip best = null;
            float bd = 14;
            foreach (var s in SeaCombat.I.Pirates)
                if (s.d < bd && s.hp > 0) { bd = s.d; best = s; }
            if (best == null) { SeaHUD.Toast("No pirate ship close enough to board (get within about 14)"); return; }
            SeaHUD.Toast("Grappling hooks away!");
            StartCoroutine(StartBoard(best));
        }

        IEnumerator StartBoard(SeaShip s)
        {
            st.Busy = true;
            target = s;
            SeaHUD.FadeTo(1);
            yield return new WaitForSeconds(.7f);

            st.Mode = GameMode.Board;
            ship.Speed = 0;
            BuildArena();
            ClearActors();
            actors = Parts.Group(arena, "Actors");

            Player = SpawnFighter(Team.Player, "You", assets != null ? assets.PlayerModel : null, new Vector3(0, 0, 9), 0x8b1a1a);
            Player.hp = Player.maxHp = PlayerMaxHp;
            for (int i = 0; i < 2; i++)
            {
                var a = SpawnFighter(Team.Ally, AllyNames[i], assets != null ? assets.captain : null,
                                     new Vector3(i == 0 ? -2.6f : 2.6f, 0, 8), AllyJacket[i]);
                a.hp = a.maxHp = 6;
                a.cd = .5f + i * .6f;
                DressAlly(a, AllyJacket[i]);
                Allies.Add(a);
            }

            // crew spread over the front half of the deck, at least 2.8 m apart
            int n = 4 + Random.Range(0, 2);
            var spots = new List<Vector3>();
            for (int tries = 0; spots.Count < n && tries < 400; tries++)
            {
                var c = new Vector3(Random.Range(-5.5f, 5.5f), 0, Random.Range(-7.5f, 1.5f));
                if (Blocked(c)) continue;
                bool ok = true;
                foreach (var o in spots) if ((o - c).sqrMagnitude < 2.8f * 2.8f) { ok = false; break; }
                if (ok) spots.Add(c);
            }
            for (int i = 0; i < spots.Count; i++)
            {
                var e = SpawnFighter(Team.Enemy, "Pirate", assets != null ? assets.crew : null, spots[i], 0x4a2a1a);
                e.hp = e.maxHp = 3 + (Random.value < .3f ? 1 : 0);
                e.cd = 1.2f + i * .7f + Random.value; // stagger their first moves
                e.circleDir = Random.value < .5f ? -1 : 1;
                e.state = FState.Circle;
                float sc = .92f + Random.value * .14f;
                e.t.localScale = Vector3.one * sc;
                Enemies.Add(e);
            }

            camYaw = Mathf.PI; // looking toward the crew
            atk = Atk.None;
            atkT = rollT = rollCd = 0;
            combo = 0;
            LockTarget = null;
            hardLock = false;
            ending = false;
            Texts.Clear();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            cam.transform.position = Origin + new Vector3(0, 5, 16);
            SeaHUD.FadeTo(0);
            st.Busy = false;
            SeaHUD.Toast("Board the ship! You and your crew against theirs.");
        }

        IEnumerator Finish(bool win)
        {
            if (ending) yield break;
            ending = true;
            st.Busy = true;
            SeaHUD.FadeTo(1);
            yield return new WaitForSeconds(.65f);
            var bt = target;
            if (win && bt != null && SeaCombat.I.Pirates.Contains(bt))
            {
                SeaCombat.I.AddToFleet(bt);
                st.Money += 60;
                SeaHUD.Toast($"Ship captured! It follows and fires for you. Fleet: {SeaCombat.I.Fleet.Count}");
            }
            else if (!win)
            {
                SeaHUD.Toast("You were driven back!");
                ship.Hull = Mathf.Max(1, ship.Hull - 1);
            }
            target = null;
            ClearActors();
            arena.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            st.Mode = GameMode.Sea;
            ship.Snap = true;
            SeaHUD.FadeTo(0);
            st.Busy = false;
        }

        Fighter SpawnFighter(Team team, string name, GameObject prefab, Vector3 pos, int fallbackHex)
        {
            var f = new Fighter { team = team, name = name };
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, actors);
                foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            else
            {
                go = new GameObject(name);
                go.transform.SetParent(actors, false);
                Parts.Lit(go.transform, MeshKit.Cylinder(.35f, .4f, 1.4f, 10), fallbackHex, new Vector3(0, .9f, 0));
                Parts.Lit(go.transform, MeshKit.Sphere(.28f, 10, 8), 0xecc4a2, new Vector3(0, 1.85f, 0));
            }
            go.name = name;
            go.transform.localPosition = new Vector3(pos.x, DeckY, pos.z);
            go.transform.localRotation = Quaternion.LookRotation(team == Team.Enemy ? Vector3.forward : Vector3.back);
            f.t = go.transform;
            f.anim = go.GetComponentInChildren<Animator>();
            if (f.anim != null)
            {
                if (assets != null && assets.humanoidAnimator != null) f.anim.runtimeAnimatorController = assets.humanoidAnimator;
                f.anim.applyRootMotion = false;
            }
            if (assets != null && assets.cutlass != null)
            {
                f.sword = Instantiate(assets.cutlass, actors).transform;
                foreach (var c in f.sword.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            return f;
        }

        /// <summary>Your crew use the captain model without the hat and with a coloured coat, so they don't look like you.</summary>
        static void DressAlly(Fighter a, int jacketHex)
        {
            foreach (Transform c in a.t)
            {
                if (c.name.Contains("Hat")) c.gameObject.SetActive(false);
                if (!c.name.Contains("Jacket")) continue;
                foreach (var r in c.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.materials; // instances, so the captain keeps his own colours
                    foreach (var m in mats)
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", PG.Hex(jacketHex) * 1.6f);
                    r.materials = mats;
                }
            }
        }

        void ClearActors()
        {
            if (actors != null) Destroy(actors.gameObject);
            actors = null;
            Enemies.Clear();
            Allies.Clear();
            Player = null;
            LockTarget = null;
        }

        // ================================================================ arena

        /// <summary>The pirate ship's deck: planks, rails, stern cabin with lit windows, masts, cannons, crates.</summary>
        void BuildArena()
        {
            if (arena != null) { arena.gameObject.SetActive(true); return; }
            arena = new GameObject("BoardingArena").transform;
            arena.position = Origin;
            void B(float w, float h, float d, int c, float x, float y, float z) =>
                Parts.Lit(arena, MeshKit.Box(w, h, d), c, new Vector3(x, y, z));

            Parts.Lit(arena, MeshKit.Cylinder(120, 120, .2f, 48), 0x1a6e9a, new Vector3(0, -2.3f, 0)); // sea
            B(16, .45f, 30, 0x6b4423, 0, 0, 0);
            for (int i = -7; i <= 7; i += 2) B(.15f, .48f, 29.5f, 0x4a3018, i * .95f, 0, 0);
            foreach (float x in new[] { -7.8f, 7.8f })
            {
                B(.35f, 1.1f, 28, 0x3a2410, x, .75f, 0);
                for (int z = -12; z <= 12; z += 3) B(.16f, 1.3f, .16f, 0x5a3818, x, .65f, z);
            }
            B(10, 3.2f, 5, 0x5a3a1a, 0, 1.8f, -11);
            B(10.5f, .3f, 5.5f, 0x3a2410, 0, 3.5f, -11);
            foreach (float x in new[] { -3f, 0f, 3f })
                Parts.Glow(arena, MeshKit.Box(1.2f, 1.1f, .15f), 0xffcc55, new Vector3(x, 2.1f, -13.5f));
            // three masts with square sails set high, across the ship, so they stay above the camera
            float[] mastZ = { -6f, 1f, 8f };
            for (int i = 0; i < mastZ.Length; i++)
            {
                float z = mastZ[i], hgt = i == 1 ? 16f : 13.5f;
                Parts.Lit(arena, MeshKit.Cylinder(.22f, .28f, hgt, 20), 0x3a2410, new Vector3(0, hgt / 2f, z));
                float sw = i == 1 ? 9f : 7.5f, sh = i == 1 ? 5.5f : 4.5f, sy = hgt - sh / 2f - 1.2f;
                Parts.Lit(arena, MeshKit.Box(sw, sh, .08f), 0x2a1a12, new Vector3(0, sy, z + .3f)).name = "Sail";
                Parts.Lit(arena, MeshKit.Cylinder(.08f, .08f, sw + .6f, 8), 0x3a2410, new Vector3(0, sy + sh / 2f, z + .3f), new Vector3(0, 0, Mathf.PI / 2));
            }
            foreach (float x in new[] { -6.5f, 6.5f })
                foreach (float z in new[] { -8f, -3f, 3f, 8f })
                {
                    B(1.1f, .6f, 1.1f, 0x2a1a10, x, .5f, z);
                    Parts.Lit(arena, MeshKit.Cylinder(.18f, .22f, 1.8f, 20), 0x222222, new Vector3(x + (x > 0 ? .9f : -.9f), .7f, z), new Vector3(0, 0, Mathf.PI / 2));
                }
            foreach (var a in Crates) B(1.4f, 1.2f, 1.4f, 0x7a4b25, a.x, .7f, a.y);
        }

        static readonly Vector2[] Crates = { new Vector2(-3, 4), new Vector2(3, -2), new Vector2(-2, -7), new Vector2(4, 6) };
        static readonly Vector2[] Masts = { new Vector2(0, -6), new Vector2(0, 1), new Vector2(0, 8) };

        static bool Blocked(Vector3 p)
        {
            foreach (var c in Crates) if (Mathf.Abs(p.x - c.x) < 1.4f && Mathf.Abs(p.z - c.y) < 1.4f) return true;
            foreach (var m in Masts) if (new Vector2(p.x - m.x, p.z - m.y).sqrMagnitude < 1f) return true;
            return false;
        }

        /// <summary>Keeps a fighter on the deck and out of crates, masts, cannons and the cabin.</summary>
        static Vector3 KeepOnDeck(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, -6.6f, 6.6f);
            p.z = Mathf.Clamp(p.z, -12f, 12.5f);
            if (Mathf.Abs(p.x) < 5.4f && p.z < -8.2f) p.z = -8.2f; // cabin front
            foreach (var c in Crates)
            {
                float dx = p.x - c.x, dz = p.z - c.y;
                if (Mathf.Abs(dx) < 1.15f && Mathf.Abs(dz) < 1.15f)
                {
                    if (Mathf.Abs(dx) > Mathf.Abs(dz)) p.x = c.x + Mathf.Sign(dx) * 1.15f;
                    else p.z = c.y + Mathf.Sign(dz) * 1.15f;
                }
            }
            foreach (var m in Masts)
            {
                var d = new Vector2(p.x - m.x, p.z - m.y);
                if (d.sqrMagnitude < .6f * .6f && d.sqrMagnitude > 1e-4f) { d = d.normalized * .6f; p.x = m.x + d.x; p.z = m.y + d.y; }
            }
            p.y = DeckY;
            return p;
        }

        // ================================================================ update

        void Update()
        {
            if (st.Mode != GameMode.Board || Player == null) return;
            float dt = Time.deltaTime;
            for (int i = Texts.Count - 1; i >= 0; i--)
            {
                var ft = Texts[i];
                ft.t += dt;
                if (ft.t > 1f) Texts.RemoveAt(i); else Texts[i] = ft;
            }
            if (ending) return;

            UpdatePlayer(dt);
            foreach (var a in Allies) UpdateAlly(a, dt);
            AssignTargets(dt);
            foreach (var e in Enemies) UpdateEnemy(e, dt);
            Separate();
            UpdateDowned(dt);

            if (LockTarget != null && !LockTarget.Alive) LockTarget = hardLock ? NearestEnemy(Player.Pos, 12f, Vector3.zero) : null;
            if (Enemies.TrueForAll(e => !e.Alive)) StartCoroutine(Finish(true));
        }

        // ---------------------------------------------------------------- player

        Vector3 CamForward => new Vector3(Mathf.Sin(camYaw), 0, Mathf.Cos(camYaw));
        Vector3 CamRight => new Vector3(Mathf.Cos(camYaw), 0, -Mathf.Sin(camYaw));

        void UpdatePlayer(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool input = !st.Busy;
            var P = Player;
            P.hitFlash = Mathf.Max(0, P.hitFlash - dt);
            rollCd -= dt;

            if (mouse != null) camYaw += mouse.delta.ReadValue().x * .0028f;

            Vector2 mv = Vector2.zero;
            bool sprint = false;
            if (input && kb != null)
            {
                mv.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
                mv.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
                sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (kb.tabKey.wasPressedThisFrame) ToggleLock();
                if (kb.fKey.wasPressedThisFrame) StartAttack(Atk.Strong);
                if (kb.qKey.wasPressedThisFrame) StartRoll(mv);
                if (kb.spaceKey.wasPressedThisFrame && jumpY <= 0 && jumpV <= 0 && rollT <= 0) jumpV = 8.5f;
            }
            bool wasBlock = blockHeld;
            blockHeld = input && mouse != null && mouse.rightButton.isPressed && rollT <= 0 && atk == Atk.None;
            if (blockHeld && !wasBlock) blockStart = Time.time;
            if (input && mouse != null)
            {
                if (mouse.middleButton.wasPressedThisFrame) ToggleLock();
                if (mouse.leftButton.wasPressedThisFrame) StartAttack(Atk.Fast);
            }

            var moveDir = (CamRight * mv.x + CamForward * mv.y);
            if (moveDir.sqrMagnitude > 1) moveDir.Normalize();
            var pos = P.Pos;
            Vector3 face = P.t.forward;
            float speed = 0;

            if (rollT > 0)
            {
                rollT -= dt;
                pos += rollDir * 10f * dt;
                face = rollDir;
            }
            else if (atk != Atk.None)
            {
                atkT += dt;
                var tgt = LockTarget ?? currentAttackTarget;
                if (tgt != null && tgt.Alive)
                {
                    var to = tgt.Pos - pos; to.y = 0;
                    face = to.normalized;
                    if (atkT < atkHitAt && to.magnitude > 2f) pos += face * 4.5f * dt; // small lunge to close the gap (stops short of bumping)
                }
                if (!atkResolved && atkT >= atkHitAt) { atkResolved = true; ResolvePlayerHit(); }
                if (atkT >= atkDur) { atk = Atk.None; if (combo >= 3) combo = 0; }
            }
            else
            {
                speed = moveDir.magnitude * (blockHeld ? 2.2f : sprint ? 8f : 5f);
                if (moveDir.sqrMagnitude > .0001f) pos += moveDir.normalized * speed * dt;
                if (hardLock && LockTarget != null) { var to = LockTarget.Pos - pos; to.y = 0; if (to.sqrMagnitude > .01f) face = to.normalized; }
                else if (moveDir.sqrMagnitude > .01f) face = moveDir.normalized;
            }

            var before = P.Pos;
            if (jumpY > 0 || jumpV > 0) { jumpV -= 24f * dt; jumpY += jumpV * dt; if (jumpY <= 0) { jumpY = 0; jumpV = 0; } }
            var deckPos = KeepOnDeck(pos);
            deckPos.y += jumpY;
            P.t.localPosition = deckPos;
            var targetRot = Quaternion.LookRotation(face.sqrMagnitude > .001f ? face : P.t.forward);
            P.t.localRotation = Quaternion.Slerp(P.t.localRotation, targetRot, 1 - Mathf.Pow(.0001f, dt));
            P.t.localScale = Vector3.one * Mathf.MoveTowards(P.t.localScale.x, rollT > 0 ? .72f : 1f, dt * 6f); // tuck low into the roll (no tilt into the deck)
            // animate from real movement (also while attacking) so swings don't snap between run and idle
            var moved = P.Pos - before; moved.y = 0;
            float real = dt > 0 && moved.magnitude < 1.5f ? Mathf.Min(12f, moved.magnitude / dt) : 0;
            playerAnimSpeed = Mathf.Lerp(playerAnimSpeed, rollT > 0 ? 6f : atk != Atk.None ? 0f : real * .85f, 1 - Mathf.Exp(-dt * 8)); // steady stance while swinging
            SetAnimSpeed(P, playerAnimSpeed);
        }

        Fighter currentAttackTarget;

        void StartAttack(Atk kind)
        {
            if (rollT > 0) return;
            bool chain = atk == Atk.Fast && kind == Atk.Fast && atkT > atkDur * .55f && combo < 3;
            if (atk != Atk.None && !chain) return;
            atk = kind;
            atkT = 0;
            atkResolved = false;
            if (kind == Atk.Fast) { combo = chain ? combo + 1 : 1; atkDur = combo == 3 ? .5f : .42f; atkHitAt = atkDur * .5f; }
            else { combo = 0; atkDur = .9f; atkHitAt = .58f; }
            // soft lock: swing at whoever is nearest in the direction you're facing or moving
            currentAttackTarget = LockTarget ?? NearestEnemy(Player.Pos, 5.5f, Player.t.forward);
            atkAir = jumpY > .35f; // mid-air strike = double damage
        }

        void StartRoll(Vector2 mv)
        {
            if (rollT > 0 || rollCd > 0) return;
            atk = Atk.None;
            combo = 0;
            var d = CamRight * mv.x + CamForward * mv.y;
            rollDir = d.sqrMagnitude > .01f ? d.normalized : -Player.t.forward;
            rollT = .45f;
            rollCd = .65f;
        }

        bool Invulnerable => rollT > .08f; // the roll dodges anything

        void ResolvePlayerHit()
        {
            bool strong = atk == Atk.Strong;
            float reach = strong ? 3.1f : 2.7f, arc = strong ? 75f : 55f;
            float dmg = (strong ? 2.5f : combo == 3 ? 1.5f : 1f) * (atkAir ? 2f : 1f);
            if (atkAir) Float(Player, "Jump attack! x2", new Color(1f, .7f, .2f));
            SlashFx(Player, strong);
            var fwd = Player.t.forward;
            bool any = false;
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                var to = e.Pos - Player.Pos; to.y = 0;
                if (to.magnitude > reach || Vector3.Angle(fwd, to) > arc) continue;
                float d = dmg;
                if (e.state == FState.Stagger) { d *= 1.5f; Float(e, "Counter!", new Color(1f, .85f, .3f)); }
                e.hp -= d;
                e.hitFlash = .3f;
                any = true;
                SeaFx.I.Pop(e.t.position + Vector3.up * 1.5f, 0xc4141f, 1.2f, .35f);
                e.t.localPosition = KeepOnDeck(e.Pos + to.normalized * (strong ? 1.8f : .5f));
                if (e.state == FState.Windup || strong) Stagger(e, strong ? 1.1f : .5f); // hits interrupt their swing
                if (!e.Alive) { ReleaseToken(e); e.state = FState.Down; }
            }
            if (!any && strong) Float(Player, "Miss", Color.white);
        }

        void ToggleLock()
        {
            if (hardLock) { hardLock = false; LockTarget = null; return; }
            LockTarget = NearestEnemy(Player.Pos, 14f, CamForward);
            hardLock = LockTarget != null;
        }

        Fighter NearestEnemy(Vector3 from, float range, Vector3 prefer)
        {
            Fighter best = null;
            float bs = 1e9f;
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                var to = e.Pos - from; to.y = 0;
                float d = to.magnitude;
                if (d > range) continue;
                float score = d - (prefer.sqrMagnitude > 0 && d > .01f ? Vector3.Dot(prefer.normalized, to / d) * 2.5f : 0);
                if (score < bs) { bs = score; best = e; }
            }
            return best;
        }

        // ---------------------------------------------------------------- enemies

        /// <summary>Spread enemies over you and your crew; whoever has the fewest attackers gets picked.</summary>
        void AssignTargets(float dt)
        {
            foreach (var e in Enemies)
            {
                if (!e.Alive || e.token) continue;
                e.retarget -= dt;
                if (e.target != null && e.target.Alive && e.retarget > 0) continue;
                e.retarget = 2f + Random.value * 2f;
                Fighter best = null;
                float bs = 1e9f;
                foreach (var c in Defenders())
                {
                    int load = 0;
                    foreach (var o in Enemies) if (o != e && o.Alive && o.target == c) load++;
                    float score = (c.Pos - e.Pos).magnitude + load * 3.5f - (c.team == Team.Player ? 1.5f : 0);
                    if (score < bs) { bs = score; best = c; }
                }
                e.target = best;
            }
        }

        IEnumerable<Fighter> Defenders()
        {
            if (Player != null && Player.Alive) yield return Player;
            foreach (var a in Allies) if (a.Alive) yield return a;
        }

        bool TokenFree(Fighter defender)
        {
            foreach (var e in Enemies) if (e.Alive && e.token && e.target == defender) return false;
            return true;
        }

        void ReleaseToken(Fighter e) => e.token = false;

        void UpdateEnemy(Fighter e, float dt)
        {
            if (!e.Alive) return;
            e.hitFlash = Mathf.Max(0, e.hitFlash - dt);
            e.cd -= dt;
            e.stateT += dt;
            var tgt = e.target;
            if (tgt == null || !tgt.Alive) { e.state = FState.Circle; ReleaseToken(e); SetAnimSpeed(e, 0); return; }
            var to = tgt.Pos - e.Pos; to.y = 0;
            float d = to.magnitude;
            var dir = d > .01f ? to / d : e.t.forward;
            var pos = e.Pos;
            float speed = 0;

            switch (e.state)
            {
                case FState.Stagger:
                    if (e.stateT > e.cd) { e.state = FState.Circle; e.cd = 1.2f + Random.value; }
                    break;

                case FState.Idle:
                case FState.Circle:
                    // wait your turn: hold a ring around the target and drift sideways
                    var ringPoint = tgt.Pos - dir * RingDistance + Vector3.Cross(Vector3.up, dir) * e.circleDir * 1.5f;
                    var go = ringPoint - pos; go.y = 0;
                    if (go.magnitude > .3f) { speed = Mathf.Min(2.2f, go.magnitude * 1.5f); pos += go.normalized * speed * dt; }
                    if (Random.value < dt * .25f) e.circleDir = -e.circleDir;
                    if (e.cd <= 0 && TokenFree(tgt) && d < RingDistance + 3f) { e.token = true; e.state = FState.Approach; e.stateT = 0; }
                    break;

                case FState.Approach:
                    speed = 3.6f;
                    pos += dir * speed * dt;
                    if (d < 2f) { e.state = FState.Windup; e.stateT = 0; }
                    else if (e.stateT > 4f) { ReleaseToken(e); e.state = FState.Circle; e.cd = 1f; }
                    break;

                case FState.Windup:
                    if (e.stateT >= EnemyWindup) { EnemyStrike(e, tgt, d); e.state = FState.Recover; e.stateT = 0; }
                    break;

                case FState.Recover:
                    pos -= dir * .8f * dt; // step back after the swing
                    if (e.stateT >= EnemyRecover)
                    {
                        ReleaseToken(e);
                        e.state = FState.Circle;
                        e.cd = 2.2f + Random.value * 1.6f; // pause before trying again
                    }
                    break;
            }

            e.t.localPosition = KeepOnDeck(pos);
            if (dir.sqrMagnitude > .001f)
                e.t.localRotation = Quaternion.Slerp(e.t.localRotation, Quaternion.LookRotation(dir), 1 - Mathf.Pow(.002f, dt));
            if (e.state == FState.Stagger) e.t.localRotation *= Quaternion.Euler(-12f, 0, 0);
            SetAnimSpeed(e, speed);
        }

        void EnemyStrike(Fighter e, Fighter tgt, float d)
        {
            if (d > 2.9f) return; // they stepped out of reach
            if (tgt.team == Team.Player)
            {
                if (Invulnerable) { Float(Player, "Dodged", new Color(.7f, .9f, 1f)); return; }
                if (blockHeld)
                {
                    if (Time.time - blockStart <= ParryWindow) // raised the guard just before the hit
                    {
                        Float(Player, "Parry!", new Color(1f, .85f, .3f));
                        SeaFx.I.Pop(Player.t.position + Vector3.up * 1.5f + Player.t.forward * .7f, 0xfff2a0, 1.6f, .25f);
                        ReleaseToken(e);
                        Stagger(e, 1.6f);
                    }
                    else
                    {
                        Float(Player, "Blocked", Color.white);
                        SeaFx.I.Pop(Player.t.position + Vector3.up * 1.5f + Player.t.forward * .7f, 0xfff2a0, 1f, .2f);
                    }
                    return;
                }
                Player.hp -= 1;
                Player.hitFlash = .35f;
                SeaFx.I.Pop(Player.t.position + Vector3.up * 1.7f, 0xc4141f, 1.2f, .35f);
                if (Player.hp <= 0) StartCoroutine(Finish(false));
            }
            else
            {
                if (Random.value < .35f) { SeaFx.I.Pop(tgt.t.position + Vector3.up * 1.5f + tgt.t.forward * .6f, 0xfff2a0, 1f, .2f); return; } // ally blocks
                tgt.hp -= 1;
                tgt.hitFlash = .35f;
                SeaFx.I.Pop(tgt.t.position + Vector3.up * 1.7f, 0xc4141f, 1.1f, .3f);
                if (!tgt.Alive) { tgt.state = FState.Down; Float(tgt, tgt.name + " is down!", new Color(1f, .6f, .5f)); }
            }
        }

        void Stagger(Fighter e, float time)
        {
            ReleaseToken(e);
            e.state = FState.Stagger;
            e.stateT = 0;
            e.cd = time;
        }

        // ---------------------------------------------------------------- your crew

        void UpdateAlly(Fighter a, float dt)
        {
            if (!a.Alive) return;
            a.hitFlash = Mathf.Max(0, a.hitFlash - dt);
            a.cd -= dt;
            a.stateT += dt;
            if (a.target == null || !a.target.Alive) a.target = NearestEnemy(a.Pos, 30f, Vector3.zero);
            var tgt = a.target;
            if (tgt == null) { SetAnimSpeed(a, 0); return; }
            var to = tgt.Pos - a.Pos; to.y = 0;
            float d = to.magnitude;
            var dir = d > .01f ? to / d : a.t.forward;
            var pos = a.Pos;
            float speed = 0;

            if (a.state == FState.Windup)
            {
                if (a.stateT >= AllyWindup)
                {
                    if (d < 2.6f && Random.value < .75f)
                    {
                        tgt.hp -= 1;
                        tgt.hitFlash = .3f;
                        SeaFx.I.Pop(tgt.t.position + Vector3.up * 1.5f, 0xc4141f, 1.1f, .3f);
                        if (tgt.state == FState.Windup && tgt.target != Player) Stagger(tgt, .5f);
                        if (!tgt.Alive) { ReleaseToken(tgt); tgt.state = FState.Down; }
                        else if (!tgt.token && Random.value < .5f) tgt.target = a; // they turn on whoever hit them
                    }
                    a.state = FState.Recover;
                    a.stateT = 0;
                }
            }
            else if (a.state == FState.Recover)
            {
                if (a.stateT > .4f) { a.state = FState.Idle; a.cd = 1.2f + Random.value * .9f; }
            }
            else
            {
                if (d > 1.9f) { speed = 3.8f; pos += dir * speed * dt; }
                else if (a.cd <= 0) { a.state = FState.Windup; a.stateT = 0; }
            }

            a.t.localPosition = KeepOnDeck(pos);
            if (dir.sqrMagnitude > .001f)
                a.t.localRotation = Quaternion.Slerp(a.t.localRotation, Quaternion.LookRotation(dir), 1 - Mathf.Pow(.002f, dt));
            SetAnimSpeed(a, speed);
        }

        // ---------------------------------------------------------------- shared

        /// <summary>Pushes standing fighters apart so nobody stacks on top of anybody else.</summary>
        void Separate()
        {
            var all = new List<Fighter>();
            if (Player != null) all.Add(Player);
            foreach (var a in Allies) if (a.Alive) all.Add(a);
            foreach (var e in Enemies) if (e.Alive) all.Add(e);
            const float min = 1.35f;
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                {
                    var A = all[i]; var B = all[j];
                    var d = B.Pos - A.Pos; d.y = 0;
                    float m = d.magnitude;
                    if (m >= min) continue;
                    var push = (m > .001f ? d / m : new Vector3(Random.value - .5f, 0, Random.value - .5f).normalized) * (min - m) * .5f;
                    bool aFixed = A.team == Team.Player && (rollT > 0 || atk != Atk.None); // don't shove you around mid-swing
                    A.t.localPosition = KeepOnDeck(A.Pos - (aFixed ? Vector3.zero : push));
                    B.t.localPosition = KeepOnDeck(B.Pos + push * (aFixed ? 2 : 1));
                }
        }

        /// <summary>Fallen fighters topple over. Enemies vanish; your crew stay down until the fight ends.</summary>
        void UpdateDowned(float dt)
        {
            foreach (var list in new[] { Enemies, Allies })
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var f = list[i];
                    if (f.Alive) continue;
                    if (f.dead == 0) { f.deathRot = f.t.localRotation; SetAnimSpeed(f, 0); }
                    f.dead += dt;
                    f.t.localRotation = f.deathRot * Quaternion.Euler(-Mathf.Min(83f, f.dead * 170f), 0, 0);
                    if (list == Enemies && f.dead > 1.2f)
                    {
                        Destroy(f.t.gameObject);
                        if (f.sword != null) Destroy(f.sword.gameObject);
                        if (LockTarget == f) LockTarget = null;
                        list.RemoveAt(i);
                    }
                }
        }

        void LateUpdate()
        {
            if (st.Mode != GameMode.Board || Player == null) return;
            PoseArm(Player, PlayerArmAngle(), blockHeld && atk == Atk.None && rollT <= 0);
            foreach (var a in Allies) if (a.Alive) PoseArm(a, NpcArmAngle(a, AllyWindup), false);
            foreach (var e in Enemies) if (e.Alive) PoseArm(e, NpcArmAngle(e, EnemyWindup), false);

            // third-person camera that follows the mouse; frames your lock-on target when locked
            var p = Player.t.position;
            var fwd = CamForward;
            var right = CamRight;
            var focus = p + Vector3.up * 1.5f;
            if (hardLock && LockTarget != null) focus = Vector3.Lerp(focus, LockTarget.t.position + Vector3.up * 1.2f, .35f);
            var want = p - fwd * 7f + right * 1.2f + Vector3.up * 4.2f;
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, want, ref camVel, .08f);
            cam.transform.rotation = Quaternion.LookRotation(focus + right * .6f - cam.transform.position, Vector3.up); // aim directly: no sway
        }

        float PlayerArmAngle()
        {
            if (atk == Atk.None || atkDur <= 0) return -35f;
            float s = atkT / atkDur;
            bool strong = atk == Atk.Strong;
            float w = atkHitAt / atkDur, top = strong ? -175f : -150f;
            return s < w ? Mathf.Lerp(-35f, top, s / w) : Mathf.Lerp(top, -15f, Mathf.Clamp01((s - w) / (1 - w) * 2.2f));
        }

        static float NpcArmAngle(Fighter f, float windup)
        {
            if (f.state == FState.Windup) return Mathf.Lerp(-35f, -165f, Mathf.Clamp01(f.stateT / windup));
            if (f.state == FState.Recover) return Mathf.Lerp(-165f, -20f, Mathf.Clamp01(f.stateT / .18f));
            if (f.state == FState.Stagger) return -5f;
            return -35f;
        }

        static void SetAnimSpeed(Fighter f, float v)
        {
            if (f.anim != null && f.anim.runtimeAnimatorController != null) f.anim.SetFloat("Speed", v, .1f, Time.deltaTime);
        }

        /// <summary>
        /// Raises and swings the sword arm on top of the walk animation, and keeps the sword in the hand.
        /// Uses world-space rotations, so it works with any humanoid rig.
        /// </summary>
        static void PoseArm(Fighter f, float angle, bool block)
        {
            if (f.anim == null || !f.anim.isHuman) { PlaceSwordSimple(f); return; }
            var upper = f.anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var lower = f.anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = f.anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (upper == null || hand == null || lower == null) { PlaceSwordSimple(f); return; }
            var right = f.t.right;
            if (block) angle = -95f;
            upper.rotation = Quaternion.AngleAxis(angle, right) * upper.rotation;
            if (block) upper.rotation = Quaternion.AngleAxis(-35f, f.t.up) * upper.rotation;

            if (f.sword == null) return;
            var armDir = (hand.position - lower.position).normalized;
            var blade = Vector3.Slerp(armDir, f.t.forward, .55f).normalized;
            if (block) blade = Vector3.Slerp(blade, -right, .6f).normalized;
            f.sword.position = hand.position;
            f.sword.rotation = Quaternion.LookRotation(-blade, f.t.up); // the cutlass model points along -Z
        }

        static void PlaceSwordSimple(Fighter f)
        {
            if (f.sword == null) return;
            f.sword.position = f.t.position + f.t.up * 1.1f + f.t.right * .4f + f.t.forward * .3f;
            f.sword.rotation = Quaternion.LookRotation(-f.t.forward, f.t.up);
        }

        void SlashFx(Fighter f, bool strong)
        {
            var col = PG.Hex(strong ? 0xffb030 : 0xffffff);
            var mat = PGMat.Particle(Texture2D.whiteTexture, col);
            var go = Parts.Add(f.t, MeshKit.Arc(strong ? 2.1f : 1.7f, strong ? .1f : .07f, Mathf.PI * .75f, 20), mat, new Vector3(0, 1.3f, .4f), default, "Slash");
            go.transform.localRotation = Quaternion.Euler(0, 90, 120);
            SeaFx.I.Add(.3f, s => { col.a = .9f * (1 - s); mat.SetColor("_BaseColor", col); }, null, go.transform, mat);
        }

        void Float(Fighter f, string text, Color c) =>
            Texts.Add(new FloatText { worldPos = f.t.position + Vector3.up * 2.4f, text = text, color = c });
    }
}
