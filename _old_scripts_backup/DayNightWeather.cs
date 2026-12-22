using UnityEngine;

/// <summary>
/// Assign a directional light, skybox material, fog settings and optional rain system.
/// Cycles clear, fog and storm conditions while advancing a day/night cycle.
/// </summary>
public class DayNightWeather : MonoBehaviour
{
    public Light Sun;
    public Material SkyboxMaterial;
    public ParticleSystem Rain;
    public float DayLengthSeconds = 180f;
    public float WeatherChangeSeconds = 35f;
    public Color DayFog = new Color(.75f, .88f, .95f);
    public Color NightFog = new Color(.025f, .05f, .09f);
    public Color StormFog = new Color(.12f, .18f, .25f);
    float clock, weatherClock;
    int weather;

    void Update()
    {
        clock += Time.deltaTime / Mathf.Max(1, DayLengthSeconds) * 360f;
        weatherClock += Time.deltaTime;
        if (weatherClock >= WeatherChangeSeconds)
        {
            weatherClock = 0;
            weather = (weather + 1) % 3;
        }

        float elevation = Mathf.Sin(clock * Mathf.Deg2Rad);
        if (Sun != null)
        {
            Sun.transform.rotation = Quaternion.Euler(clock - 90f, 25f, 0);
            Sun.intensity = Mathf.Lerp(.05f, 1.1f, Mathf.Clamp01(elevation * 2f + .25f));
        }

        bool storm = weather == 2;
        bool fog = weather == 1;
        RenderSettings.fog = fog || storm || elevation < .1f;
        RenderSettings.fogColor = storm ? StormFog : elevation < 0 ? NightFog : DayFog;
        RenderSettings.fogDensity = storm ? .025f : fog ? .012f : .003f;

        if (Rain != null)
        {
            var emission = Rain.emission;
            emission.rateOverTime = storm ? 180 : fog ? 20 : 0;
        }
    }
}
