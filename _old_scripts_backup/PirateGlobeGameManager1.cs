using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central state for the sea/island gameplay loop.
/// Add this to an empty GameObject named GameManager.
/// </summary>
public class PirateGlobeGameManager : MonoBehaviour
{
    public static PirateGlobeGameManager Instance { get; private set; }

    public enum GameMode { Sea, Island }
    [Header("State")]
    public GameMode Mode = GameMode.Sea;
    public int Hull = 5;
    public int Gold = 0;
    [Range(0, 10)] public float Infamy = 0;
    [Range(0, 5)] public int Wanted = 0;
    public int Cannonballs = 6;
    public int CapturedIslands => captured.Count;
    public IReadOnlyCollection<int> Captured => captured;

    [Header("References")]
    public ShipController Ship;
    public GlobeWorld Globe;
    public IslandExplorer Explorer;
    public PirateHUD HUD;

    readonly HashSet<int> captured = new HashSet<int>();
    float wantedHiddenTimer;
    const float WantedClearDelay = 30f;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Update()
    {
        Infamy = Mathf.Max(0, Infamy - Time.deltaTime / 60f);
        if (Wanted > 0)
        {
            wantedHiddenTimer += Time.deltaTime;
            if (wantedHiddenTimer >= WantedClearDelay)
            {
                Wanted = 0;
                wantedHiddenTimer = 0;
                MarineAI.DisengageAll();
                HUD?.ShowToast("You lost the marines. Wanted cleared.");
            }
        }
    }

    public bool IsCaptured(int islandId) => captured.Contains(islandId);

    public void CaptureIsland(int islandId)
    {
        if (!captured.Add(islandId)) return;
        Infamy = Mathf.Min(10, Infamy + 2);
        HUD?.Refresh();
        HUD?.ShowToast("Island captured!");
    }

    public void AddWanted(int amount = 1)
    {
        Wanted = Mathf.Clamp(Wanted + amount, 0, 5);
        wantedHiddenTimer = 0;
        HUD?.Refresh();
    }

    public void MarineSawCrime() => wantedHiddenTimer = 0;

    public void DamageHull(int amount)
    {
        Hull -= amount;
        if (Hull <= 0) RespawnShip();
        HUD?.Refresh();
    }

    void RespawnShip()
    {
        Hull = 5;
        Gold = Mathf.FloorToInt(Gold * .75f);
        Wanted = 0;
        Infamy = 0;
        if (Ship != null) Ship.ResetAtStart();
        HUD?.ShowToast("Your ship was sunk. You have been returned to the starting point.");
    }

    public void EnterIsland(IslandSite site)
    {
        if (site == null || Mode != GameMode.Sea) return;
        Mode = GameMode.Island;
        if (Ship != null) Ship.enabled = false;
        if (Explorer != null) Explorer.BeginIsland(site);
        HUD?.SetIslandMode(true);
    }

    public void LeaveIsland()
    {
        if (Mode != GameMode.Island) return;
        Mode = GameMode.Sea;
        if (Explorer != null) Explorer.EndIsland();
        if (Ship != null) Ship.enabled = true;
        HUD?.SetIslandMode(false);
    }
}
