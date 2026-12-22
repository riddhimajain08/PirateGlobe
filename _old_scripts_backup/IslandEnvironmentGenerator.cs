using UnityEngine;

/// <summary>
/// Optional island dressing: palm-like trees and Yevon-inspired stone relics.
/// Place this on an island scene object and call Generate(seed).
/// </summary>
public class IslandEnvironmentGenerator : MonoBehaviour
{
    public int PalmCount = 14;
    public int RuinCount = 4;
    public float Radius = 30f;
    public Material TrunkMaterial;
    public Material LeafMaterial;
    public Material StoneMaterial;
    public Material RuneMaterial;

    public void Generate(int seed)
    {
        Random.InitState(seed);
        for (int i = 0; i < PalmCount; i++) CreatePalm(Random.insideUnitCircle.normalized * Random.Range(7f, Radius));
        for (int i = 0; i < RuinCount; i++) CreateRuin(Random.insideUnitCircle.normalized * Random.Range(12f, 27f));
    }

    void CreatePalm(Vector2 point)
    {
        var root = new GameObject("Spiran Palm");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(point.x, 0, point.y);
        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.name = "Palm Trunk"; trunk.transform.SetParent(root.transform, false);
        trunk.transform.localPosition = Vector3.up * 2.25f;
        trunk.transform.localScale = new Vector3(.35f, 2.25f, .35f);
        if (TrunkMaterial != null) trunk.GetComponent<Renderer>().sharedMaterial = TrunkMaterial;
        for (int f = 0; f < 5; f++)
        {
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "Palm Frond"; leaf.transform.SetParent(root.transform, false);
            leaf.transform.localPosition = new Vector3(Mathf.Cos(f * 1.25f) * 1.1f, 4.5f, Mathf.Sin(f * 1.25f) * 1.1f);
            leaf.transform.localRotation = Quaternion.Euler(0, f * 72f, 20);
            leaf.transform.localScale = new Vector3(2.4f, .1f, .8f);
            if (LeafMaterial != null) leaf.GetComponent<Renderer>().sharedMaterial = LeafMaterial;
        }
    }

    void CreateRuin(Vector2 point)
    {
        var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pillar.name = "Yevon Relic Pillar";
        pillar.transform.SetParent(transform, false);
        pillar.transform.localPosition = new Vector3(point.x, 2.5f, point.y);
        pillar.transform.localScale = new Vector3(1.4f, 5f, 1.4f);
        if (StoneMaterial != null) pillar.GetComponent<Renderer>().sharedMaterial = StoneMaterial;
        var rune = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rune.name = "Glowing Rune";
        rune.transform.SetParent(pillar.transform, false);
        rune.transform.localPosition = new Vector3(0, .35f, 0);
        rune.transform.localScale = new Vector3(1.2f, .08f, 1.2f);
        if (RuneMaterial != null) rune.GetComponent<Renderer>().sharedMaterial = RuneMaterial;
    }
}
