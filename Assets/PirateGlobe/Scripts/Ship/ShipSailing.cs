using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGlobe
{
    /// <summary>
    /// The player's ship sailing around the globe: W/S speed, A/D steer, rolls into turns,
    /// bounces off islands and icebergs. Ported from updSea() in the prototype.
    /// P is the ship's position as a unit vector from the planet centre; H is its heading.
    /// </summary>
    public class ShipSailing : MonoBehaviour
    {
        public Vector3 P = Vector3.forward;
        public Vector3 H = Vector3.up;
        public float Speed;
        public int Hull = 5;
        public const int MaxHull = 5;
        /// <summary>Counts down after a sinking, while the "back at the start" message shows.</summary>
        public float SunkTimer;
        /// <summary>Tells the camera to jump straight to its spot (after a respawn).</summary>
        public bool Snap = true;

        public float TurnInput { get; private set; }
        public bool ShoreAvailable { get; private set; }
        public bool ShoreIsDock { get; private set; }
        public int NearestIsland { get; private set; } = -1;
        public float NearestDist { get; private set; }

        GlobeWorld world;
        Transform visual, captain;
        float roll;

        public void Init(GlobeWorld world, PGAssets assets)
        {
            this.world = world;
            BuildVisual(assets);
            Spawn();
        }

        /// <summary>Start at sea, south of Cinder Maw, facing the port.</summary>
        public void Spawn()
        {
            var c = world.Cinder;
            P = (c.n * PG.R + c.t2 * 170f).normalized;
            H = PG.Tangent(-c.t2, P);
            Speed = 0;
            Snap = true;
        }

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            var st = PirateState.I;
            if (st != null && st.Mode != GameMode.Sea) return; // frozen while boarding / ashore
            var kb = Keyboard.current;
            float turn = 0, fwd = 0;
            bool canSteer = (st == null || !st.Busy) && !Cutscene.Active && (GameFlow.I == null || GameFlow.I.Playing);
            if (kb != null && canSteer)
            {
                turn = (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0) - (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0);
                fwd = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
            }
            TurnInput = turn;

            const float SPD = PG.SPD;
            if (fwd > 0) Speed = Mathf.Min(28 * SPD, Speed + 14 * SPD * dt);
            else if (fwd < 0) Speed = Mathf.Max(-6 * SPD, Speed - 18 * SPD * dt);
            else Speed -= Speed * .8f * dt;

            // Steering gets stronger with speed. A = left; in Unity a left turn is a negative angle around "up".
            float steer = turn * .9f * dt * (.25f + .75f * Mathf.Min(1, Mathf.Abs(Speed) / (10 * SPD)));
            H = PG.Rotate(H, P, -steer);

            // Move along the great circle we are facing.
            var axis = Vector3.Cross(P, H).normalized;
            float ang = Speed * dt / PG.R;
            P = PG.Rotate(P, axis, ang);
            H = PG.Rotate(H, axis, ang);

            if (world.PushOut(ref P)) Speed *= .6f;
            foreach (var ib in world.Icebergs)
            {
                float d = PG.SurfaceDist(P, ib.n);
                if (d >= ib.r) continue;
                var dir = (P - ib.n * Vector3.Dot(P, ib.n)).normalized;
                P += dir * ((ib.r - d) / PG.R);
                Speed *= .5f;
                if (Random.value < dt * 2) Hull = Mathf.Max(0, Hull - 1);
            }
            P.Normalize();
            H = PG.Tangent(H, P);

            // Pose: face the heading, lean away from the turn, bob on the waves.
            transform.rotation = Quaternion.LookRotation(H, P);
            float wantRoll = -turn * .28f * Mathf.Min(1, Mathf.Abs(Speed) / (15 * SPD));
            roll += (wantRoll - roll) * Mathf.Min(1, dt * 4);
            transform.rotation *= Quaternion.Euler(0, 0, roll * Mathf.Rad2Deg);
            transform.position = P * (PG.R + .2f + Mathf.Sin(t * 2) * .12f);

            // sinking (Hull <= 0) is handled by SeaCombat, which also resets the sea
            SunkTimer = Mathf.Max(0, SunkTimer - dt);

            world.UpdateStreaming(P, out int nearest, out float nd);
            NearestIsland = nearest;
            NearestDist = nd;
            bool dock = false;
            ShoreAvailable = world.Current >= 0 && Mathf.Abs(Speed) < 16 * SPD
                             && world.FindShore(transform.position, out _, out dock);
            ShoreIsDock = ShoreAvailable && dock;

            if (ShoreAvailable && kb != null && kb.eKey.wasPressedThisFrame && canSteer)
                LandPlayer.I?.GoAshore();
        }

        /// <summary>Puts the model where P/H say (used when docking at a berth).</summary>
        public void Place()
        {
            P.Normalize();
            H = PG.Tangent(H, P);
            transform.rotation = Quaternion.LookRotation(H, P);
            transform.position = P * (PG.R + .2f);
        }

        public void SetCaptainVisible(bool on)
        {
            if (captain != null && captain.gameObject.activeSelf != on) captain.gameObject.SetActive(on);
        }

        // ---------------------------------------------------------------- model

        void BuildVisual(PGAssets assets)
        {
            visual = Parts.Group(transform, "Visual");
            if (assets != null && assets.playerShip != null)
            {
                var model = FitModel(assets.playerShip, assets.playerShipLength, assets.playerShipYaw, assets.playerShipDraft);
                model.SetParent(visual, false);
                if (assets.PlayerModel != null) PlaceCaptain(model, assets);
            }
            else
            {
                // Simple stand-in if no ship model is assigned.
                Parts.Lit(visual, MeshKit.Box(3.6f, 1.6f, 10f), 0x5b3418, Vector3.zero);
                Parts.Lit(visual, MeshKit.Cylinder(.14f, .14f, 9f, 8), 0x3a2410, new Vector3(0, 5, 0));
            }
        }

        /// <summary>
        /// Instantiates a model and scales it to the given length, turned by yaw degrees,
        /// with its lowest point "draft" metres below the waterline.
        /// </summary>
        public static Transform FitModel(GameObject prefab, float length, float yaw, float draft)
        {
            var holder = new GameObject(prefab.name).transform;
            var m = Instantiate(prefab, holder);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);

            var rs = m.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return holder;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float s = length / Mathf.Max(.001f, Mathf.Max(b.size.x, b.size.z));
            holder.localScale = Vector3.one * s;
            m.transform.localPosition = new Vector3(-b.center.x, -b.min.y - draft / s, -b.center.z);
            foreach (var r in rs)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return holder;
        }

        /// <summary>Stands the captain on the deck near the stern, found by casting a ray down onto the hull.</summary>
        void PlaceCaptain(Transform model, PGAssets assets)
        {
            var tempColliders = new System.Collections.Generic.List<MeshCollider>();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                tempColliders.Add(mc);
            }
            Physics.SyncTransforms();

            float len = assets.playerShipLength;
            var deck = new Vector3(0, 0, -len * .3f);
            var top = visual.TransformPoint(new Vector3(0, 40, deck.z));
            var down = -visual.up;
            if (Physics.Raycast(top, down, out var hit, 80f))
                deck = visual.InverseTransformPoint(hit.point);
            else
                deck.y = 1.2f;
            foreach (var mc in tempColliders) Destroy(mc);

            var cap = Instantiate(assets.PlayerModel, visual);
            cap.name = "Captain";
            cap.transform.localPosition = deck;
            cap.transform.localRotation = Quaternion.identity;
            foreach (var c in cap.GetComponentsInChildren<Collider>()) Destroy(c);
            var anim = cap.GetComponentInChildren<Animator>();
            if (anim != null && assets.humanoidAnimator != null) anim.runtimeAnimatorController = assets.humanoidAnimator;
            captain = cap.transform;
        }
    }
}
