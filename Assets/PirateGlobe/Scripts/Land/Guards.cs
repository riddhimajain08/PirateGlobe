using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PirateGlobe
{
    public enum Alert { Patrol, Suspicious, Search, Alert }
    public enum CState { Idle, Approach, Windup, Recover, Stagger }

    /// <summary>A guard or island boss on foot.</summary>
    public class LandEnemy
    {
        public string name = "Guard";
        public Transform t;
        public Animator anim;
        public Transform weapon;
        public float hp, maxHp;
        public bool isBoss;
        // stealth (Cinder Maw)
        public Alert state = Alert.Patrol;
        public float aw, lost, srch, react, wait, ph, baseYaw;
        public Vector2 last;
        public Vector2[] route;
        public int ri;
        public bool sentry;
        // combat
        public CState cst;
        public float cT, cd, hitFlash, dead, staggerFor, circleDir = 1, speed;
        public bool token, heavy;
        public bool shuffling; // moving back to its waiting spot (with hysteresis, so it doesn't flicker idle/walk)
        public float animSpeed;
        public Vector3 lastPos;
        public bool Alive => hp > 0 && t != null && t.gameObject.activeSelf;
        public Vector3 Pos => t.localPosition;
        public float Yaw => t.localEulerAngles.y * Mathf.Deg2Rad;
    }

    /// <summary>
    /// Guards and island bosses. On Cinder Maw the guards use stealth (vision cones, line of sight,
    /// hearing, awareness, alert spreading, search). On other islands they simply attack.
    /// In a fight, only one enemy attacks you at a time and every attack is telegraphed.
    /// Defeating an island's boss captures the island.
    /// Ported from the guards / stealth / boss sections of the prototype.
    /// </summary>
    public class Guards : MonoBehaviour
    {
        public static Guards I { get; private set; }

        public readonly List<LandEnemy> List = new List<LandEnemy>();
        public LandEnemy Boss { get; private set; }

        const float WALK = 2.3f, CHASE = 4.8f, Windup = .65f, HeavyWindup = .95f, Recover = .55f, Ring = 5f;
        static readonly Vector2[] GenericPosts = { new Vector2(-9, -31), new Vector2(9, -31), new Vector2(-6, -41), new Vector2(7, -41) };

        LandWorld lw;
        GlobeWorld world;
        PGAssets assets;
        float alertToastT, zoneOut;
        bool zoneIn;

        public void Init(LandWorld lw, GlobeWorld world, PGAssets assets)
        {
            I = this;
            this.lw = lw;
            this.world = world;
            this.assets = assets;
            for (int i = 0; i < 8; i++)
            {
                var go = CombatKit.Spawn(assets != null ? assets.crew : null, lw.Root, assets, -1, true, 1.1f);
                go.name = "Guard";
                go.SetActive(false);
                var e = new LandEnemy { t = go.transform, anim = go.GetComponentInChildren<Animator>() };
                e.weapon = CombatKit.SpawnWeapon(assets != null ? assets.cutlass : null, go.transform.parent, 1.15f * CombatKit.HumanScale);
                if (e.weapon != null) e.weapon.gameObject.SetActive(false);
                List.Add(e);
            }
            var bgo = CombatKit.Spawn(assets != null ? assets.captain : null, lw.Root, assets, 0x7a1c1c, true, 1.5f);
            bgo.name = "PirateLord";
            bgo.SetActive(false);
            Boss = new LandEnemy { name = "Pirate Lord", t = bgo.transform, anim = bgo.GetComponentInChildren<Animator>(), isBoss = true };
            Boss.weapon = CombatKit.SpawnWeapon(Weapons.Prefab(Weapons.Axe, assets), bgo.transform.parent, 1.5f * CombatKit.HumanScale);
            if (Boss.weapon != null) Boss.weapon.gameObject.SetActive(false);
        }

        IEnumerable<LandEnemy> All()
        {
            foreach (var e in List) yield return e;
            yield return Boss;
        }

        public IEnumerable<LandEnemy> Live => All().Where(e => e.Alive);

        void Show(LandEnemy e, bool on)
        {
            e.t.gameObject.SetActive(on);
            if (e.weapon != null) e.weapon.gameObject.SetActive(on);
        }

        // ---------------------------------------------------------------- reset

        public void ResetGuards()
        {
            var o = lw.Island;
            foreach (var e in List) Show(e, false);
            if (o == null) return;
            int idx = lw.IslandIndex;
            bool cin = o.cinder;
            bool beaten = PirateState.I.Captured.Contains(idx) || o.friendly;
            if (beaten) return;
            System.Func<float, float> P = IslandTerrain.PathX;
            var defs = cin
                ? new[]
                {
                    (r: new[] { new Vector2(P(-68) * .5f, -68) }, sc: true),
                    (r: new[] { new Vector2(-1, -84), new Vector2(1.5f, -95) }, sc: false),
                    (r: new[] { new Vector2(0, -106) }, sc: true),
                    (r: new[] { new Vector2(-1.5f, -117), new Vector2(1.5f, -127) }, sc: false),
                    (r: new[] { new Vector2(7, -142), new Vector2(-7, -142) }, sc: false),
                }
                : GenericPosts.Select(p => (r: new[] { p }, sc: true)).ToArray();
            for (int i = 0; i < defs.Length && i < List.Count; i++)
            {
                var e = List[i];
                e.hp = e.maxHp = 3;
                e.state = Alert.Patrol;
                e.aw = e.lost = e.srch = e.react = e.wait = e.dead = 0;
                e.ri = 0;
                e.ph = Random.value * 6;
                e.cst = CState.Idle;
                e.cd = 1 + Random.value;
                e.token = false;
                e.route = defs[i].r;
                e.sentry = defs[i].sc || defs[i].r.Length < 2;
                var p0 = e.route[0];
                e.t.localPosition = new Vector3(p0.x, lw.GY(p0.x, p0.y), p0.y);
                float yaw = e.route.Length > 1 ? Mathf.Atan2(e.route[1].x - p0.x, e.route[1].y - p0.y) : Mathf.PI;
                if (!cin) yaw = Mathf.Atan2(-p0.x, 20 - p0.y);
                e.baseYaw = yaw;
                e.t.localRotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
                Show(e, true);
            }
        }

        /// <summary>Ordinary islands have a pirate lord near the camp; beating him captures the island.</summary>
        public void ResetBoss()
        {
            var o = lw.Island;
            Show(Boss, false);
            if (o == null || o.cinder || o.friendly || PirateState.I.Captured.Contains(lw.IslandIndex)) return;
            Boss.hp = Boss.maxHp = 8;
            Boss.dead = 0;
            Boss.cst = CState.Idle;
            Boss.token = false;
            Boss.cd = 2;
            Boss.state = Alert.Patrol;
            Boss.t.localPosition = new Vector3(0, lw.GY(0, -35), -35);
            Boss.t.localRotation = Quaternion.Euler(0, 180, 0);
            Show(Boss, true);
        }

        // ---------------------------------------------------------------- update

        void Update()
        {
            var st = PirateState.I;
            var lp = LandPlayer.I;
            if (st == null || st.Mode != GameMode.Land || lp == null || lp.InArena || Cutscene.Active) return;
            float dt = Time.deltaTime;
            alertToastT -= dt;
            if (lw.Cinder) { UpdateStealth(dt, lp); StealthZone(dt, lp); }
            else
            {
                foreach (var e in List)
                {
                    if (!e.Alive) continue;
                    float d = Flat(lp.LocalPos - e.Pos).magnitude;
                    e.state = d < 32 ? Alert.Alert : Alert.Patrol;
                    if (e.state == Alert.Alert) e.last = new Vector2(lp.LocalPos.x, lp.LocalPos.z);
                }
                if (Boss.Alive)
                {
                    float d = Flat(lp.LocalPos - Boss.Pos).magnitude;
                    Boss.state = d < 45 ? Alert.Alert : Alert.Patrol;
                }
            }
            foreach (var e in All()) if (e.Alive) Fight(e, dt, lp);
            foreach (var e in All()) if (e.Alive) SmoothAnim(e, dt);
            UpdateDead(dt);
        }

        /// <summary>
        /// Walk/run animation from how far the enemy really moved, eased. Stops the pose flickering between
        /// idle and walk when they shuffle around their waiting spot or bump into cover (that looked like bouncing).
        /// </summary>
        static void SmoothAnim(LandEnemy e, float dt)
        {
            var moved = e.Pos - e.lastPos; moved.y = 0;
            e.lastPos = e.Pos;
            float real = dt > 0 && moved.magnitude < 1.5f ? moved.magnitude / dt : 0;
            float want = e.cst == CState.Windup || e.cst == CState.Recover || e.cst == CState.Stagger ? 0 : real * .65f;
            e.animSpeed = Mathf.Lerp(e.animSpeed, want, 1 - Mathf.Exp(-dt * 5));
            if (e.animSpeed < .25f && want < .25f) e.animSpeed = Mathf.MoveTowards(e.animSpeed, 0, dt);
            CombatKit.SetAnimSpeed(e.anim, e.animSpeed);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        bool Move(LandEnemy e, float tx, float tz, float sp, float dt)
        {
            var p = e.Pos;
            float dx = tx - p.x, dz = tz - p.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < .15f) return false;
            float stp = Mathf.Min(d, sp * dt), nx = p.x + dx / d * stp, nz = p.z + dz / d * stp;
            bool Ok(float x, float z) => !lw.Water(x, z) && !lw.CoverAt(x, z) && !lw.Solid(x, z);
            if (Ok(nx, nz)) { p.x = nx; p.z = nz; }
            else if (Ok(nx, p.z)) p.x = nx;
            else if (Ok(p.x, nz)) p.z = nz;
            else return false;
            p.y = lw.GY(p.x, p.z);
            e.t.localPosition = p;
            e.speed = sp;
            return true;
        }

        static void TurnTo(LandEnemy e, float ang, float dt, float rate)
        {
            float y = e.Yaw, d = Mathf.DeltaAngle(y * Mathf.Rad2Deg, ang * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            y += Mathf.Clamp(d, -rate * dt, rate * dt);
            e.t.localRotation = Quaternion.Euler(0, y * Mathf.Rad2Deg, 0);
        }

        // ---------------------------------------------------------------- stealth

        float Sees(LandEnemy e, LandPlayer lp, float d, float dx, float dz)
        {
            var px = lp.LocalPos.x; var pz = lp.LocalPos.z;
            float rng = lp.Crouch ? 9 : 26;
            if (lp.Crouch && lw.InHide(px, pz)) rng = 4;
            if (e.state == Alert.Alert) rng *= 1.5f;
            if (d > rng) return 0;
            float dot = (Mathf.Sin(e.Yaw) * dx + Mathf.Cos(e.Yaw) * dz) / Mathf.Max(d, .001f);
            if (e.state != Alert.Alert && d > 2.2f && dot < Mathf.Cos(.95f)) return 0;
            if (lw.LosBlocked(e.Pos.x, e.Pos.z, px, pz, lp.Crouch)) return 0;
            return 1 - d / rng;
        }

        public void RaiseAlert(LandEnemy g, float x, float z)
        {
            if (!lw.Cinder) return;
            bool was = g.state == Alert.Alert;
            g.state = Alert.Alert; g.aw = 1; g.last = new Vector2(x, z); g.lost = 0;
            foreach (var o in List)
            {
                if (o == g || !o.Alive || o.state == Alert.Alert) continue;
                if (Flat(o.Pos - g.Pos).magnitude < 26) { o.state = Alert.Alert; o.aw = 1; o.last = new Vector2(x, z); o.lost = 0; o.react = .35f + Random.value * .9f; }
            }
            if (!was && alertToastT <= 0) { SeaHUD.Toast("Spotted! The guards are alerted"); alertToastT = 4; }
        }

        /// <summary>A loud noise (a pistol shot): unalerted guards nearby come to look.</summary>
        public void Noise(float x, float z, float r)
        {
            if (!lw.Cinder) return;
            foreach (var g in List)
            {
                if (!g.Alive || g.state == Alert.Alert) continue;
                if (Flat(g.Pos - new Vector3(x, 0, z)).magnitude < r) { g.state = Alert.Search; g.last = new Vector2(x, z); g.srch = 7; g.aw = Mathf.Max(g.aw, .6f); }
            }
        }

        void UpdateStealth(float dt, LandPlayer lp)
        {
            float px = lp.LocalPos.x, pz = lp.LocalPos.z;
            float noise = lp.Crouch ? 0 : (lp.Moving ? (lp.Sprinting ? 16 : 8) : 0);
            foreach (var g in List)
            {
                if (!g.Alive || g.cst == CState.Stagger) continue;
                float dx = px - g.Pos.x, dz = pz - g.Pos.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                float vis = Sees(g, lp, d, dx, dz), heard = d < noise ? 1 - d / noise : 0;
                g.speed = 0;
                if (g.state == Alert.Alert)
                {
                    if (vis > 0 || d < 3) { g.last = new Vector2(px, pz); g.lost = 0; } else g.lost += dt;
                    if (g.react > 0) { g.react -= dt; TurnTo(g, Mathf.Atan2(g.last.x - g.Pos.x, g.last.y - g.Pos.z), dt, 6); }
                    if (g.lost > 4.5f) { g.state = Alert.Search; g.srch = 7; g.aw = .5f; g.token = false; g.cst = CState.Idle; }
                    continue; // the fight code moves alerted guards
                }
                float rate = vis > 0 ? .55f + 2.4f * vis + (d < 5 ? 3 : 0) : heard > 0 ? 1.1f * heard : 0;
                if (rate > 0) { g.aw += rate * dt; if (vis > 0 || heard > .3f) g.last = new Vector2(px, pz); }
                else g.aw = Mathf.Max(0, g.aw - .28f * dt);
                if (g.aw >= 1) RaiseAlert(g, px, pz);
                else if (g.state == Alert.Search)
                {
                    float td = Vector2.Distance(g.last, new Vector2(g.Pos.x, g.Pos.z));
                    if (td > 1.6f) { Move(g, g.last.x, g.last.y, CHASE * .6f, dt); TurnTo(g, Mathf.Atan2(g.last.x - g.Pos.x, g.last.y - g.Pos.z), dt, 6); }
                    else { g.srch -= dt; g.t.localRotation *= Quaternion.Euler(0, Mathf.Sin(g.srch * 2.2f) * 1.7f * dt * Mathf.Rad2Deg, 0); }
                    if (g.srch <= 0) { g.state = Alert.Patrol; g.aw = 0; }
                }
                else if (g.state == Alert.Suspicious || g.aw > .3f)
                {
                    g.state = Alert.Suspicious;
                    TurnTo(g, Mathf.Atan2(g.last.x - g.Pos.x, g.last.y - g.Pos.z), dt, 5);
                    if (g.aw < .12f) g.state = Alert.Patrol;
                }
                else if (g.sentry || g.route == null || g.route.Length < 2)
                {
                    g.ph += dt * .6f;
                    TurnTo(g, g.baseYaw + Mathf.Sin(g.ph) * 1.15f, dt, 3);
                }
                else if (g.wait > 0) g.wait -= dt;
                else
                {
                    var T = g.route[g.ri];
                    float td = Vector2.Distance(T, new Vector2(g.Pos.x, g.Pos.z));
                    if (td < .5f) { g.ri = (g.ri + 1) % g.route.Length; g.wait = .9f; }
                    else { Move(g, T.x, T.y, WALK, dt); TurnTo(g, Mathf.Atan2(T.x - g.Pos.x, T.y - g.Pos.z), dt, 3.5f); }
                }
            }
        }

        /// <summary>Leave the stealth area (back into the jungle) for a while and the guards return to their posts.</summary>
        void StealthZone(float dt, LandPlayer lp)
        {
            bool inside = lp.LocalPos.z < -62;
            if (inside)
            {
                if (!zoneIn && zoneOut > 4 && !PirateState.I.Captured.Contains(lw.IslandIndex) && List.Any(g => g.Alive && g.state != Alert.Patrol))
                {
                    ResetGuards();
                    SeaHUD.Toast("The guards are back at their posts");
                }
                zoneIn = true;
                zoneOut = 0;
            }
            else { zoneIn = false; zoneOut += dt; }
        }

        // ---------------------------------------------------------------- fighting

        bool TokenFree() => !All().Any(e => e.Alive && e.token);

        void Fight(LandEnemy e, float dt, LandPlayer lp)
        {
            e.hitFlash = Mathf.Max(0, e.hitFlash - dt);
            e.cd -= dt;
            e.cT += dt;
            if (e.state != Alert.Alert && e.cst != CState.Stagger)
            {
                e.token = false;
                e.cst = CState.Idle;
                return;
            }
            var to = Flat(lp.LocalPos - e.Pos);
            float d = to.magnitude;
            var dir = d > .01f ? to / d : e.t.forward;
            float speed = 0;
            float reach = e.isBoss ? 3.9f : 2.6f;

            switch (e.cst)
            {
                case CState.Stagger:
                    if (e.cT > e.staggerFor) { e.cst = CState.Idle; e.cd = 1.2f + Random.value; }
                    break;
                case CState.Idle:
                    if (e.react > 0) break;
                    // wait your turn at a distance, drifting sideways (unless you are the boss)
                    float want = e.isBoss ? 2.4f : Ring;
                    var ringPt = lp.LocalPos - dir * want + Vector3.Cross(Vector3.up, dir) * e.circleDir * (e.isBoss ? 0 : 1.5f);
                    var go = Flat(ringPt - e.Pos);
                    // start shuffling only when well off the spot, stop once close (no start/stop jitter)
                    if (go.magnitude > 1.2f) e.shuffling = true; else if (go.magnitude < .3f) e.shuffling = false;
                    if (e.shuffling) { speed = Mathf.Clamp(go.magnitude * 1.5f, 1.2f, e.isBoss ? 3.4f : 2.6f); if (!Move(e, e.Pos.x + go.normalized.x, e.Pos.z + go.normalized.z, speed, dt)) e.shuffling = false; }
                    if (Random.value < dt * .25f) e.circleDir = -e.circleDir;
                    if (e.cd <= 0 && TokenFree() && d < Ring + 4) { e.token = true; e.cst = CState.Approach; e.cT = 0; }
                    break;
                case CState.Approach:
                    speed = CHASE * .8f;
                    if (!Move(e, lp.LocalPos.x, lp.LocalPos.z, speed, dt)) speed = 0;
                    if (d < reach)
                    {
                        e.cst = CState.Windup;
                        e.cT = 0;
                        e.heavy = e.isBoss && Random.value < .25f; // red flash: can't be blocked, dodge it
                    }
                    else if (e.cT > 5) { e.token = false; e.cst = CState.Idle; e.cd = 1; }
                    break;
                case CState.Windup:
                    if (e.cT >= (e.heavy ? HeavyWindup : Windup))
                    {
                        if (d < reach + .9f) lp.ReceiveHit(e, e.heavy, e.isBoss ? 2 : 1);
                        e.cst = CState.Recover;
                        e.cT = 0;
                    }
                    break;
                case CState.Recover:
                    if (e.cT >= Recover) { e.token = false; e.cst = CState.Idle; e.cd = (e.isBoss ? 1.4f : 2.2f) + Random.value * 1.4f; }
                    break;
            }
            if (dir.sqrMagnitude > .001f && e.cst != CState.Stagger)
                e.t.localRotation = Quaternion.Slerp(e.t.localRotation, Quaternion.LookRotation(dir), 1 - Mathf.Pow(.002f, dt));
        }

        public void Stagger(LandEnemy e, float time)
        {
            e.token = false;
            e.cst = CState.Stagger;
            e.cT = 0;
            e.staggerFor = time;
        }

        /// <summary>Your swing or shot. Returns how many were hit.</summary>
        public int HitEnemies(Vector3 from, Vector3 fwd, float reach, float arcDeg, float dmg, bool strong, float knock, bool ranged = false)
        {
            int hits = 0;
            var st = PirateState.I;
            LandEnemy shotTarget = null;
            if (ranged)
            {
                float bd = 1e9f;
                foreach (var e in Live)
                {
                    var to = Flat(e.Pos - from);
                    if (to.magnitude < reach && Vector3.Angle(fwd, to) < 26 && to.magnitude < bd) { bd = to.magnitude; shotTarget = e; }
                }
            }
            foreach (var e in Live.ToList())
            {
                var to = Flat(e.Pos - from);
                if (ranged) { if (e != shotTarget) continue; }
                else if (to.magnitude > reach + (e.isBoss ? .8f : 0) || Vector3.Angle(fwd, to) > arcDeg) continue;
                var head = lw.Root.TransformPoint(e.Pos + Vector3.up * (e.isBoss ? 3.6f : 2.6f));
                hits++;
                // silent takedown: from behind, while the guard isn't on to you
                bool behind = Vector3.Dot(e.t.forward, Flat(from - e.Pos)) < 0;
                if (!ranged && !e.isBoss && lw.Cinder && e.state != Alert.Alert && behind && e.aw < .7f)
                {
                    e.hp = 0;
                    st.Money += 25;
                    CombatKit.Blood(head, 2f);
                    SeaHUD.Toast("Silent takedown +25g");
                    continue;
                }
                float d = dmg;
                if (e.cst == CState.Stagger) { d *= 1.5f; LandPlayer.I.Float(head, "Counter!", new Color(1f, .85f, .3f)); }
                e.hp -= d;
                e.hitFlash = .3f;
                CombatKit.Blood(head);
                if (lw.Cinder) RaiseAlert(e, from.x, from.z);
                if (!e.isBoss || knock > 3) Push(e, to.normalized, ranged ? .2f : knock * (strong ? 2.2f : 1f));
                if (e.cst == CState.Windup || strong) Stagger(e, strong ? 1.1f : .5f);
                if (e.hp <= 0)
                {
                    e.token = false;
                    if (e.isBoss) { st.Money += 250; SeaHUD.Toast("Boss defeated! +250 gold"); IslandCapture.Capture(lw.IslandIndex, false); }
                    else st.Money += 15;
                    CombatKit.Blood(head, 2.2f);
                }
            }
            return hits;
        }

        /// <summary>Knock an enemy back; into the sea finishes them.</summary>
        void Push(LandEnemy e, Vector3 dir, float dist)
        {
            float left = dist;
            var p = e.Pos;
            while (left > 0)
            {
                float stp = Mathf.Min(.5f, left);
                left -= stp;
                float nx = p.x + dir.x * stp, nz = p.z + dir.z * stp;
                if (lw.H(nx, nz) < .1f && !lw.OnPier(nx, nz)) { e.hp = 0; SeaHUD.Toast("Knocked into the water!"); break; }
                if (lw.CoverAt(nx, nz) || lw.Solid(nx, nz)) break;
                p.x = nx; p.z = nz;
            }
            p.y = lw.GY(p.x, p.z);
            e.t.localPosition = p;
        }

        void UpdateDead(float dt)
        {
            foreach (var e in All())
            {
                if (e.hp > 0 || !e.t.gameObject.activeSelf) continue;
                if (e.dead == 0) CombatKit.SetAnimSpeed(e.anim, 0);
                e.dead += dt;
                e.t.localRotation = Quaternion.Euler(0, e.Yaw * Mathf.Rad2Deg, 0) * Quaternion.Euler(-Mathf.Min(83f, e.dead * 170f), 0, 0);
                if (e.dead > 1.4f) Show(e, false);
            }
        }

        void LateUpdate()
        {
            if (PirateState.I == null || PirateState.I.Mode != GameMode.Land) return;
            foreach (var e in All())
            {
                if (!e.t.gameObject.activeSelf) continue;
                float ang = e.cst == CState.Windup ? Mathf.Lerp(-35f, -165f, Mathf.Clamp01(e.cT / (e.heavy ? HeavyWindup : Windup)))
                          : e.cst == CState.Recover ? Mathf.Lerp(-165f, -20f, Mathf.Clamp01(e.cT / .18f))
                          : e.cst == CState.Stagger ? -5f : -35f;
                CombatKit.PoseArm(e.t, e.anim, e.weapon, e.hp > 0 ? ang : -10f, false);
            }
        }

        /// <summary>Overall stealth status for the HUD (Cinder Maw only).</summary>
        public string StealthStatus(out Color c)
        {
            var live = List.Where(g => g.Alive).ToList();
            c = new Color(.81f, .85f, .86f);
            if (live.Any(g => g.state == Alert.Alert)) { c = PG.Hex(0xe63a2a); return "ALERT"; }
            if (live.Any(g => g.state == Alert.Search)) { c = PG.Hex(0x7aa6d8); return "SEARCHING"; }
            if (live.Any(g => g.aw > .05f)) { c = PG.Hex(0xf2b632); return "NOTICED"; }
            bool crouch = LandPlayer.I != null && LandPlayer.I.Crouch;
            if (crouch) { c = PG.Hex(0x7ad88a); return "HIDDEN · CROUCHING"; }
            return live.Count > 0 ? "UNSEEN" : "";
        }
    }

    /// <summary>Taking islands: flag turns blue, infamy rises, treasure is looted, a short victory scene.</summary>
    public static class IslandCapture
    {
        public static void Capture(int i, bool silent)
        {
            var st = PirateState.I;
            var world = Object.FindAnyObjectByType<GlobeWorld>();
            if (i < 0 || world == null || st.Captured.Contains(i)) return;
            st.Captured.Add(i);
            Guards.I?.ResetGuards(); // the island is yours: its guards are gone
            st.Infamy = Mathf.Min(10, st.Infamy + 2);
            world.RefreshFlag(i);
            LandWorld.I?.RefreshFlags();
            var o = world.Islands[i];
            if (o.treasure && !st.Looted.Contains(i))
            {
                st.Looted.Add(i);
                int loot = 180 + Random.Range(0, 120);
                st.Money += loot;
                SeaHUD.Toast($"Treasure found! +{loot} gold");
            }
            if (!silent && st.Mode == GameMode.Land && LandWorld.I != null && LandWorld.I.IslandIndex == i) VictoryScene(o.name);
        }

        static void VictoryScene(string islandName)
        {
            var lp = LandPlayer.I;
            if (lp == null) return;
            var c = lp.LocalPos;
            float yw = lp.Yaw;
            var shots = new List<Cutscene.Shot>
            {
                Cutscene.LandOrbit(4.2f, c, 16, 12, 9, 7, .2f, 1.1f, 1.2f, "The last of the pirate lord's men run for their ships.", ""),
                Cutscene.LandOrbit(3.6f, c, 4, 3.4f, 1.6f, 2f, yw + .3f, yw - .3f, 1.9f, islandName + " is free.", "ISLAND LIBERATED"),
                Cutscene.LandOrbit(4.2f, c, 8, 7, 2.2f, 2.6f, yw + Mathf.PI - 1.1f, yw + Mathf.PI + 1.1f, 1.5f, "Twenty years under that flag. We thought no one would ever come.", "ELDER"),
                Cutscene.LandOrbit(5, c, 6, 26, 4, 16, yw + Mathf.PI - .5f, yw + Mathf.PI + 1.3f, 1.2f, "Four islanders join your crew.", "CREW RECRUITED"),
            };
            Cutscene.I.Play(shots, () => { PirateState.I.Crew += 4; SeaHUD.Toast($"+4 crew · {PirateState.I.Crew} total"); });
        }
    }
}
