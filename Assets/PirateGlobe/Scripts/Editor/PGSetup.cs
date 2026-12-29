using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PirateGlobe.EditorTools
{
    /// <summary>
    /// One-click project setup. Menu: Pirate Globe > Setup Everything.
    /// Safe to run again; it updates what already exists.
    /// </summary>
    public static class PGSetup
    {
        const string Root = "Assets/PirateGlobe";
        const string ScenePath = Root + "/Scenes/PirateGlobe.unity";
        const string ControllerPath = Root + "/Animation/PG_Humanoid.controller";
        const string AssetsPath = "Assets/Resources/PG/PGAssets.asset";

        static readonly string[] ImportedFolders =
        {
            "Assets/PolyAngel-Mini Pirates Island", "Assets/tt-3d", "Assets/PolyRonin",
            "Assets/LowPolyTropicalEnvironment_LITE", "Assets/Kevin Iglesias"
        };

        [MenuItem("Pirate Globe/Setup Everything")]
        public static string SetupEverything()
        {
            var sb = new StringBuilder();
            sb.AppendLine(CreateMaterials());
            sb.AppendLine(ConvertImportedMaterials());
            sb.AppendLine(CreateAnimator());
            sb.AppendLine(CreateAssetSet());
            sb.AppendLine(CreateScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[PirateGlobe] " + sb);
            return sb.ToString();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Base materials in Resources so the custom shaders ship with builds.</summary>
        [MenuItem("Pirate Globe/Steps/1 Create Materials")]
        public static string CreateMaterials()
        {
            EnsureFolder("Assets/Resources/PG");
            int made = 0;
            foreach (var (name, shader) in PGMat.All)
            {
                var sh = Shader.Find(shader);
                if (sh == null) return $"Materials: shader {shader} missing (compile error?)";
                string path = $"Assets/Resources/PG/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { AssetDatabase.CreateAsset(new Material(sh) { name = name }, path); made++; }
                else if (m.shader != sh) { m.shader = sh; EditorUtility.SetDirty(m); }
            }
            return $"Materials: {made} created, {PGMat.All.Length} total";
        }

        /// <summary>The asset packs use the old built-in "Standard" shader, which shows pink in URP.</summary>
        [MenuItem("Pirate Globe/Steps/2 Convert Imported Materials To URP")]
        public static string ConvertImportedMaterials()
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return "Convert: URP Lit shader not found";
            var folders = ImportedFolders.Where(AssetDatabase.IsValidFolder).ToArray();
            if (folders.Length == 0) return "Convert: no imported folders found";
            int converted = 0, embedded = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", folders))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat")) { embedded++; continue; }
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == urpLit) continue;
                string sn = m.shader != null ? m.shader.name : "";
                if (!(sn.StartsWith("Standard") || sn.StartsWith("Legacy Shaders") || sn.StartsWith("Mobile") || sn.Contains("InternalErrorShader") || sn == "")) continue;

                Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : .2f;
                Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                float mode = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : 0f;
                float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : .5f;

                m.shader = urpLit;
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", col);
                m.SetFloat("_Smoothness", Mathf.Min(gloss, .35f));
                m.SetFloat("_Metallic", 0f);
                if (bump != null) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
                if (mode == 1f)
                {
                    m.SetFloat("_AlphaClip", 1f);
                    m.SetFloat("_Cutoff", cutoff);
                    m.EnableKeyword("_ALPHATEST_ON");
                }
                EditorUtility.SetDirty(m);
                converted++;
            }
            return $"Convert: {converted} materials switched to URP Lit" + (embedded > 0 ? $", {embedded} embedded in models (left as is)" : "");
        }

        static AnimationClip Clip(string fbx)
        {
            return AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        /// <summary>Idle / walk / run / sprint blend driven by a "Speed" float (m/s).</summary>
        [MenuItem("Pirate Globe/Steps/3 Create Character Animator")]
        public static string CreateAnimator()
        {
            const string A = "Assets/Kevin Iglesias/Human Animations/Animations/Male/";
            var idle = Clip(A + "Idles/HumanM@Idle01.fbx");
            var walk = Clip(A + "Movement/Walk/HumanM@Walk01_Forward.fbx");
            var run = Clip(A + "Movement/Run/HumanM@Run01_Forward.fbx");
            var sprint = Clip(A + "Movement/Sprint/HumanM@Sprint01_Forward.fbx");
            if (idle == null) return "Animator: idle clip not found (animation pack missing?)";

            EnsureFolder(Root + "/Animation");
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            if (walk) tree.AddChild(walk, 2f);
            if (run) tree.AddChild(run, 5f);
            if (sprint) tree.AddChild(sprint, 8f);
            EditorUtility.SetDirty(ctrl);
            return $"Animator: {ControllerPath} (idle{(walk ? ", walk" : "")}{(run ? ", run" : "")}{(sprint ? ", sprint" : "")})";
        }

        static GameObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        /// <summary>Fills Assets/Resources/PG/PGAssets.asset with the imported models.</summary>
        [MenuItem("Pirate Globe/Steps/4 Create Asset Set")]
        public static string CreateAssetSet()
        {
            EnsureFolder("Assets/Resources/PG");
            var set = AssetDatabase.LoadAssetAtPath<PGAssets>(AssetsPath);
            bool fresh = set == null;
            if (fresh)
            {
                set = ScriptableObject.CreateInstance<PGAssets>();
                AssetDatabase.CreateAsset(set, AssetsPath);
            }
            const string S = "Assets/PolyAngel-Mini Pirates Island/Prefabs/";
            // 01 = square-rigged galleon, 02 = two-mast schooner, 03 = small lateen sloop
            if (fresh || set.playerShip == null) set.playerShip = Prefab(S + "Ship(Black)01.prefab");
            if (fresh || set.marineShips == null || set.marineShips.Length == 0)
                set.marineShips = new[]
                {
                    Prefab(S + "Ship(Blue)03.prefab"), Prefab(S + "Ship(Blue)02.prefab"),
                    Prefab(S + "Ship(Blue)01.prefab"), Prefab(S + "Ship(Whiite)01.prefab")
                };
            if (fresh || set.pirateShip == null) set.pirateShip = Prefab(S + "Ship(Red)01.prefab");
            if (fresh || set.merchantShip == null) set.merchantShip = Prefab(S + "Ship(Whiite)02.prefab");
            if (fresh || set.treasureChest == null) set.treasureChest = Prefab(S + "Treasure chest(With Gold).prefab");
            const string C = "Assets/tt-3d/LowPolyPirateStaterPack/";
            if (fresh || set.captain == null) set.captain = Prefab(C + "Character/Prefabs/Captain_Male.prefab");
            if (fresh || set.player == null) set.player = Prefab("Assets/ArisaAnime/Arisa_Anime.prefab");
            if (fresh || set.crew == null) set.crew = Prefab(C + "Character/Prefabs/SharkCrew.prefab");
            if (fresh || set.cutlass == null) set.cutlass = Prefab(C + "Weapons/Prefabs/Cutlass.prefab");
            if (fresh || set.flintlock == null) set.flintlock = Prefab("Assets/PolyRonin/Caribbean Pirate Weapons Pack/Prefabs/Flintlock.prefab");
            const string T = "Assets/LowPolyTropicalEnvironment_LITE/Prefabs/";
            if (fresh || set.palmTree == null) set.palmTree = Prefab(T + "PalmTree_05.prefab");
            if (fresh || set.rock == null) set.rock = Prefab(T + "Rock_01.prefab");
            if (fresh || set.barrel == null) set.barrel = Prefab(T + "Barrel_04.prefab");
            if (fresh || set.tent == null) set.tent = Prefab(T + "Tent_01.prefab");
            const string W = "Assets/PolyRonin/Caribbean Pirate Weapons Pack/Prefabs/";
            if (fresh || set.weaponPrefabs == null || set.weaponPrefabs.Length < 6)
                set.weaponPrefabs = new[]
                {
                    Prefab(C + "Weapons/Prefabs/Cutlass.prefab"), Prefab(W + "Culass1.prefab"), Prefab(W + "Culass2.prefab"),
                    Prefab(W + "Culass2.prefab"), Prefab(W + "Flintlock.prefab"), Prefab(W + "Hook.prefab")
                };
            // town + forest packs (RPG Poly Pack Lite, Hand Painted Nature Kit Lite)
            const string R = "Assets/RPGPP_LT/Prefabs/";
            const string N = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/Prefabs/";
            GameObject RP(string p) => Prefab(R + p + ".prefab");
            GameObject NP(string p) => Prefab(N + p + ".prefab");
            GameObject[] Some(params GameObject[] a) => a.Where(x => x != null).ToArray();
            if (RP("Buildings/Bld_closed/rpgpp_lt_building_01") != null)
            {
                if (fresh || set.houses == null || set.houses.Length == 0)
                    set.houses = Some(RP("Buildings/Bld_closed/rpgpp_lt_building_05"), RP("Buildings/Bld_closed/rpgpp_lt_building_04"),
                                      RP("Buildings/Bld_closed/rpgpp_lt_building_01"), RP("Buildings/Bld_closed/rpgpp_lt_building_02"));
                if (fresh || set.shed == null) set.shed = RP("Exterior/Wood_path/rpgpp_lt_shed_wood_01");
                if (fresh || set.well == null) set.well = RP("Props/Misc/rpgpp_lt_well_01");
                if (fresh || set.wagon == null) set.wagon = RP("Props/Misc/rpgpp_lt_wagon_01");
                if (fresh || set.awning == null) set.awning = RP("Exterior/Wood_path/rpgpp_lt_awning_standing_01a");
                if (fresh || set.crateModel == null) set.crateModel = RP("Props/Containers/rpgpp_lt_box_wood_01");
                if (fresh || set.barrelModel == null) set.barrelModel = RP("Props/Containers/rpgpp_lt_barrel_01");
                if (fresh || set.bench == null) set.bench = RP("Props/Benches/rpgpp_lt_bench_wood_01");
                if (fresh || set.townProps == null || set.townProps.Length == 0)
                    set.townProps = Some(RP("Props/Containers/rpgpp_lt_sack_02_set"), RP("Props/Containers/rpgpp_lt_barrel_02"), RP("Props/Containers/rpgpp_lt_basket_01"),
                                         RP("Props/Containers/rpgpp_lt_crate_03"), RP("Props/Containers/rpgpp_lt_bucket_01"), RP("Props/Containers/rpgpp_lt_trough_01"),
                                         RP("Props/Wood/rpgpp_lt_log_wood_01"), RP("Props/Containers/rpgpp_lt_vase_01"));
                if (fresh || set.rocks == null || set.rocks.Length == 0)
                    set.rocks = Some(RP("Nature/Rocks/rpgpp_lt_rock_01"), RP("Nature/Rocks/rpgpp_lt_rock_02"), RP("Nature/Rocks/rpgpp_lt_rock_03"));
                if (fresh || set.treesTemperate == null || set.treesTemperate.Length == 0)
                    set.treesTemperate = Some(RP("Nature/Vegetation/Trees/rpgpp_lt_tree_01"), RP("Nature/Vegetation/Trees/rpgpp_lt_tree_02"), NP("Larch_Tree"), NP("Cedar_Tree_03"));
                if (fresh || set.treesPolar == null || set.treesPolar.Length == 0)
                    set.treesPolar = Some(RP("Nature/Vegetation/Trees/rpgpp_lt_tree_pine_01"), NP("Pine_Tree"));
                if (fresh || set.treesSwamp == null || set.treesSwamp.Length == 0)
                    set.treesSwamp = Some(RP("Nature/Vegetation/Trees/rpgpp_lt_tree_01"), RP("Nature/Vegetation/Trees/rpgpp_lt_tree_02"), RP("Nature/Vegetation/Bushes/rpgpp_lt_bush_02"));
                if (fresh || set.undergrowth == null || set.undergrowth.Length == 0)
                    set.undergrowth = Some(RP("Nature/Vegetation/Bushes/rpgpp_lt_bush_01"), RP("Nature/Vegetation/Bushes/rpgpp_lt_bush_02"), RP("Nature/Vegetation/Flowers/rpgpp_lt_flower_01"),
                                           RP("Nature/Vegetation/Flowers/rpgpp_lt_flower_02"), RP("Nature/Vegetation/Grass/rpgpp_lt_grass_small_01b"), RP("Nature/Vegetation/Plants/rpgpp_lt_plant_01"),
                                           RP("Nature/Rocks/rpgpp_lt_rock_small_01"), NP("Fern"), NP("Fern"), NP("Stump"), NP("Boletus_Edulis"), NP("Plantain"));
            }
            // desert and volcanic palms made in Blender (source: Art/Palms/Palms.blend)
            const string P = "Assets/PirateGlobe/Models/Palms/";
            GameObject[] Palms(string kind) => Enumerable.Range(1, 3).Select(k => Prefab($"{P}Palm_{kind}_{k}.fbx")).Where(x => x != null).ToArray();
            if (fresh || set.treesDesert == null || set.treesDesert.Length == 0) set.treesDesert = Palms("Desert");
            if (fresh || set.treesVolcanic == null || set.treesVolcanic.Length == 0) set.treesVolcanic = Palms("Volcanic");
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            if (ctrl != null) set.humanoidAnimator = ctrl;
            EditorUtility.SetDirty(set);
            return $"Asset set: {AssetsPath} (ship {(set.playerShip ? set.playerShip.name : "none")}, captain {(set.captain ? set.captain.name : "none")})";
        }

        /// <summary>A clean scene with a camera and the bootstrap object; added to Build Settings first.</summary>
        [MenuItem("Pirate Globe/Steps/5 Create Game Scene")]
        public static string CreateScene()
        {
            EnsureFolder(Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.nearClipPlane = .5f;
            cam.farClipPlane = 2500f;
            cam.fieldOfView = 60f;
            var boot = new GameObject("PirateGlobe").AddComponent<GameBootstrap>();
            boot.assets = AssetDatabase.LoadAssetAtPath<PGAssets>(AssetsPath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            return $"Scene: {ScenePath} (first in Build Settings)";
        }
    }
}
