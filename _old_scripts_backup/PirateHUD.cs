using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Optional Canvas HUD. Assign TMP labels and sliders in the Inspector.
/// </summary>
public class PirateHUD : MonoBehaviour
{
    public TMP_Text LocationText;
    public TMP_Text PromptText;
    public TMP_Text StatsText;
    public TMP_Text CapturedText;
    public TMP_Text ToastText;
    public Slider HullSlider;
    public Slider AmmoSlider;
    float toastTimer;

    void Update()
    {
        if (toastTimer > 0)
        {
            toastTimer -= Time.deltaTime;
            if (toastTimer <= 0 && ToastText != null) ToastText.gameObject.SetActive(false);
        }

        var game = PirateGlobeGameManager.Instance;
        if (game != null && StatsText != null)
            StatsText.text = $"Infamy {game.Infamy:0.0}  |  Wanted {new string('★', game.Wanted)}{new string('☆', 5-game.Wanted)}  |  Hull {game.Hull}  |  Gold {game.Gold}";
        Refresh();
    }

    public void Refresh()
    {
        var game = PirateGlobeGameManager.Instance;
        if (game == null) return;
        if (CapturedText != null) CapturedText.text = $"Captured {game.CapturedIslands} of 30";
        if (HullSlider != null) HullSlider.value = game.Hull / 5f;
        if (AmmoSlider != null && game.Ship != null)
        {
            var combat = game.Ship.GetComponent<ShipCombat>();
            if (combat != null) AmmoSlider.value = combat.Ammo / 6f;
        }
    }

    public void ShowToast(string message)
    {
        if (ToastText == null) return;
        ToastText.gameObject.SetActive(true);
        ToastText.text = message;
        toastTimer = 3.5f;
    }

    public void SetIslandMode(bool islandMode)
    {
        if (PromptText != null) PromptText.text = islandMode ? "WASD move · F attack · E return to ship" : "W/S sail · A/D steer · Space fire · E enter island · C/V camera";
    }

    public void SetLocation(string location)
    {
        if (LocationText != null) LocationText.text = location;
    }
}
