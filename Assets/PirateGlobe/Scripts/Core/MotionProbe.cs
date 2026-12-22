using System.Collections.Generic;
using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Test tool: records your height, the ground height, your hip height and the camera every frame,
    /// to find visual bouncing. Read with MotionProbe.I.Report().
    /// </summary>
    [DefaultExecutionOrder(400)] // after the camera
    public class MotionProbe : MonoBehaviour
    {
        public static MotionProbe I { get; private set; }
        struct Sample { public float t, bodyY, groundY, hipY, camY, camDist, speed; public Vector3 pos; }
        readonly List<Sample> samples = new List<Sample>();
        public bool Recording;

        void Awake() => I = this;

        public void Begin() { samples.Clear(); Recording = true; }

        void LateUpdate()
        {
            var lp = LandPlayer.I;
            if (!Recording || lp == null || lp.Body == null) return;
            var body = lp.Body;
            var root = lp.CurrentRoot;
            var anim = body.GetComponentInChildren<Animator>();
            float hip = 0;
            if (anim != null && anim.isHuman) { var h = anim.GetBoneTransform(HumanBodyBones.Hips); if (h != null) hip = root.InverseTransformPoint(h.position).y - body.localPosition.y; }
            var cam = Camera.main.transform.position;
            var camLocal = root.InverseTransformPoint(cam);
            samples.Add(new Sample
            {
                t = Time.time, bodyY = body.localPosition.y, groundY = lp.GroundY, hipY = hip, camY = camLocal.y - body.localPosition.y,
                camDist = Vector3.Distance(cam, body.position), pos = body.localPosition, speed = 0
            });
            if (samples.Count > 2000) samples.RemoveAt(0);
        }

        /// <summary>The last n hip heights, for eyeballing the pattern.</summary>
        public string HipSeries(int n)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = Mathf.Max(0, samples.Count - n); i < samples.Count; i++) sb.Append(samples[i].hipY.ToString("0.00")).Append(' ');
            return sb.ToString();
        }

        /// <summary>Frame-to-frame jumps in each value, and how often each changes direction (wobble).</summary>
        public string Report()
        {
            if (samples.Count < 3) return "no samples";
            float maxBody = 0, maxHip = 0, maxCamY = 0, maxCamD = 0, maxStep = 0;
            int flipsBody = 0, flipsHip = 0, flipsCam = 0;
            float prevDB = 0, prevDH = 0, prevDC = 0;
            float hipMin = 99, hipMax = -99;
            for (int i = 1; i < samples.Count; i++)
            {
                var a = samples[i - 1]; var b = samples[i];
                float dB = b.bodyY - a.bodyY, dH = b.hipY - a.hipY, dC = b.camY - a.camY;
                var step = b.pos - a.pos; step.y = 0;
                maxStep = Mathf.Max(maxStep, step.magnitude);
                maxBody = Mathf.Max(maxBody, Mathf.Abs(dB));
                maxHip = Mathf.Max(maxHip, Mathf.Abs(dH));
                maxCamY = Mathf.Max(maxCamY, Mathf.Abs(dC));
                maxCamD = Mathf.Max(maxCamD, Mathf.Abs(b.camDist - a.camDist));
                if (Mathf.Abs(dB) > .002f && Mathf.Sign(dB) != Mathf.Sign(prevDB) && Mathf.Abs(prevDB) > .002f) flipsBody++;
                if (Mathf.Abs(dH) > .002f && Mathf.Sign(dH) != Mathf.Sign(prevDH) && Mathf.Abs(prevDH) > .002f) flipsHip++;
                if (Mathf.Abs(dC) > .002f && Mathf.Sign(dC) != Mathf.Sign(prevDC) && Mathf.Abs(prevDC) > .002f) flipsCam++;
                if (Mathf.Abs(dB) > .002f) prevDB = dB;
                if (Mathf.Abs(dH) > .002f) prevDH = dH;
                if (Mathf.Abs(dC) > .002f) prevDC = dC;
                hipMin = Mathf.Min(hipMin, b.hipY); hipMax = Mathf.Max(hipMax, b.hipY);
            }
            float secs = samples[samples.Count - 1].t - samples[0].t;
            return $"{samples.Count} frames/{secs:0.0}s | body y: max jump {maxBody:0.000} m/frame, {flipsBody / Mathf.Max(.1f, secs):0.0} up-down flips/s | " +
                   $"hips: range {hipMin:0.00}..{hipMax:0.00} m, max jump {maxHip:0.000}, {flipsHip / Mathf.Max(.1f, secs):0.0} flips/s | " +
                   $"camera height vs you: max jump {maxCamY:0.000}, {flipsCam / Mathf.Max(.1f, secs):0.0} flips/s | camera distance max jump {maxCamD:0.000} | max step {maxStep:0.00}";
        }
    }
}
