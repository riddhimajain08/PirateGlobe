using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGlobe
{
    /// <summary>
    /// Everything that fights at sea: your cannons (mouse aim, click/Space to fire),
    /// marine patrols and pursuit fleets, merchants, pirates, your captured fleet,
    /// bribes and surrender, wanted stars and infamy.
    /// Ported from the MARINES / CIVILIANS / PIRATES / AIM, CANNONS sections of the prototype.
    /// </summary>
    [DefaultExecutionOrder(10)] // after the player ship has moved
    public class SeaCombat : MonoBehaviour
    {
        public static SeaCombat I { get; private set; }

        /// <summary>Marine size classes: sloop, frigate, galleon, man-o'-war.</summary>
        static readonly (int hp, int fp, float sc)[] Tier = { (3, 1, 1f), (5, 2, 1.25f), (8, 3, 1.5f), (12, 4, 1.8f) };
        const float BaseShipLength = 12f;

        public readonly List<SeaShip> Marines = new List<SeaShip>();
        public readonly List<SeaShip> Merchants = new List<SeaShip>();
        public readonly List<SeaShip> Pirates = new List<SeaShip>();
        public readonly List<SeaShip> Fleet = new List<SeaShip>();

        /// <summary>A marine asking for a bribe (null when none).</summary>
        public SeaShip DemandShip { get; private set; }
        public float DemandTime { get; private set; }
        public int DemandCost { get; private set; }

        /// <summary>Where the mouse aims on the sea (unit vector), and whether a ship is under it.</summary>
        public Vector3 AimU { get; private set; } = Vector3.forward;
        public bool AimLocked { get; private set; }

        GlobeWorld world;
        ShipSailing ship;
        PGAssets assets;
        Camera cam;
        PirateState st;
        Transform shipRoot;
        float cool, ammoT, fleetW;

        public void Init(GlobeWorld world, ShipSailing ship, PGAssets assets, Camera cam)
        {
            I = this;
            this.world = world;
            this.ship = ship;
            this.assets = assets;
            this.cam = cam;
            st = PirateState.I;
            shipRoot = new GameObject("AIShips").transform;
        }

        /// <summary>Marine view radius: grows with infamy, huge when wanted.</summary>
        public float ViewRadius => st.Wanted > 0 ? 120 + st.Wanted * 25 : 50 + Mathf.Min(st.Infamy, 10) * 3;

        public IEnumerable<SeaShip> AllEnemies => Marines.Concat(Merchants).Concat(Pirates);

        void Update()
        {
            if (st.Mode != GameMode.Sea) return;
            float dt = Time.deltaTime, t = Time.time;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool input = !st.Busy && !Cutscene.Active && (GameFlow.I == null || GameFlow.I.Playing);
            if (GameFlow.I != null && !GameFlow.I.Playing) return; // title screen / paused: the sea waits

            if (input && kb != null)
            {
                if (kb.pKey.wasPressedThisFrame) PayDemand();
                if (kb.uKey.wasPressedThisFrame) Surrender();
                if (kb.bKey.wasPressedThisFrame) Boarding.I?.TryBoard();
                if (kb.spaceKey.wasPressedThisFrame) Fire();
                // TODO BEFORE RELEASE: remove this test key (see BEFORE_RELEASE.md). F9 adds 3 infamy so marines ask for bribes
                if (kb.f9Key.wasPressedThisFrame) { st.Infamy = Mathf.Min(10, st.Infamy + 3); SeaHUD.Toast($"Infamy {st.Infamy:0.0} (test key)"); }
            }
            if (input && mouse != null && mouse.leftButton.wasPressedThisFrame) Fire();

            UpdateMarines(dt, t);
            UpdatePirates(dt, t);
            UpdateFleet(dt, t);

            if (st.Ammo < PirateState.MaxAmmo) { ammoT += dt; if (ammoT >= 1.8f) { st.Ammo++; ammoT = 0; } }
            else ammoT = 0;
            cool -= dt;
            Aim();

            if (ship.Hull <= 0) Sunk();
        }

        // ---------------------------------------------------------------- spawning

        /// <summary>A random spot a-b metres from the player, with a random heading (like ringPos()).</summary>
        (Vector3 q, Vector3 g) RingPos(float a, float b)
        {
            var p = ship.P;
            var ax = PG.Rotate(Vector3.Cross(p, ship.H), p, Random.value * 6.283f);
            var q = PG.Rotate(p, ax, (a + Random.value * (b - a)) / PG.R);
            var g = PG.Rotate(PG.Tangent(p, q), q, Random.value * 6.283f);
            return (q, g);
        }

        Transform MakeModel(GameObject prefab, float length, string name, int fallbackHex)
        {
            Transform t;
            if (prefab != null) t = ShipSailing.FitModel(prefab, length, assets.playerShipYaw, assets.playerShipDraft * length / BaseShipLength);
            else
            {
                t = new GameObject(name).transform;
                Parts.Lit(t, MeshKit.Box(length * .3f, length * .13f, length), fallbackHex, Vector3.zero);
                Parts.Lit(t, MeshKit.Cylinder(.12f, .12f, length * .6f, 8), 0x222222, new Vector3(0, length * .35f, 0));
            }
            t.name = name;
            t.SetParent(shipRoot, true);
            return t;
        }

        SeaShip NewMarine(Vector3 q, Vector3 g, int tier)
        {
            var T = Tier[tier];
            var prefab = assets != null && assets.marineShips != null && assets.marineShips.Length > 0
                ? assets.marineShips[Mathf.Min(tier, assets.marineShips.Length - 1)] : null;
            var s = new SeaShip
            {
                kind = ShipKind.Marine, q = q, g = g, aq = q, hp = T.hp, mhp = T.hp, fp = T.fp, sc = T.sc,
                cd = 2, ph = Random.value * 6, pr = 55,
                m = MakeModel(prefab, BaseShipLength * T.sc, "Marine", 0x24324d)
            };
            Marines.Add(s);
            return s;
        }

        void SpawnMerchant(float a, float b)
        {
            var (q, g) = RingPos(a, b);
            Merchants.Add(new SeaShip
            {
                kind = ShipKind.Merchant, q = q, g = g, aq = q, hp = 2, mhp = 2, ph = Random.value * 6, pr = 90, sp = 8,
                m = MakeModel(assets != null ? assets.merchantShip : null, BaseShipLength * .85f, "Merchant", 0x6b5a3a)
            });
        }

        SeaShip NewPirate(Vector3 q, Vector3 g, int tier)
        {
            var T = Tier[Mathf.Min(2, tier)];
            var s = new SeaShip
            {
                kind = ShipKind.Pirate, mode = ShipMode.Hunt, q = q, g = g, aq = q, hp = T.hp + 1, mhp = T.hp + 1,
                fp = T.fp, sc = T.sc, cd = 2.2f, ph = Random.value * 6, pr = 70,
                m = MakeModel(assets != null ? assets.pirateShip : null, BaseShipLength * T.sc * .95f, "Pirate", 0x2a1a12)
            };
            Pirates.Add(s);
            return s;
        }

        void Remove(List<SeaShip> list, SeaShip s)
        {
            list.Remove(s);
            if (s.m != null) Destroy(s.m.gameObject);
            s.m = null;
        }

        // ---------------------------------------------------------------- marines and merchants

        void UpdateMarines(float dt, float t)
        {
            var p = ship.P;
            st.Infamy = Mathf.Max(0, Mathf.Min(10, st.Infamy) - dt / 60f); // infamy fades over time
            float vr = ViewRadius;
            int want = 1 + Mathf.CeilToInt(st.Infamy * 1.5f);
            var patrols = Marines.Where(s => !s.pursuit && s.mode != ShipMode.Parley).ToList();
            if (patrols.Count < want && Random.value < dt * .8f)
            {
                var (q, g) = RingPos(140, 260);
                NewMarine(q, g, 0);
            }
            else if (patrols.Count > want + 2 && Random.value < dt * .3f)
            {
                var f = patrols.FirstOrDefault(s => s.mode == ShipMode.Patrol && s.d > 150);
                if (f != null) Remove(Marines, f);
            }
            if (Merchants.Count < 9 && Random.value < dt * .5f) SpawnMerchant(130, 300);

            // each new star sends more, bigger warships
            if (st.Wanted < fleetW) fleetW = st.Wanted;
            if (st.Wanted > fleetW)
            {
                int n = st.Wanted - (int)fleetW + (fleetW == 0 ? 1 : 0);
                int tier = Mathf.Min(3, Mathf.FloorToInt(st.Wanted / 1.5f));
                for (int i = 0; i < n; i++)
                {
                    var (q, g) = RingPos(100, 150);
                    var s = NewMarine(q, g, tier);
                    s.pursuit = true;
                    s.mode = ShipMode.Chase;
                }
                fleetW = st.Wanted;
            }

            bool seen = false;
            for (int i = Marines.Count - 1; i >= 0; i--)
            {
                var s = Marines[i];
                s.d = PG.SurfaceDist(s.q, p);
                s.cd -= dt;
                s.ign -= dt;
                if (s.d < vr) seen = true;
                if (!s.pursuit && s.mode == ShipMode.Patrol && s.d > 450) { Remove(Marines, s); continue; }
                if (s.mode == ShipMode.Patrol && s.d < vr) // you entered its view radius
                {
                    if (st.Wanted > 0) { s.mode = ShipMode.Chase; s.lost = 0; }
                    else if (st.Infamy >= .5f && DemandShip == null && s.ign <= 0) StartBribe(s);
                }
                if (s.mode == ShipMode.Chase)
                {
                    s.lost = s.d > vr * 1.7f ? s.lost + dt : 0;
                    if (s.lost > 4) { s.mode = ShipMode.Patrol; s.pursuit = false; s.aq = s.q; }
                    s.Sail(world, Mathf.Clamp(s.AngleTo(p) * 3, -1, 1) * 1.2f, s.d < 18 ? 8 : (15 + st.Wanted) * PG.SPD, dt, t);
                    if (s.d < 50 && s.cd <= 0) { s.cd = 2.4f; EnemyFire(s); }
                }
                else if (s.mode == ShipMode.Parley)
                    s.Sail(world, Mathf.Clamp(s.AngleTo(p) * 3, -1, 1) * 1.2f, s.d > 22 ? 10 : 4, dt, t);
                else
                    s.Sail(world, PG.SurfaceDist(s.q, s.aq) > s.pr ? Mathf.Clamp(s.AngleTo(s.aq) * 3, -1, 1) * .9f : s.Wander(dt), 8, dt, t);
            }

            for (int i = Merchants.Count - 1; i >= 0; i--)
            {
                var s = Merchants[i];
                s.d = PG.SurfaceDist(s.q, p);
                if (s.d > 450) { Remove(Merchants, s); continue; }
                s.Sail(world, PG.SurfaceDist(s.q, s.aq) > s.pr ? Mathf.Clamp(s.AngleTo(s.aq) * 3, -1, 1) * .7f : s.Wander(dt) * .6f, s.sp, dt, t);
            }

            // wanted clears after 30 s with no marine seeing you
            if (st.Wanted > 0)
            {
                if (seen) st.CalmTime = 0; else st.CalmTime += dt;
                if (st.CalmTime >= 30)
                {
                    st.Wanted = 0;
                    st.CalmTime = 0;
                    fleetW = 0;
                    foreach (var s in Marines)
                    {
                        s.pursuit = false;
                        if (s.mode == ShipMode.Chase) { s.mode = ShipMode.Patrol; s.aq = s.q; }
                    }
                    SeaHUD.Toast("You lost the marines. Wanted cleared.");
                }
            }
            else st.CalmTime = 0;

            if (DemandShip != null)
            {
                bool alive = Marines.Contains(DemandShip);
                if (!alive || DemandShip.d > vr * 1.7f)
                {
                    if (alive) SeaHUD.Toast("You slipped away from the marine.");
                    EndDemand(false);
                }
                else
                {
                    DemandTime -= dt;
                    if (DemandTime <= 0)
                    {
                        st.Wanted = Mathf.Max(1, st.Wanted);
                        st.CalmTime = 0;
                        SeaHUD.Toast("You didn't pay. The marines are after you!");
                        EndDemand(true);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- bribes

        void StartBribe(SeaShip s)
        {
            DemandShip = s;
            DemandTime = 15;
            DemandCost = 60 + 30 * Mathf.CeilToInt(st.Infamy);
            s.mode = ShipMode.Parley;
            SeaHUD.Toast("A marine spotted you!");
        }

        void EndDemand(bool chase)
        {
            var s = DemandShip;
            if (s != null)
            {
                s.mode = chase ? ShipMode.Chase : ShipMode.Patrol;
                s.aq = s.q;
                s.lost = 0;
                s.ign = chase ? 0 : 40;
            }
            DemandShip = null;
        }

        void PayDemand()
        {
            if (DemandShip == null) return;
            if (st.Money < DemandCost) { SeaHUD.Toast($"Not enough gold ({st.Money} / {DemandCost})"); return; }
            st.Money -= DemandCost;
            st.Infamy = Mathf.Max(0, st.Infamy - 2);
            SeaHUD.Toast("Bribe paid. Your infamy dropped.");
            EndDemand(false);
        }

        void Surrender()
        {
            if (DemandShip == null) return;
            int bi = -1;
            float bd = 1e9f;
            foreach (int i in st.Captured)
            {
                float d = PG.SurfaceDist(world.Islands[i].n, ship.P);
                if (d < bd) { bd = d; bi = i; }
            }
            if (bi < 0) { SeaHUD.Toast("You have no island to surrender."); return; }
            st.Captured.Remove(bi);
            world.Islands[bi].flag.sharedMaterial = PGMat.Lit(PG.Hex(0xcc2222));
            st.Infamy = Mathf.Max(0, st.Infamy - 2);
            SeaHUD.Toast($"You surrendered {world.Islands[bi].name}.");
            EndDemand(false);
        }

        // ---------------------------------------------------------------- pirates and your fleet

        void UpdatePirates(float dt, float t)
        {
            var p = ship.P;
            if (Pirates.Count < 4 + Mathf.FloorToInt(st.Infamy / 2) && Random.value < dt * .3f)
            {
                var (q, g) = RingPos(130, 260);
                NewPirate(q, g, Random.Range(0, 2));
            }
            for (int i = Pirates.Count - 1; i >= 0; i--)
            {
                var s = Pirates[i];
                s.d = PG.SurfaceDist(s.q, p);
                s.cd -= dt;
                if (s.d > 520) { Remove(Pirates, s); continue; }
                bool see = false;
                if (s.d < 85) see = Vector3.Dot(s.g, PG.Tangent(p, s.q)) > .75f; // only inside their forward view cone
                if (see) { s.mode = ShipMode.Chase; s.lost = 0; }
                else if (s.mode == ShipMode.Chase) { s.lost += dt; if (s.lost > 5) s.mode = ShipMode.Hunt; }
                if (s.mode == ShipMode.Chase)
                {
                    s.Sail(world, Mathf.Clamp(s.AngleTo(p) * 2.8f, -1, 1) * 1.15f, s.d < 20 ? 9 : 14 * PG.SPD, dt, t);
                    if (s.d < 48 && s.cd <= 0) { s.cd = 2.8f; EnemyFire(s); }
                }
                else s.Sail(world, s.Wander(dt) * .8f, 9, dt, t);
            }
        }

        /// <summary>Captured ships follow in formation and shell nearby pirates.</summary>
        void UpdateFleet(float dt, float t)
        {
            var p = ship.P;
            for (int i = Fleet.Count - 1; i >= 0; i--)
            {
                var s = Fleet[i];
                var des = PG.Rotate(p, ship.H, (i % 2 == 1 ? -1 : 1) * (.045f + i * .018f));
                float d = PG.SurfaceDist(s.q, des);
                if (d > 9) s.Sail(world, Mathf.Clamp(s.AngleTo(des) * 2.8f, -1, 1), Mathf.Min(20, 9 + d * .18f) * PG.SPD, dt, t);
                else if (d > 4) s.Sail(world, Mathf.Clamp(s.AngleTo(des) * 1.5f, -1, 1), 8 * PG.SPD, dt, t);
                else s.Sail(world, s.Wander(dt) * .35f, 5, dt, t);

                s.cd -= dt;
                if (s.cd > 0) continue;
                SeaShip target = null;
                float bd = 60;
                foreach (var e in Pirates)
                {
                    float dd = PG.SurfaceDist(s.q, e.q);
                    if (e.hp > 0 && dd < bd) { bd = dd; target = e; }
                }
                if (target == null) { s.cd = 1; continue; }
                s.cd = 2.8f + Random.value * .8f;
                SeaFx.I.Pop(s.m.position + s.q * 2.5f, 0xffd24a, 2.2f, .18f);
                float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(s.q, target.q), -1, 1));
                var tg = target;
                SeaFx.I.Ball(s.q, target.q, Mathf.Max(.25f, ang * PG.R / 70), .45f, 0x222222, 3, () =>
                {
                    if (!Pirates.Contains(tg)) return;
                    tg.hp--;
                    if (tg.m != null) SeaFx.I.Pop(tg.m.position + tg.q * 2, 0xff6a1e, 3.5f, .35f);
                    if (tg.hp <= 0)
                    {
                        Pirates.Remove(tg);
                        st.Money += 40;
                        SeaHUD.Toast("Fleet ship sank a pirate! +40 gold");
                        SeaFx.I.Sink(tg);
                    }
                }, Vector3.Cross(p, ship.H));
            }
        }

        /// <summary>A pirate ship you won by boarding joins your fleet.</summary>
        public void AddToFleet(SeaShip s)
        {
            Pirates.Remove(s);
            s.kind = ShipKind.Fleet;
            s.hp = s.mhp = 4;
            s.fp = 1;
            s.cd = 1.5f;
            Fleet.Add(s);
        }

        // ---------------------------------------------------------------- cannons

        /// <summary>Mouse ray onto the sea, clamped to 60 m from the ship (like aim()).</summary>
        void Aim()
        {
            var p = ship.P;
            var mouse = Mouse.current;
            Vector3 aim;
            var ray = mouse != null ? cam.ScreenPointToRay(mouse.position.ReadValue()) : new Ray(cam.transform.position, cam.transform.forward);
            if (RaySphere(ray, PG.R, out var hit)) aim = hit.normalized;
            else aim = PG.Rotate(p, Vector3.Cross(p, ship.H).normalized, 40 / PG.R);
            float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(p, aim), -1, 1)), max = 60 / PG.R;
            if (ang > max) aim = PG.Rotate(p, Vector3.Cross(p, aim).normalized, max);
            AimU = aim;
            AimLocked = AllEnemies.Any(s => PG.SurfaceDist(s.q, aim) < 7);
        }

        static bool RaySphere(Ray r, float radius, out Vector3 hit)
        {
            hit = default;
            float b = Vector3.Dot(r.origin, r.direction);
            float c = r.origin.sqrMagnitude - radius * radius;
            float disc = b * b - c;
            if (disc < 0) return false;
            float tHit = -b - Mathf.Sqrt(disc);
            if (tHit < 0) return false;
            hit = r.origin + r.direction * tHit;
            return true;
        }

        void Fire()
        {
            if (st.Mode != GameMode.Sea || st.Busy || cool > 0 || st.Ammo <= 0) return;
            st.Ammo--;
            cool = .5f;
            var p = ship.P;
            var u1 = AimU;
            float ang = Mathf.Max(.002f, Mathf.Acos(Mathf.Clamp(Vector3.Dot(p, u1), -1, 1)));
            SeaFx.I.Pop(ship.transform.position + p * 2 + ship.H * 2.5f, 0xffd24a, 2.5f, .18f);
            SeaFx.I.Ball(p, u1, Mathf.Max(.3f, ang * PG.R / 55), .6f, 0x15151a, 3 + ang * PG.R * .1f, () => Impact(u1), Vector3.Cross(p, ship.H));
        }

        void Impact(Vector3 u)
        {
            SeaFx.I.Pop(u * (PG.R + .2f), 0xffffff, 5, .6f, true, u);
            SeaShip b = null;
            float bd = 7;
            foreach (var s in AllEnemies)
            {
                float d = PG.SurfaceDist(s.q, u);
                if (d < bd) { bd = d; b = s; }
            }
            if (b == null) return;
            HitShip(b);
            if (b.m != null) SeaFx.I.Pop(b.m.position + b.q * 2, 0xff8a1e, 4, .4f);
            if (b.hp <= 0)
            {
                (b.kind == ShipKind.Merchant ? Merchants : b.kind == ShipKind.Pirate ? Pirates : Marines).Remove(b);
                SeaFx.I.Sink(b);
            }
        }

        /// <summary>A cannonball landed on a ship. Only a marine who sees you sink a merchant gives you a star.</summary>
        void HitShip(SeaShip b)
        {
            if (b.kind == ShipKind.Pirate)
            {
                b.hp--;
                b.mode = ShipMode.Chase;
                b.lost = 0;
                if (b.hp <= 0)
                {
                    int g = 30 + Random.Range(0, 50);
                    st.Money += g;
                    SeaHUD.Toast($"Pirate ship destroyed. Salvaged {g} gold.");
                }
                return;
            }
            b.hp--;
            if (b.kind == ShipKind.Merchant)
            {
                b.sp = 16;
                if (b.hp <= 0)
                {
                    int gn = 60 + Random.Range(0, 80);
                    bool seen = Marines.Any(s => s.d < ViewRadius);
                    st.Money += gn;
                    if (seen) st.AddWanted();
                    SeaHUD.Toast($"Merchant sunk! +{gn} gold. " + (seen ? "A marine saw you. Wanted up!" : "Nobody saw it."));
                }
            }
            else
            {
                if (DemandShip == b) EndDemand(true);
                b.mode = ShipMode.Chase;
                b.lost = 0;
                if (b.hp <= 0) { st.AddWanted(); SeaHUD.Toast("Marine ship sunk! Wanted up."); }
            }
        }

        /// <summary>Slow ball aimed ahead of you with some spread; you can dodge by turning.</summary>
        void EnemyFire(SeaShip s)
        {
            var p = ship.P;
            float dur = Mathf.Max(.5f, s.d / 40f);
            var u1 = PG.Rotate(p, Vector3.Cross(p, ship.H).normalized, ship.Speed * dur * .6f / PG.R);
            var jitter = Vector3.Cross(u1, new Vector3(Random.value - .5f, Random.value - .5f, Random.value - .5f)).normalized;
            u1 = PG.Rotate(u1, jitter, Random.value * 6 / PG.R);
            float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(s.q, u1), -1, 1));
            SeaFx.I.Pop(s.m.position + s.q * 2, 0xffd24a, 2.5f, .18f);
            int fp = s.fp;
            SeaFx.I.Ball(s.q, u1, dur, .6f, 0x6a1010, 3 + ang * PG.R * .1f, () =>
            {
                if (PG.SurfaceDist(u1, ship.P) < 6)
                {
                    ship.Hull -= fp;
                    ship.Speed *= .7f;
                    SeaFx.I.Pop(ship.transform.position + ship.P * 2, 0xff4a1e, 5, .5f);
                }
                else SeaFx.I.Pop(u1 * (PG.R + .2f), 0xffffff, 4, .5f, true, u1);
            }, Vector3.Cross(p, ship.H));
        }

        // ---------------------------------------------------------------- sinking

        /// <summary>Clears every AI ship (new game / load).</summary>
        public void ResetSea()
        {
            foreach (var s in Marines.Concat(Merchants).Concat(Pirates).Concat(Fleet)) if (s.m != null) Destroy(s.m.gameObject);
            Marines.Clear(); Merchants.Clear(); Pirates.Clear(); Fleet.Clear();
            DemandShip = null;
            fleetW = 0;
            SeaFx.I.ClearAll();
        }

        /// <summary>Your ship went down: clear the sea, lose a quarter of your gold, restart at sea.</summary>
        void Sunk()
        {
            foreach (var s in Marines.Concat(Pirates)) if (s.m != null) Destroy(s.m.gameObject);
            Marines.Clear();
            Pirates.Clear();
            DemandShip = null;
            SeaFx.I.ClearAll();
            st.Money = Mathf.FloorToInt(st.Money * .75f);
            st.Wanted = 0;
            st.CalmTime = 0;
            fleetW = 0;
            ship.Spawn();
            ship.Hull = ShipSailing.MaxHull;
            ship.SunkTimer = 4;
        }
    }
}
