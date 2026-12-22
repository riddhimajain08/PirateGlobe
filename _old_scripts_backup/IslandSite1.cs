using UnityEngine;

public class IslandSite : MonoBehaviour
{
    public int IslandId { get; private set; }
    public string IslandName { get; private set; }
    public Vector3 SurfaceNormal { get; private set; }
    public GlobeWorld World { get; private set; }

    [Header("Visuals")]
    public Renderer CaptureFlag;
    public Color UncapturedColor = new Color(.75f, .12f, .1f);
    public Color CapturedColor = new Color(.12f, .35f, .85f);

    public void Initialize(int id, string islandName, Vector3 normal, GlobeWorld world)
    {
        IslandId = id;
        IslandName = islandName;
        SurfaceNormal = normal.normalized;
        World = world;
        name = islandName;
        SetCaptured(PirateGlobeGameManager.Instance != null &&
                    PirateGlobeGameManager.Instance.IsCaptured(id));
    }

    public void SetCaptured(bool captured)
    {
        if (CaptureFlag != null) CaptureFlag.material.color = captured ? CapturedColor : UncapturedColor;
    }
}
