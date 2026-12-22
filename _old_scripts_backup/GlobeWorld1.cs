using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds a spherical sea world and places island sites on its surface.
/// The original browser prototype used a custom Three.js shader; this Unity
/// version uses a generated sphere mesh and configurable Unity materials.
/// </summary>
public class GlobeWorld : MonoBehaviour
{
    [Header("Planet")]
    public float Radius = 60f;
    [Range(4, 64)] public int LongitudeSegments = 48;
    [Range(2, 32)] public int LatitudeSegments = 24;
    public Material OceanMaterial;
    public Transform WorldRoot;

    [Header("Islands")]
    [Range(1, 30)] public int IslandCount = 30;
    public GameObject IslandPrefab;
    public float MinimumIslandAngle = 20f;
    public int RandomSeed = 11;

    public readonly List<IslandSite> Islands = new List<IslandSite>();
    System.Random random;

    void Start()
    {
        if (WorldRoot == null) WorldRoot = transform;
        random = new System.Random(RandomSeed);
        BuildOcean();
        GenerateIslands();
    }

    void BuildOcean()
    {
        var ocean = new GameObject("Procedural Ocean");
        ocean.transform.SetParent(WorldRoot, false);
        var filter = ocean.AddComponent<MeshFilter>();
        var renderer = ocean.AddComponent<MeshRenderer>();
        filter.sharedMesh = CreateSphere(Radius, LongitudeSegments, LatitudeSegments);
        Shader waterShader = Shader.Find("Universal Render Pipeline/Lit");
        if (waterShader == null) waterShader = Shader.Find("Standard");
        Material runtimeWater = OceanMaterial != null
            ? new Material(OceanMaterial)
            : new Material(waterShader);
        if (runtimeWater.HasProperty("_BaseColor"))
            runtimeWater.SetColor("_BaseColor", new Color(0.0f, 0.17f, 0.30f, 1f));
        if (runtimeWater.HasProperty("_Color"))
            runtimeWater.SetColor("_Color", new Color(0.0f, 0.17f, 0.30f, 1f));
        renderer.sharedMaterial = runtimeWater;
        // The generated sphere itself is the ocean surface; keep it just outside the planet.
        filter.sharedMesh = CreateSphere(Radius + 0.35f, LongitudeSegments, LatitudeSegments);
        var oceanCollider = ocean.AddComponent<SphereCollider>();
        oceanCollider.radius = Radius + 0.35f;
        oceanCollider.enabled = false;
    }

    Mesh CreateSphere(float radius, int lon, int lat)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int y = 0; y <= lat; y++)
        {
            float v = y / (float)lat;
            float phi = v * Mathf.PI;
            for (int x = 0; x <= lon; x++)
            {
                float u = x / (float)lon;
                float theta = u * Mathf.PI * 2;
                vertices.Add(new Vector3(
                    -radius * Mathf.Cos(theta) * Mathf.Sin(phi),
                    radius * Mathf.Cos(phi),
                    radius * Mathf.Sin(theta) * Mathf.Sin(phi)));
            }
        }
        for (int y = 0; y < lat; y++)
        for (int x = 0; x < lon; x++)
        {
            int a = y * (lon + 1) + x;
            int b = a + lon + 1;
            triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
            triangles.Add(b); triangles.Add(b + 1); triangles.Add(a + 1);
        }
        var mesh = new Mesh { name = "Procedural Globe" };
        mesh.indexFormat = vertices.Count > 65535
            ? UnityEngine.Rendering.IndexFormat.UInt32
            : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    void GenerateIslands()
    {
        Islands.Clear();
        var directions = new List<Vector3>();
        int attempts = 0;
        while (directions.Count < IslandCount && attempts++ < IslandCount * 1000)
        {
            Vector3 direction = RandomUnitVector();
            if (direction.z > .9f) continue; // leave the starting region open
            bool valid = true;
            foreach (var existing in directions)
                if (Vector3.Angle(existing, direction) < MinimumIslandAngle)
                { valid = false; break; }
            if (valid) directions.Add(direction);
        }

        string[] prefixes = { "Tor", "Mar", "Kai", "Sol", "Ven", "Dru", "Lum", "Bel", "Ash", "Nor" };
        string[] suffixes = { "a", "en", "ia", "os", "ur", "ay" };
        for (int i = 0; i < directions.Count; i++)
        {
            Vector3 normal = directions[i];
            Vector3 position = normal * (Radius + .15f);
            GameObject instance = IslandPrefab != null
                ? Instantiate(IslandPrefab, position, Quaternion.FromToRotation(Vector3.up, normal), WorldRoot)
                : CreateFallbackIsland(position, normal);
            instance.name = "Island_" + i;
            var site = instance.GetComponent<IslandSite>();
            if (site == null) site = instance.AddComponent<IslandSite>();
            site.Initialize(i, prefixes[random.Next(prefixes.Length)] + suffixes[random.Next(suffixes.Length)], normal, this);
            Islands.Add(site);
        }
    }

    GameObject CreateFallbackIsland(Vector3 position, Vector3 normal)
    {
        var root = new GameObject("Island");
        root.transform.SetParent(WorldRoot, true);
        root.transform.position = position;
        root.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
        var baseObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        baseObj.name = "Coral Sand Shore";
        baseObj.transform.SetParent(root.transform, false);
        baseObj.transform.localPosition = Vector3.up * .5f;
        baseObj.transform.localScale = new Vector3(17f, 1.4f, 17f);
        baseObj.GetComponent<Renderer>().material.color = new Color(.82f, .72f, .52f);
        var hill = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        hill.name = "Green Island Hill";
        hill.transform.SetParent(root.transform, false);
        hill.transform.localPosition = Vector3.up * 4f;
        hill.transform.localScale = new Vector3(8f, 4f, 8f);
        hill.GetComponent<Renderer>().material.color = new Color(.16f, .48f, .28f);
        return root;
    }

    Vector3 RandomUnitVector()
    {
        float y = (float)(random.NextDouble() * 2 - 1);
        float angle = (float)(random.NextDouble() * Mathf.PI * 2);
        float r = Mathf.Sqrt(1 - y * y);
        return new Vector3(r * Mathf.Cos(angle), y, r * Mathf.Sin(angle)).normalized;
    }

    public IslandSite FindNearest(Vector3 direction, float maxDistance)
    {
        IslandSite best = null;
        float bestDistance = maxDistance;
        foreach (var island in Islands)
        {
            float distance = Vector3.Angle(direction.normalized, island.SurfaceNormal) * Mathf.Deg2Rad * Radius;
            if (distance < bestDistance) { bestDistance = distance; best = island; }
        }
        return best;
    }
}
