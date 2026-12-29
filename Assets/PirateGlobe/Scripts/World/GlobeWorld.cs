using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PirateGlobe
{
    public class IslandInfo
    {
        public string name;
        /// <summary>Unit vector from the planet centre to the island.</summary>
        public Vector3 n;
        public bool cinder, friendly, treasure;
        /// <summary>Island radius (Cinder Maw is much bigger).</summary>
        public float ri = IslandTerrain.RI;
        /// <summary>0 Tropical, 1 Temperate, 2 Desert, 3 Volcanic, 4 Polar, 5 Swamp.</summary>
        public int climate;
        /// <summary>Rotation that turns "up" into the island's normal; t1/t2 are its local x/z axes.</summary>
        public Quaternion qt;
        public Vector3 t1, t2;
        /// <summary>Small marker model seen from far away (hidden while the full ground is shown).</summary>
        public GameObject lod;
        public MeshRenderer flag, baseR, hillR;

        public Vector3 ToLocal(Vector3 world) => Quaternion.Inverse(qt) * (world - n * PG.R);
        public Vector3 ToWorld(Vector3 local) => n * PG.R + qt * local;
    }

    public class Iceberg
    {
        public Vector3 n;
        public float r;
        public Transform t;
    }

    /// <summary>
    /// The planet: ocean sphere, 30 islands with climates, polar icebergs, clouds, the
    /// Cinder Maw volcano, and the island ground that streams in as you sail close.
    /// Ported from the "SEA (globe)" section of the prototype.
    /// </summary>
    public class GlobeWorld : MonoBehaviour
    {
        public readonly List<IslandInfo> Islands = new List<IslandInfo>();
        public readonly List<Iceberg> Icebergs = new List<Iceberg>();
        public IslandInfo Cinder { get; private set; }
        /// <summary>Index of the island whose full ground is shown, or -1.</summary>
        public int Current { get; private set; } = -1;
        public Transform Clouds { get; private set; }
        public Material CloudMaterial { get; private set; }
        /// <summary>Root of the island ground; everything on land is placed in its local space (x, height, z).</summary>
        public Transform Land => land;
        /// <summary>Fires when the shown island changes (index, or -1 for none).</summary>
        public event System.Action<int> WorldChanged;

        /// <summary>Flag colour: blue = yours, green = trading post, gold = treasure, red = enemy.</summary>
        public void RefreshFlag(int i)
        {
            var o = Islands[i];
            bool mine = PirateState.I != null && PirateState.I.Captured.Contains(i);
            o.flag.sharedMaterial = PGMat.Lit(PG.Hex(mine ? 0x2a6fdb : o.friendly ? 0x2ecc71 : o.treasure ? 0xf1c40f : 0xcc2222));
        }

        public int CinderIndex => Islands.IndexOf(Cinder);
        public Transform Volcano { get; private set; }

        public static readonly string[] Biomes = { "Tropical", "Temperate", "Desert", "Volcanic", "Polar", "Swamp" };
        static readonly string[] Syl = { "Tor", "Mar", "Kai", "Sol", "Ven", "Dru", "Lum", "Bel", "Ash", "Nor" };
        static readonly string[] Suf = { "a", "en", "ia", "os", "ur", "ay" };
        static readonly int[] Tint = { 0xffffff, 0xf0f5e0, 0xffd9a0, 0xd8c0b0, 0xeaf2ff, 0xb8c8a0 };
        static readonly int[,] BCol =
        {
            { 0xd4b87a, 0x1e8b3a }, { 0xc8b070, 0x3d8b4a }, { 0xe8c878, 0xc4a05a },
            { 0x5a4a40, 0x3a2a22 }, { 0xdde8f0, 0xb0c4d8 }, { 0x6a7a4a, 0x3a6a3a }
        };

        SeededRandom rng;
        Transform land;
        GameObject genTerrain, cinTerrain;
        Material genMat;

        public void Build()
        {
            rng = new SeededRandom(11);
            BuildOcean();
            BuildIslands();
            BuildIcebergs();
            BuildClouds();
            BuildVolcano();
            BuildTerrains();
        }

        // ---------------------------------------------------------------- ocean

        void BuildOcean()
        {
            var go = new GameObject("Ocean");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.SmoothSphere(PG.R, 256, 128);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PGMat.Make("Ocean", PGMat.OceanShader);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // ---------------------------------------------------------------- islands

        void BuildIslands()
        {
            // The order of rng calls matches the prototype, so the map comes out the same.
            Cinder = new IslandInfo
            {
                name = "Cinder Maw",
                cinder = true,
                ri = 240,
                n = Quaternion.AngleAxis(-.9f * Mathf.Rad2Deg, Vector3.right) * Vector3.forward
            };
            Islands.Add(Cinder);
            while (Islands.Count < PG.N)
            {
                var n = new Vector3((float)(rng.Next() * 2 - 1), (float)(rng.Next() * 2 - 1), (float)(rng.Next() * 2 - 1));
                float l = n.sqrMagnitude;
                if (l > 1 || l < .01f) continue;
                n.Normalize();
                if (n.z > .9f) continue; // keep the start free
                bool clear = Islands.All(o => Vector3.Dot(o.n, n) < Mathf.Cos(o.cinder ? .75f : .45f));
                if (!clear) continue;
                string s1 = Syl[(int)System.Math.Floor(rng.Next() * 10)];
                string s2 = Suf[(int)System.Math.Floor(rng.Next() * 6)];
                Islands.Add(new IslandInfo { n = n, name = s1 + s2 });
            }

            var root = Parts.Group(transform, "Islands");
            foreach (var o in Islands)
            {
                var g = Parts.Group(root, o.name);
                o.baseR = Parts.Lit(g, MeshKit.Cylinder(7, 9, 3, 20), 0xe2cf8f, new Vector3(0, .5f, 0)).GetComponent<MeshRenderer>();
                o.hillR = Parts.Lit(g, MeshKit.Cone(5.5f, 7, 10), 0x3f9b4d, new Vector3(0, 5.5f, 0)).GetComponent<MeshRenderer>();
                Parts.Lit(g, MeshKit.Cylinder(.12f, .12f, 9, 8), 0x553311, new Vector3(0, 11, 0));
                o.flag = Parts.Lit(g, MeshKit.Box(2.2f, 1.2f, .1f), 0xcc2222, new Vector3(1.1f, 14.5f, 0)).GetComponent<MeshRenderer>();
                o.lod = g.gameObject;
                o.qt = Quaternion.FromToRotation(Vector3.up, o.n);
                o.t1 = o.qt * Vector3.right;
                o.t2 = o.qt * Vector3.forward;
                g.position = o.n * PG.R;
                g.rotation = o.qt;
            }

            // climates by latitude
            foreach (var o in Islands)
            {
                if (o.cinder) { o.climate = 3; continue; }
                float a = Mathf.Abs(Mathf.Asin(Mathf.Clamp(o.n.y, -1f, 1f)));
                o.climate = a > 1.15f ? 4
                          : a > .85f ? (rng.Next() < .45 ? 3 : 1)
                          : a > .5f ? (rng.Next() < .4 ? 2 : 1)
                          : a > .25f ? (rng.Next() < .35 ? 5 : 0)
                          : 0;
            }

            // climate dressing on the far-away markers
            foreach (var o in Islands)
            {
                if (o.cinder) continue;
                int c = o.climate;
                var g = o.lod.transform;
                o.baseR.sharedMaterial = PGMat.Lit(PG.Hex(BCol[c, 0]));
                o.hillR.sharedMaterial = PGMat.Lit(PG.Hex(BCol[c, 1]));
                float R2() => (rng.NextF() - .5f) * 8;
                void Add(Mesh m, int hex, float y, float spread = 1f, bool glow = false)
                {
                    float x = R2() * spread, z = R2() * spread;
                    if (glow) Parts.Glow(g, m, hex, new Vector3(x, y, z));
                    else Parts.Lit(g, m, hex, new Vector3(x, y, z));
                }
                switch (c)
                {
                    case 0: for (int i = 0; i < 3; i++) Add(MeshKit.Cone(1.8f, 2.4f, 5), 0x1e7a34, 4.3f, .8f); break;
                    case 1: for (int i = 0; i < 4; i++) Add(MeshKit.Cone(1.5f, 3.4f, 6), 0x2d6b35, 3.2f); break;
                    case 2: for (int i = 0; i < 3; i++) Add(MeshKit.Cylinder(.25f, .3f, 2.6f, 20), 0x3a8a3a, 1.8f); break;
                    case 3:
                        for (int i = 0; i < 4; i++) { var rock = MeshKit.Rock(1 + rng.NextF()); Add(rock, 0x2a1a12, 1.5f); }
                        Parts.Glow(g, MeshKit.Sphere(1.2f, 16, 12), 0xff4400, new Vector3(0, 1.5f, 0));
                        break;
                    case 4: for (int i = 0; i < 4; i++) { var cone = MeshKit.Cone(.6f, 3 + rng.NextF() * 3, 5); Add(cone, 0xe8f4ff, 2.4f); } break;
                    case 5: for (int i = 0; i < 3; i++) Add(MeshKit.Sphere(1.4f, 16, 12), 0x2a5a2a, 2.2f, .8f); break;
                }
            }

            // friendly trading posts near the equator, treasure islands near the poles
            var idx = Enumerable.Range(0, Islands.Count).Where(i => !Islands[i].cinder)
                                .OrderBy(i => Mathf.Abs(Islands[i].n.y)).ToList();
            foreach (int i in idx.Take(6)) { Islands[i].friendly = true; Islands[i].flag.sharedMaterial = PGMat.Lit(PG.Hex(0x2ecc71)); }
            foreach (int i in idx.Skip(idx.Count - 4)) { Islands[i].treasure = true; Islands[i].flag.sharedMaterial = PGMat.Lit(PG.Hex(0xf1c40f)); }
        }

        // ---------------------------------------------------------------- icebergs

        void BuildIcebergs()
        {
            var root = Parts.Group(transform, "Icebergs");
            for (int i = 0; i < 28; i++)
            {
                float lat = (rng.Next() > .5 ? 1 : -1) * (.95f + rng.NextF() * .4f), lon = rng.NextF() * 6.283f;
                var n = new Vector3(Mathf.Cos(lon) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(lon) * Mathf.Cos(lat)).normalized;
                var g = Parts.Group(root, "Iceberg");
                var cone = MeshKit.Cone(4 + rng.NextF() * 6, 6 + rng.NextF() * 10, 6);
                Parts.Lit(g, cone, 0xe0f0ff, new Vector3(0, 3, 0));
                var slab = MeshKit.Cylinder(5 + rng.NextF() * 4, 6, 3, 7);
                Parts.Lit(g, slab, 0xc8dce8, new Vector3(0, 1, 0));
                g.position = n * (PG.R + 1.5f);
                g.rotation = Quaternion.FromToRotation(Vector3.up, n);
                Icebergs.Add(new Iceberg { n = n, t = g, r = 8 + rng.NextF() * 6 });
            }
        }

        // ---------------------------------------------------------------- clouds

        /// <summary>350 cumulus clusters of soft puffs, drawn as one billboard mesh.</summary>
        void BuildClouds()
        {
            var rnd = new System.Random(3);
            float Rf() => (float)rnd.NextDouble();
            Color[] tints = { PG.Hex(0xffffff), PG.Hex(0xeef3f8), PG.Hex(0xcfdae6) };
            var verts = new List<Vector3>();
            var uv = new List<Vector2>();
            var corner = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            for (int i = 0; i < 350; i++)
            {
                var u = new Vector3(Rf() * 2 - 1, Rf() * 2 - 1, Rf() * 2 - 1);
                float l = u.sqrMagnitude;
                if (l > 1 || l < .01f) { i--; continue; }
                u.Normalize();
                float w = 45 + Rf() * 60;
                int count = 7 + (int)(Rf() * 5);
                var gpos = u * (PG.R + 45 + Rf() * 50);
                var grot = Quaternion.FromToRotation(Vector3.up, u);
                for (int j = 0; j < count; j++)
                {
                    float f = (float)j / (count - 1) * 2 - 1;
                    float y = (1 - f * f) * w * .12f + Rf() * w * .08f;
                    float sz = (28 + Rf() * 22) * (1 - .35f * f * f);
                    int tint = y > w * .13f ? 0 : y > w * .07f ? 1 : 2;
                    int variant = (int)(Rf() * 3);
                    var local = new Vector3(f * w * .5f + (Rf() - .5f) * 8, y, (Rf() - .5f) * w * .3f);
                    var center = gpos + grot * local;
                    var col = tints[tint];
                    col.a = .92f;
                    int b = verts.Count;
                    float hx = sz * .5f, hy = sz * .8f * .5f;
                    float u0 = variant / 3f, u1 = (variant + 1) / 3f;
                    verts.Add(center); verts.Add(center); verts.Add(center); verts.Add(center);
                    corner.Add(new Vector2(-hx, -hy)); corner.Add(new Vector2(hx, -hy));
                    corner.Add(new Vector2(hx, hy)); corner.Add(new Vector2(-hx, hy));
                    uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u1, 0));
                    uv.Add(new Vector2(u1, 1)); uv.Add(new Vector2(u0, 1));
                    cols.Add(col); cols.Add(col); cols.Add(col); cols.Add(col);
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }

            var mesh = new Mesh { name = "Clouds" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, corner);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (PG.R * 2.6f));

            var go = new GameObject("Clouds");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            CloudMaterial = PGMat.Billboard(ProcTextures.PuffAtlas(), Color.white);
            mr.sharedMaterial = CloudMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Clouds = go.transform;
        }

        // ---------------------------------------------------------------- volcano

        /// <summary>Cinder Maw's volcano and smoke column, visible from far out at sea.</summary>
        void BuildVolcano()
        {
            var c = Cinder;
            c.baseR.gameObject.SetActive(false);
            c.hillR.gameObject.SetActive(false);
            var vdir = (c.n * PG.R + c.t2 * -165f).normalized;
            Volcano = Parts.Group(transform, "Volcano");
            Volcano.position = vdir * PG.R;
            Volcano.rotation = Quaternion.FromToRotation(Vector3.up, vdir);
            Parts.Lit(Volcano, MeshKit.Cylinder(9, 78, 48, 40), 0x3a3438, new Vector3(0, 8, 0));
            Parts.Glow(Volcano, MeshKit.Cylinder(8, 8, 1.2f, 20), 0xff6a1a, new Vector3(0, 32.3f, 0));

            // smoke stays visible even when the full island ground replaces the volcano marker
            var smoke = new GameObject("VolcanoSmoke");
            smoke.transform.SetParent(transform, false);
            smoke.transform.position = Volcano.position + Volcano.up * 28f;
            smoke.transform.rotation = Volcano.rotation * Quaternion.Euler(-90, 0, 0); // emit along the volcano's up
            var ps = smoke.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 33f;
            main.startLifetime = 33f;
            main.startSpeed = 140f / 33f;
            main.startSize = 14f;
            main.startColor = new Color(.29f, .275f, .31f, .75f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 64;
            main.prewarm = true;
            var em = ps.emission;
            em.rateOverTime = 16f / 33f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 3f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 6));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var pr = smoke.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = PGMat.Particle(ProcTextures.Puff(), Color.white);
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
        }

        // ---------------------------------------------------------------- island ground

        void BuildTerrains()
        {
            land = Parts.Group(transform, "IslandGround");
            genMat = PGMat.Make("FlatLit", PGMat.FlatLitShader);
            genTerrain = TerrainObject("GenericIsland", TerrainMesh(2 * (IslandTerrain.RI + 30), 88, IslandTerrain.Hgen,
                (hh, x, z) => IslandTerrain.GenColor(hh), 0), genMat);
            cinTerrain = TerrainObject("CinderMaw", TerrainMesh(330, 120, (x, z) => IslandTerrain.Hc(x, z),
                IslandTerrain.CinderColor, -95, IslandTerrain.CinderLayer), IslandGround.Get());
            land.gameObject.SetActive(false);
        }

        GameObject TerrainObject(string name, Mesh mesh, Material mat)
        {
            var go = Parts.Add(land, mesh, mat, Vector3.zero, default, name);
            return go;
        }

        /// <summary>Grid of heights curved to the planet, coloured per vertex (like mkTerrain).</summary>
        static Mesh TerrainMesh(float S, int SG, System.Func<float, float, float> hf,
                                System.Func<float, float, float, int> colF, float cz,
                                System.Func<float, float, float, int> layerF = null)
        {
            int n = SG + 1;
            var P = new Vector3[n * n];
            var Cc = new Color[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = -S / 2 + S * i / SG, z = cz - S / 2 + S * j / SG;
                    float hh = hf(x, z);
                    int k = j * n + i;
                    P[k] = new Vector3(x, hh - IslandTerrain.DropAt(x, z), z);
                    var c = PG.Hex(colF(hh, x, z));
                    float jitter = Mathf.Sin(k * 12.9f) * .04f;
                    // vertex colours are not converted by Unity, so convert from the prototype's sRGB here
                    Cc[k] = new Color(Mathf.Clamp01(c.r + jitter), Mathf.Clamp01(c.g + jitter), Mathf.Clamp01(c.b + jitter)).linear;
                }
            var b = new MeshBuilder();
            for (int j = 0; j < SG; j++)
                for (int i = 0; i < SG; i++)
                {
                    int a = j * n + i, bb = a + 1, c = a + n + 1, d = a + n;
                    if (layerF == null)
                    {
                        b.Tri(P[a], P[bb], P[c], Vector3.up, Cc[a], Cc[bb], Cc[c]);
                        b.Tri(P[a], P[c], P[d], Vector3.up, Cc[a], Cc[c], Cc[d]);
                        continue;
                    }
                    // one texture layer per face (uv.x), picked at the face's centre, so each facet stays crisp
                    var u1 = new Vector2(FaceLayer(layerF, P[a], P[bb], P[c]), 0);
                    var u2 = new Vector2(FaceLayer(layerF, P[a], P[c], P[d]), 0);
                    b.Tri(P[a], P[bb], P[c], Vector3.up, Cc[a], Cc[bb], Cc[c], u1, u1, u1);
                    b.Tri(P[a], P[c], P[d], Vector3.up, Cc[a], Cc[c], Cc[d], u2, u2, u2);
                }
            return b.ToMesh("IslandGround");
        }

        static float FaceLayer(System.Func<float, float, float, int> layerF, Vector3 p, Vector3 q, Vector3 r)
        {
            float x = (p.x + q.x + r.x) / 3, z = (p.z + q.z + r.z) / 3;
            float hh = (p.y + q.y + r.y) / 3 + IslandTerrain.DropAt(x, z);
            return layerF(hh, x, z);
        }

        /// <summary>Shows the full ground for island i (or none for -1), like setWorld().</summary>
        public void SetWorld(int i)
        {
            if (i == Current) return;
            if (Current >= 0)
            {
                Islands[Current].lod.SetActive(true);
                if (Islands[Current].cinder) Volcano.gameObject.SetActive(true);
                land.gameObject.SetActive(false);
            }
            Current = i;
            if (i < 0) { WorldChanged?.Invoke(-1); return; }
            var o = Islands[i];
            land.position = o.n * PG.R;
            land.rotation = o.qt;
            genTerrain.SetActive(!o.cinder);
            cinTerrain.SetActive(o.cinder);
            genMat.SetColor("_BaseColor", PG.Hex(Tint[o.climate]));
            land.gameObject.SetActive(true);
            o.lod.SetActive(false);
            if (o.cinder) Volcano.gameObject.SetActive(false);
            WorldChanged?.Invoke(i);
        }

        /// <summary>Forces the ground of island i to show (used when loading a save next to an island).</summary>
        public void ForceWorld(int i) { Current = -2; SetWorld(i); }

        /// <summary>Finds the nearest island and streams its ground in or out.</summary>
        public void UpdateStreaming(Vector3 p, out int nearest, out float nearestDist)
        {
            nearest = -1;
            nearestDist = 1e9f;
            for (int i = 0; i < Islands.Count; i++)
            {
                float d = PG.SurfaceDist(p, Islands[i].n);
                if (d < nearestDist) { nearestDist = d; nearest = i; }
            }
            float extra = Islands[nearest].cinder ? 100 : 0;
            if (nearestDist < 360 + extra) SetWorld(nearest);
            else if (nearestDist > 430 + extra) SetWorld(-1);
        }

        /// <summary>Pushes a point (unit vector) back off any island ground. True if it hit land.</summary>
        public bool PushOut(ref Vector3 q)
        {
            bool hit = false;
            foreach (var o in Islands)
            {
                if (Vector3.Dot(q, o.n) < Mathf.Cos((o.ri + 40) / PG.R)) continue;
                var P = q * PG.R - o.n * PG.R;
                float x = Vector3.Dot(P, o.t1), z = Vector3.Dot(P, o.t2);
                if (IslandTerrain.H(x, z, o.cinder) > -.5f)
                {
                    var dir = (P - o.n * Vector3.Dot(P, o.n)).normalized;
                    q = (q + dir * (3f / PG.R)).normalized;
                    hit = true;
                }
                // Cinder Maw's pier sticks out over the water: treat it (plus room for the hull) as solid,
                // pushing the ship sideways off it so it can't sail over the planks. Berth (x = 8) stays reachable.
                else if (o.cinder)
                {
                    const float half = 2.4f + 4.5f;
                    float zs = IslandTerrain.ZS;
                    if (Mathf.Abs(x) < half && z > zs - 4 && z < zs + 34)
                    {
                        float side = x >= 0 ? 1f : -1f;
                        q = (q + o.t1 * ((side * half - x) / PG.R)).normalized;
                        hit = true;
                    }
                }
            }
            return hit;
        }

        /// <summary>Looks for a spot to go ashore near the ship (like findShore()).</summary>
        public bool FindShore(Vector3 shipWorldPos, out Vector2 spot, out bool dock)
        {
            spot = default;
            dock = false;
            if (Current < 0) return false;
            var o = Islands[Current];
            var bl = o.ToLocal(shipWorldPos);
            if (Mathf.Sqrt(bl.x * bl.x + bl.z * bl.z) > o.ri + 50) return false;
            var berth = IslandTerrain.Berth;
            if (o.cinder && Vector2.Distance(new Vector2(bl.x, bl.z), berth) < 40)
            {
                spot = new Vector2(0, IslandTerrain.ZS + 26);
                dock = true;
                return true;
            }
            for (float r = 6; r <= 26; r += 4)
                for (int a = 0; a < 16; a++)
                {
                    float x = bl.x + Mathf.Cos(a * .3927f) * r, z = bl.z + Mathf.Sin(a * .3927f) * r;
                    if (IslandTerrain.H(x, z, o.cinder) > .9f) { spot = new Vector2(x, z); return true; }
                }
            return false;
        }
    }
}
