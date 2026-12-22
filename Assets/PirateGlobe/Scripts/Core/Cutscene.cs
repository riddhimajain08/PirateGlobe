using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGlobe
{
    /// <summary>
    /// Camera cutscenes with letterbox bars and subtitles (like playCut()).
    /// Each shot moves the camera over its duration. Click = next shot, Space / Esc / E = skip.
    /// </summary>
    [DefaultExecutionOrder(200)] // after every other camera script
    public class Cutscene : MonoBehaviour
    {
        public static Cutscene I { get; private set; }
        public static bool Active => I != null && I.shots != null;

        public class Shot
        {
            public float d;
            public string text, who;
            public Func<float, (Vector3 pos, Vector3 look, Vector3 up)> f;
        }

        public string Who => Active && i < shots.Count ? shots[i].who : "";
        public string Text => Active && i < shots.Count ? shots[i].text : "";
        public float Bars { get; private set; }

        List<Shot> shots;
        int i;
        float t;
        Action done;
        Camera cam;

        public void Init(Camera cam)
        {
            I = this;
            this.cam = cam;
        }

        public void Play(List<Shot> list, Action onDone = null)
        {
            if (Active || list == null || list.Count == 0) { onDone?.Invoke(); return; }
            shots = list;
            i = 0;
            t = 0;
            done = onDone;
            if (LandPlayer.I != null) LandPlayer.I.CloseUI();
        }

        void Next()
        {
            i++;
            t = 0;
            if (i >= shots.Count) End();
        }

        public void End()
        {
            if (!Active) return;
            var d = done;
            shots = null;
            done = null;
            var ship = FindAnyObjectByType<ShipSailing>();
            if (ship != null) ship.Snap = true;
            d?.Invoke();
        }

        void LateUpdate()
        {
            Bars = Mathf.MoveTowards(Bars, Active ? 1 : 0, Time.unscaledDeltaTime * 2.5f);
            if (!Active) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) { End(); return; }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) { Next(); if (!Active) return; }

            var sh = shots[i];
            t += Time.deltaTime;
            float u = Mathf.Min(1, t / sh.d), e = u * u * (3 - 2 * u);
            var c = sh.f(e);
            cam.transform.position = c.pos;
            cam.transform.rotation = Quaternion.LookRotation(c.look - c.pos, c.up);
            if (t >= sh.d) Next();
        }

        // ---------------------------------------------------------------- shot helpers

        static Transform LandRoot(Transform root) => root != null ? root : LandWorld.I.Root;

        /// <summary>Camera slides from a to b looking from l0 to l1 (local to the island or arena).</summary>
        public static Shot LandShot(float d, Vector3 a, Vector3 b, Vector3 l0, Vector3 l1, string text, string who, Transform root = null) =>
            new Shot
            {
                d = d, text = text, who = who,
                f = u =>
                {
                    var r = LandRoot(root);
                    return (r.TransformPoint(Vector3.Lerp(a, b, u)), r.TransformPoint(Vector3.Lerp(l0, l1, u)), r.up);
                }
            };

        /// <summary>Camera circles a centre c: radius r0→r1, height y0→y1, angle a0→a1, looking at height ly.</summary>
        public static Shot LandOrbit(float d, Vector3 c, float r0, float r1, float y0, float y1, float a0, float a1, float ly, string text, string who, Transform root = null) =>
            new Shot
            {
                d = d, text = text, who = who,
                f = u =>
                {
                    var r = LandRoot(root);
                    float a = a0 + (a1 - a0) * u, rad = r0 + (r1 - r0) * u;
                    var pos = c + new Vector3(Mathf.Sin(a) * rad, y0 + (y1 - y0) * u, Mathf.Cos(a) * rad);
                    return (r.TransformPoint(pos), r.TransformPoint(c + Vector3.up * ly), r.up);
                }
            };

        /// <summary>Camera circles your ship at sea.</summary>
        public static Shot SeaOrbit(float d, float r0, float r1, float h0, float h1, float a0, float a1, string text, string who) =>
            new Shot
            {
                d = d, text = text, who = who,
                f = u =>
                {
                    var ship = FindAnyObjectByType<ShipSailing>();
                    var p = ship.P;
                    var h = ship.H;
                    var x = Vector3.Cross(p, h);
                    float a = a0 + (a1 - a0) * u, r = r0 + (r1 - r0) * u, hh = h0 + (h1 - h0) * u;
                    var b = ship.transform.position;
                    return (b + p * hh + h * Mathf.Cos(a) * r + x * Mathf.Sin(a) * r, b + p * 5, p);
                }
            };
    }
}
