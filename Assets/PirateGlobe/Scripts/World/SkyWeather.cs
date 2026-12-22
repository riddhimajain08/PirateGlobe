using System.Collections.Generic;
using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Day/night cycle, sun and moon, stars, sky dome, weather (clear, fog, storm with
    /// lightning and rain) and drifting clouds. Feeds the ocean and sky shaders.
    /// Ported from updSea() in the prototype.
    /// </summary>
    [DefaultExecutionOrder(100)] // after the camera has moved
    public class SkyWeather : MonoBehaviour
    {
        public enum Weather { Clear = 0, Fog = 1, Storm = 2 }

        [Tooltip("Seconds between weather changes.")]
        public float weatherPeriod = 35f;
        [Tooltip("Day/night speed (radians per second). 0.035 = one day every ~3 minutes.")]
        public float daySpeed = .035f;

        public float DayTime;
        public Weather Mode;
        public float SunElevation { get; private set; }

        static readonly string[] WeatherNames = { "Clear skies", "Dense sea fog", "Thunderstorm brewing!" };
        static readonly int IdHaze = Shader.PropertyToID("_PG_Haze"), IdZen = Shader.PropertyToID("_PG_Zen"),
            IdSunDir = Shader.PropertyToID("_PG_SunDir"), IdTime = Shader.PropertyToID("_PG_Time"),
            IdSkyUp = Shader.PropertyToID("_PG_SkyUp"), IdSkyHz = Shader.PropertyToID("_PG_SkyHz"),
            IdAmbient = Shader.PropertyToID("_PG_Ambient"), IdDayLight = Shader.PropertyToID("_PG_DayLight");

        GlobeWorld world;
        ShipSailing ship;
        Camera cam;
        Light sun;
        Transform sunMesh, moonMesh, sky, stars;
        Material starMat;
        ParticleSystem rain;
        Vector3 cloudAxis;
        float weatherTimer, lightning;
        Color haze, zen;

        public void Init(GlobeWorld world, ShipSailing ship, Camera cam, Light sun)
        {
            this.world = world;
            this.ship = ship;
            this.cam = cam;
            this.sun = sun;
            haze = PG.Hex(0xbfe2f4);
            zen = PG.Hex(0x3f8fd8);
            cloudAxis = new Vector3(.3f, 1, .2f).normalized;

            var skyGo = new GameObject("SkyDome");
            skyGo.transform.SetParent(transform, false);
            skyGo.AddComponent<MeshFilter>().sharedMesh = MeshKit.SmoothSphere(1200, 32, 16);
            var skyR = skyGo.AddComponent<MeshRenderer>();
            skyR.sharedMaterial = PGMat.Make("Sky", PGMat.SkyShader);
            skyR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sky = skyGo.transform;

            sunMesh = Parts.Glow(transform, MeshKit.Sphere(14, 16, 16), 0xffdd44, Vector3.zero).transform;
            sunMesh.name = "SunDisc";
            moonMesh = Parts.Glow(transform, MeshKit.Sphere(10, 16, 16), 0xddf0ff, Vector3.zero).transform;
            moonMesh.name = "Moon";

            BuildStars();
            BuildRain();
        }

        void BuildStars()
        {
            var verts = new List<Vector3>();
            var uv = new List<Vector2>();
            var corner = new List<Vector2>();
            var tris = new List<int>();
            var rnd = new System.Random(9);
            for (int i = 0; i < 600; i++)
            {
                var v = new Vector3((float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 2 - 1);
                if (v.sqrMagnitude < .0001f) v = Vector3.up;
                v = v.normalized * 1100f;
                int b = verts.Count;
                const float s = 1.8f;
                for (int k = 0; k < 4; k++) verts.Add(v);
                corner.Add(new Vector2(-s, -s)); corner.Add(new Vector2(s, -s)); corner.Add(new Vector2(s, s)); corner.Add(new Vector2(-s, s));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }
            var mesh = new Mesh { name = "Stars" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, corner);
            var white = new Color[verts.Count];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            mesh.colors = white;
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2400);
            var go = new GameObject("Stars");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            starMat = PGMat.Billboard(ProcTextures.SoftDot(), new Color(1, 1, 1, 0));
            mr.sharedMaterial = starMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stars = go.transform;
        }

        void BuildRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            rain = go.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rain.main;
            main.loop = true;
            main.startLifetime = 1.4f;
            main.startSpeed = 0f;
            main.startSize = .12f;
            main.startColor = new Color(.667f, .8f, 1f, .75f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 3000;
            var em = rain.emission;
            em.rateOverTime = 0f;
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(120, 1, 120);
            shape.position = new Vector3(0, 40, 0);
            var vel = rain.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = 0f;
            vel.y = -60f;
            vel.z = 0f;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = PGMat.Particle(ProcTextures.SoftDot(), Color.white);
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = .015f;
            pr.maxParticleSize = .05f;
            pr.lengthScale = 1f;
            rain.Play();
        }

        void LateUpdate()
        {
            if (ship == null || cam == null) return;
            float dt = Time.deltaTime, t = Time.time;
            Vector3 p = ship.P, h = ship.H;

            // --- day / night: sun and moon circle the planet around the ship
            DayTime += dt * daySpeed;
            float a = DayTime % (Mathf.PI * 2);
            float el = Mathf.Sin(a), co = Mathf.Cos(a);
            SunElevation = el;
            Vector3 sunPos = p + h * co * 600 + p * el * 600;
            Vector3 moonPos = p - h * co * 600 - p * el * 600;
            sunMesh.position = (p + sunPos).normalized * (PG.R + 350);
            moonMesh.position = (p + moonPos).normalized * (PG.R + 350);

            // light comes from the sun by day, a dim blue moonlight at night
            float day = Mathf.Clamp01(el * 3f + .5f);
            var lightFrom = el > -.05f ? sunPos : moonPos;
            sun.transform.rotation = Quaternion.LookRotation(-lightFrom.normalized);
            sun.color = Color.Lerp(new Color(.55f, .62f, .85f), Color.white, day);
            sun.intensity = Mathf.Lerp(.25f, .9f, day);

            // --- weather cycle: clear -> fog -> storm
            weatherTimer += dt;
            if (weatherTimer > weatherPeriod)
            {
                weatherTimer = 0;
                Mode = (Weather)(((int)Mode + 1) % 3);
                SeaHUD.Toast(WeatherNames[(int)Mode]);
            }
            if (Mode == Weather.Storm && Random.value < dt * .4f) lightning = 1f;
            lightning = Mathf.Max(0, lightning - dt * 4f);

            // --- sky colours (blended so changes are not instant)
            Color wantHaze = PG.Hex(0xbfe2f4), wantZen = PG.Hex(0x3f8fd8);
            if (Mode == Weather.Fog) { wantHaze = PG.Hex(0x90a8b8); wantZen = PG.Hex(0x507088); }
            else if (Mode == Weather.Storm) { wantHaze = PG.Hex(0x203040); wantZen = PG.Hex(0x101828); }
            else if (el < .2f && el > -.2f) { wantHaze = PG.Hex(0xe67e43); wantZen = PG.Hex(0x4a2c5a); }
            else if (el <= -.2f) { wantHaze = PG.Hex(0x0a1220); wantZen = PG.Hex(0x040810); }
            float k = 1f - Mathf.Exp(-dt * 1.5f);
            haze = Color.Lerp(haze, wantHaze, k);
            zen = Color.Lerp(zen, wantZen, k);
            Color outHaze = Color.Lerp(haze, PG.Hex(0xddeeff), lightning);
            Color outZen = Color.Lerp(zen, Color.white, lightning);

            Shader.SetGlobalColor(IdHaze, outHaze);
            Shader.SetGlobalColor(IdZen, outZen);
            Shader.SetGlobalVector(IdSunDir, sunPos.normalized);
            Shader.SetGlobalFloat(IdTime, t * (Mode == Weather.Storm ? 2.5f : 1f)); // choppier waves in a storm

            var amb = Color.Lerp(new Color(.10f, .12f, .18f), new Color(.62f, .66f, .72f), day);
            if (Mode == Weather.Storm) amb *= .6f;
            amb += Color.white * (lightning * .5f);
            Shader.SetGlobalColor(IdAmbient, amb);
            float dayLight = day * (Mode == Weather.Storm ? .55f : Mode == Weather.Fog ? .85f : 1f) + lightning * .6f;
            Shader.SetGlobalFloat(IdDayLight, dayLight);
            // clouds pick up the sky colour at dusk, night and in storms
            world.CloudMaterial.SetColor("_BaseColor", Color.Lerp(outHaze * 1.4f, Color.white, Mathf.Clamp01(dayLight)));
            // imported models use URP Lit, which reads Unity's own ambient setting
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = amb;

            RenderSettings.fogColor = outHaze;
            RenderSettings.fogStartDistance = Mode == Weather.Fog ? 40 : Mode == Weather.Storm ? 60 : 90;
            RenderSettings.fogEndDistance = Mode == Weather.Fog ? 260 : Mode == Weather.Storm ? 320 : 420;
            cam.backgroundColor = outHaze;

            // --- rain follows the camera and falls toward the planet
            var em = rain.emission;
            bool underground = LandPlayer.I != null && LandPlayer.I.InArena;
            em.rateOverTime = underground ? 0f : Mode == Weather.Storm ? 1400f : Mode == Weather.Fog ? 300f : 0f;
            var camPos = cam.transform.position;
            rain.transform.position = camPos;
            rain.transform.rotation = Quaternion.FromToRotation(Vector3.up, camPos.normalized);

            // --- stars fade in at night
            stars.position = camPos;
            float starA = el < 0 ? Mathf.Min(1, -el * 2.5f) : 0;
            starMat.SetColor("_BaseColor", new Color(1, 1, 1, .8f * starA));

            // --- sky dome sits on the camera; its horizon matches the real globe horizon
            sky.position = camPos;
            Shader.SetGlobalVector(IdSkyUp, camPos.normalized);
            float q = PG.R / camPos.magnitude;
            Shader.SetGlobalFloat(IdSkyHz, -Mathf.Sqrt(Mathf.Max(0, 1 - q * q)));

            world.Clouds.rotation = Quaternion.AngleAxis(dt * .006f * Mathf.Rad2Deg, cloudAxis) * world.Clouds.rotation;
        }

        public string TimeOfDay => SunElevation > .2f ? "Day" : SunElevation > -.2f ? (Mathf.Cos(DayTime % (Mathf.PI * 2)) > 0 ? "Dawn" : "Dusk") : "Night";
    }
}
