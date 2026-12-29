using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGlobe
{
    /// <summary>
    /// You, on foot. Same Witcher-style controls as boarding:
    /// WASD move (relative to the camera), mouse look, Shift sprint, C crouch (sneak, hide in grass/behind cover),
    /// left-click fast attack (x3 combo) or fire the pistol, Q strong attack, hold right-click block (tap = parry),
    /// Space dodge roll, Tab / middle-click lock on, 1-9 or mouse wheel weapons, H bandage, J rum,
    /// E talk / shop / doors / climb into the hole / open the chest / board your ship.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class LandPlayer : MonoBehaviour
    {
        public static LandPlayer I { get; private set; }

        public struct FloatText { public Vector3 worldPos; public string text; public float t; public Color color; }
        public readonly List<FloatText> Texts = new List<FloatText>();

        // --- read by guards, HUD, arena
        public Vector3 LocalPos => body != null ? body.localPosition : Vector3.zero;
        public float Yaw => body != null ? body.localEulerAngles.y * Mathf.Deg2Rad : 0;
        public bool Crouch { get; private set; }
        public bool Moving { get; private set; }
        public bool Sprinting { get; private set; }
        public bool InArena;
        public bool Blocking => blockHeld;
        public bool Rolling => rollT > .08f;
        public float HitFlash { get; private set; }
        public Transform Body => body;
        public Npc Talking { get; private set; }
        public int TalkLine { get; private set; }
        public bool ShopOpen { get; private set; }
        public string ItemGetTitle { get; private set; }
        public string ItemGetDesc { get; private set; }
        public float ItemGetTime { get; private set; }
        public bool UIOpen => Talking != null || ShopOpen || ItemGetTitle != null;
        public string Prompt { get; private set; } = "";
        public float StripTime { get; private set; }
        public LandEnemy LockTarget { get; private set; }

        ShipSailing ship;
        Camera cam;
        PGAssets assets;
        GlobeWorld world;
        LandWorld lw;
        PirateState st;
        Transform body, weapon;
        Animator anim;
        Vector2 spawn;
        float spawnYaw, camYaw, camPitch = .32f, rollT, rollCd, atkT, atkDur, atkHitAt, gunCd, blockStart = -9, camFloor, animSpeed, crouchK = 1, jumpY, jumpV;
        bool atkAir;
        /// <summary>Ground height under you this frame (for checks).</summary>
        public float GroundY { get; private set; }
        [System.NonSerialized] public Vector2 DebugMove;
        [System.NonSerialized] public bool DebugAttack;
        Vector3 camVel;
        Vector3 rollDir, kbVel;
        float kbT;
        int combo;
        bool atkStrong, atkResolved, blockHeld, hardLock, doorBusy, camSnap;
        LandEnemy currentTarget;
        Building nearDoorB;
        bool nearDoorInside, nearHole, nearShip, nearChest;

        public void Init(ShipSailing ship, Camera cam, PGAssets assets, GlobeWorld world, LandWorld lw)
        {
            I = this;
            this.ship = ship;
            this.cam = cam;
            this.assets = assets;
            this.world = world;
            this.lw = lw;
            st = PirateState.I;
        }

        Transform Root => InArena && HywelArena.I != null ? HywelArena.I.Root : lw.Root;
        public Transform CurrentRoot => Root;

        // ================================================================ going ashore / leaving

        /// <summary>From the ship: land at the spot found by GlobeWorld.FindShore.</summary>
        public void GoAshore()
        {
            var i = world.Current;
            if (i < 0) return;
            var o = world.Islands[i];
            if (o.treasure && st.MapsOwned <= 0) { SeaHUD.Toast("You need a treasure map to land here. Maps are sold in shops."); return; }
            if (!world.FindShore(ship.transform.position, out var spot, out bool dock)) return;
            if (dock) SnapToBerth();
            spawn = spot;
            spawnYaw = dock ? Mathf.PI : Mathf.Atan2(-spot.x, -spot.y);
            ship.Speed = 0;
            SpawnBody();
            Place(spawn.x, spawn.y, spawnYaw);
            st.Mode = GameMode.Land;
            st.Hp = PirateState.MaxHp;
            Crouch = false;
            camYaw = spawnYaw;
            camSnap = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Guards.I.ResetGuards();
            Guards.I.ResetBoss();
            SeaHUD.Toast($"You step ashore on {o.name}.");
        }

        /// <summary>Moves your ship to the berth beside the Cinder Maw pier.</summary>
        void SnapToBerth()
        {
            var berth = IslandTerrain.Berth;
            float y = -IslandTerrain.DropAt(berth.x, berth.y);
            var bw = lw.Root.TransformPoint(new Vector3(berth.x, y, berth.y));
            var p = bw.normalized;
            var dw = lw.Root.TransformPoint(new Vector3(berth.x, y, berth.y + 5)) - bw;
            ship.P = p;
            ship.H = PG.Tangent(dw, p);
            ship.Place();
        }

        void BoardShip()
        {
            st.Mode = GameMode.Sea;
            ship.Snap = true;
            ship.Speed = 0;
            CloseUI();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (body != null) body.gameObject.SetActive(false);
            if (weapon != null) weapon.gameObject.SetActive(false);
        }

        void SpawnBody()
        {
            if (body == null)
            {
                var go = CombatKit.Spawn(assets != null ? assets.PlayerModel : null, lw.Root, assets);
                go.name = "You";
                body = go.transform;
                anim = go.GetComponentInChildren<Animator>();
                Equip(st.CurWeapon, false);
            }
            body.gameObject.SetActive(true);
            if (weapon != null) weapon.gameObject.SetActive(true);
            SetParentRoot();
        }

        /// <summary>Re-parents you to the island ground or the lava arena.</summary>
        public void SetParentRoot()
        {
            if (body == null) return;
            body.SetParent(Root, false);
            if (weapon != null) weapon.SetParent(Root, false);
        }

        public void Place(float x, float z, float yaw)
        {
            body.localPosition = new Vector3(x, Ground(x, z), z);
            body.localRotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
            camYaw = yaw;
            camSnap = true;
            rollT = 0;
            kbT = 0;
            atkT = 0;
            atkDur = 0;
            jumpY = jumpV = 0;
            animSpeed = 0;
            if (anim != null && anim.runtimeAnimatorController != null) anim.SetFloat("Speed", 0); // land standing, not mid-stride
        }

        public void HideBody()
        {
            if (body != null) body.gameObject.SetActive(false);
            if (weapon != null) weapon.gameObject.SetActive(false);
        }

        float Ground(float x, float z) => InArena ? 0 : lw.GY(x, z);

        bool Blocked(float ox, float oz, float nx, float nz)
        {
            if (InArena) return HywelArena.I.Blocked(ox, oz, nx, nz);
            bool pier = lw.OnPier(nx, nz);
            if (lw.H(nx, nz) < .1f && !pier) return true;
            if (lw.Solid(nx, nz)) return true;
            float stp = Mathf.Sqrt((nx - ox) * (nx - ox) + (nz - oz) * (nz - oz)), dh = lw.GY(nx, nz) - lw.GY(ox, oz);
            return stp > 1e-4f && dh > .2f && dh / stp > 1.25f;
        }

        // ================================================================ update

        void Update()
        {
            if (st.Mode != GameMode.Land || body == null) return;
            float dt = Time.deltaTime;
            for (int i = Texts.Count - 1; i >= 0; i--) { var f = Texts[i]; f.t += dt; if (f.t > 1) Texts.RemoveAt(i); else Texts[i] = f; }
            StripTime -= dt;
            HitFlash = Mathf.Max(0, HitFlash - dt);
            gunCd -= dt;
            rollCd -= dt;
            if (ItemGetTitle != null) ItemGetTime += dt;

            bool frozen = st.Busy || Cutscene.Active || doorBusy || (GameFlow.I != null && !GameFlow.I.Playing);
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool ui = UIOpen;
            Cursor.lockState = ui || frozen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = ui || frozen;

            if (!frozen && kb != null)
            {
                if (kb.eKey.wasPressedThisFrame) Interact();
                if (kb.escapeKey.wasPressedThisFrame && ui) CloseUI();
                if (ShopOpen) for (int k = 0; k < 9; k++) if (kb[(Key)((int)Key.Digit1 + k)].wasPressedThisFrame) ShopPick(k);
            }
            if (!frozen && !ui && mouse != null)
            {
                var md = mouse.delta.ReadValue();
                camYaw += md.x * .0028f;
                camPitch = Mathf.Clamp(camPitch - md.y * .0018f, -.1f, .9f);
            }

            Vector2 mv = Vector2.zero;
            bool sprint = false;
            if (!frozen && !ui && kb != null)
            {
                mv.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
                mv.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
                sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                if (kb.cKey.wasPressedThisFrame && !InArena) Crouch = !Crouch;
                if (kb.spaceKey.wasPressedThisFrame) Jump();
                if (kb.qKey.wasPressedThisFrame) StartRoll(mv);
                if (kb.fKey.wasPressedThisFrame) StartAttack(true);
                if (kb.tabKey.wasPressedThisFrame) ToggleLock();
                if (kb.hKey.wasPressedThisFrame) Heal(false);
                if (kb.jKey.wasPressedThisFrame) Heal(true);
                for (int k = 0; k < 9; k++)
                    if (kb[(Key)((int)Key.Digit1 + k)].wasPressedThisFrame)
                    {
                        var owned = st.Owned.OrderBy(x => x).ToList();
                        if (k < owned.Count) Equip(owned[k], true);
                    }
            }
            bool wasBlock = blockHeld;
            blockHeld = !frozen && !ui && mouse != null && mouse.rightButton.isPressed && rollT <= 0 && atkDur <= 0 && !Weapons.Current.ranged;
            if (blockHeld && !wasBlock) blockStart = Time.time;
            if (!frozen && !ui && mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame) { if (Weapons.Current.ranged) FireGun(); else StartAttack(false); }
                if (mouse.middleButton.wasPressedThisFrame) ToggleLock();
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > .1f) CycleWeapon(wheel < 0 ? 1 : -1);
            }
            if (ui && mouse != null && mouse.leftButton.wasPressedThisFrame && ItemGetTitle != null) CloseItemGet();

            // test autopilot (used only by automated checks)
            if (DebugMove != Vector2.zero) mv = DebugMove;
            if (DebugAttack && atkDur <= 0 && rollT <= 0) StartAttack(false);

            Move(dt, mv, sprint);
            UpdateNearby();
            if (LockTarget != null && !LockTarget.Alive) LockTarget = null;
        }

        Vector3 CamForward => new Vector3(Mathf.Sin(camYaw), 0, Mathf.Cos(camYaw));
        Vector3 CamRight => new Vector3(Mathf.Cos(camYaw), 0, -Mathf.Sin(camYaw));

        void Move(float dt, Vector2 mv, bool sprint)
        {
            var pos = body.localPosition;
            // facing in the island's own (local) space, kept flat; body.forward is world space and the
            // island root is tilted on the globe, which made the body wobble when you weren't steering
            var face = body.localRotation * Vector3.forward; face.y = 0;
            var moveDir = CamRight * mv.x + CamForward * mv.y;
            if (moveDir.sqrMagnitude > 1) moveDir.Normalize();
            float speed = 0;
            Vector3 step = Vector3.zero;

            if (kbT > 0) { kbT -= dt; step = kbVel * dt; }
            else if (rollT > 0) { rollT -= dt; step = rollDir * 12f * dt; face = rollDir; }
            else if (atkDur > 0)
            {
                atkT += dt;
                if (currentTarget != null && currentTarget.Alive)
                {
                    var to = currentTarget.Pos - pos; to.y = 0;
                    if (to.sqrMagnitude > .01f) face = to.normalized;
                    if (atkT < atkHitAt && to.magnitude > 2.3f) step = face * 5.5f * dt;
                }
                else if (InArena && HywelArena.I.BossAlive)
                {
                    var to = HywelArena.I.BossLocal - pos; to.y = 0;
                    if (to.sqrMagnitude > .01f && to.magnitude < 9) face = to.normalized;
                }
                if (!atkResolved && atkT >= atkHitAt) { atkResolved = true; ResolveHit(); }
                if (atkT >= atkDur) { atkDur = 0; if (combo >= 3) combo = 0; }
            }
            else
            {
                speed = moveDir.magnitude * (blockHeld ? 2.6f : Crouch ? 3.8f : sprint ? 11f : 7.2f);
                if (moveDir.sqrMagnitude > .0001f) step = moveDir.normalized * speed * dt;
                if (LockTarget != null && hardLock) { var to = LockTarget.Pos - pos; to.y = 0; if (to.sqrMagnitude > .01f) face = to.normalized; }
                else if (moveDir.sqrMagnitude > .01f) face = moveDir.normalized;
            }
            Moving = speed > .1f;
            Sprinting = sprint && Moving && !Crouch;

            if (step.sqrMagnitude > 0)
            {
                float nx = pos.x + step.x, nz = pos.z + step.z;
                if (InArena && kbT > 0) { pos.x = nx; pos.z = nz; HywelArena.I.CheckEdge(pos); }
                else if (!Blocked(pos.x, pos.z, nx, nz)) { pos.x = nx; pos.z = nz; }
                else if (!Blocked(pos.x, pos.z, nx, pos.z)) pos.x = nx;
                else if (!Blocked(pos.x, pos.z, pos.x, nz)) pos.z = nz;
            }
            // jumping: simple arc above the ground
            if (jumpY > 0 || jumpV > 0)
            {
                jumpV -= 24f * dt;
                jumpY += jumpV * dt;
                if (jumpY <= 0) { jumpY = 0; jumpV = 0; }
            }
            GroundY = Ground(pos.x, pos.z);
            pos.y = GroundY + jumpY;
            if (InArena && HywelArena.I.LavaSink > 0) pos.y -= HywelArena.I.LavaSink;
            var before = body.localPosition;
            body.localPosition = pos;
            face.y = 0;
            var targetRot = face.sqrMagnitude > .001f ? Quaternion.LookRotation(face) : body.localRotation;
            body.localRotation = Quaternion.Slerp(body.localRotation, targetRot, 1 - Mathf.Pow(.0001f, dt));

            // drive the walk/run animation from how fast you really move (also during attacks),
            // so swinging doesn't snap the body between run and idle poses
            var moved = pos - before; moved.y = 0;
            float realSpeed = dt > 0 && moved.magnitude < 1.5f ? Mathf.Min(12f, moved.magnitude / dt) : 0; // ignore teleports (doors, respawn)
            // attacks hold a steady stance (the small lunge must not blend into the run cycle)
            float wantAnim = rollT > 0 ? 6f : atkDur > 0 ? 0f : realSpeed * .7f; // bigger body = longer strides
            animSpeed = Mathf.Lerp(animSpeed, wantAnim, 1 - Mathf.Exp(-dt * 8));
            CombatKit.SetAnimSpeed(anim, animSpeed);
            // crouch (and the low tuck of a dodge roll) shrink you a little; eased so it never pops
            float wantK = rollT > 0 ? .7f : Crouch ? .82f : 1f;
            crouchK = Mathf.MoveTowards(crouchK, wantK, dt * (rollT > 0 ? 6f : 2.5f));
            body.localScale = Vector3.one * CombatKit.HumanScale * crouchK;
        }

        void LateUpdate()
        {
            if (st.Mode != GameMode.Land || body == null) return;
            float ang = atkDur > 0 ? CombatKit.SwingAngle(atkT, atkDur, atkHitAt, atkStrong) : -35f;
            CombatKit.PoseArm(body, anim, weapon, ang, blockHeld, Weapons.Current.ranged);
            if (Cutscene.Active) return;

            // third-person camera: follows the mouse, tighter indoors and in the cave, wider in the arena
            var p = body.localPosition;
            var b = InArena ? null : lw.BuildingAt(p.x, p.z);
            bool cave = !InArena && lw.Cinder && IslandTerrain.CdCave(p.x, p.z) < 2;
            float dist = b != null ? 4.6f : cave ? 7.5f : InArena ? 13f : 9.5f;
            float hgt = Mathf.Sin(camPitch) * dist + 2.3f, back = Mathf.Cos(camPitch) * dist;
            var local = p - CamForward * back + CamRight * 1.2f + Vector3.up * hgt;
            if (b != null) { local.x = Mathf.Clamp(local.x, b.x1 + .5f, b.x2 - .5f); local.z = Mathf.Clamp(local.z, b.z1 + .5f, b.z2 - .5f); local.y = Mathf.Min(local.y, p.y + 4.2f); }
            else if (!InArena)
            {
                // keep the camera above the ground, but ease its floor so bumps don't shake the view
                float floor = lw.GY(local.x, local.z) + (cave ? 1.6f : 1.2f);
                camFloor = camSnap ? floor : Mathf.Lerp(camFloor, floor, 1 - Mathf.Exp(-Time.deltaTime * 6));
                local.y = Mathf.Max(local.y, camFloor);
            }
            if (cave) local.y = Mathf.Min(local.y, IslandTerrain.Hc(local.x, local.z, true) - IslandTerrain.DropAt(local.x, local.z) - .8f);
            var focus = p + Vector3.up * (Crouch ? 1.6f : 2.2f) + CamRight * .7f;
            if (hardLock && LockTarget != null) focus = Vector3.Lerp(focus, LockTarget.Pos + Vector3.up * 1.2f, .3f);
            var R = Root;
            if (!InArena) lw.HideTreesNear(local, p);
            var wantPos = R.TransformPoint(local);
            if (camSnap) { cam.transform.position = wantPos; camVel = Vector3.zero; camSnap = false; }
            else cam.transform.position = Vector3.SmoothDamp(cam.transform.position, wantPos, ref camVel, .08f);
            // always aim straight at you from wherever the camera is: no separate rotation lag, so no swaying
            cam.transform.rotation = Quaternion.LookRotation(R.TransformPoint(focus) - cam.transform.position, R.up);
        }

        // ================================================================ combat

        void StartAttack(bool strong)
        {
            if (rollT > 0 || kbT > 0 || Weapons.Current.ranged) return;
            var W = Weapons.Current;
            bool chain = atkDur > 0 && !atkStrong && !strong && atkT > atkDur * .55f && combo < 3;
            if (atkDur > 0 && !chain) return;
            Crouch = false;
            atkStrong = strong;
            atkT = 0;
            atkResolved = false;
            if (!strong) { combo = chain ? combo + 1 : 1; atkDur = W.speed * (combo == 3 ? 1.2f : 1f); atkHitAt = atkDur * .5f; }
            else { combo = 0; atkDur = W.speed * 2.1f; atkHitAt = atkDur * .64f; }
            currentTarget = LockTarget ?? NearestEnemy(5.5f, body.forward);
            atkAir = Airborne; // a strike started in mid-air does double damage
        }

        void Jump()
        {
            if (jumpY > 0 || jumpV > 0 || kbT > 0 || rollT > 0) return;
            if (Crouch) { Crouch = false; return; } // Space stands you up first, like the original
            jumpV = 8.5f;
        }

        public bool Airborne => jumpY > .35f;

        void StartRoll(Vector2 mv)
        {
            if (rollT > 0 || rollCd > 0 || kbT > 0) return;
            atkDur = 0;
            combo = 0;
            Crouch = false;
            var d = CamRight * mv.x + CamForward * mv.y;
            rollDir = d.sqrMagnitude > .01f ? d.normalized : -body.forward;
            rollT = .45f;
            rollCd = .65f;
        }

        void ResolveHit()
        {
            var W = Weapons.Current;
            float reach = (W.reach + (atkStrong ? .4f : 0)) * 1.2f, arc = atkStrong ? 75f : 55f; // longer arms at the larger size
            float dmg = W.dmg * (atkStrong ? 2.5f : combo == 3 ? 1.5f : 1f) * (atkAir ? 2f : 1f);
            if (atkAir) Float(Root.TransformPoint(body.localPosition + Vector3.up * 3f), "Jump attack! x2", new Color(1f, .7f, .2f));
            CombatKit.Slash(body, atkStrong || atkAir, W.color);
            if (InArena) HywelArena.I.PlayerHit(body.localPosition, body.forward, reach, arc, dmg, atkStrong, W.knock);
            else Guards.I.HitEnemies(body.localPosition, body.forward, reach, arc, dmg, atkStrong, W.knock);
        }

        void FireGun()
        {
            if (gunCd > 0) return;
            if (st.PistolAmmo <= 0) { SeaHUD.Toast("Out of shot! Buy more from a shop."); gunCd = .5f; return; }
            gunCd = .8f;
            st.PistolAmmo--;
            var fwd = LockTarget != null ? (LockTarget.Pos - body.localPosition).normalized : body.forward;
            var muzzle = Root.TransformPoint(body.localPosition + Vector3.up * 2.3f + fwd * 1.6f);
            SeaFx.I.Pop(muzzle, 0xffd24a, 1.5f, .12f);
            if (InArena) HywelArena.I.PlayerHit(body.localPosition, fwd, 18, 26, 2, false, 0, true);
            else { Guards.I.Noise(body.localPosition.x, body.localPosition.z, 45); Guards.I.HitEnemies(body.localPosition, fwd, 18, 26, 2, false, 0, true); }
        }

        void ToggleLock()
        {
            if (hardLock) { hardLock = false; LockTarget = null; return; }
            LockTarget = NearestEnemy(16, CamForward);
            hardLock = LockTarget != null;
        }

        LandEnemy NearestEnemy(float range, Vector3 prefer)
        {
            if (InArena || Guards.I == null) return null;
            LandEnemy best = null;
            float bs = 1e9f;
            foreach (var e in Guards.I.Live)
            {
                var to = e.Pos - body.localPosition; to.y = 0;
                float d = to.magnitude;
                if (d > range) continue;
                float score = d - (prefer.sqrMagnitude > 0 && d > .01f ? Vector3.Dot(prefer.normalized, to / d) * 2.5f : 0);
                if (score < bs) { bs = score; best = e; }
            }
            return best;
        }

        /// <summary>A guard's swing reaches you.</summary>
        public void ReceiveHit(LandEnemy e, bool unblockable, float dmg)
        {
            var from = e.Pos;
            bool parried = TakeHit(from, dmg, unblockable, 0);
            if (parried) Guards.I.Stagger(e, 1.6f);
        }

        /// <summary>
        /// Something hits you from a local position. Returns true if you parried it.
        /// knock = metres of knockback (Hywel's attacks).
        /// </summary>
        public bool TakeHit(Vector3 fromLocal, float dmg, bool unblockable, float knock)
        {
            if (st.Mode != GameMode.Land || body == null) return false;
            var head = Root.TransformPoint(body.localPosition + Vector3.up * 2.5f);
            var dir = body.localPosition - fromLocal; dir.y = 0;
            dir = dir.sqrMagnitude > .001f ? dir.normalized : -body.forward;
            if (Rolling) { Float(head, "Dodged", new Color(.7f, .9f, 1f)); return false; }
            if (blockHeld && !unblockable)
            {
                if (Time.time - blockStart <= .3f)
                {
                    Float(head, "Parry!", new Color(1f, .85f, .3f));
                    SeaFx.I.Pop(head + Root.TransformDirection(body.forward) * .6f, 0xfff2a0, 1.6f, .25f);
                    return true;
                }
                Float(head, "Blocked", Color.white);
                if (knock > 0) Knock(dir, knock * .35f);
                return false;
            }
            st.Hp -= dmg;
            HitFlash = .35f;
            Crouch = false;
            CombatKit.Blood(head);
            if (knock > 0) Knock(dir, knock);
            if (st.Hp <= 0) StartCoroutine(Die());
            return false;
        }

        public void Knock(Vector3 dir, float dist)
        {
            kbVel = dir * dist / .3f;
            kbT = .3f;
            atkDur = 0;
            rollT = 0;
        }

        IEnumerator Die()
        {
            if (doorBusy) yield break;
            doorBusy = true;
            SeaHUD.Toast("You were beaten!");
            SeaHUD.FadeTo(1);
            yield return new WaitForSeconds(.7f);
            st.Hp = PirateState.MaxHp;
            if (InArena) HywelArena.I.Respawn();
            else
            {
                Place(spawn.x, spawn.y, spawnYaw);
                Guards.I.ResetGuards();
                Guards.I.ResetBoss();
            }
            SeaHUD.FadeTo(0);
            doorBusy = false;
        }

        void Heal(bool rum)
        {
            if (st.Hp >= PirateState.MaxHp) { SeaHUD.Toast("Already at full health"); return; }
            if (!rum)
            {
                if (st.Bandages <= 0) { SeaHUD.Toast("No bandages. Buy them in a shop."); return; }
                st.Bandages--;
                st.Hp = Mathf.Min(PirateState.MaxHp, st.Hp + 4);
                SeaHUD.Toast($"Bandaged. +4 health ({st.Bandages} left)");
            }
            else
            {
                if (st.Rums <= 0) { SeaHUD.Toast("No rum. Buy it in a shop."); return; }
                st.Rums--;
                st.Hp = PirateState.MaxHp;
                SeaHUD.Toast($"Rum! Fully healed ({st.Rums} left)");
            }
        }

        // ================================================================ weapons

        public void Equip(int i, bool announce)
        {
            st.CurWeapon = i;
            if (weapon != null) Destroy(weapon.gameObject);
            var W = Weapons.All[i];
            float len = (W.ranged ? .55f : W.hook ? .9f : i == Weapons.Rapier ? 1.2f : 1.05f) * CombatKit.HumanScale;
            weapon = CombatKit.SpawnWeapon(Weapons.Prefab(i, assets), body != null ? body.parent : lw.Root, len);
            if (weapon != null && i == Weapons.Ember)
                foreach (var r in weapon.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.materials;
                    foreach (var m in mats) if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", PG.Hex(0xff8a3a));
                    r.materials = mats;
                }
            if (announce) StripTime = 2.4f;
        }

        void CycleWeapon(int dir)
        {
            var l = st.Owned.OrderBy(x => x).ToList();
            if (l.Count > 1) Equip(l[(l.IndexOf(st.CurWeapon) + dir + l.Count) % l.Count], true);
            else StripTime = 2.4f;
        }

        // ================================================================ interacting

        void UpdateNearby()
        {
            var p = body.localPosition;
            nearDoorB = null;
            nearHole = nearShip = nearChest = false;
            Npc npc = null;
            if (!InArena)
            {
                if (lw.Cinder)
                {
                    var inB = lw.BuildingAt(p.x, p.z);
                    float dm = 5.8f;
                    foreach (var b in lw.Buildings)
                    {
                        float dd = Vector2.Distance(new Vector2(p.x, p.z), b.doorC);
                        if (dd < dm) { dm = dd; nearDoorB = b; nearDoorInside = b == inB; }
                    }
                    nearHole = Vector2.Distance(new Vector2(p.x, p.z), LandWorld.Hole) < 5.5f;
                }
                npc = lw.NearestNpc(p);
                var bl = lw.Root.InverseTransformPoint(ship.transform.position);
                nearShip = Vector2.Distance(new Vector2(bl.x, bl.z), new Vector2(p.x, p.z)) < 28;
            }
            else nearChest = HywelArena.I.NearChest(p);
            if (Talking != null && Vector3.Distance(Talking.t.localPosition, p) > 8) CloseUI();

            bool bossNear = !InArena && Guards.I.Boss.Alive && Vector3.Distance(Guards.I.Boss.Pos, p) < 30;
            if (UIOpen) Prompt = "";
            else if (nearChest) Prompt = "Press E to open the treasure chest";
            else if (nearHole) Prompt = "Press E to climb down into the hole";
            else if (nearDoorB != null && !doorBusy) Prompt = nearDoorInside ? "Press E to go outside" : "Press E to enter";
            else if (npc != null) Prompt = "Press E to talk to " + npc.name;
            else if (nearShip && !bossNear) Prompt = "Press E to board your ship";
            else Prompt = "";
            nearNpc = npc;
        }

        Npc nearNpc;

        void Interact()
        {
            if (ItemGetTitle != null) { CloseItemGet(); return; }
            if (UIOpen) { Advance(); return; }
            if (nearChest) { HywelArena.I.OpenChest(); return; }
            if (nearHole) { HywelArena.I.Enter(); return; }
            if (nearDoorB != null && !doorBusy) { StartCoroutine(UseDoor(nearDoorB, nearDoorInside)); return; }
            if (nearNpc != null) { Talking = nearNpc; TalkLine = 0; return; }
            if (nearShip) BoardShip();
        }

        IEnumerator UseDoor(Building b, bool inside)
        {
            doorBusy = true;
            SeaHUD.FadeTo(1);
            yield return new WaitForSeconds(.45f);
            var t = inside ? b.doorOut : b.doorIn;
            Place(t.x, t.y, inside ? b.outYaw : b.inYaw);
            yield return new WaitForSeconds(.1f);
            SeaHUD.FadeTo(0);
            doorBusy = false;
        }

        void Advance()
        {
            if (ShopOpen) { CloseUI(); return; }
            if (Talking == null) return;
            TalkLine++;
            if (TalkLine >= Talking.lines.Length) { if (Talking.shop) { ShopOpen = true; } else CloseUI(); }
        }

        public void CloseUI()
        {
            Talking = null;
            ShopOpen = false;
            ItemGetTitle = null;
        }

        /// <summary>Shop rows (index, label, enabled). Weapons first, then map, shot, bandage, rum.</summary>
        public List<(int index, string label)> ShopRows()
        {
            var rows = new List<(int, string)>();
            for (int i = 0; i < Weapons.All.Length; i++)
            {
                var w = Weapons.All[i];
                if (w.locked && !st.Owned.Contains(i)) continue;
                string state = st.Owned.Contains(i) ? (st.CurWeapon == i ? "equipped" : "owned, click to equip") : w.cost + " gold";
                rows.Add((i, $"{w.name} · {state} · {w.desc}"));
            }
            int n = Weapons.All.Length;
            rows.Add((n, $"Treasure Map · 120 gold · lets you land on treasure islands (you hold {st.MapsOwned})"));
            rows.Add((n + 1, $"Pistol Shot x6 · 40 gold · you hold {st.PistolAmmo}"));
            rows.Add((n + 2, $"Bandage · 30 gold · restores 4 health, press H (you hold {st.Bandages})"));
            rows.Add((n + 3, $"Rum Flask · 75 gold · restores all health, press J (you hold {st.Rums})"));
            return rows;
        }

        public void ShopPick(int row)
        {
            var rows = ShopRows();
            if (row < 0 || row >= rows.Count) return;
            int i = rows[row].index, n = Weapons.All.Length;
            if (i == n) Buy(120, () => { st.MapsOwned++; ItemGet("Treasure Map", "Lets you land on treasure islands. Gold dots on the radar mark them."); });
            else if (i == n + 1)
            {
                if (!st.Owned.Contains(Weapons.Pistol)) SeaHUD.Toast("Buy the pistol first");
                else Buy(40, () => { st.PistolAmmo += 6; ItemGet("Pistol Shot x6", "Six more rounds for your flintlock."); });
            }
            else if (i == n + 2) Buy(30, () => { st.Bandages++; ItemGet("Bandage", "Restores 4 health. Press H to use it."); });
            else if (i == n + 3) Buy(75, () => { st.Rums++; ItemGet("Rum Flask", "Restores all your health. Press J to drink it."); });
            else
            {
                var w = Weapons.All[i];
                if (st.Owned.Contains(i)) Equip(i, true);
                else Buy(w.cost, () =>
                {
                    st.Owned.Add(i);
                    if (w.ranged) st.PistolAmmo += 6;
                    Equip(i, true);
                    ItemGet(w.name, char.ToUpper(w.desc[0]) + w.desc.Substring(1) + ".");
                });
            }
        }

        void Buy(int cost, System.Action give)
        {
            if (st.Money < cost) { SeaHUD.Toast($"Not enough gold ({st.Money} / {cost})"); return; }
            st.Money -= cost;
            give();
        }

        /// <summary>"You got the ...!" moment (Zelda-style banner).</summary>
        public void ItemGet(string name, string desc)
        {
            ItemGetTitle = "You got the " + name + "!";
            ItemGetDesc = desc;
            ItemGetTime = 0;
        }

        void CloseItemGet()
        {
            if (ItemGetTime < .9f) return;
            ItemGetTitle = null;
        }

        public void Float(Vector3 worldPos, string text, Color c) => Texts.Add(new FloatText { worldPos = worldPos, text = text, color = c });
    }
}
