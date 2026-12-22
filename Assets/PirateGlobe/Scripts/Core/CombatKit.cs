using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Shared helpers for anyone fighting on foot: sword-arm swings layered on the walk
    /// animation, keeping the weapon in the hand, slash arcs, blood, and dressing up
    /// the captain model as other characters.
    /// </summary>
    public static class CombatKit
    {
        /// <summary>
        /// The imported characters are ~2 m tall; the prototype's world (houses, palms, islands) was built
        /// for a ~3 m character. Everyone on land is scaled by this so they fit the world.
        /// </summary>
        public const float HumanScale = 1.45f;
        public static void SetAnimSpeed(Animator anim, float v)
        {
            if (anim != null && anim.runtimeAnimatorController != null) anim.SetFloat("Speed", v, .1f, Time.deltaTime);
        }

        /// <summary>
        /// Raises/swings the right arm by "angle" degrees around the body's right axis (negative = up/forward)
        /// and places the weapon in the hand. Works with any humanoid rig.
        /// </summary>
        public static void PoseArm(Transform body, Animator anim, Transform weapon, float angle, bool block, bool pistol = false)
        {
            if (anim == null || !anim.isHuman) { PlaceSimple(body, weapon); return; }
            var upper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var lower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (upper == null || hand == null || lower == null) { PlaceSimple(body, weapon); return; }
            var right = body.right;
            if (block) angle = -95f;
            if (pistol) angle = Mathf.Min(angle, -80f); // pistol held out in front
            upper.rotation = Quaternion.AngleAxis(angle, right) * upper.rotation;
            if (block) upper.rotation = Quaternion.AngleAxis(-35f, body.up) * upper.rotation;
            if (weapon == null) return;
            var armDir = (hand.position - lower.position).normalized;
            var blade = pistol ? body.forward : Vector3.Slerp(armDir, body.forward, .55f).normalized;
            if (block) blade = Vector3.Slerp(blade, -right, .6f).normalized;
            weapon.position = hand.position;
            weapon.rotation = Quaternion.LookRotation(pistol ? blade : -blade, body.up);
        }

        static void PlaceSimple(Transform body, Transform weapon)
        {
            if (weapon == null) return;
            weapon.position = body.position + body.up * 1.1f + body.right * .4f + body.forward * .3f;
            weapon.rotation = Quaternion.LookRotation(-body.forward, body.up);
        }

        /// <summary>Arm angle through a swing: wind up overhead until hitAt, then slash down.</summary>
        public static float SwingAngle(float t, float dur, float hitAt, bool strong)
        {
            if (dur <= 0) return -35f;
            float s = t / dur, w = hitAt / dur, top = strong ? -175f : -150f;
            return s < w ? Mathf.Lerp(-35f, top, s / w) : Mathf.Lerp(top, -15f, Mathf.Clamp01((s - w) / (1 - w) * 2.2f));
        }

        public static void Slash(Transform who, bool strong, int hex = 0xffffff)
        {
            var col = PG.Hex(strong ? 0xffb030 : hex);
            var mat = PGMat.Particle(Texture2D.whiteTexture, col);
            var go = Parts.Add(who, MeshKit.Arc(strong ? 2.1f : 1.7f, strong ? .1f : .07f, Mathf.PI * .75f, 20), mat, new Vector3(0, 1.3f, .4f), default, "Slash");
            go.transform.localRotation = Quaternion.Euler(0, 90, 120);
            SeaFx.I.Add(.3f, s => { col.a = .9f * (1 - s); mat.SetColor("_BaseColor", col); }, null, go.transform, mat);
        }

        public static void Blood(Vector3 worldPos, float size = 1.2f) => SeaFx.I.Pop(worldPos, 0xc4141f, size, .35f);

        /// <summary>
        /// Spawns a humanoid from a prefab (or a simple stand-in), strips colliders, hooks up the
        /// locomotion animator. Optional coat colour and hat.
        /// </summary>
        public static GameObject Spawn(GameObject prefab, Transform parent, PGAssets assets, int coatHex = -1, bool hat = true, float scale = 1f)
        {
            GameObject go;
            if (prefab != null)
            {
                go = Object.Instantiate(prefab, parent);
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            }
            else
            {
                go = new GameObject("Person");
                go.transform.SetParent(parent, false);
                Parts.Lit(go.transform, MeshKit.Cylinder(.35f, .4f, 1.4f, 10), coatHex >= 0 ? coatHex : 0x8b1a1a, new Vector3(0, .9f, 0));
                Parts.Lit(go.transform, MeshKit.Sphere(.28f, 10, 8), 0xecc4a2, new Vector3(0, 1.85f, 0));
            }
            go.transform.localScale = Vector3.one * scale * HumanScale;
            var anim = go.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                if (assets != null && assets.humanoidAnimator != null) anim.runtimeAnimatorController = assets.humanoidAnimator;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            foreach (Transform c in go.transform)
            {
                if (!hat && c.name.Contains("Hat")) c.gameObject.SetActive(false);
                if (coatHex < 0 || !c.name.Contains("Jacket")) continue;
                foreach (var r in c.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.materials;
                    foreach (var m in mats) if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", PG.Hex(coatHex) * 1.6f);
                    r.materials = mats;
                }
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        public static Transform SpawnWeapon(GameObject prefab, Transform parent, float length = -1)
        {
            if (prefab == null) return null;
            var w = Object.Instantiate(prefab, parent).transform;
            foreach (var c in w.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (length > 0)
            {
                var rs = w.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    if (big > .001f) w.localScale *= length / big;
                }
            }
            return w;
        }
    }
}
