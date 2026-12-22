using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Short timed effects: flying cannonballs, muzzle flashes, splashes, explosions,
    /// sinking ships. Each runs a function from 0 to 1 over its duration (like fx[] / pop()).
    /// </summary>
    public class SeaFx : MonoBehaviour
    {
        public static SeaFx I { get; private set; }

        class Entry
        {
            public Transform m;
            public Material mat;
            public float t, d;
            public Action<float> f;
            public Action end;
        }

        readonly List<Entry> list = new List<Entry>();
        Transform root;

        void Awake()
        {
            I = this;
            root = new GameObject("Effects").transform;
        }

        public void Add(float duration, Action<float> f, Action end = null, Transform m = null, Material mat = null)
        {
            list.Add(new Entry { d = Mathf.Max(.0001f, duration), f = f, end = end, m = m, mat = mat });
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var e = list[i];
                e.t += dt;
                float s = Mathf.Min(1, e.t / e.d);
                e.f?.Invoke(s);
                if (s < 1) continue;
                list.RemoveAt(i);
                if (e.m != null) Destroy(e.m.gameObject);
                if (e.mat != null) Destroy(e.mat);
                e.end?.Invoke();
            }
        }

        /// <summary>Removes every running effect (used when the ship sinks and the sea is reset).</summary>
        public void ClearAll()
        {
            foreach (var e in list)
            {
                if (e.m != null) Destroy(e.m.gameObject);
                if (e.mat != null) Destroy(e.mat);
            }
            list.Clear();
        }

        /// <summary>Expanding, fading flash. flat = a ring lying on the water (splash).</summary>
        public void Pop(Vector3 pos, int hex, float size, float duration, bool flat = false, Vector3 normal = default)
        {
            var mat = PGMat.Particle(Texture2D.whiteTexture, PG.Hex(hex));
            var go = Parts.Add(root, flat ? MeshKit.Ring(.5f, 1.1f, 24) : MeshKit.Sphere(1, 16, 12), mat, pos, default, "Pop");
            if (flat) go.transform.rotation = Quaternion.FromToRotation(Vector3.forward, normal);
            var tr = go.transform;
            var c = PG.Hex(hex);
            Add(duration, s =>
            {
                tr.localScale = Vector3.one * (1 + s * size);
                c.a = 1 - s;
                mat.SetColor("_BaseColor", c);
            }, null, tr, mat);
        }

        /// <summary>
        /// A cannonball flying from u0 to u1 (unit vectors) along the globe in a high arc.
        /// onLand runs when it comes down.
        /// </summary>
        public void Ball(Vector3 u0, Vector3 u1, float duration, float radius, int hex, float arc, Action onLand, Vector3 fallbackAxis)
        {
            float ang = Mathf.Max(.002f, Mathf.Acos(Mathf.Clamp(Vector3.Dot(u0, u1), -1f, 1f)));
            var ax = Vector3.Cross(u0, u1).normalized;
            if (ax.sqrMagnitude < .5f) ax = fallbackAxis.normalized;
            var ball = Parts.Lit(root, MeshKit.Sphere(radius, 16, 12), hex, u0 * PG.R).transform;
            Add(duration, s =>
            {
                ball.position = PG.Rotate(u0, ax, ang * s) * (PG.R + 2 + Mathf.Sin(Mathf.PI * s) * arc);
            }, onLand, ball);
        }

        /// <summary>Ship slips under the waves while rolling, then is removed.</summary>
        public void Sink(SeaShip s)
        {
            var m = s.m;
            var q = s.q;
            s.m = null;
            if (m == null) return;
            Add(1.6f, k =>
            {
                m.position = q * (PG.R + .2f - 4 * k);
                m.Rotate(0, 0, 1.7f, Space.Self);
            }, null, m);
        }
    }
}
