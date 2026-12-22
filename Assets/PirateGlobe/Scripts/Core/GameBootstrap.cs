using UnityEngine;

namespace PirateGlobe
{
    /// <summary>
    /// Builds the whole game at start-up: globe, sun, player ship, camera, sky/weather, HUD.
    /// Put this on one empty GameObject in the scene (Pirate Globe > Setup Everything does it).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameBootstrap : MonoBehaviour
    {
        public PGAssets assets;

        void Awake()
        {
            if (assets == null) assets = Resources.Load<PGAssets>("PG/PGAssets");

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 90;
            RenderSettings.fogEndDistance = 420;
            RenderSettings.fogColor = PG.Hex(0xbfe2f4);
            Shader.SetGlobalColor("_PG_Ambient", new Color(.62f, .66f, .72f));

            gameObject.AddComponent<PirateState>();
            gameObject.AddComponent<SeaFx>();

            var world = new GameObject("GlobeWorld").AddComponent<GlobeWorld>();
            world.Build();

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = .9f;
            sun.shadows = LightShadows.None;
            RenderSettings.sun = sun;

            var ship = new GameObject("PlayerShip").AddComponent<ShipSailing>();
            ship.Init(world, assets);

            var cam = Camera.main;
            if (cam == null)
            {
                var cg = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = cg.AddComponent<Camera>();
                cg.AddComponent<AudioListener>();
            }
            cam.nearClipPlane = .5f;
            cam.farClipPlane = 2500f;
            cam.fieldOfView = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = PG.Hex(0xbfe2f4);
            cam.gameObject.AddComponent<SeaCamera>().ship = ship;

            var sky = new GameObject("SkyWeather").AddComponent<SkyWeather>();
            sky.Init(world, ship, cam, sun);

            gameObject.AddComponent<SeaCombat>().Init(world, ship, assets, cam);
            gameObject.AddComponent<Boarding>().Init(ship, cam, assets);
            gameObject.AddComponent<Cutscene>().Init(cam);

            // on foot: island content, guards, you, the lava arena
            var landWorld = new GameObject("LandWorld").AddComponent<LandWorld>();
            landWorld.Init(world, assets);
            gameObject.AddComponent<Guards>().Init(landWorld, world, assets);
            gameObject.AddComponent<LandPlayer>().Init(ship, cam, assets, world, landWorld);
            gameObject.AddComponent<HywelArena>().Init(assets, sun);

            gameObject.AddComponent<SeaHUD>().Init(world, ship, sky);
            gameObject.AddComponent<LandHUD>().Init(cam);
            gameObject.AddComponent<GameFlow>().Init(world, ship, cam);
            gameObject.AddComponent<MotionProbe>(); // test tool, idle unless a check turns it on
        }
    }
}
