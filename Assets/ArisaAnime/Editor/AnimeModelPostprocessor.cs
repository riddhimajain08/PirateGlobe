using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Adds what the shader "Anime/Character Toon" needs to every model whose file name ends in "_Anime":
/// smooth normals for the outline, and the direction of the face (stored in the mesh, so it follows the head by itself).
/// </summary>
public class AnimeModelPostprocessor : AssetPostprocessor
{
    const string HeadBone = "J_Bip_C_Head";
    public override uint GetVersion() => 3;
    void OnPostprocessModel(GameObject root)
    {
        if (!System.IO.Path.GetFileNameWithoutExtension(assetPath).EndsWith("_Anime")) return;
        foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Prepare(r.sharedMesh, r.transform, root.transform);
        foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) Prepare(f.sharedMesh, f.transform, root.transform);
    }
    static void Prepare(Mesh m, Transform t, Transform root)
    {
        var v = m.vertices; var n = m.normals; var c = m.colors; if (n.Length != v.Length) { m.RecalculateNormals(); n = m.normals; }
        // smooth normal: all corners at one place share one direction, weighted by their angle
        var sum = new Dictionary<Vector3, Vector3>(v.Length);
        for (int s = 0; s < m.subMeshCount; s++)
        {
            var tri = m.GetTriangles(s);
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector3 a = v[tri[i]], b = v[tri[i + 1]], d = v[tri[i + 2]], fn = Vector3.Cross(b - a, d - a).normalized;
                Add(sum, a, fn * Vector3.Angle(b - a, d - a)); Add(sum, b, fn * Vector3.Angle(a - b, d - b)); Add(sum, d, fn * Vector3.Angle(a - d, b - d));
            }
        }
        Vector3 F = t.InverseTransformDirection(root.forward), U = t.InverseTransformDirection(root.up), R = t.InverseTransformDirection(root.right);
        var tan = new Vector4[v.Length]; var real = new List<Vector3>(v.Length); bool face = false;
        for (int i = 0; i < v.Length; i++)
        {
            var sm = sum.TryGetValue(v[i], out var q) && q.sqrMagnitude > 1e-9f ? q.normalized : n[i];
            if (Vector3.Dot(sm, n[i]) < 0) sm = n[i];
            if (c.Length > 0 && c[i].b > .5f)
            {
                face = true; real.Add(new Vector3(Vector3.Dot(n[i], R), Vector3.Dot(n[i], U), Vector3.Dot(n[i], F)));
                n[i] = F; tan[i] = new Vector4(R.x, R.y, R.z, 1);
            }
            else { real.Add(Vector3.zero); tan[i] = new Vector4(sm.x, sm.y, sm.z, 1); }
        }
        m.normals = n; m.tangents = tan; if (face) m.SetUVs(3, real);
    }
    static void Add(Dictionary<Vector3, Vector3> d, Vector3 k, Vector3 a) { d.TryGetValue(k, out var q); d[k] = q + a; }
}
