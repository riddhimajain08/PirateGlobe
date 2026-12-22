using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGlobe
{
    /// <summary>
    /// Collects triangles for a flat-shaded (low-poly) mesh. Every triangle gets its own
    /// vertices, so normals come out faceted like the prototype's flatShading.
    /// Each triangle takes an "outward" hint and is flipped if needed, so faces always
    /// point the right way.
    /// </summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<Color> C = new List<Color>();
        public readonly List<int> T = new List<int>();

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward,
                        Color ca, Color cb, Color cc,
                        Vector2 ua = default, Vector2 ub = default, Vector2 uc = default)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
            {
                (b, c) = (c, b);
                (cb, cc) = (cc, cb);
                (ub, uc) = (uc, ub);
            }
            int i = V.Count;
            V.Add(a); V.Add(b); V.Add(c);
            C.Add(ca); C.Add(cb); C.Add(cc);
            UV.Add(ua); UV.Add(ub); UV.Add(uc);
            T.Add(i); T.Add(i + 1); T.Add(i + 2);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward) =>
            Tri(a, b, c, outward, Color.white, Color.white, Color.white);

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(a, b, c, outward);
            Tri(a, c, d, outward);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V);
            m.SetUVs(0, UV);
            m.SetColors(C);
            m.SetTriangles(T, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Low-poly shapes matching the three.js geometries the prototype used.</summary>
    public static class MeshKit
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = make();
            cache[key] = m;
            return m;
        }

        /// <summary>Like THREE.CylinderGeometry: centred, along Y. rt = 0 makes a cone.</summary>
        public static Mesh Cylinder(float rt, float rb, float h, int seg) =>
            Cached($"cyl{rt}_{rb}_{h}_{seg}", () =>
            {
                var b = new MeshBuilder();
                float y0 = -h / 2f, y1 = h / 2f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    var b0 = new Vector3(Mathf.Cos(a0) * rb, y0, Mathf.Sin(a0) * rb);
                    var b1 = new Vector3(Mathf.Cos(a1) * rb, y0, Mathf.Sin(a1) * rb);
                    var t0 = new Vector3(Mathf.Cos(a0) * rt, y1, Mathf.Sin(a0) * rt);
                    var t1 = new Vector3(Mathf.Cos(a1) * rt, y1, Mathf.Sin(a1) * rt);
                    var mid = (b0 + b1 + t0 + t1) * .25f;
                    var outw = new Vector3(mid.x, 0f, mid.z);
                    if (rt > 0f) b.Quad(b0, b1, t1, t0, outw);
                    else b.Tri(b0, b1, new Vector3(0f, y1, 0f), outw);
                    if (rb > 0f) b.Tri(new Vector3(0f, y0, 0f), b0, b1, Vector3.down);
                    if (rt > 0f) b.Tri(new Vector3(0f, y1, 0f), t0, t1, Vector3.up);
                }
                return b.ToMesh("Cylinder");
            });

        /// <summary>Like THREE.ConeGeometry: centred, point up.</summary>
        public static Mesh Cone(float r, float h, int seg) => Cylinder(0f, r, h, seg);

        public static Mesh Box(float w, float h, float d) =>
            Cached($"box{w}_{h}_{d}", () =>
            {
                var b = new MeshBuilder();
                float x = w / 2f, y = h / 2f, z = d / 2f;
                b.Quad(new Vector3(x, -y, -z), new Vector3(x, y, -z), new Vector3(x, y, z), new Vector3(x, -y, z), Vector3.right);
                b.Quad(new Vector3(-x, -y, -z), new Vector3(-x, y, -z), new Vector3(-x, y, z), new Vector3(-x, -y, z), Vector3.left);
                b.Quad(new Vector3(-x, y, -z), new Vector3(x, y, -z), new Vector3(x, y, z), new Vector3(-x, y, z), Vector3.up);
                b.Quad(new Vector3(-x, -y, -z), new Vector3(x, -y, -z), new Vector3(x, -y, z), new Vector3(-x, -y, z), Vector3.down);
                b.Quad(new Vector3(-x, -y, z), new Vector3(x, -y, z), new Vector3(x, y, z), new Vector3(-x, y, z), Vector3.forward);
                b.Quad(new Vector3(-x, -y, -z), new Vector3(x, -y, -z), new Vector3(x, y, -z), new Vector3(-x, y, -z), Vector3.back);
                return b.ToMesh("Box");
            });

        /// <summary>Faceted UV sphere, centred.</summary>
        public static Mesh Sphere(float r, int ws, int hs) =>
            Cached($"sph{r}_{ws}_{hs}", () =>
            {
                var b = new MeshBuilder();
                Vector3 P(int ii, int jj)
                {
                    float th = jj * Mathf.PI / hs, ph = ii * Mathf.PI * 2f / ws;
                    return new Vector3(Mathf.Cos(ph) * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(ph) * Mathf.Sin(th)) * r;
                }
                for (int j = 0; j < hs; j++)
                    for (int i = 0; i < ws; i++)
                    {
                        var a = P(i, j); var bb = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1);
                        var mid = (a + bb + c + d) * .25f;
                        if (j > 0) b.Tri(a, bb, c, mid);
                        if (j < hs - 1) b.Tri(a, c, d, mid);
                    }
                return b.ToMesh("Sphere");
            });

        /// <summary>Smooth sphere with shared vertices (ocean and sky dome).</summary>
        public static Mesh SmoothSphere(float r, int ws, int hs)
        {
            var verts = new List<Vector3>();
            for (int j = 0; j <= hs; j++)
                for (int i = 0; i <= ws; i++)
                {
                    float th = j * Mathf.PI / hs, ph = i * Mathf.PI * 2f / ws;
                    verts.Add(new Vector3(Mathf.Cos(ph) * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(ph) * Mathf.Sin(th)) * r);
                }
            var tris = new List<int>();
            void AddTri(int a, int b, int c)
            {
                Vector3 A = verts[a], B = verts[b], Cc = verts[c];
                if (Vector3.Dot(Vector3.Cross(B - A, Cc - A), A + B + Cc) < 0f) (b, c) = (c, b);
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            for (int j = 0; j < hs; j++)
                for (int i = 0; i < ws; i++)
                {
                    int a = j * (ws + 1) + i, b = a + 1, c = a + ws + 2, d = a + ws + 1;
                    if (j > 0) AddTri(a, b, c);
                    if (j < hs - 1) AddTri(a, c, d);
                }
            var m = new Mesh { name = "SmoothSphere" };
            if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Flat ring in the XY plane facing +Z (like THREE.RingGeometry). Use a double-sided material.</summary>
        public static Mesh Ring(float inner, float outer, int seg) =>
            Cached($"ring{inner}_{outer}_{seg}", () =>
            {
                var b = new MeshBuilder();
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0);
                    var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0);
                    b.Quad(d0 * inner, d1 * inner, d1 * outer, d0 * outer, Vector3.forward);
                }
                return b.ToMesh("Ring");
            });

        /// <summary>Part of a flat ring (a sword-slash arc), in the XY plane, from angle 0 to "angle".</summary>
        public static Mesh Arc(float radius, float width, float angle, int seg) =>
            Cached($"arc{radius}_{width}_{angle}_{seg}", () =>
            {
                var b = new MeshBuilder();
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * angle / seg, a1 = (i + 1) * angle / seg;
                    var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0);
                    var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0);
                    float w0 = width * (1f - (float)i / seg), w1 = width * (1f - (float)(i + 1) / seg);
                    b.Quad(d0 * (radius - w0), d1 * (radius - w1), d1 * (radius + w1), d0 * (radius + w0), Vector3.forward);
                }
                return b.ToMesh("Arc");
            });

        /// <summary>Low-poly rock (stands in for THREE.DodecahedronGeometry).</summary>
        public static Mesh Rock(float r) =>
            Cached($"rock{r}", () =>
            {
                float t = (1f + Mathf.Sqrt(5f)) / 2f;
                var p = new[]
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
                };
                for (int i = 0; i < p.Length; i++) p[i] = p[i].normalized * r;
                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
                };
                var b = new MeshBuilder();
                for (int i = 0; i < f.Length; i += 3)
                    b.Tri(p[f[i]], p[f[i + 1]], p[f[i + 2]], p[f[i]] + p[f[i + 1]] + p[f[i + 2]]);
                return b.ToMesh("Rock");
            });
    }

    /// <summary>Helpers to drop a coloured mesh part into a hierarchy.</summary>
    public static class Parts
    {
        public static GameObject Add(Transform parent, Mesh mesh, Material mat, Vector3 pos,
                                     Vector3 eulerRadians = default, string name = "Part")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(eulerRadians * Mathf.Rad2Deg);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        public static GameObject Lit(Transform parent, Mesh mesh, int hex, Vector3 pos, Vector3 eulerRadians = default) =>
            Add(parent, mesh, PGMat.Lit(PG.Hex(hex)), pos, eulerRadians);

        public static GameObject Glow(Transform parent, Mesh mesh, int hex, Vector3 pos, Vector3 eulerRadians = default) =>
            Add(parent, mesh, PGMat.Unlit(PG.Hex(hex)), pos, eulerRadians);

        public static Transform Group(Transform parent, string name, Vector3 pos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }
    }
}
