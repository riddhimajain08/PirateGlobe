using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PirateGlobe
{
    /// <summary>Axis-aligned box on the ground (x1..x2, z1..z2) with a height (used for walls, furniture and stealth cover).</summary>
    public class Rect2
    {
        public float x1, z1, x2, z2, h;
        public Rect2(float x1, float z1, float x2, float z2, float h = 9) { this.x1 = x1; this.z1 = z1; this.x2 = x2; this.z2 = z2; this.h = h; }
        public bool Contains(float x, float z, float m = 0) => x > x1 - m && x < x2 + m && z > z1 - m && z < z2 + m;
    }

    public class Building
    {
        public float x1, x2, z1, z2, y0;
        public GameObject roof;
        /// <summary>Procedural walls + furniture (shown only while you're inside) and the house model (shown outside).</summary>
        public GameObject shell, model;
        public Vector2 doorC, doorIn, doorOut;
        public float inYaw, outYaw;
        public bool Inside(float x, float z) => x > x1 && x < x2 && z > z1 && z < z2;
    }

    public class Npc
    {
        public string name;
        public string[] lines;
        public bool shop;
        public float wander, ph;
        public Vector2 home;
        public Transform t;
        public Animator anim;
    }

    /// <summary>
    /// Everything standing on the islands: palm forests, the camp on ordinary islands, and Cinder Maw
    /// (port, pier, town with enterable buildings, townsfolk, jungle path, cover props, cave and hole).
    /// All positions are local to the island ground (GlobeWorld.Land): x/z across, y up.
    /// Ported from the ISLAND / OPEN-WORLD ISLANDS / Cinder Maw sections of the prototype.
    /// </summary>
    public class LandWorld : MonoBehaviour
    {
        public static LandWorld I { get; private set; }

        public readonly List<Rect2> Colliders = new List<Rect2>();
        public readonly List<Rect2> Covers = new List<Rect2>();
        public readonly List<Rect2> Hides = new List<Rect2>();
        public readonly List<Building> Buildings = new List<Building>();
        public readonly List<Npc> Npcs = new List<Npc>();
        public Npc Merchant { get; private set; }

        public static readonly Vector2 Hole = new Vector2(0, -152);

        GlobeWorld world;
        PGAssets assets;
        Transform land, baseG, townG, treesG, merchantSign;
        MeshRenderer genFlag, cinFlag;
        static readonly int[] Leaf = { 0x2f9a4a, 0x3d7a3a, 0xa89a5a, 0x4a3a30, 0xdde8f0, 0x4a6a3a };

        public IslandInfo Island => world != null && world.Current >= 0 ? world.Islands[world.Current] : null;
        public int IslandIndex => world != null ? world.Current : -1;
        public bool Cinder => Island != null && Island.cinder;
        public Transform Root => land;

        public void Init(GlobeWorld world, PGAssets assets)
        {
            I = this;
            this.world = world;
            this.assets = assets;
            land = world.Land;
            baseG = Parts.Group(land, "IslandCamp");
            townG = Parts.Group(land, "CinderMawTown");
            BuildCamp();
            BuildTown();
            baseG.gameObject.SetActive(false);
            townG.gameObject.SetActive(false);
            world.WorldChanged += OnWorld;
        }

        void OnWorld(int i)
        {
            if (i < 0) return;
            var o = world.Islands[i];
            baseG.gameObject.SetActive(!o.cinder);
            townG.gameObject.SetActive(o.cinder);
            Merchant.t.gameObject.SetActive(o.friendly);
            merchantSign.gameObject.SetActive(o.friendly);
            BuildTrees(i);
            RefreshFlags();
            Guards.I?.ResetGuards();
            Guards.I?.ResetBoss();
        }

        public void RefreshFlags()
        {
            int i = IslandIndex;
            if (i < 0) return;
            var m = PGMat.Lit(PG.Hex(PirateState.I.Captured.Contains(i) ? 0x2a6fdb : 0x111111));
            genFlag.sharedMaterial = m;
            cinFlag.sharedMaterial = m;
        }

        // ================================================================ heights and collision

        public static float HL(float x, float z) => IslandTerrain.Hgen(x, z) - IslandTerrain.DropAt(x, z);
        public static float HC(float x, float z) => IslandTerrain.Hc(x, z) - IslandTerrain.DropAt(x, z);
        public float H(float x, float z) => IslandTerrain.H(x, z, Cinder);
        public static float ZS => IslandTerrain.ZS;
        public static float PierY(float z) => Mathf.Max(-IslandTerrain.DropAt(0, z) + .7f, HC(0, z) + .12f);
        public bool OnPier(float x, float z) => Cinder && Mathf.Abs(x) < 2.4f && z > ZS - 4 && z < ZS + 31;

        /// <summary>Ground height you stand on (island ground, pier planks or a building floor).</summary>
        public float GY(float x, float z)
        {
            if (!Cinder) return MeshHeight(x, z, false);
            if (OnPier(x, z)) return PierY(z);
            foreach (var b in Buildings) if (b.Inside(x, z)) return b.y0 + .12f;
            return MeshHeight(x, z, true);
        }

        /// <summary>
        /// Height of the ground exactly as drawn: the same grid and triangles as the island mesh,
        /// so feet stay on the visible surface instead of sinking/floating over the smooth formula.
        /// </summary>
        public static float MeshHeight(float x, float z, bool cinder)
        {
            float S = cinder ? 330 : 2 * (IslandTerrain.RI + 30), cz = cinder ? -95 : 0;
            int SG = cinder ? 120 : 88;
            float fx = (x + S / 2) / S * SG, fz = (z - cz + S / 2) / S * SG;
            if (fx < 0 || fz < 0 || fx >= SG || fz >= SG) return cinder ? HC(x, z) : HL(x, z);
            int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fz);
            float u = fx - i, v = fz - j;
            float P(int ii, int jj)
            {
                float px = -S / 2 + S * ii / SG, pz = cz - S / 2 + S * jj / SG;
                return cinder ? HC(px, pz) : HL(px, pz);
            }
            float a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), d = P(i, j + 1);
            // the mesh splits each cell along a -> c
            return u >= v ? a + u * (b - a) + v * (c - b) : a + v * (d - a) + u * (c - d);
        }

        public bool Water(float x, float z) => H(x, z) < .1f && !OnPier(x, z);
        public bool Solid(float x, float z) => Cinder && Colliders.Any(c => c.Contains(x, z, .6f));
        public bool CoverAt(float x, float z) => Cinder && Covers.Any(c => c.Contains(x, z, .35f));
        public bool InHide(float x, float z) => Cinder && Hides.Any(c => c.Contains(x, z));
        public Building BuildingAt(float x, float z) => Cinder ? Buildings.FirstOrDefault(b => b.Inside(x, z)) : null;

        static bool SegBox(float ax, float az, float bx, float bz, Rect2 c)
        {
            float t0 = 0, t1 = 1, dx = bx - ax, dz = bz - az;
            float[][] axes = { new[] { dx, ax, c.x1, c.x2 }, new[] { dz, az, c.z1, c.z2 } };
            foreach (var a in axes)
            {
                float pp = a[0], q = a[1], lo = a[2], hi = a[3];
                if (Mathf.Abs(pp) < 1e-9f) { if (q < lo || q > hi) return false; }
                else
                {
                    float u = (lo - q) / pp, v = (hi - q) / pp;
                    if (u > v) (u, v) = (v, u);
                    t0 = Mathf.Max(t0, u);
                    t1 = Mathf.Min(t1, v);
                    if (t0 > t1) return false;
                }
            }
            return true;
        }

        /// <summary>Is the view from a to b blocked by cover or by a hill? low = target is crouching.</summary>
        public bool LosBlocked(float ax, float az, float bx, float bz, bool low)
        {
            foreach (var c in Covers)
            {
                if (c.h <= 1.6f && !low) continue;
                if (SegBox(ax, az, bx, bz, c)) return true;
            }
            float d = Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            int n = Mathf.Max(2, Mathf.CeilToInt(d / 2.5f));
            float ya = IslandTerrain.Hc(ax, az) + 1.8f, yb = IslandTerrain.Hc(bx, bz) + (low ? 1 : 1.8f);
            for (int i = 1; i < n; i++)
            {
                float t = (float)i / n;
                if (IslandTerrain.Hc(ax + (bx - ax) * t, az + (bz - az) * t) > ya + (yb - ya) * t) return true;
            }
            return false;
        }

        // ================================================================ helpers

        static GameObject Box(Transform g, float w, float h, float d, int c, float x, float y, float z, float ry = 0)
            => Parts.Lit(g, MeshKit.Box(w, h, d), c, new Vector3(x, y, z), new Vector3(0, ry, 0));

        static GameObject Glow(Transform g, float w, float h, float d, int c, float x, float y, float z)
            => Parts.Glow(g, MeshKit.Box(w, h, d), c, new Vector3(x, y, z));

        static readonly Dictionary<(GameObject, float), Bounds> boundsCache = new Dictionary<(GameObject, float), Bounds>();

        /// <summary>Bounds of a prefab turned by yaw degrees, measured once (unscaled, pivot at origin).</summary>
        static Bounds PrefabBounds(GameObject prefab, float yaw)
        {
            if (boundsCache.TryGetValue((prefab, yaw), out var b)) return b;
            var probe = Instantiate(prefab, new Vector3(0, -9000, 0), Quaternion.Euler(0, yaw, 0));
            var rs = probe.GetComponentsInChildren<Renderer>();
            b = rs.Length > 0 ? rs[0].bounds : new Bounds(probe.transform.position, Vector3.one);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            b.center -= probe.transform.position;
            DestroyImmediate(probe);
            boundsCache[(prefab, yaw)] = b;
            return b;
        }

        /// <summary>
        /// Places a model with its bottom centre at "bottom", turned by yaw, stretched to fill "size"
        /// (x/z in island space). keepAspect = uniform scale that fits inside instead.
        /// </summary>
        static Transform FitBox(GameObject prefab, Transform parent, Vector3 bottom, float yawDeg, Vector3 size, bool keepAspect)
        {
            var b = PrefabBounds(prefab, yawDeg);
            var holder = new GameObject(prefab.name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = bottom;
            var m = Instantiate(prefab, holder).transform;
            m.localRotation = Quaternion.Euler(0, yawDeg, 0);
            m.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var r in m.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            float sx = size.x / Mathf.Max(.01f, b.size.x), sz = size.z / Mathf.Max(.01f, b.size.z);
            if (keepAspect) { float s = Mathf.Min(sx, sz); holder.localScale = Vector3.one * s; }
            else holder.localScale = new Vector3(sx, size.y > 0 ? size.y / Mathf.Max(.01f, b.size.y) : (sx + sz) * .5f, sz);
            return holder;
        }

        /// <summary>A model at its natural proportions scaled by s, turned by yaw (degrees), pivot on the ground.</summary>
        static Transform PlaceScaled(GameObject prefab, Transform parent, Vector3 pos, float yawDeg, float s)
        {
            var t = Instantiate(prefab, parent).transform;
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0, yawDeg, 0);
            t.localScale = Vector3.one * s;
            foreach (var c in t.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var r in t.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            return t;
        }

        static Font font;
        static Material textMat;

        /// <summary>A wooden board with gold lettering, readable from both sides.</summary>
        static void Sign(Transform g, string text, float x, float y, float z, float ry, float w)
        {
            var s = Parts.Group(g, "Sign " + text, new Vector3(x, y, z));
            s.localRotation = Quaternion.Euler(0, ry * Mathf.Rad2Deg, 0);
            Parts.Lit(s, MeshKit.Box(w, 1.25f, .1f), 0x5b3a1a, Vector3.zero);
            Parts.Glow(s, MeshKit.Box(w + .12f, 1.37f, .06f), 0xd4a82a, Vector3.zero);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (textMat == null)
            {
                // the font's own material draws through everything; this one respects depth and shows only its front
                textMat = PGMat.Make("Text3D", PGMat.TextShader);
                textMat.SetTexture("_MainTex", font.material.mainTexture);
            }
            for (int side = 0; side < 2; side++)
            {
                var go = new GameObject("Text");
                go.transform.SetParent(s, false);
                go.transform.localPosition = new Vector3(0, 0, side == 0 ? -.07f : .07f);
                go.transform.localRotation = Quaternion.Euler(0, side == 0 ? 0 : 180, 0);
                var tm = go.AddComponent<TextMesh>();
                tm.text = text;
                tm.font = font;
                tm.fontSize = 64;
                tm.characterSize = Mathf.Min(.075f, w * .9f / Mathf.Max(1, text.Length) / .55f * .1f);
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = PG.Hex(0xffe9a8);
                tm.fontStyle = FontStyle.Bold;
                go.GetComponent<MeshRenderer>().sharedMaterial = textMat;
            }
        }

        // ================================================================ trees

        /// <summary>Palm forest for island i (same seeded layout as buildTrees()).</summary>
        void BuildTrees(int i)
        {
            if (treesG != null) Destroy(treesG.gameObject);
            treesG = Parts.Group(land, "Trees");
            treeList.Clear();
            var o = world.Islands[i];
            bool cin = o.cinder;
            var rng = new SeededRandom(100 + i * 37);
            int NP = (cin ? 300 : 100) + 80, count = 0;
            // trees by climate: palms (tropical, Cinder Maw), leafy trees (temperate), dry palms (desert), charred palms
            // (volcanic), pines (polar), bushy trees (swamp); if a set is missing, the prototype's tinted palms are built instead
            GameObject[] set = null;
            if (assets != null)
            {
                if (cin || o.climate == 0) set = assets.palmTree != null ? new[] { assets.palmTree } : null;
                else if (o.climate == 1) set = assets.treesTemperate;
                else if (o.climate == 2) set = assets.treesDesert;
                else if (o.climate == 3) set = assets.treesVolcanic;
                else if (o.climate == 4) set = assets.treesPolar;
                else if (o.climate == 5) set = assets.treesSwamp;
            }
            bool usePrefab = set != null && set.Length > 0;
            var mb = usePrefab ? null : new MeshBuilder();
            var leafCol = PG.Hex(cin ? 0x2f9a4a : Leaf[o.climate]).linear;
            var trunkCol = PG.Hex(0x6b4a2b).linear;
            var nutCol = PG.Hex(0x4a3018).linear;
            float zs = ZS;

            bool Put(float x, float z)
            {
                float hh = H(x, z);
                if (hh < 1.1f || hh > (cin ? 13 : 9) || count >= NP) return false;
                float y = hh - IslandTerrain.DropAt(x, z), s = .85f + rng.NextF() * .75f, ry = rng.NextF() * 6.28f, lean = (rng.NextF() - .5f) * .3f;
                var rot = Quaternion.Euler(0, ry * Mathf.Rad2Deg, lean * Mathf.Rad2Deg);
                var basePos = new Vector3(x, y, z);
                if (usePrefab)
                {
                    var prefab = set[Mathf.Min(set.Length - 1, (int)(rng.NextF() * set.Length))];
                    if (prefab == assets.palmTree)
                    {
                        var t = PlaceScaled(prefab, treesG, basePos, 0, s * 1.25f);
                        t.localRotation = rot;
                        treeList.Add(t);
                    }
                    else
                    {
                        // other trees: scale to 7-12 m tall, upright
                        float top = Mathf.Max(1f, PrefabBounds(prefab, 0).max.y);
                        treeList.Add(PlaceScaled(prefab, treesG, basePos + Vector3.down * .3f, ry * Mathf.Rad2Deg, 7.5f * s / top));
                    }
                }
                else
                {
                    var trunk = Matrix4x4.TRS(basePos, rot, Vector3.one * s) * Matrix4x4.Translate(new Vector3(0, 2.5f, 0));
                    AddMesh(mb, MeshKit.Cylinder(.22f, .42f, 5, 7), trunk, trunkCol);
                    var top = basePos + rot * new Vector3(0, 5 * s, 0);
                    for (int k = 0; k < 7; k++)
                    {
                        var lr = Quaternion.Euler(0, (ry + k * .8976f) * Mathf.Rad2Deg, -.38f * Mathf.Rad2Deg);
                        AddMesh(mb, MeshKit.Box(3.6f, .1f, .95f), Matrix4x4.TRS(top, lr, Vector3.one * s) * Matrix4x4.Translate(new Vector3(1.8f, 0, 0)), leafCol);
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * 2.09f + ry;
                        AddMesh(mb, MeshKit.Sphere(.27f, 6, 4), Matrix4x4.TRS(top + new Vector3(Mathf.Cos(a) * .34f * s, -.32f * s, Mathf.Sin(a) * .34f * s), Quaternion.identity, Vector3.one * s), nutCol);
                    }
                }
                count++;
                return true;
            }

            for (int j = 0; j < NP * 6 && count < NP - 80; j++)
            {
                float x = (rng.NextF() * 2 - 1) * (cin ? 150 : IslandTerrain.RI);
                float z = cin ? -95 + (rng.NextF() * 2 - 1) * 155 : (rng.NextF() * 2 - 1) * IslandTerrain.RI;
                if (cin)
                {
                    if (Mathf.Sqrt(x * x + z * z) < 40 || IslandTerrain.Cdist(x, z) < 8 ||
                        (z > -76 && z < -22 && Mathf.Abs(x - IslandTerrain.PathX(z)) < 6) ||
                        z > zs - 6 || IslandTerrain.CinderLayer(IslandTerrain.Hc(x, z), x, z) != IslandTerrain.L_JUNGLE) continue; // Barren Island: trees only on the outer slopes
                }
                else if (Mathf.Sqrt(x * x + (z + 35) * (z + 35)) < 28) continue;
                Put(x, z);
            }
            if (cin) // dense coconut palms lining the jungle path
                for (float z = -26; z > -76; z -= 2.1f)
                    foreach (int sd in new[] { -1, 1 })
                    {
                        float x = IslandTerrain.PathX(z) + sd * (6.4f + rng.NextF() * 6);
                        if (IslandTerrain.Cdist(x, z) < 6) continue;
                        Put(x, z + (rng.NextF() - .5f) * 1.5f);
                    }
            if (mb != null && mb.V.Count > 0) Parts.Add(treesG, mb.ToMesh("Palms"), PGMat.Lit(Color.white), Vector3.zero);
            BuildUndergrowth(i, o, cin);
        }

        /// <summary>Ferns, bushes, flowers, mushrooms, stumps and rocks scattered under the trees (rocks only on polar islands).</summary>
        void BuildUndergrowth(int i, IslandInfo o, bool cin)
        {
            if (assets == null) return;
            bool polar = !cin && o.climate == 4;
            var list = polar ? assets.rocks : assets.undergrowth;
            if (list == null || list.Length == 0) return;
            var rnd = new System.Random(500 + i * 13);
            float Rf() => (float)rnd.NextDouble();
            int want = cin ? 260 : polar ? 50 : 130, placed = 0;
            float zs = ZS;
            for (int k = 0; k < want * 5 && placed < want; k++)
            {
                float x = (Rf() * 2 - 1) * (cin ? 150 : IslandTerrain.RI), z = cin ? -95 + (Rf() * 2 - 1) * 155 : (Rf() * 2 - 1) * IslandTerrain.RI;
                float hh = H(x, z);
                if (hh < .9f || hh > 12) continue;
                if (cin)
                {
                    if (Mathf.Sqrt(x * x + z * z) < 36 || IslandTerrain.Cdist(x, z) < 5 || z > zs - 4 || IslandTerrain.CinderLayer(hh, x, z) != IslandTerrain.L_JUNGLE) continue;
                    if (z > -76 && z < -22 && Mathf.Abs(x - IslandTerrain.PathX(z)) < 3.5f) continue; // keep the trail clear
                }
                else if (Mathf.Sqrt(x * x + (z + 35) * (z + 35)) < 24) continue; // keep the camp clear
                var p = list[Mathf.Min(list.Length - 1, (int)(Rf() * list.Length))];
                if (p == null) continue;
                float sc = CombatKit.HumanScale * (polar ? 1.2f + Rf() : .8f + Rf() * .7f);
                PlaceScaled(p, treesG, new Vector3(x, MeshHeight(x, z, cin) - .05f, z), Rf() * 360, sc);
                placed++;
            }
        }

        readonly List<Transform> treeList = new List<Transform>();

        /// <summary>Hides trees that sit between the camera and you (or right on the camera) so they don't block the view.</summary>
        public void HideTreesNear(Vector3 cam, Vector3 me)
        {
            var a = new Vector2(cam.x, cam.z);
            var b = new Vector2(me.x, me.z);
            var ab = b - a;
            float len2 = Mathf.Max(.01f, ab.sqrMagnitude);
            foreach (var t in treeList)
            {
                if (t == null) continue;
                var p = new Vector2(t.localPosition.x, t.localPosition.z);
                float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                float d = Vector2.Distance(p, a + ab * k);
                bool hide = d < 3.2f && k < .92f; // in the way (but never the tree right next to you)
                if (t.gameObject.activeSelf == hide) t.gameObject.SetActive(!hide);
            }
        }

        /// <summary>Copies a mesh into a builder, transformed and tinted (to merge many small parts into one).</summary>
        static void AddMesh(MeshBuilder b, Mesh m, Matrix4x4 mat, Color c)
        {
            var v = m.vertices;
            var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var a = mat.MultiplyPoint3x4(v[t[i]]);
                var bb = mat.MultiplyPoint3x4(v[t[i + 1]]);
                var cc = mat.MultiplyPoint3x4(v[t[i + 2]]);
                var n = Vector3.Cross(bb - a, cc - a);
                b.Tri(a, bb, cc, n, c, c, c);
            }
        }

        // ================================================================ ordinary islands: camp

        void BuildCamp()
        {
            var g = baseG;
            void Hut(float x, float z, float ry, int wc)
            {
                if (assets != null && assets.shed != null)
                {
                    // wooden shed from the town pack, door facing the camp centre
                    FitBox(assets.shed, g, new Vector3(x, HL(x, z) - .1f, z), ry * Mathf.Rad2Deg, new Vector3(5.5f, 0, 5.5f), true);
                    return;
                }
                var h = Parts.Group(g, "Hut", new Vector3(x, HL(x, z), z));
                h.localRotation = Quaternion.Euler(0, ry * Mathf.Rad2Deg, 0);
                Box(h, 5, 3, 4, wc, 0, 1.5f, 0);
                Parts.Lit(h, MeshKit.Cone(4.2f, 2.2f, 4), 0x8a6a2b, new Vector3(0, 4.1f, 0), new Vector3(0, Mathf.PI / 4, 0));
                Box(h, 1, 2, .1f, 0x2a1d12, 0, 1, 2.05f);
            }
            void Tower(float x, float z)
            {
                var t = Parts.Group(g, "Tower", new Vector3(x, HL(x, z), z));
                foreach (var a in new[] { new Vector2(-1.4f, -1.4f), new Vector2(1.4f, -1.4f), new Vector2(-1.4f, 1.4f), new Vector2(1.4f, 1.4f) })
                    Parts.Lit(t, MeshKit.Cylinder(.18f, .25f, 9, 10), 0x5b3a1a, new Vector3(a.x, 4.5f, a.y));
                Box(t, 4.2f, .3f, 4.2f, 0x7a4b25, 0, 9, 0);
                Parts.Lit(t, MeshKit.Cone(3.6f, 1.8f, 4), 0x8a6a2b, new Vector3(0, 11, 0), new Vector3(0, Mathf.PI / 4, 0));
            }
            Hut(-10, -42, .4f, 0x9a7b4f); Hut(11, -44, -.5f, 0x8a6a4a); Hut(-12, -28, 2.2f, 0x9a7b4f); Hut(12, -27, -2.2f, 0x7d5f3d);
            Tower(0, -52); Tower(17, -24); Tower(-17, -24);
            for (int i = 0; i < 36; i++)
            {
                float a = i / 36f * 6.283f;
                if (Mathf.Abs(a - 1.571f) < .4f) continue; // gate facing the beach
                float x = Mathf.Cos(a) * 22, z = -35 + Mathf.Sin(a) * 22;
                Box(g, 1.6f, 4.5f, .6f, 0x6b4a2b, x, HL(x, z) + 2, z, -a - Mathf.PI / 2);
            }
            foreach (var a in new[] { new Vector2(3, -33), new Vector2(5, -36), new Vector2(-4, -38) })
                Box(g, 1.6f, 1.6f, 1.6f, 0x8a5a2b, a.x, HL(a.x, a.y) + .8f, a.y, a.x);
            Parts.Glow(g, MeshKit.Sphere(.7f, 12, 8), 0xff8a1e, new Vector3(-3, HL(-3, -30) + .7f, -30));
            Parts.Lit(g, MeshKit.Cylinder(.12f, .12f, 9, 10), 0x3a2410, new Vector3(0, HL(0, -27) + 4.5f, -27));
            genFlag = Box(g, 2.4f, 1.4f, .08f, 0x111111, 1.2f, HL(0, -27) + 8, -27).GetComponent<MeshRenderer>();

            Merchant = MakeNpc(g, "Merchant", 3, -26, HL(3, -26), 0, 0x2a6a4a, true,
                new[] { "Welcome, captain! Safe harbor here.", "I sell maps, powder and steel. Treasure islands need a map before you can land." }, true);
            Npcs.Remove(Merchant); // handled separately (only on trading posts)
            merchantSign = Parts.Group(g, "MerchantSign");
            Sign(merchantSign, "TRADING POST", 0, HL(0, -24) + 3.4f, -22, 0, 5);
        }

        // ================================================================ Cinder Maw

        void BuildTown()
        {
            var g = townG;
            float zs = ZS;
            BuildingAt(-26, -17, 18, 14, 'E', 0x8a6a4a, 0x7a2a22, 0);
            Sign(g, "BRANN'S ARMS", -16.6f, HC(-26, -17) + 3.6f, -21.5f, Mathf.PI / 2, 5);
            BuildingAt(27, -17, 16, 13, 'W', 0xcdb98a, 0x5a3a6a, 1);
            BuildingAt(-27, 17, 16, 13, 'E', 0xbfa27a, 0x2a5a7a, 2);
            BuildingAt(27, 17, 16, 13, 'W', 0xa5b27c, 0x4a7a3a, 3);

            // plaza: well, lamps, crates, flag
            float y0 = HC(0, 0);
            if (assets != null && assets.well != null) FitBox(assets.well, g, new Vector3(0, y0, 0), 0, new Vector3(3.6f, 0, 3.6f), true);
            else
            {
                Parts.Lit(g, MeshKit.Cylinder(1.5f, 1.7f, 1.1f, 20), 0x8a8a8a, new Vector3(0, y0 + .55f, 0));
                Parts.Lit(g, MeshKit.Cylinder(1.1f, 1.1f, .1f, 20), 0x1a3a5a, new Vector3(0, y0 + 1.05f, 0));
            }
            Colliders.Add(new Rect2(-1.8f, -1.8f, 1.8f, 1.8f));
            BuildPlazaProps(g);
            foreach (var a in new[] { new Vector2(-9, -8), new Vector2(9, -8), new Vector2(-9, 8), new Vector2(9, 8) })
            {
                Box(g, .25f, 4, .25f, 0x3a2a1a, a.x, HC(a.x, a.y) + 2, a.y);
                Parts.Glow(g, MeshKit.Sphere(.5f, 12, 8), 0xffd27a, new Vector3(a.x, HC(a.x, a.y) + 4.2f, a.y));
            }
            foreach (var a in new[] { new Vector2(6, zs - 9), new Vector2(7.4f, zs - 8), new Vector2(-6, zs - 10) })
                Box(g, 1.4f, 1.4f, 1.4f, 0x8a5a2b, a.x, HC(a.x, a.y) + .7f, a.y, a.x);
            Parts.Lit(g, MeshKit.Cylinder(.12f, .12f, 9, 10), 0x3a2410, new Vector3(0, y0 + 4.5f, -8));
            cinFlag = Box(g, 2.4f, 1.4f, .08f, 0x111111, 1.2f, HC(0, -8) + 8, -8).GetComponent<MeshRenderer>();

            // pier and port sign
            for (float z = zs - 4; z <= zs + 30; z += 2)
            {
                Box(g, 4.8f, .35f, 2.05f, 0x8a6a3e, 0, PierY(z) - .17f, z);
                if (Mathf.Abs((z - zs) % 6) < .01f)
                    foreach (float sx in new[] { -2.2f, 2.2f }) Box(g, .4f, 3.4f, .4f, 0x4a3018, sx, PierY(z) - 1.6f, z);
            }
            foreach (float sx in new[] { -3f, 3f }) Box(g, .3f, 5, .3f, 0x3a2410, sx, PierY(zs - 3) + 2.4f, zs - 3);
            Sign(g, "CINDER PORT", 0, PierY(zs - 3) + 4.4f, zs - 3, 0, 5.6f);
            if (assets != null && assets.merchantShip != null)
            {
                var ship = ShipSailing.FitModel(assets.merchantShip, 10f, 0, .9f);
                ship.SetParent(g, false);
                ship.localPosition = new Vector3(-8, -IslandTerrain.DropAt(-8, zs + 10) + .45f, zs + 10);
                ship.localRotation = Quaternion.Euler(0, .25f * Mathf.Rad2Deg, 0);
            }

            BuildCave(g);
            BuildCover(g);

            MakeNpc(g, "Brann", -31.8f, -17, -1, Mathf.PI / 2, 0x6a3d2a, true,
                new[] { "Welcome to Brann's Arms! The best steel on Cinder Maw.", "Hywel's crew pays in gold, so I price for pirates. Have a look." }, true);
            MakeNpc(g, "Mara", 25, -15, -1, -Mathf.PI / 2, 0x7a3a6a, false,
                new[] { "You came by sea? Few do since the marines started watching the water.", "Hywel, the head pirate, rules the volcano. His guards patrol the jungle path and the cave." });
            MakeNpc(g, "Tobias", -25, 15, -1, Mathf.PI / 2, 0x3a5a7a, true,
                new[] { "The jungle path leads north from the plaza to the volcano. Stay on the dirt trail.", "The cave mouth is at the foot of the mountain. Few who climb down his hole come back up." });
            MakeNpc(g, "Dolly", 25, 15, -1, -Mathf.PI / 2, 0x4a7a4a, false,
                new[] { "A blade is only as good as your timing. Block just as the strike lands.", "Watch for the red flash. That one cannot be blocked, so dodge it." });
            var pip = MakeNpc(g, "Pip", 5, 5, -1, 0, 0xd8c060, false,
                new[] { "Are you really a pirate? Can I see your sword?", "Hywel's guards can't see you if you crouch behind crates. Press C!" });
            pip.wander = 4;
            pip.t.localScale = Vector3.one * .7f * CombatKit.HumanScale; // a kid
            MakeNpc(g, "Hale", -4, zs - 6, -1, 0, 0x4a4a6a, true,
                new[] { "Your ship is safe at my pier. Stay as long as you like.", "Marines do not dare dock here, but they shell the beach if your infamy gets too high." });
            MakeNpc(g, "Rurik", 0, -30, -1, 0, 0x6a6a6a, true,
                new[] { "Beyond here is the jungle path. Hywel's cave lies at the volcano's foot.", "Bring a good blade. Brann sells them in the shop, west side of the plaza." });
        }

        /// <summary>Market stalls, a wagon, benches and cargo around the plaza and at the foot of the pier.</summary>
        void BuildPlazaProps(Transform g)
        {
            if (assets == null) return;
            const float S = CombatKit.HumanScale;
            void Prop(GameObject p, float x, float z, float yawDeg, float scale, float colHalf = 0)
            {
                if (p == null) return;
                PlaceScaled(p, g, new Vector3(x, HC(x, z), z), yawDeg, scale);
                if (colHalf > 0) Colliders.Add(new Rect2(x - colHalf, z - colHalf, x + colHalf, z + colHalf));
            }
            // market stalls between the houses
            Prop(assets.awning, -13, 3, 90, S, 1.6f);
            Prop(assets.awning, 13, 3, -90, S, 1.6f);
            Prop(assets.awning, -6, -24, 180, S, 1.6f);
            // benches facing the well
            Prop(assets.bench, -5, -5, 45, S);
            Prop(assets.bench, 5, -5, -45, S);
            Prop(assets.bench, 0, 6, 180, S);
            // wagon by the road to the pier
            Prop(assets.wagon, 9, 24, 20, S, 1.8f);
            // cargo on the quay and around the stalls
            if (assets.townProps != null && assets.townProps.Length > 0)
            {
                var spots = new[]
                {
                    new Vector2(-11, 5), new Vector2(-15, 5.5f), new Vector2(11, 5), new Vector2(15, 1), new Vector2(-8, -26),
                    new Vector2(4, 28), new Vector2(-4, 30), new Vector2(5.5f, 31), new Vector2(-6, 26), new Vector2(12, 22),
                    new Vector2(-3, -27), new Vector2(18, 7), new Vector2(-18, 8)
                };
                for (int i = 0; i < spots.Length; i++)
                {
                    var p = assets.townProps[i % assets.townProps.Length];
                    Prop(p, spots[i].x, spots[i].y, i * 47, S, .5f);
                }
            }
        }

        Npc MakeNpc(Transform g, string name, float x, float z, float y, float ry, int coat, bool hat, string[] lines, bool shop = false)
        {
            var go = CombatKit.Spawn(assets != null ? assets.captain : null, g, assets, coat, hat);
            go.name = name;
            go.transform.localPosition = new Vector3(x, y == -1 ? HC(x, z) : y, z); // -1 = stand on Cinder Maw ground
            go.transform.localRotation = Quaternion.Euler(0, ry * Mathf.Rad2Deg, 0);
            var n = new Npc { name = name, lines = lines, shop = shop, home = new Vector2(x, z), t = go.transform, anim = go.GetComponentInChildren<Animator>(), ph = Random.value * 6 };
            Npcs.Add(n);
            return n;
        }

        /// <summary>A timber house with stone foundation, walls with a door gap, glowing windows, roof and chimney (like building()).</summary>
        void BuildingAt(float x, float z, float w, float d, char door, int wc, int rc, int furn)
        {
            var g0 = Parts.Group(townG, "Building");
            var g = Parts.Group(g0, "Interior"); // walls, windows, door, roof, furniture: what you see from inside
            float y0 = HC(x, z), hx = w / 2, hz = d / 2, T = .6f, Hh = 8.4f, G = 2;
            const int wood = 0x4a3018, stone = 0x77726a;
            Box(g0, w + 1, 1.8f, d + 1, stone, x, y0 - .8f, z); // stone foundation, always visible (hides slopes)
            Box(g, w, .24f, d, 0x7a5a38, x, y0, z);
            void Seg(float x1, float z1, float x2, float z2)
            {
                Box(g, x2 - x1, Hh, z2 - z1, wc, (x1 + x2) / 2, y0 + Hh / 2, (z1 + z2) / 2);
                Colliders.Add(new Rect2(x1, z1, x2, z2));
            }
            void SH(float zz, bool dr) { if (!dr) Seg(x - hx, zz - T / 2, x + hx, zz + T / 2); else { Seg(x - hx, zz - T / 2, x - G, zz + T / 2); Seg(x + G, zz - T / 2, x + hx, zz + T / 2); } }
            void SV(float xx, bool dr) { if (!dr) Seg(xx - T / 2, z - hz, xx + T / 2, z + hz); else { Seg(xx - T / 2, z - hz, xx + T / 2, z - G); Seg(xx - T / 2, z + G, xx + T / 2, z + hz); } }
            SH(z - hz, door == 'N'); SH(z + hz, door == 'S'); SV(x - hx, door == 'W'); SV(x + hx, door == 'E');
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                Box(g, .9f, Hh + .3f, .9f, wood, x + c.x * hx, y0 + Hh / 2 + .1f, z + c.y * hz);
            Box(g, w + .9f, .45f, .9f, wood, x, y0 + Hh - .2f, z - hz);
            Box(g, w + .9f, .45f, .9f, wood, x, y0 + Hh - .2f, z + hz);
            Box(g, .9f, .45f, d + .9f, wood, x - hx, y0 + Hh - .2f, z);
            Box(g, .9f, .45f, d + .9f, wood, x + hx, y0 + Hh - .2f, z);

            // windows on the outside of each wall without a door
            void Win(float wx, float wz, bool alongX, float sd)
            {
                float o = T / 2 + .1f, ox = alongX ? 0 : sd * o, oz = alongX ? sd * o : 0;
                Box(g, alongX ? 2.2f : .3f, 2.4f, alongX ? .3f : 2.2f, wood, wx + ox, y0 + 4.4f, wz + oz);
                Glow(g, alongX ? 1.6f : .15f, 1.8f, alongX ? .15f : 1.6f, 0xffe08a, wx + ox * 1.5f, y0 + 4.4f, wz + oz * 1.5f);
                Box(g, alongX ? 2.6f : .6f, .22f, alongX ? .6f : 2.6f, 0x6a5a4a, wx + ox * 2.6f, y0 + 3.2f, wz + oz * 2.6f);
            }
            foreach (float c in new[] { -1f, 1f })
            {
                if (door != 'N') Win(x + c * w * .27f, z - hz, true, -1);
                if (door != 'S') Win(x + c * w * .27f, z + hz, true, 1);
                if (door != 'W') Win(x - hx, z + c * d * .27f, false, -1);
                if (door != 'E') Win(x + hx, z + c * d * .27f, false, 1);
            }

            // door: frame, lintel, closed leaf, step, lantern (you go in and out with E)
            int dx = door == 'E' ? 1 : door == 'W' ? -1 : 0, dz = door == 'S' ? 1 : door == 'N' ? -1 : 0, lx = -dz, lz = dx;
            float wcx = x + dx * hx, wcz = z + dz * hz;
            Vector2 At(float a, float o) => new Vector2(wcx + lx * a + dx * o, wcz + lz * a + dz * o);
            void Door3(float t, float h, float wd, int c, float a, float o, float yy)
            {
                var p2 = At(a, o);
                if (dx != 0) Box(g, t, h, wd, c, p2.x, yy, p2.y); else Box(g, wd, h, t, c, p2.x, yy, p2.y);
            }
            foreach (float c in new[] { -1f, 1f }) Door3(.9f, Hh - .6f, .7f, wood, c * (G + .1f), 0, y0 + (Hh - .6f) / 2);
            Door3(T + .5f, Hh - 3.9f, 2 * G + 1.4f, wood, 0, 0, y0 + 3.9f + (Hh - 3.9f) / 2);
            Door3(2.2f, .3f, 2 * G + 1.8f, stone, 0, T / 2 + 1.1f, y0 + .15f);
            Door3(.3f, 3.78f, 2 * G - .1f, 0x5a3a1a, 0, 0, y0 + 2.01f);
            foreach (float o in new[] { 1f, -1f }) Door3(.14f, .5f, .5f, 0xc8a850, G * .72f, o * .3f, y0 + 2f);
            if (dx != 0) Colliders.Add(new Rect2(wcx - T / 2, wcz - G, wcx + T / 2, wcz + G)); else Colliders.Add(new Rect2(wcx - G, wcz - T / 2, wcx + G, wcz + T / 2));
            var lp = At(G + 1.8f, 1.2f);
            Box(g, .25f, 3, .25f, wood, lp.x, y0 + 1.5f, lp.y);
            Glow(g, .6f, .7f, .6f, 0xffcc66, lp.x, y0 + 3.3f, lp.y);

            // roof with wide eaves, and a chimney
            var roof = Parts.Group(g, "Roof");
            Box(roof, w + 3, .4f, d + 3, wood, x, y0 + Hh + .2f, z);
            var rf = Parts.Lit(roof, MeshKit.Cone(1, 1, 4), rc, new Vector3(x, y0 + Hh + 2.6f, z), new Vector3(0, Mathf.PI / 4, 0));
            rf.transform.localScale = new Vector3((hx + 1.5f) / .707f, 4.4f, (hz + 1.5f) / .707f);
            float chx = x + (door == 'W' || door == 'E' ? -dx * hx * .5f : hx * .5f), chz = z + (door == 'N' || door == 'S' ? -dz * hz * .5f : -hz * .5f);
            Box(roof, 1.7f, 5.2f, 1.7f, 0x8a8478, chx, y0 + Hh + 2.6f, chz);
            Box(roof, 2.1f, .35f, 2.1f, 0x5a5650, chx, y0 + Hh + 5.3f, chz);

            var dIn = At(0, -3.4f);
            var dOut = At(0, 3.6f);
            // the outside: a house model from the asset set, its front door turned toward this building's door
            GameObject model = null;
            if (assets != null && assets.houses != null && assets.houses.Length > 0)
            {
                var prefab = assets.houses[furn % assets.houses.Length];
                if (prefab != null)
                {
                    float yaw = door == 'E' ? 90 : door == 'W' ? -90 : door == 'N' ? 180 : 0;
                    model = FitBox(prefab, g0, new Vector3(x, y0 - .2f, z), yaw, new Vector3(w + .8f, 0, d + .8f), false).gameObject;
                    g.gameObject.SetActive(false);
                }
            }
            Buildings.Add(new Building
            {
                x1 = x - hx + T / 2, x2 = x + hx - T / 2, z1 = z - hz + T / 2, z2 = z + hz - T / 2, y0 = y0, roof = roof.gameObject,
                shell = g.gameObject, model = model,
                doorC = new Vector2(wcx, wcz), doorIn = dIn, doorOut = dOut,
                inYaw = Mathf.Atan2(-dx, -dz), outYaw = Mathf.Atan2(dx, dz)
            });

            float fy = y0 + .12f;
            if (furn == 0)
            {
                // Brann's shop: counter, weapon racks, cannonballs, crates
                float cx = x - hx + 5;
                Box(g, hx * 1.3f, .05f, hz * 1.2f, 0x6a2a2a, x + 1, fy + .03f, z);
                Box(g, 1.8f, 1.5f, 9.6f, 0x6b4a2b, cx, fy + .75f, z);
                Box(g, 2.1f, .2f, 10, 0x8a6a3a, cx, fy + 1.55f, z);
                Colliders.Add(new Rect2(cx - .9f, z - 4.8f, cx + .9f, z + 4.8f));
                Box(g, .8f, 4.2f, 12, 0x4a3018, x - hx + .7f, fy + 2.1f, z);
                for (int r = 0; r < 3; r++)
                {
                    Box(g, 1, .12f, 12, 0x6b4a2b, x - hx + .9f, fy + 1 + r * 1.3f, z);
                    for (int i = 0; i < 7; i++)
                        Box(g, .14f, .14f, 1.3f, new[] { 0xdadde2, 0xc9a14a, 0x8e949c, 0xff7a2a, 0xe8f2ff }[(i + r) % 5], x - hx + 1.1f, fy + 1.28f + r * 1.3f, z - 5 + i * 1.65f);
                }
                Box(g, 8, 3, .5f, 0x4a3018, x - 2, fy + 1.9f, z - hz + .5f);
                foreach (var a in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, .9f) })
                    Parts.Lit(g, MeshKit.Sphere(.45f, 10, 8), 0x1a1a1e, new Vector3(x + 4 + a.x * .9f, fy + .45f + a.y, z + hz - 1.4f));
                Box(g, 1.6f, 1.4f, 1.6f, 0x7a4b25, x + hx - 2, fy + .7f, z + hz - 1.4f);
                Box(g, 1.6f, 1.4f, 1.6f, 0x7a4b25, x + hx - 2, fy + .7f, z - hz + 1.4f);
                Colliders.Add(new Rect2(x + hx - 2.9f, z + hz - 2.3f, x + hx - 1.1f, z + hz - .5f));
                Colliders.Add(new Rect2(x + hx - 2.9f, z - hz + .5f, x + hx - 1.1f, z - hz + 2.3f));
            }
            else
            {
                // house: rug, bed, table with stools, fireplace, bookshelf, barrels
                float s = door == 'W' ? 1 : -1;
                int pc = new[] { 0x8a2a2a, 0x2a5a7a, 0x4a7a3a }[furn % 3];
                Box(g, hx * 1.2f, .05f, hz * 1.1f, pc, x - s * .6f, fy + .03f, z + .5f);
                float bx0 = x + s * (hx - 2.7f), bz0 = z - hz + 2.5f;
                Box(g, 3.6f, .9f, 2.6f, 0x5a3a1a, bx0, fy + .45f, bz0);
                Box(g, 3.3f, .4f, 2.3f, 0xe8e0d0, bx0, fy + 1.05f, bz0);
                Box(g, 2.2f, .2f, 2.4f, pc, bx0 - s * .6f, fy + 1.3f, bz0);
                Colliders.Add(new Rect2(bx0 - 1.9f, bz0 - 1.4f, bx0 + 1.9f, bz0 + 1.4f));
                float tx = x - s * 1.4f, tz = z + 1.6f;
                Box(g, 3, .18f, 2, 0x7a5a38, tx, fy + 1.4f, tz);
                foreach (var l in new[] { new Vector2(-1.2f, -.7f), new Vector2(1.2f, -.7f), new Vector2(-1.2f, .7f), new Vector2(1.2f, .7f) })
                    Box(g, .25f, 1.4f, .25f, 0x4a3018, tx + l.x, fy + .7f, tz + l.y);
                Glow(g, .5f, .4f, .5f, 0xffd27a, tx, fy + 1.7f, tz);
                Colliders.Add(new Rect2(tx - 1.6f, tz - 1.1f, tx + 1.6f, tz + 1.1f));
                float fx = x + s * (hx - 1.1f), fz = z + 1.2f;
                Box(g, 1.7f, 3.8f, 3.8f, 0x77726a, fx, fy + 1.9f, fz);
                Glow(g, .3f, 1.1f, 2, 0xff7a2a, fx - s * .9f, fy + .9f, fz);
                Colliders.Add(new Rect2(fx - 1, fz - 2, fx + 1, fz + 2));
                float kx = x - s * 1.2f;
                Box(g, 4.8f, 3.4f, .8f, 0x4a3018, kx, fy + 1.7f, z - hz + .7f);
                for (int r = 0; r < 2; r++)
                    for (int i = 0; i < 9; i++)
                        Box(g, .38f, .9f, .5f, new[] { 0x8a2a2a, 0x2a5a7a, 0x4a7a3a, 0xd8c070, 0x6a3a8a }[(i + r) % 5], kx - 2 + i * .5f, fy + 1 + r * 1.3f, z - hz + .85f);
                Colliders.Add(new Rect2(kx - 2.5f, z - hz + .3f, kx + 2.5f, z - hz + 1.3f));
                foreach (float bx in new[] { x + s * (hx - 1.3f), x + s * (hx - 2.8f) })
                {
                    Parts.Lit(g, MeshKit.Cylinder(.6f, .6f, 1.3f, 14), 0x5a3818, new Vector3(bx, fy + .65f, z + hz - 1.3f));
                    Colliders.Add(new Rect2(bx - .7f, z + hz - 2f, bx + .7f, z + hz - .6f));
                }
            }
        }

        /// <summary>Cave roof that follows the mountain, glowing lava pools, torches, the crater, and the hole.</summary>
        void BuildCave(Transform g)
        {
            var b = new MeshBuilder();
            const float STEP = 1.5f, x0 = -24, z0 = -172;
            // The roof is the outside surface over the carved tunnel/arena, so it follows the island
            // mesh's own coarse grid (uncarved), a little below it: it then never pokes out through
            // the ground mesh beside the hole, even on the steep ash cone.
            float RoofY(float x, float z)
            {
                const float S = 330, cz = -95; const int SG = 120;
                float fx = (x + S / 2) / S * SG, fz = (z - cz + S / 2) / S * SG;
                int gi = Mathf.FloorToInt(fx), gj = Mathf.FloorToInt(fz);
                float u = fx - gi, v = fz - gj;
                float P(int ii, int jj)
                {
                    float px = -S / 2 + S * ii / SG, pz = cz - S / 2 + S * jj / SG;
                    return IslandTerrain.Hc(px, pz, true) - IslandTerrain.DropAt(px, pz);
                }
                float pa = P(gi, gj), pb = P(gi + 1, gj), pc = P(gi + 1, gj + 1), pd = P(gi, gj + 1);
                return u >= v ? pa + u * (pb - pa) + v * (pc - pb) : pa + v * (pd - pa) + u * (pc - pd);
            }
            Vector3 Pt(float x, float z) => new Vector3(x, RoofY(x, z) - .12f, z);
            for (int i = 0; i < 32; i++)
                for (int j = 0; j < 44; j++)
                {
                    float xa = x0 + i * STEP, xb = xa + STEP, za = z0 + j * STEP, zb = za + STEP;
                    if (Mathf.Max(Mathf.Max(IslandTerrain.CdCave(xa, za), IslandTerrain.CdCave(xb, za)), Mathf.Max(IslandTerrain.CdCave(xa, zb), IslandTerrain.CdCave(xb, zb))) > 3.2f) continue;
                    Vector3 a = Pt(xa, za), bb = Pt(xb, za), c = Pt(xb, zb), d = Pt(xa, zb);
                    // same look as the ground around it: ash on the cone, rim rock elsewhere
                    float dv = Mathf.Sqrt((xa + STEP / 2) * (xa + STEP / 2) + (za + STEP / 2 - IslandTerrain.CONE_Z) * (za + STEP / 2 - IslandTerrain.CONE_Z));
                    var col = PG.Hex(dv < 8 ? 0xd2531a : dv < 34 ? 0x6a6460 : 0x5a4e44).linear;
                    var uv = new Vector2(dv < 34 ? IslandTerrain.L_ASH : IslandTerrain.L_ROCK, 0);
                    b.Tri(a, d, bb, Vector3.down, col, col, col, uv, uv, uv);
                    b.Tri(bb, d, c, Vector3.down, col, col, col, uv, uv, uv);
                }
            if (b.V.Count > 0)
            {
                var m = new Material(IslandGround.Get());
                m.SetFloat("_Cull", 0);
                Parts.Add(g, b.ToMesh("CaveRoof"), m, Vector3.zero, default, "CaveRoof");
            }
            float F = IslandTerrain.FLOORY;
            foreach (var a in new[] { new Vector2(-8, -146), new Vector2(8, -146) })
                Parts.Glow(g, MeshKit.Cylinder(3.2f, 3.2f, .06f, 14), 0xff5a14, new Vector3(a.x, F - IslandTerrain.DropAt(a.x, a.y) + .08f, a.y));
            foreach (float sx in new[] { -4.5f, 4.5f })
                foreach (float sz in new[] { -114f, -122f })
                {
                    Box(g, .3f, 1.6f, .3f, 0x3a2410, sx, F - IslandTerrain.DropAt(sx, sz) + 1, sz);
                    Parts.Glow(g, MeshKit.Sphere(.35f, 10, 8), 0xffa040, new Vector3(sx, F - IslandTerrain.DropAt(sx, sz) + 2, sz));
                }
            Parts.Glow(g, MeshKit.Cylinder(9, 9, .1f, 16), 0xff5a10, new Vector3(0, HC(0, IslandTerrain.CONE_Z) + .4f, IslandTerrain.CONE_Z));
            float hy = F - IslandTerrain.DropAt(Hole.x, Hole.y);
            Parts.Glow(g, MeshKit.Cylinder(2.7f, 2.7f, .04f, 28), 0x050203, new Vector3(Hole.x, hy + .07f, Hole.y));
            Parts.Glow(g, MeshKit.Cylinder(2.6f, 2.6f, .02f, 28), 0xff4a14, new Vector3(Hole.x, hy + .05f, Hole.y));
            Parts.Lit(g, MeshKit.Cylinder(3.3f, 3.4f, .5f, 22), 0x3a3338, new Vector3(Hole.x, hy - .1f, Hole.y));
        }

        /// <summary>Stealth cover: low cover hides a crouching player, tall cover hides everyone; grass hides you when crouched.</summary>
        void BuildCover(Transform g)
        {
            void Crate(float x, float z, bool stack)
            {
                const float s = 1.7f;
                float y = HC(x, z);
                int n = stack ? 2 : 1;
                for (int i = 0; i < n; i++)
                {
                    if (assets != null && assets.crateModel != null)
                        FitBox(assets.crateModel, g, new Vector3(x + (i > 0 ? .1f : 0), y + i * s * .92f, z), i > 0 ? 17 : 0, new Vector3(s, s * .92f, s), false);
                    else
                    {
                        Box(g, s, s * .92f, s, i > 0 ? 0x6e4f2c : 0x7a5a32, x + (i > 0 ? .1f : 0), y + s * .46f + i * s * .92f, z, i > 0 ? .3f : 0);
                        Box(g, s + .05f, .14f, s + .05f, 0x3a2814, x, y + s * .46f + i * s * .92f, z);
                    }
                }
                Colliders.Add(new Rect2(x - s / 2, z - s / 2, x + s / 2, z + s / 2));
                Covers.Add(new Rect2(x - s / 2, z - s / 2, x + s / 2, z + s / 2, n * s * .92f));
            }
            void Barrel(float x, float z)
            {
                float y = HC(x, z);
                if (assets != null && assets.barrelModel != null) FitBox(assets.barrelModel, g, new Vector3(x, y, z), 0, new Vector3(1.4f, 1.5f, 1.4f), false);
                else Parts.Lit(g, MeshKit.Cylinder(.7f, .7f, 1.5f, 14), 0x5a3818, new Vector3(x, y + .75f, z));
                Colliders.Add(new Rect2(x - .75f, z - .75f, x + .75f, z + .75f));
                Covers.Add(new Rect2(x - .75f, z - .75f, x + .75f, z + .75f, 1.5f));
            }
            void Boulder(float x, float z, float r)
            {
                float y = HC(x, z);
                if (assets != null && assets.rocks != null && assets.rocks.Length > 0)
                    FitBox(assets.rocks[Mathf.Abs((int)(x * 7 + z * 3)) % assets.rocks.Length], g, new Vector3(x, y - r * .25f, z), (x * 40) % 360, new Vector3(r * 2.1f, r * 1.9f, r * 2.1f), false);
                else
                {
                    var m = Parts.Lit(g, MeshKit.Rock(r), 0x6b6a70, new Vector3(x, y + r * .55f, z));
                    m.transform.localScale = new Vector3(1, .9f, 1);
                }
                float q = r * .85f;
                Colliders.Add(new Rect2(x - q, z - q, x + q, z + q));
                Covers.Add(new Rect2(x - q, z - q, x + q, z + q, r * 1.7f));
            }
            void LowWall(float x, float z, float w, float d)
            {
                float y = HC(x, z);
                Box(g, w, 1.3f, d, 0x8a8478, x, y + .65f, z);
                Box(g, w + .1f, .18f, d + .1f, 0x6a655c, x, y + 1.35f, z);
                Colliders.Add(new Rect2(x - w / 2, z - d / 2, x + w / 2, z + d / 2));
                Covers.Add(new Rect2(x - w / 2, z - d / 2, x + w / 2, z + d / 2, 1.4f));
            }
            var grass = new MeshBuilder();
            var gc = PG.Hex(0x3f8f3a).linear;
            void Grass(float x1, float z1, float x2, float z2)
            {
                Hides.Add(new Rect2(x1, z1, x2, z2));
                int n = Mathf.FloorToInt((x2 - x1) * (z2 - z1) * .8f);
                var cone = MeshKit.Cone(.16f, 1.7f, 5);
                for (int i = 0; i < n; i++)
                {
                    float x = x1 + Random.value * (x2 - x1), z = z1 + Random.value * (z2 - z1);
                    var m = Matrix4x4.TRS(new Vector3(x, HC(x, z), z), Quaternion.Euler((Random.value - .5f) * 17, Random.value * 360, (Random.value - .5f) * 17),
                                          new Vector3(1, .8f + Random.value * .6f, 1)) * Matrix4x4.Translate(new Vector3(0, .85f, 0));
                    AddMesh(grass, cone, m, gc);
                }
            }
            System.Func<float, float> P = IslandTerrain.PathX;
            Boulder(P(-30) + 4.8f, -30, 2.2f); Grass(P(-48) - 9, -52, P(-48) - 4, -46); Boulder(P(-58) - 4.6f, -58, 1.9f);
            Crate(P(-66) - 3.8f, -66, true); Barrel(P(-66) - 5.4f, -65); Grass(P(-66) + 3, -69, P(-66) + 8, -63); LowWall(P(-72) + 3, -72, 5, .8f);
            Crate(-3.7f, -76, false); Crate(3.7f, -79, true);
            Boulder(3.9f, -87, 2); LowWall(-3.9f, -91, .8f, 5);
            Crate(-3.8f, -95, false); Barrel(3.9f, -96);
            Boulder(-3.9f, -103, 2.1f); Crate(3.8f, -107, true);
            LowWall(3.9f, -112, .8f, 4.5f); Grass(-5.6f, -111, -2, -105);
            Crate(-4, -118, false); Boulder(4, -121, 1.8f);
            Boulder(-9.5f, -139, 2.4f); Boulder(9.5f, -136, 2.3f); Crate(-8.6f, -150, true); Crate(8.6f, -149, false); LowWall(-3, -146.5f, 4, .8f); LowWall(4.5f, -142, .8f, 4);
            if (grass.V.Count > 0) Parts.Add(g, grass.ToMesh("Grass"), PGMat.Lit(Color.white), Vector3.zero, default, "Grass");
        }

        // ================================================================ townsfolk

        void Update()
        {
            if (PirateState.I == null || PirateState.I.Mode != GameMode.Land || LandPlayer.I == null) return;
            var p = LandPlayer.I.LocalPos;
            float dt = Time.deltaTime;
            foreach (var n in Cinder ? Npcs : (IEnumerable<Npc>)new[] { Merchant })
            {
                if (n.t == null || !n.t.gameObject.activeInHierarchy) continue;
                bool talking = LandPlayer.I.Talking == n;
                float speed = 0;
                if (n.wander > 0 && !talking)
                {
                    n.ph += dt * .5f;
                    float x = n.home.x + Mathf.Cos(n.ph) * n.wander, z = n.home.y + Mathf.Sin(n.ph) * n.wander;
                    var prev = n.t.localPosition;
                    n.t.localPosition = new Vector3(x, GY(x, z), z);
                    var mv = n.t.localPosition - prev; mv.y = 0;
                    if (mv.sqrMagnitude > 1e-6f) n.t.localRotation = Quaternion.LookRotation(mv);
                    speed = 1.6f;
                }
                if (talking)
                {
                    var to = p - n.t.localPosition; to.y = 0;
                    if (to.sqrMagnitude > .01f) n.t.localRotation = Quaternion.Slerp(n.t.localRotation, Quaternion.LookRotation(to), dt * 6);
                }
                CombatKit.SetAnimSpeed(n.anim, speed);
            }
            // inside a building: show its interior (no roof) and hide the house model; outside: the model
            var bIn = BuildingAt(p.x, p.z);
            foreach (var b in Buildings)
            {
                bool inside = b == bIn;
                if (b.roof.activeSelf == inside) b.roof.SetActive(!inside);
                if (b.model == null) continue;
                if (b.model.activeSelf == inside) b.model.SetActive(!inside);
                if (b.shell.activeSelf != inside) b.shell.SetActive(inside);
            }
        }

        /// <summary>The closest townsperson within 4.5 m, if any.</summary>
        public Npc NearestNpc(Vector3 p)
        {
            Npc best = null;
            float bd = 4.5f;
            var list = Cinder ? Npcs : (Island != null && Island.friendly ? new List<Npc> { Merchant } : new List<Npc>());
            foreach (var n in list)
            {
                var d = n.t.localPosition - p; d.y = 0;
                if (d.magnitude < bd) { bd = d.magnitude; best = n; }
            }
            return best;
        }
    }
}
