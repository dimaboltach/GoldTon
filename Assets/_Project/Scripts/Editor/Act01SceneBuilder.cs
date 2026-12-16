using System;
using System.Collections.Generic;
using System.Reflection;
using GoldTon;
using GoldTon.Audio;
using GoldTon.Deposits;
using GoldTon.Economy;
using GoldTon.Player;
using GoldTon.UI;
using GoldTon.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GoldTon.Editor
{
    /// <summary>
    /// Editor builder for the Act 1 "Верховье" scene. Stage 1 built the grey prototype;
    /// stage 2 adds the art style pilot on top: third-party nature models, textured ground, water,
    /// warm light, first-person tool view models, particles, audio and the Rubik HUD font.
    /// Gameplay objects (deposits, nuggets, pads, sluice, player rig) keep their stage 1 names and layout.
    /// </summary>
    public static class Act01SceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Act01_Verkhovye.unity";
        public const string BalanceAssetPath = "Assets/_Project/Settings/BalanceConfig.asset";
        public const string MaterialFolder = "Assets/_Project/Materials/Stage1";
        public const string PanelSettingsAssetPath = "Assets/_Project/UI/PanelSettings.asset";
        public const string HudUxmlPath = "Assets/_Project/UI/Hud.uxml";
        public const string HudUssPath = "Assets/_Project/UI/Hud.uss";

        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string UnlitShaderName = "Universal Render Pipeline/Unlit";
        private const string ParticleShaderName = "Sprites/Default";
        private const string KenneyModelFolder = "Assets/ThirdParty/KenneyNatureKit/Models/";
        private const string QuaterniusModelFolder = "Assets/ThirdParty/QuaterniusPolyPizza/Models/";
        private const string GroundTexColor = "Assets/ThirdParty/AmbientCG/Ground110/Ground110_1K_Color.jpg";
        private const string GroundTexNormal = "Assets/ThirdParty/AmbientCG/Ground110/Ground110_1K_NormalGL.jpg";
        private const string GravelTexColor = "Assets/ThirdParty/AmbientCG/Gravel043/Gravel043_1K_Color.jpg";
        private const string GravelTexNormal = "Assets/ThirdParty/AmbientCG/Gravel043/Gravel043_1K_NormalGL.jpg";
        private const string ParticleTexFolder = "Assets/ThirdParty/KenneyParticles/PNG/";

        private const string RiverClipPath = "Assets/ThirdParty/OGA/Thimras/park_ambience_river_loop.wav";
        private const string ForestClipPath = "Assets/ThirdParty/OGA/TinyWorlds/forest_ambience.mp3";
        private const string MusicClipPath = "Assets/ThirdParty/OGA/cynicmusic/town_theme_rpg.mp3";

        // Full version: Verkhovye (x -12..18) and Porog (x 19..47) share one continuous river valley (x -12..48).
        private const float RiverCenterX = 18f;
        private const float RiverCenterZ = 7f;
        private const float RiverSizeX = 60f;
        private const float RiverSizeZ = 9f;
        private const float RiverBedTopY = -0.30f;
        private const float WaterSurfaceY = -0.08f;
        private const float NorthBankTopY = 1.04f;
        private const float CellSize = 0.75f;
        private const int DepositSeedSand = 101;
        private const int DepositSeedGravel = 202;
        private const int DepositSeedEast = 303;
        private const int DepositSeedRich = 404;
        // Act 2 "Porog" (full version): the Gold Mountain, a layered mound east of the boulder jam.
        private const int DepositSeedMountain = 505;
        private const float Act2GateX = 18.75f;
        private const float MoundLayerHeight = 0.5f;
        private const float MountainCenterX = 34.0f;
        private const float MountainCenterZ = -1.6f;
        private const float MountainLayerHeight = 0.5f;

        // Act 1 heaps: 5 x 5 stepped mounds, 50 cells each (row-major, row = +Z, column = +X).
        // Heights 1..3 with no steps higher than one layer, so the player can walk onto them.
        private static readonly int[] MoundHeights5x5 =
        {
            1, 2, 2, 2, 1,
            2, 2, 3, 2, 2,
            2, 3, 2, 3, 2,
            2, 2, 3, 2, 2,
            1, 2, 2, 2, 1
        };

        // Gold Mountain: 9 x 9 irregular hill, heights 1..5 (layers 0.5 m -> 2.5 m), 165 cells.
        // Strata are counted from the top of each column: sand / gravel / clay / dense gravel / gold vein core.
        // The single height-5 column (row 4, column 4) holds the gold vein core at its bottom (the "bottom" goal).
        private static readonly int[] MountainHeights9x9 =
        {
            1, 1, 1, 2, 2, 1, 1, 1, 1,
            1, 1, 1, 2, 3, 2, 2, 1, 1,
            1, 2, 2, 3, 3, 3, 3, 2, 1,
            1, 2, 3, 4, 4, 4, 3, 2, 1,
            1, 2, 3, 4, 5, 4, 3, 3, 2,
            2, 2, 3, 4, 4, 4, 3, 2, 2,
            1, 2, 2, 3, 3, 3, 2, 2, 1,
            1, 1, 2, 2, 2, 2, 2, 1, 1,
            1, 1, 1, 1, 2, 1, 1, 1, 1
        };

        private sealed class SluiceMaterialPair
        {
            public Renderer Renderer;
            public Material Material;
        }

        [MenuItem("GoldTon/Act 01/Rebuild Scene (Style Pilot)")]
        public static void Build()
        {
            try
            {
                BuildInternal();
                Debug.Log("[Act01SceneBuilder] Act01_Verkhovye (style pilot) rebuilt successfully.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[Act01SceneBuilder] Failed: " + exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void BuildInternal()
        {
            AssetDatabase.Refresh();

            // Release identity of the demo (window title, save folder under LocalLow/GoldTon/Намыть тонну).
            PlayerSettings.productName = "Намыть тонну";
            PlayerSettings.companyName = "GoldTon";
            PlayerSettings.bundleVersion = "1.1.0";

            BalanceConfig balance = EnsureBalanceConfig();
            Dictionary<string, Material> materials = EnsureMaterials();
            Dictionary<string, Material> palette = BuildPalette(materials);
            PanelSettings panelSettings = EnsurePanelSettings();
            VisualTreeAsset hudUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            StyleSheet hudUss = AssetDatabase.LoadAssetAtPath<StyleSheet>(HudUssPath);
            if (hudUxml == null)
            {
                throw new InvalidOperationException("Hud.uxml is missing at " + HudUxmlPath);
            }

            if (hudUss == null)
            {
                throw new InvalidOperationException("Hud.uss is missing at " + HudUssPath);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light sun = ConfigureRenderSettings(materials);
            Transform environment = new GameObject("Environment").transform;
            BuildTerrain(environment, materials, palette);

            // River animation: scrolling ripple texture + swaying foam strips.
            Transform waterSurface = environment.Find("WaterSurface");
            if (waterSurface != null)
            {
                WaterFlow waterFlow = environment.gameObject.AddComponent<WaterFlow>();
                waterFlow.Configure(waterSurface.GetComponent<Renderer>(), environment.Find("FoamSouth"), environment.Find("FoamNorth"));
            }

            BuildPostProcessing(environment);
            BuildCamp(environment, materials, palette);
            BuildTreesAndRocks(environment, materials, palette);

            WaterZone waterZone = BuildWaterZone();

            // Three Act 1 heaps (5 x 5 stepped mounds, 50 cells each, GDD 13.1 "35-50 cells") + the hidden rich
            // pocket on the north bank at the old roots (3 x 1 rich cells, GDD 6.2, 13.1).
            DepositDepthSpec[] moundSpecs = BuildMoundDepthSpecs(balance);
            Material[] moundPalette =
            {
                materials["DepositSand"], materials["DepositGravel"], materials["Clay"],
                materials["DenseGravel"], materials["Pebbles"], materials["GoldVein"]
            };
            DepositView depositWest = BuildLayeredDeposit(
                environment, "Deposit_West", new Vector3(-6.0f, 0f, 0.63f), DepositSeedSand, 5, 5, CellSize, MoundLayerHeight,
                RotateHeights(MoundHeights5x5, 5, 5, 0), moundSpecs, moundPalette, false);
            DepositView depositMid = BuildLayeredDeposit(
                environment, "Deposit_Mid", new Vector3(2.9f, 0f, 0.63f), DepositSeedGravel, 5, 5, CellSize, MoundLayerHeight,
                RotateHeights(MoundHeights5x5, 5, 5, 1), moundSpecs, moundPalette, false);
            DepositView depositEast = BuildLayeredDeposit(
                environment, "Deposit_East", new Vector3(11.8f, 0f, 0.63f), DepositSeedEast, 5, 5, CellSize, MoundLayerHeight,
                RotateHeights(MoundHeights5x5, 5, 5, 2), moundSpecs, moundPalette, false);
            DepositView depositRich = BuildDeposit(environment, "Deposit_Rich", new Vector3(5.0f, NorthBankTopY, 15.25f), DepositSeedRich, 3, 1, materials["DepositRich"]);
            depositRich.ConfigureRich(true, balance.RichCellPortionsMin, balance.RichCellPortionsMax, balance.RichPortionGoldMinDg, balance.RichPortionGoldMaxDg);

            // Full version, Act 2 "Porog": the Gold Mountain, a layered hill east of the boulder jam.
            // Dig it down through the strata to the gold vein core at the bottom (2.5 m below the original surface).
            DepositDepthSpec[] mountainSpecs = BuildMountainDepthSpecs(balance);
            Material[] mountainPalette =
            {
                materials["MountainSand"], materials["MountainGravel"], materials["Clay"],
                materials["DenseGravel"], materials["Pebbles"], materials["GoldVein"]
            };
            DepositView depositMountain = BuildLayeredDeposit(
                environment, "Deposit_GoldMountain", new Vector3(MountainCenterX, 0f, MountainCenterZ), DepositSeedMountain, 9, 9, CellSize, MountainLayerHeight,
                (int[])MountainHeights9x9.Clone(), mountainSpecs, mountainPalette, true);

            DepositView[] deposits = { depositWest, depositMid, depositEast, depositRich, depositMountain };
            for (int i = 0; i < deposits.Length; i++)
            {
                deposits[i].ConfigureHighlight(materials["Highlight"]);
            }

            // Three pads of the Verkhovye + two pads of the Porog behind the Act 2 deposits.
            SluiceAnchorView[] anchors =
            {
                BuildPad(environment, "SluicePad_1", new Vector3(-1.2f, 0f, -2.2f), materials),
                BuildPad(environment, "SluicePad_2", new Vector3(5.8f, 0f, -2.2f), materials),
                BuildPad(environment, "SluicePad_3", new Vector3(12.2f, 0f, -2.2f), materials),
                BuildPad(environment, "SluicePad_4", new Vector3(24.2f, 0f, -3.6f), materials),
                BuildPad(environment, "SluicePad_5", new Vector3(42.4f, 0f, -3.6f), materials)
            };

            SluiceView sluiceView = BuildSluice(materials);

            // Six surface nuggets (2-5 g) + six rich-pocket nuggets on the north bank (GDD 6.4, 13.1).
            float richGroundY = NorthBankTopY;
            NuggetView[] nuggets =
            {
                BuildNugget(environment, "Nugget_1", new Vector3(-11.0f, 0.11f, 1.9f), 25L, 0f, materials, palette),
                BuildNugget(environment, "Nugget_2", new Vector3(-2.8f, -0.14f, 3.4f), 30L, RiverBedTopY, materials, palette),
                BuildNugget(environment, "Nugget_3", new Vector3(0.2f, 0.12f, 2.7f), 35L, 0f, materials, palette),
                BuildNugget(environment, "Nugget_4", new Vector3(4.0f, -0.14f, 4.4f), 40L, RiverBedTopY, materials, palette),
                BuildNugget(environment, "Nugget_5", new Vector3(6.9f, 0.13f, 2.75f), 45L, 0f, materials, palette),
                BuildNugget(environment, "Nugget_6", new Vector3(12.0f, -0.14f, 3.8f), 50L, RiverBedTopY, materials, palette),
                BuildNugget(environment, "Nugget_Rich1", new Vector3(3.55f, richGroundY + 0.11f, 15.55f), 20L, richGroundY, materials, palette),
                BuildNugget(environment, "Nugget_Rich2", new Vector3(4.35f, richGroundY + 0.11f, 14.55f), 30L, richGroundY, materials, palette),
                BuildNugget(environment, "Nugget_Rich3", new Vector3(5.55f, richGroundY + 0.11f, 15.9f), 30L, richGroundY, materials, palette),
                BuildNugget(environment, "Nugget_Rich4", new Vector3(6.35f, richGroundY + 0.11f, 14.5f), 35L, richGroundY, materials, palette),
                BuildNugget(environment, "Nugget_Rich5", new Vector3(2.8f, richGroundY + 0.11f, 14.9f), 40L, richGroundY, materials, palette),
                BuildNugget(environment, "Nugget_Rich6", new Vector3(6.85f, richGroundY + 0.11f, 15.75f), 45L, richGroundY, materials, palette),
                // Act 2 "Porog": eight richer nuggets (18-40 g) on the south bank, river bed and north bank.
                BuildNugget(environment, "Nugget_Porog1", new Vector3(20.8f, 0.11f, -5.2f), 180L, 0f, materials, palette),
                BuildNugget(environment, "Nugget_Porog2", new Vector3(28.6f, 0.11f, -5.15f), 220L, 0f, materials, palette),
                BuildNugget(environment, "Nugget_Porog3", new Vector3(38.2f, 0.11f, -5.2f), 280L, 0f, materials, palette),
                BuildNugget(environment, "Nugget_Porog4", new Vector3(46.4f, 0.11f, -2.3f), 350L, 0f, materials, palette),
                BuildNugget(environment, "Nugget_Porog5", new Vector3(26.8f, -0.14f, 4.3f), 250L, RiverBedTopY, materials, palette),
                BuildNugget(environment, "Nugget_Porog6", new Vector3(36.8f, -0.14f, 3.9f), 300L, RiverBedTopY, materials, palette),
                BuildNugget(environment, "Nugget_Porog7", new Vector3(43.2f, -0.14f, 5.1f), 400L, RiverBedTopY, materials, palette),
                BuildNugget(environment, "Nugget_Porog8", new Vector3(30.6f, richGroundY + 0.11f, 14.7f), 320L, richGroundY, materials, palette)
            };
            for (int i = 0; i < nuggets.Length; i++)
            {
                nuggets[i].ConfigureHighlight(materials["Highlight"]);
            }

            // Runtime-spawned content: heap template, mini nugget template, golden fish, rich pocket sparkle hint.
            var dynamicRoot = new GameObject("Dynamic").transform;
            dynamicRoot.SetParent(environment, false);
            HeapView heapTemplate = BuildHeapTemplate(dynamicRoot, materials);
            NuggetView nuggetTemplate = BuildMiniNuggetTemplate(dynamicRoot, materials, palette);
            FishView fishView = BuildFish(dynamicRoot, materials, out Transform fishVisual, out SphereCollider fishCollider, out ParticleSystem fishSplash, out ParticleSystem fishRipple);
            GameObject richHint = BuildRichHint(environment, materials);
            GameObject act2Gate = BuildAct2Gate(environment, materials, palette);

            FirstPersonWalker walker;
            PlayerTools playerTools;
            FirstPersonViewTools viewTools;
            Transform panView;
            GameObject panContent;
            Transform shovelView;
            GameObject shovelArm;
            Transform shovelPivot;
            Camera playerCamera = BuildPlayer(balance, waterZone, materials, palette, out walker, out playerTools, out viewTools, out panView, out panContent, out shovelView, out shovelArm, out shovelPivot);

            GameObject sessionObject = new GameObject("GameSession");
            GameSession session = sessionObject.AddComponent<GameSession>();
            session.Configure(balance, walker, playerTools, playerCamera, deposits, nuggets, anchors, sluiceView, waterZone);
            session.ConfigureExtras(heapTemplate, dynamicRoot, nuggetTemplate, richHint);
            session.ConfigureAct2Gate(act2Gate);
            session.ConfigureRespawn(new Vector3(-7.0f, 0.02f, -5.2f), 14f);
            sessionObject.AddComponent<PilotPerfProbe>();
            viewTools.Configure(session, panView, panContent, shovelView, shovelArm, shovelPivot);
            fishView.Configure(session, fishVisual, fishCollider, fishSplash, fishRipple);
            richHint.SetActive(false);

            GameObject hudObject = new GameObject("HUD");
            StageAudio stageAudio = BuildAudio(session, walker);

            UIDocument document = hudObject.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = hudUxml;
            HudView hudView = hudObject.AddComponent<HudView>();
            hudView.Configure(session, hudUss);
            MenuView menuView = hudObject.AddComponent<MenuView>();
            menuView.Configure(session, hudUss, stageAudio);

            BuildFx(session, playerCamera, deposits, materials);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException("Failed to save scene at " + ScenePath);
            }

            EnsureSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ Render settings

        private static Light ConfigureRenderSettings(Dictionary<string, Material> materials)
        {
            var lightObject = new GameObject("Sun");
            lightObject.transform.rotation = Quaternion.Euler(40f, -28f, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.87f, 0.70f);
            light.intensity = 1.5f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.78f;
            AddUrpLightData(lightObject);

            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var sky = new Material(skyShader) { name = "PilotSky" };
                sky.SetFloat("_SunSize", 0.03f);
                sky.SetFloat("_SunSizeConvergence", 8f);
                sky.SetFloat("_AtmosphereThickness", 0.98f);
                sky.SetColor("_SkyTint", new Color(0.52f, 0.6f, 0.7f));
                sky.SetColor("_GroundColor", new Color(0.52f, 0.52f, 0.46f));
                sky.SetFloat("_Exposure", 1.12f);
                AssetDatabase.DeleteAsset(MaterialFolder + "/PilotSky.mat");
                AssetDatabase.CreateAsset(sky, MaterialFolder + "/PilotSky.mat");
                RenderSettings.skybox = sky;
            }
            else
            {
                Debug.LogWarning("[Act01SceneBuilder] Skybox/Procedural shader was not found.");
            }

            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.52f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.33f, 0.28f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.80f, 0.82f, 0.78f);
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 85f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.55f;
            return light;
        }

        private static void EnsureSceneInBuildSettings()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            bool found = false;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i].path == ScenePath)
                {
                    scenes[i].enabled = true;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                var updated = new EditorBuildSettingsScene[scenes.Length + 1];
                Array.Copy(scenes, updated, scenes.Length);
                updated[scenes.Length] = new EditorBuildSettingsScene(ScenePath, true);
                EditorBuildSettings.scenes = updated;
            }
            else
            {
                EditorBuildSettings.scenes = scenes;
            }
        }

        // ------------------------------------------------------------------ Assets

        private static BalanceConfig EnsureBalanceConfig()
        {
            EnsureFolder("Assets/_Project/Settings");
            BalanceConfig balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>(BalanceAssetPath);
            if (balance == null)
            {
                balance = ScriptableObject.CreateInstance<BalanceConfig>();
                AssetDatabase.CreateAsset(balance, BalanceAssetPath);
            }

            // Full-version level curve (L2..L20) and Gold Mountain strata: keep the authored asset in sync with defaults.
            var serialized = new SerializedObject(balance);
            bool dirty = false;
            dirty |= SyncIntArray(serialized, "_xpThresholds", new[] { 50, 150, 350, 700, 1100, 1700, 2600, 3900, 5800, 8500, 12400, 18000, 26000, 37500, 54000, 77000, 109000, 154000, 217000 });
            dirty |= SyncIntArray(serialized, "_mountainPortionsMin", new[] { 3, 3, 4, 4, 5 });
            dirty |= SyncIntArray(serialized, "_mountainPortionsMax", new[] { 4, 4, 5, 5, 6 });
            dirty |= SyncIntArray(serialized, "_mountainGoldMinDg", new[] { 380, 560, 750, 1600, 4700 });
            dirty |= SyncIntArray(serialized, "_mountainGoldMaxDg", new[] { 480, 700, 940, 2050, 5850 });
            if (dirty)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(balance);
            return balance;
        }

        private static PanelSettings EnsurePanelSettings()
        {
            EnsureFolder("Assets/_Project/UI");
            PanelSettings settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsAssetPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, PanelSettingsAssetPath);
            }

            ThemeStyleSheet theme = FindDefaultTheme();
            if (theme != null)
            {
                settings.themeStyleSheet = theme;
            }

            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        private static ThemeStyleSheet FindDefaultTheme()
        {
            string[] guids = AssetDatabase.FindAssets("t:ThemeStyleSheet");
            ThemeStyleSheet fallback = null;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(path);
                if (theme == null)
                {
                    continue;
                }

                if (path.EndsWith("UnityDefaultRuntimeTheme.tss", StringComparison.OrdinalIgnoreCase))
                {
                    return theme;
                }

                if (fallback == null)
                {
                    fallback = theme;
                }
            }

            return fallback;
        }

        /// <summary>Keeps an int array in BalanceConfig.asset equal to the given values; returns true when it changed.</summary>
        private static bool SyncIntArray(SerializedObject serialized, string propertyName, int[] values)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null || !property.isArray)
            {
                return false;
            }

            bool changed = property.arraySize != values.Length;
            if (!changed)
            {
                for (int i = 0; i < values.Length; i++)
                {
                    if (property.GetArrayElementAtIndex(i).intValue != values[i])
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
            {
                return false;
            }

            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).intValue = values[i];
            }

            return true;
        }

        private static Dictionary<string, Material> EnsureMaterials()
        {
            EnsureFolder("Assets/_Project/Materials");
            EnsureFolder(MaterialFolder);

            var materials = new Dictionary<string, Material>();

            // Terrain (textured with ambientCG 1K PBR maps).
            // Pilot decision: the 1K photoscanned dirt read too noisy against flat low-poly models,
            // so the bank uses warm flat colours; the gravel PBR texture stays on the river bed under water.
            materials["Earth"] = CreateLitFlat("Earth", "#B7A27C", 0f, 0.06f);
            materials["SandStrip"] = CreateLitFlat("SandStrip", "#DAC69B", 0f, 0.06f);
            materials["RiverBed"] = CreateLitTextured("RiverBed", "#CFC9B4", GravelTexColor, GravelTexNormal, new Vector2(7f, 3f), 0.22f, 0f);
            materials["NorthBank"] = CreateLitFlat("NorthBank", "#8FA36A", 0f, 0.06f);
            materials["BankEarth"] = CreateLitFlat("BankEarth", "#9C8767", 0f, 0.06f);
            materials["DepositSand"] = CreateLitFlat("DepositSand", "#DCC08A", 0f, 0.08f);
            materials["DepositGravel"] = CreateLitFlat("DepositGravel", "#A2A6A3", 0f, 0.12f);
            materials["Water"] = CreateLitFlat("Water", "#36808F", 0f, 0.93f, 0.74f);
            Texture2D ripples = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Generated/WaterRipples.png");
            if (ripples != null)
            {
                var waterTiling = new Vector2(8f, 2.5f);
                materials["Water"].SetTexture("_BaseMap", ripples);
                materials["Water"].SetTexture("_MainTex", ripples);
                materials["Water"].SetTextureScale("_BaseMap", waterTiling);
                materials["Water"].SetTextureScale("_MainTex", waterTiling);
                EditorUtility.SetDirty(materials["Water"]);
            }

            materials["Foam"] = CreateUnlitMaterial("Foam", "#E6F4EE", 0.32f);

            // Palette for models.
            materials["Gold"] = CreateLitFlat("Gold", "#F5B93A", 0.55f, 0.7f, 1f, new Color(0.32f, 0.2f, 0.04f));
            materials["Wood"] = CreateLitFlat("Wood", "#8A5A36", 0f, 0.12f);
            materials["WoodDark"] = CreateLitFlat("WoodDark", "#6B4528", 0f, 0.1f);
            materials["WoodInner"] = CreateLitFlat("WoodInner", "#D2A36C", 0f, 0.08f);
            materials["Bark"] = CreateLitFlat("Bark", "#7A5A3C", 0f, 0.08f);
            materials["Birch"] = CreateLitFlat("Birch", "#D8CDB8", 0f, 0.08f);
            materials["BarkDark"] = CreateLitFlat("BarkDark", "#57402E", 0f, 0.08f);
            materials["LeafGreen"] = CreateLitFlat("LeafGreen", "#5E8C4A", 0f, 0.08f);
            materials["LeafDark"] = CreateLitFlat("LeafDark", "#3F6B4F", 0f, 0.08f);
            materials["LeafFall"] = CreateLitFlat("LeafFall", "#D79B3C", 0f, 0.08f);
            materials["Grass"] = CreateLitFlat("Grass", "#6FA04E", 0f, 0.08f);
            materials["Dirt"] = CreateLitFlat("Dirt", "#8E7B62", 0f, 0.08f);
            materials["Stone"] = CreateLitFlat("Stone", "#8C8F8C", 0f, 0.1f);
            materials["StoneDark"] = CreateLitFlat("StoneDark", "#707472", 0f, 0.1f);
            materials["ColorYellow"] = CreateLitFlat("ColorYellow", "#F2C94C", 0f, 0.08f);
            materials["ColorPurple"] = CreateLitFlat("ColorPurple", "#9B6BC9", 0f, 0.08f);
            materials["ColorRed"] = CreateLitFlat("ColorRed", "#D9574F", 0f, 0.08f);
            materials["ColorRedDark"] = CreateLitFlat("ColorRedDark", "#A33B36", 0f, 0.08f);
            materials["ColorTan"] = CreateLitFlat("ColorTan", "#C9A77A", 0f, 0.08f);
            materials["DefaultMat"] = CreateLitFlat("DefaultMat", "#B8B0A0", 0f, 0.08f);
            materials["Iron"] = CreateLitFlat("Iron", "#C2C7CB", 0.7f, 0.55f);
            materials["IronDark"] = CreateLitFlat("IronDark", "#5F6468", 0.5f, 0.45f);
            materials["AccentRed"] = CreateLitFlat("AccentRed", "#B5533C", 0f, 0.25f);
            materials["TentGreen"] = CreateLitFlat("TentGreen", "#7C8B57", 0f, 0.06f);
            materials["TentLight"] = CreateLitFlat("TentLight", "#A8B274", 0f, 0.06f);
            materials["Foliage"] = materials["LeafGreen"];
            materials["Canvas"] = materials["TentLight"];

            materials["PadPlate"] = CreateLitFlat("PadPlate", "#7C7565", 0f, 0.12f);
            materials["Ember"] = CreateLitFlat("Ember", "#E08A3C", 0f, 0.2f);
            // First-person hand of the character (bare skin tone of the view-model arm).
            materials["Hand"] = CreateLitFlat("Hand", "#DFB08F", 0f, 0.12f);
            // Rich pocket cells (darker gold-bearing gravel) and the "Золотой глаз" crown highlight.
            materials["DepositRich"] = CreateLitFlat("DepositRich", "#A8905A", 0f, 0.12f);
            materials["Highlight"] = CreateLitFlat("Highlight", "#FFE169", 0.1f, 0.35f, 1f, new Color(1f, 0.72f, 0.18f));
            // Full version rock strata: Act 1 mound layers + Gold Mountain strata (sand/gravel/clay/dense/pebbles/vein).
            // Gold-bearing sand of the Gold Mountain: warmer and a bit glossier than the Verkhovye heaps.
            materials["MountainSand"] = CreateLitFlat("MountainSand", "#E3BF6E", 0.06f, 0.16f);
            materials["MountainGravel"] = CreateLitFlat("MountainGravel", "#B39A72", 0f, 0.1f);
            materials["Clay"] = CreateLitFlat("Clay", "#A9795A", 0f, 0.18f);
            materials["DenseGravel"] = CreateLitFlat("DenseGravel", "#687277", 0f, 0.14f);
            materials["Pebbles"] = CreateLitFlat("Pebbles", "#9AA3A6", 0f, 0.16f);
            materials["GoldVein"] = CreateLitFlat("GoldVein", "#9C7A34", 0.25f, 0.35f, 1f, new Color(0.24f, 0.16f, 0.04f));
            materials["PadHighlight"] = CreateUnlitMaterial("PadHighlight", "#58A6E8", 0.55f);
            materials["GhostFree"] = CreateUnlitMaterial("GhostFree", "#49A7FF", 0.62f);
            materials["GhostBlocked"] = CreateUnlitMaterial("GhostBlocked", "#E2574C", 0.62f);
            materials["RemovalHighlight"] = CreateUnlitMaterial("RemovalHighlight", "#E2574C", 0.88f);

            // Particle materials.
            materials["ParticleDirt"] = CreateParticleMaterial("ParticleDirt", ParticleTexFolder + "dirt_01.png");
            materials["ParticleDirt2"] = CreateParticleMaterial("ParticleDirt2", ParticleTexFolder + "dirt_02.png");
            materials["ParticleSpark"] = CreateParticleMaterial("ParticleSpark", ParticleTexFolder + "spark_01.png");
            materials["ParticleStar"] = CreateParticleMaterial("ParticleStar", ParticleTexFolder + "star_01.png");
            materials["ParticleGlow"] = CreateParticleMaterial("ParticleGlow", ParticleTexFolder + "light_02.png");
            materials["ParticleFlame"] = CreateParticleMaterial("ParticleFlame", ParticleTexFolder + "flame_01.png");
            materials["ParticleSmoke"] = CreateParticleMaterial("ParticleSmoke", ParticleTexFolder + "smoke_01.png");

            AssetDatabase.SaveAssets();
            return materials;
        }

        private static Dictionary<string, Material> BuildPalette(Dictionary<string, Material> materials)
        {
            var palette = new Dictionary<string, Material>
            {
                { "wood", materials["Wood"] }, { "woodDark", materials["WoodDark"] }, { "woodInner", materials["WoodInner"] },
                { "woodBark", materials["Bark"] }, { "woodBirch", materials["Birch"] }, { "woodBarkDark", materials["BarkDark"] },
                { "leafsGreen", materials["LeafGreen"] }, { "leafsDark", materials["LeafDark"] }, { "leafsFall", materials["LeafFall"] },
                { "grass", materials["Grass"] }, { "dirt", materials["Dirt"] }, { "stone", materials["Stone"] },
                { "colorYellow", materials["ColorYellow"] }, { "colorPurple", materials["ColorPurple"] },
                { "colorRed", materials["ColorRed"] }, { "colorRedDark", materials["ColorRedDark"] }, { "colorTan", materials["ColorTan"] },
                { "_defaultMat", materials["DefaultMat"] },
                // Quaternius props (Poly Pizza).
                { "DarkWood", materials["Wood"] }, { "Red", materials["AccentRed"] }, { "Grey", materials["Iron"] },
                { "Black", materials["IronDark"] }, { "Metal", materials["IronDark"] }, { "Stone_Dark", materials["StoneDark"] },
                { "Stone_Light", materials["Stone"] }, { "WoodSide", materials["WoodInner"] }, { "Atlas", materials["Gold"] },
                { "Green", materials["TentGreen"] }, { "LightGreen", materials["TentLight"] },
                // Deposits (cell colours).
                { "DepositSand", materials["DepositSand"] }, { "DepositGravel", materials["DepositGravel"] }
            };
            return palette;
        }

        private static Material CreateLitMaterial(string name, string hex, float metallic, float smoothness, float alpha = 1f)
        {
            Material material = GetOrCreateMaterial(name, LitShaderName);
            Color color = ParseColor(hex);
            color.a = alpha;
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetTexture("_BaseMap", null);
            material.DisableKeyword("_NORMALMAP");
            material.DisableKeyword("_EMISSION");
            material.enableInstancing = true;
            ApplySurface(material, alpha < 1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateLitFlat(string name, string hex, float metallic, float smoothness, float alpha = 1f, Color? emission = null)
        {
            Material material = CreateLitMaterial(name, hex, metallic, smoothness, alpha);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateLitTextured(string name, string tintHex, string colorTexPath, string normalTexPath, Vector2 tiling, float smoothness, float metallic)
        {
            Material material = GetOrCreateMaterial(name, LitShaderName);
            Texture2D colorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(colorTexPath);
            Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalTexPath);
            if (colorTex == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] Texture missing: " + colorTexPath);
            }

            Color color = ParseColor(tintHex);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            material.SetTexture("_BaseMap", colorTex);
            material.SetTexture("_MainTex", colorTex);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTextureScale("_MainTex", tiling);
            if (normalTex != null)
            {
                material.SetTexture("_BumpMap", normalTex);
                material.SetTextureScale("_BumpMap", tiling);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.DisableKeyword("_NORMALMAP");
            }

            material.DisableKeyword("_EMISSION");
            ApplySurface(material, false);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateParticleMaterial(string name, string texturePath)
        {
            Shader shader = Shader.Find(ParticleShaderName);
            if (shader == null)
            {
                shader = Shader.Find(UnlitShaderName);
            }

            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] Particle texture missing: " + texturePath);
            }

            material.SetTexture("_MainTex", texture);
            material.SetColor("_Color", Color.white);
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateUnlitMaterial(string name, string hex, float alpha)
        {
            Material material = GetOrCreateMaterial(name, UnlitShaderName);
            Color color = ParseColor(hex);
            color.a = alpha;
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_AlphaClip", 0f);
            ApplySurface(material, alpha < 1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material GetOrCreateMaterial(string name, string shaderName)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
                Debug.LogWarning("[Act01SceneBuilder] Shader not found: " + shaderName + ", using fallback for " + name);
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.name = name;
            return material;
        }

        private static void ApplySurface(Material material, bool transparent)
        {
            if (transparent)
            {
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                material.SetOverrideTag("RenderType", "Opaque");
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_ZWrite", 1f);
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Geometry;
            }
        }

        private static Color ParseColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(leaf))
            {
                return;
            }

            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void AddUrpCameraData(GameObject cameraObject)
        {
            Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (type != null && cameraObject.GetComponent(type) == null)
            {
                cameraObject.AddComponent(type);
            }
        }

        private static void EnablePostProcessing(GameObject cameraObject)
        {
            Type camType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (camType == null)
            {
                return;
            }

            Component data = cameraObject.GetComponent(camType) ?? cameraObject.AddComponent(camType);
            PropertyInfo property = camType.GetProperty("renderPostProcessing");
            if (property != null && property.CanWrite)
            {
                property.SetValue(data, true);
            }
            else
            {
                FieldInfo field = camType.GetField("m_RenderPostProcessing", BindingFlags.Instance | BindingFlags.NonPublic);
                field?.SetValue(data, true);
            }

            EditorUtility.SetDirty(data);
        }

        /// <summary>
        /// Global URP post-processing volume (GDD 15.5: light bloom for gold, soft vignette).
        /// Created via reflection because Game.Editor references only Game.Runtime, not the URP assemblies.
        /// </summary>
        private static void BuildPostProcessing(Transform parent)
        {
            Type profileType = Type.GetType("UnityEngine.Rendering.VolumeProfile, Unity.RenderPipelines.Core.Runtime");
            Type volumeType = Type.GetType("UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime");
            if (profileType == null || volumeType == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] URP Volume types not found: post-processing profile skipped.");
                return;
            }

            const string profilePath = "Assets/_Project/Settings/StagePostProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath(profilePath, profileType) as ScriptableObject;
            bool created = false;
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance(profileType);
                AssetDatabase.CreateAsset(profile, profilePath);
                created = true;
            }

            if (created)
            {
                MethodInfo add = profileType.GetMethod("Add", new[] { typeof(Type), typeof(bool) }) ?? profileType.GetMethod("Add", new[] { typeof(Type) });
                ScriptableObject bloom = AddVolumeOverride(profile, add, "UnityEngine.Rendering.Universal.Bloom, Unity.RenderPipelines.Universal.Runtime");
                SetVolumeParameter(bloom, "intensity", 0.38f);
                SetVolumeParameter(bloom, "threshold", 0.95f);
                SetVolumeParameter(bloom, "scatter", 0.55f);

                ScriptableObject vignette = AddVolumeOverride(profile, add, "UnityEngine.Rendering.Universal.Vignette, Unity.RenderPipelines.Universal.Runtime");
                SetVolumeParameter(vignette, "intensity", 0.2f);
                SetVolumeParameter(vignette, "smoothness", 0.38f);

                EditorUtility.SetDirty(profile);
            }

            var volumeObject = new GameObject("PostVolume");
            volumeObject.transform.SetParent(parent, false);
            Component volume = volumeObject.AddComponent(volumeType);
            PropertyInfo isGlobal = volumeType.GetProperty("isGlobal");
            isGlobal?.SetValue(volume, true);
            PropertyInfo sharedProfile = volumeType.GetProperty("sharedProfile");
            if (sharedProfile != null && sharedProfile.CanWrite)
            {
                sharedProfile.SetValue(volume, profile);
            }
            else
            {
                FieldInfo profileField = volumeType.GetField("m_SharedProfile", BindingFlags.Instance | BindingFlags.NonPublic) ?? volumeType.GetField("sharedProfile", BindingFlags.Instance | BindingFlags.Public);
                profileField?.SetValue(volume, profile);
            }

            FieldInfo priority = volumeType.GetField("priority", BindingFlags.Instance | BindingFlags.Public);
            priority?.SetValue(volume, 0f);
        }

        private static ScriptableObject AddVolumeOverride(ScriptableObject profile, MethodInfo add, string componentTypeName)
        {
            if (add == null)
            {
                return null;
            }

            Type componentType = Type.GetType(componentTypeName);
            if (componentType == null)
            {
                return null;
            }

            object result = add.GetParameters().Length == 2
                ? add.Invoke(profile, new object[] { componentType, true })
                : add.Invoke(profile, new object[] { componentType });
            if (result is ScriptableObject component)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
                return component;
            }

            return null;
        }

        private static void SetVolumeParameter(ScriptableObject component, string fieldName, float value)
        {
            if (component == null)
            {
                return;
            }

            FieldInfo field = component.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
            object parameter = field?.GetValue(component);
            if (parameter == null)
            {
                return;
            }

            MethodInfo overrideMethod = parameter.GetType().GetMethod("Override", new[] { typeof(float) });
            if (overrideMethod != null)
            {
                overrideMethod.Invoke(parameter, new object[] { value });
                return;
            }

            PropertyInfo valueProperty = parameter.GetType().GetProperty("value");
            if (valueProperty != null && valueProperty.CanWrite)
            {
                valueProperty.SetValue(parameter, value);
            }
        }

        private static void AddUrpLightData(GameObject lightObject)
        {
            Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalLightData, Unity.RenderPipelines.Universal.Runtime");
            if (type != null && lightObject.GetComponent(type) == null)
            {
                lightObject.AddComponent(type);
            }
        }

        // ------------------------------------------------------------------ Model helpers

        private static GameObject LoadAsset(string assetPath)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] Model missing: " + assetPath);
            }

            return asset;
        }

        private static string CleanMaterialName(string name)
        {
            string cleaned = name.Replace(" (Instance)", string.Empty).Trim();
            int space = cleaned.IndexOf(' ');
            if (space > 0)
            {
                cleaned = cleaned.Substring(0, space);
            }

            return cleaned;
        }

        private static Material ResolveMaterial(Material source, Dictionary<string, Material> palette, Material fallback)
        {
            if (source != null)
            {
                string key = CleanMaterialName(source.name);
                if (palette.TryGetValue(key, out Material material))
                {
                    return material;
                }
            }

            return fallback;
        }

        private static Bounds ComputeBounds(GameObject instance)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return new Bounds(instance.transform.position, Vector3.zero);
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }

        /// <summary>
        /// Instantiates a model, scales it to the target height, puts its base at position and
        /// remaps its materials to the pilot palette. Models are decor only: colliders are stripped.
        /// </summary>
        private static GameObject PlaceModel(Transform parent, string assetPath, string name, Vector3 position, float targetHeight, float yawDegrees, Dictionary<string, Material> palette, Material fallback, bool castShadows = true, bool addBoxCollider = false)
        {
            GameObject prefab = LoadAsset(assetPath);
            if (prefab == null)
            {
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            instance.transform.localScale = Vector3.one;

            Bounds bounds = ComputeBounds(instance);
            float scale = targetHeight > 0f && bounds.size.y > 1e-4f ? targetHeight / bounds.size.y : 1f;
            instance.transform.localScale = Vector3.one * scale;

            bounds = ComputeBounds(instance);
            Vector3 shift = new Vector3(
                position.x - ((bounds.min.x + bounds.max.x) * 0.5f),
                position.y - bounds.min.y,
                position.z - ((bounds.min.z + bounds.max.z) * 0.5f));
            instance.transform.position += shift;

            ApplyPalette(instance, palette, fallback, castShadows, true);
            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            if (addBoxCollider)
            {
                // Simple solid box for big decor (rocks, camp props): the player must not walk inside them.
                // Kept as an unscaled sibling so the box matches the model's world bounds.
                Bounds solid = ComputeBounds(instance);
                var colliderObject = new GameObject(name + "_Collider");
                colliderObject.transform.SetParent(parent, false);
                colliderObject.transform.position = solid.center;
                colliderObject.transform.rotation = Quaternion.identity;
                BoxCollider box = colliderObject.AddComponent<BoxCollider>();
                box.size = new Vector3(solid.size.x * 0.82f, solid.size.y, solid.size.z * 0.82f);
            }

            return instance;
        }

        private static void AddTrunkCollider(Transform parent, string name, Vector3 basePosition, float treeHeight)
        {
            var colliderObject = new GameObject(name + "_TrunkCollider");
            colliderObject.transform.SetParent(parent, false);
            float radius = 0.24f + (treeHeight * 0.022f);
            float height = Mathf.Clamp(treeHeight * 0.62f, 1.6f, 3.6f);
            colliderObject.transform.position = basePosition + (Vector3.up * (height * 0.5f));
            CapsuleCollider capsule = colliderObject.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = height;
        }

        private static void ApplyPalette(GameObject instance, Dictionary<string, Material> palette, Material fallback, bool castShadows, bool receiveShadows)
        {
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] assigned = renderer.sharedMaterials;
                for (int i = 0; i < assigned.Length; i++)
                {
                    assigned[i] = ResolveMaterial(assigned[i], palette, fallback);
                }

                renderer.sharedMaterials = assigned;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = receiveShadows;
            }
        }

        // ------------------------------------------------------------------ World

        private static void BuildTerrain(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            // South bank: top at y = 0, z from -6 to 2.5.
            CreateBox(parent, "SouthBank", new Vector3(RiverCenterX, -0.25f, -1.75f), new Vector3(RiverSizeX, 0.5f, 8.5f), materials["Earth"], true);
            // Beach strip along the water edge (visual only).
            CreateBox(parent, "BeachStrip", new Vector3(RiverCenterX, -0.003f, 1.95f), new Vector3(RiverSizeX - 0.02f, 0.018f, 1.1f), materials["SandStrip"], false);
            // River bed: top at y = -0.30, z from 2.5 to 11.5.
            CreateBox(parent, "RiverBed", new Vector3(RiverCenterX, -0.65f, RiverCenterZ), new Vector3(RiverSizeX, 0.7f, RiverSizeZ), materials["RiverBed"], true);
            // Far bank: calm earthen bank face with a grassy turf lip on top (collider matches the visible face,
            // so the player stops at the bank instead of walking inside decor rocks).
            CreateBox(parent, "NorthBank", new Vector3(RiverCenterX, 0.325f, 12.25f), new Vector3(RiverSizeX, 1.35f, 1.9f), materials["BankEarth"], true);
            // North bank top is walkable: it now carries a collider and reaches the old roots (rich pocket, z up to 16.25).
            CreateBox(parent, "NorthBankTop", new Vector3(RiverCenterX, NorthBankTopY - 0.04f, 13.75f), new Vector3(RiverSizeX, 0.08f, 5.0f), materials["NorthBank"], true);

            // Wooden plank ramp at the east end: the way up to the north bank and the old roots.
            // It starts on the river bed (y = -0.30) and meets the north bank top (y = 1.04) at z ~ 11.3.
            CreateBox(parent, "NorthRamp", new Vector3(16.5f, 0.37f, 10.25f), new Vector3(2.3f, 0.2f, 2.72f), materials["Wood"], true, Quaternion.Euler(-33.5f, 0f, 0f));
            CreateBox(parent, "NorthRampRailA", new Vector3(15.46f, 0.58f, 10.25f), new Vector3(0.12f, 0.26f, 2.72f), materials["WoodDark"], false, Quaternion.Euler(-33.5f, 0f, 0f));
            CreateBox(parent, "NorthRampRailB", new Vector3(17.54f, 0.58f, 10.25f), new Vector3(0.12f, 0.26f, 2.72f), materials["WoodDark"], false, Quaternion.Euler(-33.5f, 0f, 0f));

            // Second ramp in the Porog (Act 2) so the north bank east of the jam is reachable without walking back.
            CreateBox(parent, "NorthRampEast", new Vector3(44.5f, 0.37f, 10.25f), new Vector3(2.3f, 0.2f, 2.72f), materials["Wood"], true, Quaternion.Euler(-33.5f, 0f, 0f));
            CreateBox(parent, "NorthRampEastRailA", new Vector3(43.46f, 0.58f, 10.25f), new Vector3(0.12f, 0.26f, 2.72f), materials["WoodDark"], false, Quaternion.Euler(-33.5f, 0f, 0f));
            CreateBox(parent, "NorthRampEastRailB", new Vector3(45.54f, 0.58f, 10.25f), new Vector3(0.12f, 0.26f, 2.72f), materials["WoodDark"], false, Quaternion.Euler(-33.5f, 0f, 0f));

            // Water surface visual (no collider).
            CreateBox(parent, "WaterSurface", new Vector3(RiverCenterX, WaterSurfaceY, RiverCenterZ), new Vector3(RiverSizeX - 0.04f, 0.02f, RiverSizeZ - 0.04f), materials["Water"], false);
            // Thin foam lines at the water edges.
            CreateBox(parent, "FoamSouth", new Vector3(RiverCenterX, -0.068f, 2.52f), new Vector3(RiverSizeX - 0.2f, 0.008f, 0.12f), materials["Foam"], false);
            CreateBox(parent, "FoamNorth", new Vector3(RiverCenterX, -0.068f, 11.45f), new Vector3(RiverSizeX - 0.2f, 0.008f, 0.14f), materials["Foam"], false);

            // A few half-buried rocks at the foot of the far bank break the straight wall line
            // (they sit just behind the bank collider face, so no separate colliders are needed).
            string[] bankRocks = { "rock_largeA", "rock_largeC", "rock_largeE", "rock_smallC", "rock_largeA", "rock_largeE", "rock_largeC", "rock_smallC", "rock_largeA", "rock_largeC", "rock_smallC", "rock_largeE", "rock_largeC", "rock_smallC" };
            float[] bankRockX = { -9.8f, -6.2f, -2.4f, 1.2f, 5.0f, 8.8f, 12.6f, 14.4f, 21.5f, 26.5f, 31.5f, 36.5f, 40.5f, 46.8f };
            float[] bankRockH = { 1.05f, 1.2f, 0.9f, 0.85f, 1.15f, 0.95f, 1.2f, 1.0f, 1.0f, 1.2f, 0.9f, 1.1f, 1.15f, 1.0f };
            float[] bankRockYaw = { 20f, 140f, 260f, 75f, 300f, 185f, 40f, 230f, 45f, 200f, 320f, 110f, 240f, 15f };
            for (int i = 0; i < bankRockX.Length; i++)
            {
                PlaceModel(parent, KenneyModelFolder + bankRocks[i] + ".fbx", "BankRock_" + i, new Vector3(bankRockX[i], RiverBedTopY, 12.12f), bankRockH[i], bankRockYaw[i], palette, materials["Stone"]);
            }

            // Invisible boundaries around the playable rectangle.
            CreateInvisibleWall(parent, "Boundary_West", new Vector3(-12.5f, 1.9f, 5f), new Vector3(1f, 5f, 26f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_East", new Vector3(48.5f, 1.9f, 5f), new Vector3(1f, 5f, 26f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_South", new Vector3(RiverCenterX, 1.5f, -6.5f), new Vector3(RiverSizeX + 4f, 4f, 1f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_North", new Vector3(RiverCenterX, 3f, 16.75f), new Vector3(RiverSizeX + 4f, 6f, 1f), Quaternion.identity);
        }

        private static WaterZone BuildWaterZone()
        {
            var zoneObject = new GameObject("WaterZone");
            WaterZone zone = zoneObject.AddComponent<WaterZone>();
            zone.Configure(RiverCenterX, RiverCenterZ, RiverSizeX, RiverSizeZ);
            return zone;
        }

        private static void BuildCamp(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var camp = new GameObject("Camp").transform;
            camp.SetParent(parent, false);

            Material fallback = materials["DefaultMat"];
            PlaceModel(camp, QuaterniusModelFolder + "Tent.obj", "Tent", new Vector3(-10.0f, 0f, -3.8f), 1.85f, 28f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "Barrel.obj", "Barrel", new Vector3(-8.5f, 0f, -4.8f), 0.95f, 15f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "Crate.obj", "Crate", new Vector3(-7.8f, 0f, -4.4f), 0.6f, -20f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "TreeStumpMoss.obj", "Stump", new Vector3(-7.2f, 0f, -3.8f), 0.5f, 40f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "Bonfire.obj", "Bonfire", new Vector3(-8.2f, 0f, -2.3f), 0.24f, 0f, palette, fallback);
            PlaceModel(camp, KenneyModelFolder + "log.fbx", "SitLog", new Vector3(-9.2f, 0f, -2.2f), 0.34f, 96f, palette, fallback, true, true);

            // Warm campfire light.
            var fireLightObject = new GameObject("CampfireLight");
            fireLightObject.transform.SetParent(camp, false);
            fireLightObject.transform.position = new Vector3(-8.2f, 0.5f, -2.3f);
            Light fireLight = fireLightObject.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.6f, 0.28f);
            fireLight.intensity = 2.4f;
            fireLight.range = 7f;
            fireLight.shadows = LightShadows.None;
            AddUrpLightData(fireLightObject);
        }

        private static void BuildTreesAndRocks(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var decor = new GameObject("Decor").transform;
            decor.SetParent(parent, false);
            Material fallback = materials["DefaultMat"];

            // Hand-placed trees on the south bank (x, z, model, height, yaw).
            (float x, float z, string model, float h, float yaw)[] southTrees =
            {
                (-11.3f, -4.4f, "tree_tall", 7.2f, 20f), (-11.2f, 0.9f, "tree_simple_fall", 4.6f, 110f),
                (-6.1f, -5.25f, "tree_oak", 5.8f, 200f), (-2.6f, -5.3f, "tree_default_fall", 5.4f, 75f),
                (0.9f, -5.2f, "tree_tall", 6.6f, 300f), (4.2f, -5.3f, "tree_oak_fall", 5.6f, 160f),
                (7.6f, -5.2f, "tree_default", 5.8f, 40f), (10.9f, -5.2f, "tree_detailed", 6.2f, 250f),
                (14.0f, -4.8f, "tree_oak", 6.0f, 130f), (16.6f, -3.9f, "tree_tall", 6.8f, 10f),
                (16.7f, 0.9f, "tree_default_fall", 5.2f, 88f)
            };
            for (int i = 0; i < southTrees.Length; i++)
            {
                var t = southTrees[i];
                var basePosition = new Vector3(t.x, 0f, t.z);
                PlaceModel(decor, KenneyModelFolder + t.model + ".fbx", "Tree_S" + i, basePosition, t.h, t.yaw, palette, fallback);
                AddTrunkCollider(decor, "Tree_S" + i, basePosition, t.h);
            }

            // Far bank trees standing on top of the north bank (set back so they frame the skyline without crowding).
            (float x, float z, string model, float h, float yaw)[] northTrees =
            {
                (-10.6f, 14.15f, "tree_tall", 6.2f, 15f), (-7.2f, 13.95f, "tree_default", 5.2f, 220f),
                (-3.8f, 14.25f, "tree_oak_fall", 5.0f, 60f), (0.0f, 14.05f, "tree_oak", 5.6f, 140f),
                (4.0f, 14.25f, "tree_tall", 6.0f, 280f), (7.8f, 14.05f, "tree_detailed", 5.2f, 95f),
                (11.6f, 14.15f, "tree_default_fall", 5.0f, 310f), (15.2f, 14.05f, "tree_oak", 5.4f, 185f),
                (17.4f, 14.25f, "tree_simple", 4.6f, 25f)
            };
            for (int i = 0; i < northTrees.Length; i++)
            {
                var t = northTrees[i];
                var northBase = new Vector3(t.x, NorthBankTopY, t.z);
                PlaceModel(decor, KenneyModelFolder + t.model + ".fbx", "Tree_N" + i, northBase, t.h, t.yaw, palette, fallback);
                AddTrunkCollider(decor, "Tree_N" + i, northBase, t.h);
            }

            // Old roots on the north bank: a big oak and an old stump frame the hidden rich pocket.
            var oldOakBase = new Vector3(2.35f, NorthBankTopY, 15.55f);
            PlaceModel(decor, KenneyModelFolder + "tree_oak.fbx", "OldOak_Roots", oldOakBase, 7.4f, 205f, palette, fallback);
            AddTrunkCollider(decor, "OldOak_Roots", oldOakBase, 7.4f);
            PlaceModel(decor, KenneyModelFolder + "stump_old.fbx", "Stump_Roots", new Vector3(6.95f, NorthBankTopY, 15.15f), 0.72f, 15f, palette, fallback, true, true);
            PlaceModel(decor, KenneyModelFolder + "log_large.fbx", "Log_Roots", new Vector3(8.2f, NorthBankTopY, 15.7f), 0.42f, 118f, palette, fallback, true, true);

            // Big rocks and logs (hand placed).
            (float x, float y, float z, string model, float h, float yaw)[] fixedRocks =
            {
                (14.7f, 0f, -2.0f, "rock_largeC", 1.15f, 30f), (-4.3f, 0f, -4.6f, "rock_largeE", 0.95f, 200f),
                (11.7f, 0f, -4.6f, "rock_largeA", 0.9f, 75f), (15.9f, 0f, 1.6f, "rock_smallC", 0.7f, 12f),
                (-10.9f, 0f, 1.75f, "rock_largeC", 0.8f, 140f), (-0.1f, 0f, -1.9f, "rock_smallA", 0.42f, 50f),
                (5.8f, 0f, -2.9f, "rock_smallE", 0.4f, 15f), (8.7f, 0f, -2.4f, "rock_smallFlatA", 0.3f, 80f),
                // Rocks in the water near the shore.
                (3.5f, RiverBedTopY, 3.15f, "rock_smallE", 0.55f, 25f), (9.8f, RiverBedTopY, 3.05f, "rock_smallC", 0.6f, 140f),
                (12.7f, RiverBedTopY, 2.95f, "rock_smallFlatA", 0.5f, 60f), (-1.4f, RiverBedTopY, 3.6f, "rock_smallA", 0.48f, 100f),
                (-6.8f, RiverBedTopY, 4.5f, "rock_smallC", 0.45f, 10f)
            };
            for (int i = 0; i < fixedRocks.Length; i++)
            {
                var r = fixedRocks[i];
                PlaceModel(decor, KenneyModelFolder + r.model + ".fbx", "Rock_" + i, new Vector3(r.x, r.y, r.z), r.h, r.yaw, palette, fallback, true, true);
            }

            PlaceModel(decor, KenneyModelFolder + "stump_old.fbx", "Stump_Old", new Vector3(16.1f, 0f, 0.45f), 0.55f, 30f, palette, fallback, true, true);
            PlaceModel(decor, KenneyModelFolder + "stump_round.fbx", "Stump_Round", new Vector3(-4.9f, 0f, -3.4f), 0.42f, 110f, palette, fallback, true, true);
            PlaceModel(decor, KenneyModelFolder + "log_large.fbx", "Log_Large", new Vector3(13.0f, 0f, -4.2f), 0.45f, 20f, palette, fallback, true, true);
            PlaceModel(decor, KenneyModelFolder + "log_stack.fbx", "Log_Stack", new Vector3(-11.0f, 0f, -2.1f), 0.55f, 65f, palette, fallback, true, true);

            // Lily pads on the water near the far bank.
            (float x, float z, string model, float h, float yaw)[] lilies =
            {
                (13.2f, 4.4f, "lily_large", 0.035f, 0f), (13.9f, 4.9f, "lily_small", 0.03f, 70f),
                (12.8f, 5.2f, "lily_small", 0.03f, 150f), (-8.6f, 5.6f, "lily_large", 0.035f, 40f),
                (-7.9f, 6.1f, "lily_small", 0.03f, 200f), (7.2f, 8.6f, "lily_large", 0.035f, 110f)
            };
            for (int i = 0; i < lilies.Length; i++)
            {
                var l = lilies[i];
                PlaceModel(decor, KenneyModelFolder + l.model + ".fbx", "Lily_" + i, new Vector3(l.x, -0.069f, l.z), l.h, l.yaw, palette, fallback, false);
            }

            // Deterministic scatter for bushes, grass, flowers, mushrooms and small rocks.
            var rng = new System.Random(2026);
            var blocked = new List<Rect>
            {
                new Rect(-12.2f, -5.9f, 5.7f, 4.9f),   // camp
                new Rect(-10.0f, -1.5f, 8.0f, 4.3f),   // west deposit
                new Rect(-1.1f, -1.5f, 8.0f, 4.3f),    // mid deposit
                new Rect(7.8f, -1.5f, 8.0f, 4.3f),     // east deposit
                new Rect(-1.75f, -2.9f, 2.5f, 1.9f),   // pad 1
                new Rect(5.25f, -2.9f, 2.5f, 1.9f),    // pad 2
                new Rect(11.65f, -2.9f, 2.5f, 1.9f)    // pad 3
            };
            var spawn = new Vector3(-7.0f, 0f, -5.2f);

            string[] bushModels = { "plant_bush", "plant_bushDetailed", "plant_bushSmall" };
            ScatterModels(decor, rng, blocked, spawn, "Bush", bushModels, 16, -11.6f, 17.4f, -5.75f, 2.1f, 0.5f, 0.95f, palette, fallback, 1.2f);
            ScatterModels(decor, rng, blocked, spawn, "Grass", new[] { "grass", "grass_large", "grass_leafs" }, 52, -11.6f, 17.4f, -5.8f, 2.3f, 0.22f, 0.38f, palette, fallback, 0.35f);
            ScatterModels(decor, rng, blocked, spawn, "Flower", new[] { "flower_yellowA", "flower_purpleA", "flower_redA" }, 18, -11.6f, 17.4f, -5.8f, 2.2f, 0.24f, 0.34f, palette, fallback, 0.4f);
            ScatterModels(decor, rng, blocked, spawn, "Mushroom", new[] { "mushroom_red", "mushroom_tan" }, 9, -11.4f, 17.2f, -5.8f, -2.0f, 0.14f, 0.22f, palette, fallback, 0.6f);
            ScatterModels(decor, rng, blocked, spawn, "Pebble", new[] { "rock_smallA", "rock_smallC", "rock_smallE", "rock_smallF", "stone_smallA" }, 14, -11.4f, 17.2f, 0.2f, 2.35f, 0.18f, 0.36f, palette, fallback, 0.8f);

            // Vegetation on top of the far bank, behind the boulders.
            var northRng = new System.Random(777);
            for (int i = 0; i < 16; i++)
            {
                float x = -11.4f + (float)(northRng.NextDouble() * 28.6);
                float z = 11.75f + (float)(northRng.NextDouble() * 2.6);
                if (IsNorthScatterBlocked(x, z))
                {
                    continue;
                }

                PlaceModel(decor, KenneyModelFolder + bushModels[i % bushModels.Length] + ".fbx", "Bush_N" + i, new Vector3(x, NorthBankTopY, z), 0.55f + (float)(northRng.NextDouble() * 0.4), (float)(northRng.NextDouble() * 360.0), palette, fallback);
            }

            for (int i = 0; i < 26; i++)
            {
                float x = -11.4f + (float)(northRng.NextDouble() * 28.6);
                float z = 11.65f + (float)(northRng.NextDouble() * 2.8);
                if (IsNorthScatterBlocked(x, z))
                {
                    continue;
                }

                PlaceModel(decor, KenneyModelFolder + new[] { "grass", "grass_large", "grass_leafs" }[i % 3] + ".fbx", "Grass_N" + i, new Vector3(x, NorthBankTopY, z), 0.26f + (float)(northRng.NextDouble() * 0.12), (float)(northRng.NextDouble() * 360.0), palette, fallback);
            }

            // Extra greenery deeper on the north bank around the old roots (kept clear of the rich pocket and ramp landing).
            for (int i = 0; i < 18; i++)
            {
                float x = -11.0f + (float)(northRng.NextDouble() * 28.0);
                float z = 14.5f + (float)(northRng.NextDouble() * 1.6);
                if (IsNorthScatterBlocked(x, z))
                {
                    continue;
                }

                string model = i % 3 == 0 ? bushModels[i % bushModels.Length] : new[] { "grass", "grass_large", "grass_leafs" }[i % 3];
                float height = i % 3 == 0 ? 0.5f + (float)(northRng.NextDouble() * 0.3) : 0.24f + (float)(northRng.NextDouble() * 0.12);
                PlaceModel(decor, KenneyModelFolder + model + ".fbx", "NorthDeep_" + i, new Vector3(x, NorthBankTopY, z), height, (float)(northRng.NextDouble() * 360.0), palette, fallback);
            }

            // ------------------------------------------------------------------ Act 2 "Porog" decor (full version)
            // The Verkhovye scatter above stays untouched (same rng seed and ranges); the eastern valley gets its own pass.
            (float x, float z, string model, float h, float yaw)[] porogSouthTrees =
            {
                (21.2f, -4.4f, "tree_tall", 6.8f, 40f), (25.0f, -5.3f, "tree_oak", 5.8f, 170f),
                (29.2f, -5.35f, "tree_default_fall", 5.6f, 80f),
                (38.9f, -5.3f, "tree_tall", 6.4f, 15f), (43.2f, -5.25f, "tree_oak_fall", 5.6f, 140f),
                (46.0f, -4.2f, "tree_simple_fall", 4.8f, 300f)
            };
            for (int i = 0; i < porogSouthTrees.Length; i++)
            {
                var t = porogSouthTrees[i];
                var basePosition = new Vector3(t.x, 0f, t.z);
                PlaceModel(decor, KenneyModelFolder + t.model + ".fbx", "Tree_PorogS" + i, basePosition, t.h, t.yaw, palette, fallback);
                AddTrunkCollider(decor, "Tree_PorogS" + i, basePosition, t.h);
            }

            (float x, float z, string model, float h, float yaw)[] porogNorthTrees =
            {
                (21.5f, 14.15f, "tree_default", 5.2f, 40f), (25.8f, 14.05f, "tree_tall", 6.0f, 200f),
                (29.8f, 14.2f, "tree_oak_fall", 5.2f, 110f), (34.6f, 14.1f, "tree_detailed", 5.4f, 320f),
                (38.8f, 14.2f, "tree_default", 5.0f, 70f), (42.8f, 14.1f, "tree_oak", 5.4f, 230f),
                (46.2f, 14.2f, "tree_tall", 5.8f, 10f)
            };
            for (int i = 0; i < porogNorthTrees.Length; i++)
            {
                var t = porogNorthTrees[i];
                var northBase = new Vector3(t.x, NorthBankTopY, t.z);
                PlaceModel(decor, KenneyModelFolder + t.model + ".fbx", "Tree_PorogN" + i, northBase, t.h, t.yaw, palette, fallback);
                AddTrunkCollider(decor, "Tree_PorogN" + i, northBase, t.h);
            }

            (float x, float y, float z, string model, float h, float yaw)[] porogRocks =
            {
                (46.6f, 0f, 1.5f, "rock_largeC", 1.05f, 60f), (19.8f, 0f, -5.4f, "rock_smallE", 0.5f, 25f),
                (28.3f, 0f, -5.35f, "rock_smallC", 0.55f, 130f), (23.0f, RiverBedTopY, 5.3f, "rock_smallA", 0.5f, 70f),
                (35.2f, RiverBedTopY, 5.6f, "rock_smallE", 0.55f, 190f), (45.0f, RiverBedTopY, 5.2f, "rock_smallC", 0.6f, 300f),
                (24.0f, 0f, -5.5f, "log_large", 0.42f, 85f), (40.4f, 0f, -5.45f, "stump_old", 0.6f, 20f)
            };
            for (int i = 0; i < porogRocks.Length; i++)
            {
                var r = porogRocks[i];
                PlaceModel(decor, KenneyModelFolder + r.model + ".fbx", "Rock_Porog" + i, new Vector3(r.x, r.y, r.z), r.h, r.yaw, palette, fallback, true, true);
            }

            (float x, float z, string model, float h, float yaw)[] porogLilies =
            {
                (24.0f, 5.4f, "lily_large", 0.035f, 30f), (25.2f, 6.1f, "lily_small", 0.03f, 110f),
                (33.5f, 7.2f, "lily_large", 0.035f, 170f), (41.5f, 6.0f, "lily_small", 0.03f, 60f),
                (44.5f, 8.0f, "lily_large", 0.035f, 220f)
            };
            for (int i = 0; i < porogLilies.Length; i++)
            {
                var l = porogLilies[i];
                PlaceModel(decor, KenneyModelFolder + l.model + ".fbx", "Lily_Porog" + i, new Vector3(l.x, -0.069f, l.z), l.h, l.yaw, palette, fallback, false);
            }

            var porogRng = new System.Random(3026);
            var porogBlocked = new List<Rect>
            {
                // Gold Mountain footprint (9 x 9 cells of 0.75 m centred at 34, -1.6), kept clear of scatter.
                new Rect(30.5f, -5.1f, 7.0f, 7.0f),
                new Rect(23.5f, -4.05f, 1.4f, 0.95f),   // pad 4
                new Rect(41.7f, -4.05f, 1.4f, 0.95f)    // pad 5
            };
            var porogSpawn = new Vector3(22.0f, 0f, -5.6f);
            ScatterModels(decor, porogRng, porogBlocked, porogSpawn, "Bush_Porog", bushModels, 10, 19.6f, 46.8f, -5.7f, 2.1f, 0.5f, 0.95f, palette, fallback, 1.0f);
            ScatterModels(decor, porogRng, porogBlocked, porogSpawn, "Grass_Porog", new[] { "grass", "grass_large", "grass_leafs" }, 34, 19.6f, 46.8f, -5.7f, 2.3f, 0.22f, 0.38f, palette, fallback, 0.35f);
            ScatterModels(decor, porogRng, porogBlocked, porogSpawn, "Flower_Porog", new[] { "flower_yellowA", "flower_purpleA", "flower_redA" }, 12, 19.6f, 46.8f, -5.7f, 2.2f, 0.24f, 0.34f, palette, fallback, 0.4f);
            ScatterModels(decor, porogRng, porogBlocked, porogSpawn, "Pebble_Porog", new[] { "rock_smallA", "rock_smallC", "rock_smallE", "rock_smallF", "stone_smallA" }, 10, 19.6f, 46.8f, -5.6f, 2.35f, 0.18f, 0.36f, palette, fallback, 0.8f);

            // North bank vegetation east of the jam (frames the Porog skyline).
            var porogNorthRng = new System.Random(4026);
            for (int i = 0; i < 12; i++)
            {
                float x = 19.6f + (float)(porogNorthRng.NextDouble() * 27.2);
                float z = 11.75f + (float)(porogNorthRng.NextDouble() * 2.6);
                PlaceModel(decor, KenneyModelFolder + bushModels[i % bushModels.Length] + ".fbx", "Bush_PorogN" + i, new Vector3(x, NorthBankTopY, z), 0.55f + (float)(porogNorthRng.NextDouble() * 0.4), (float)(porogNorthRng.NextDouble() * 360.0), palette, fallback);
            }

            for (int i = 0; i < 22; i++)
            {
                float x = 19.6f + (float)(porogNorthRng.NextDouble() * 27.2);
                float z = 11.65f + (float)(porogNorthRng.NextDouble() * 4.5);
                PlaceModel(decor, KenneyModelFolder + new[] { "grass", "grass_large", "grass_leafs" }[i % 3] + ".fbx", "Grass_PorogN" + i, new Vector3(x, NorthBankTopY, z), 0.26f + (float)(porogNorthRng.NextDouble() * 0.12), (float)(porogNorthRng.NextDouble() * 360.0), palette, fallback);
            }
        }

        private static bool IsNorthScatterBlocked(float x, float z)
        {
            // Rich pocket and its roots area.
            if (x > 3.2f && x < 8.6f && z > 14.2f)
            {
                return true;
            }

            // Ramp landing (top of the ramp) and its approach.
            if (x > 15.0f && z < 13.4f)
            {
                return true;
            }

            return false;
        }

        private static Vector3 RandomPoint(System.Random rng, float minX, float maxX, float minZ, float maxZ)
        {
            float x = minX + ((float)rng.NextDouble() * (maxX - minX));
            float z = minZ + ((float)rng.NextDouble() * (maxZ - minZ));
            return new Vector3(x, 0f, z);
        }

        private static bool IsBlocked(Vector3 point, List<Rect> blocked, Vector3 spawn, float margin)
        {
            float dx = point.x - spawn.x;
            float dz = point.z - spawn.z;
            if ((dx * dx) + (dz * dz) < (1.7f * 1.7f))
            {
                return true;
            }

            for (int i = 0; i < blocked.Count; i++)
            {
                Rect r = blocked[i];
                if (point.x >= r.xMin - margin && point.x <= r.xMax + margin && point.z >= r.yMin - margin && point.z <= r.yMax + margin)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ScatterModels(Transform parent, System.Random rng, List<Rect> blocked, Vector3 spawn, string prefix, string[] models, int count, float minX, float maxX, float minZ, float maxZ, float heightMin, float heightMax, Dictionary<string, Material> palette, Material fallback, float margin)
        {
            int placed = 0;
            int attempts = 0;
            while (placed < count && attempts < count * 40)
            {
                attempts++;
                Vector3 point = RandomPoint(rng, minX, maxX, minZ, maxZ);
                if (IsBlocked(point, blocked, spawn, margin))
                {
                    continue;
                }

                string model = models[rng.Next(models.Length)];
                float height = heightMin + ((float)rng.NextDouble() * (heightMax - heightMin));
                float yaw = (float)(rng.NextDouble() * 360.0);
                PlaceModel(parent, KenneyModelFolder + model + ".fbx", prefix + "_" + placed, point, height, yaw, palette, fallback);
                placed++;
            }
        }

        /// <summary>
        /// Act 2 "Porog" entry: a wall of boulders across the valley at x ~ 18.75 (south bank, river, north bank).
        /// The gate root is switched off by GameSession once the 1 kg goal is completed; boulders are visual only,
        /// one invisible blocker carries the collision.
        /// </summary>
        private static GameObject BuildAct2Gate(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var gate = new GameObject("Act2Gate");
            gate.transform.SetParent(parent, false);
            CreateInvisibleWall(gate.transform, "GateBlocker", new Vector3(Act2GateX, 2.2f, 5.1f), new Vector3(0.9f, 5.5f, 23.2f), Quaternion.identity);

            (float x, float y, float z, string model, float h, float yaw)[] boulders =
            {
                (18.5f, 0f, -4.6f, "rock_largeA", 2.6f, 30f), (19.0f, 0f, -2.4f, "rock_largeC", 2.9f, 140f),
                (18.4f, 0f, -0.1f, "rock_largeE", 2.5f, 250f), (18.9f, 0f, 2.2f, "rock_largeA", 3.0f, 75f),
                (18.5f, 0f, 4.5f, "rock_largeC", 2.7f, 200f), (18.9f, 0f, 6.8f, "rock_largeE", 2.8f, 15f),
                (18.4f, 0f, 9.0f, "rock_largeA", 2.6f, 300f), (18.8f, 0f, 11.0f, "rock_largeC", 3.0f, 100f),
                (18.6f, NorthBankTopY, 13.4f, "rock_largeE", 2.6f, 60f), (18.9f, NorthBankTopY, 15.4f, "rock_largeA", 2.4f, 190f)
            };
            for (int i = 0; i < boulders.Length; i++)
            {
                var b = boulders[i];
                PlaceModel(gate.transform, KenneyModelFolder + b.model + ".fbx", "Jam_" + i, new Vector3(b.x, b.y, b.z), b.h, b.yaw, palette, materials["Stone"]);
            }

            return gate;
        }

        /// <summary>Act 1 mound strata from the top: loose sand, gravel and a pebbles base (all pan / shovel friendly).</summary>
        private static DepositDepthSpec[] BuildMoundDepthSpecs(BalanceConfig balance)
        {
            return new[]
            {
                new DepositDepthSpec(DepositMaterial.Sand, balance.CellPortionsMin, balance.CellPortionsMax, balance.CellPortionGoldMinDg, balance.CellPortionGoldMaxDg),
                new DepositDepthSpec(DepositMaterial.Gravel, balance.CellPortionsMin, balance.CellPortionsMax, balance.CellPortionGoldMinDg, balance.CellPortionGoldMaxDg),
                new DepositDepthSpec(DepositMaterial.Pebbles, balance.CellPortionsMin, balance.CellPortionsMax, balance.CellPortionGoldMinDg, balance.CellPortionGoldMaxDg)
            };
        }

        /// <summary>Gold Mountain strata from the top: sand, gravel, clay, dense gravel, gold vein (core).</summary>
        private static DepositDepthSpec[] BuildMountainDepthSpecs(BalanceConfig balance)
        {
            DepositMaterial[] materialsByDepth =
            {
                DepositMaterial.Sand, DepositMaterial.Gravel, DepositMaterial.Clay, DepositMaterial.DenseGravel, DepositMaterial.GoldVein
            };
            int layers = Mathf.Min(materialsByDepth.Length, balance.MountainDepthLayers);
            var specs = new DepositDepthSpec[layers];
            for (int d = 0; d < layers; d++)
            {
                specs[d] = new DepositDepthSpec(
                    materialsByDepth[d],
                    balance.MountainPortionsMin[d],
                    balance.MountainPortionsMax[d],
                    balance.MountainGoldMinDg[d],
                    balance.MountainGoldMaxDg[d]);
            }

            return specs;
        }

        /// <summary>Rotates a row-major heights matrix clockwise quarterTurns times (so the heaps look different).</summary>
        private static int[] RotateHeights(int[] heights, int columns, int rows, int quarterTurns)
        {
            int turns = ((quarterTurns % 4) + 4) % 4;
            if (turns == 0)
            {
                return (int[])heights.Clone();
            }

            int[] current = (int[])heights.Clone();
            int currentColumns = columns;
            int currentRows = rows;
            for (int t = 0; t < turns; t++)
            {
                var rotated = new int[currentColumns * currentRows];
                // 90 degrees clockwise: new[col][rows - 1 - row] = old[row][col]
                for (int row = 0; row < currentRows; row++)
                {
                    for (int col = 0; col < currentColumns; col++)
                    {
                        int newCol = currentRows - 1 - row;
                        int newRow = col;
                        rotated[(newRow * currentRows) + newCol] = current[(row * currentColumns) + col];
                    }
                }

                current = rotated;
                int swap = currentColumns;
                currentColumns = currentRows;
                currentRows = swap;
            }

            return current;
        }

        /// <summary>
        /// Builds a layered deposit (stepped mound / Gold Mountain): one cube per slot below the column height.
        /// Colliders live on the cubes, so dug-out cells disappear together with their collision.
        /// </summary>
        private static DepositView BuildLayeredDeposit(
            Transform parent,
            string name,
            Vector3 worldPosition,
            int seed,
            int columns,
            int rows,
            float cellSize,
            float layerHeight,
            int[] heights,
            DepositDepthSpec[] depthSpecs,
            Material[] materialByType,
            bool isMountain)
        {
            var depositObject = new GameObject(name);
            depositObject.transform.SetParent(parent, false);
            depositObject.transform.position = worldPosition;

            int maxLayers = 0;
            for (int i = 0; i < heights.Length; i++)
            {
                maxLayers = Mathf.Max(maxLayers, heights[i]);
            }

            var cellVisuals = new Transform[columns * rows * maxLayers];
            float originX = -columns * cellSize * 0.5f;
            float originZ = -rows * cellSize * 0.5f;
            // Contiguous cubes: the terraces read as solid strata and the character controller can step up
            // 0.5 m ledges without catching on cracks between cells.
            float width = cellSize;
            float height = layerHeight;
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < columns; col++)
                {
                    int columnIndex = (row * columns) + col;
                    int wrapped = 0;
                    if (columnIndex < heights.Length)
                    {
                        wrapped = heights[columnIndex];
                    }

                    int columnHeight = Mathf.Clamp(wrapped, 0, maxLayers);
                    for (int layer = 0; layer < columnHeight; layer++)
                    {
                        int slot = ((layer * rows) + row) * columns + col;
                        int depth = columnHeight - 1 - layer;
                        DepositDepthSpec spec = depthSpecs[Mathf.Min(depth, depthSpecs.Length - 1)];
                        Material material = materialByType != null && (int)spec.material < materialByType.Length ? materialByType[(int)spec.material] : null;
                        Vector3 localPosition = new Vector3(
                            originX + ((col + 0.5f) * cellSize),
                            (layer * layerHeight) + (layerHeight * 0.5f),
                            originZ + ((row + 0.5f) * cellSize));
                        GameObject cell = CreateBox(depositObject.transform, "Cell_" + layer + "_" + row + "_" + col, localPosition, new Vector3(width, height, width), material, true);
                        cellVisuals[slot] = cell.transform;
                    }
                }
            }

            DepositView view = depositObject.AddComponent<DepositView>();
            view.ConfigureLayered(seed, columns, rows, new Vector2(cellSize, cellSize), layerHeight, maxLayers, cellVisuals, heights, depthSpecs, materialByType, isMountain);
            return view;
        }

        private static DepositView BuildDeposit(Transform parent, string name, Vector3 worldPosition, int seed, int columns, int rows, Material cellMaterial)
        {
            var depositObject = new GameObject(name);
            depositObject.transform.SetParent(parent, false);
            depositObject.transform.position = worldPosition;

            // No whole-deposit collider: every cell cube carries its own BoxCollider and is switched off
            // together with its mesh when the cell is dug out (DepositView).
            var cellVisuals = new Transform[columns * rows];
            float originX = -columns * CellSize * 0.5f;
            float originZ = -rows * CellSize * 0.5f;
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int index = (row * columns) + column;
                    float height = 0.32f + (((row * 5) + (column * 3)) % 4) * 0.03f;
                    Vector3 localPosition = new Vector3(
                        originX + ((column + 0.5f) * CellSize),
                        height * 0.5f,
                        originZ + ((row + 0.5f) * CellSize));
                    GameObject cell = CreateBox(depositObject.transform, "Cell_" + row + "_" + column, localPosition, new Vector3(CellSize - 0.07f, height, CellSize - 0.07f), cellMaterial, true);
                    cellVisuals[index] = cell.transform;
                }
            }

            DepositView view = depositObject.AddComponent<DepositView>();
            view.Configure(seed, columns, rows, new Vector2(CellSize, CellSize), cellVisuals);
            return view;
        }

        private static SluiceAnchorView BuildPad(Transform parent, string name, Vector3 worldPosition, Dictionary<string, Material> materials)
        {
            var padObject = new GameObject(name);
            padObject.transform.SetParent(parent, false);
            padObject.transform.position = worldPosition;

            BoxCollider boxCollider = padObject.AddComponent<BoxCollider>();
            boxCollider.center = new Vector3(0f, 0.15f, 0f);
            boxCollider.size = new Vector3(1.4f, 0.3f, 0.9f);

            // Plate is a visual only; the pad root collider handles aim detection.
            CreateBox(padObject.transform, "Plate", new Vector3(0f, 0.03f, 0f), new Vector3(1.4f, 0.06f, 0.9f), materials["PadPlate"], false);

            // Soft blue highlight shown in build mode.
            GameObject highlight = CreateBox(padObject.transform, "Highlight", new Vector3(0f, 0.075f, 0f), new Vector3(1.48f, 0.09f, 0.98f), materials["PadHighlight"], false);
            highlight.SetActive(false);

            SluiceAnchorView anchor = padObject.AddComponent<SluiceAnchorView>();
            anchor.Configure(highlight);
            anchor.Initialize();
            return anchor;
        }

        private static SluiceView BuildSluice(Dictionary<string, Material> materials)
        {
            var sluiceObject = new GameObject("Sluice");

            // Installed trough root (hand-built kitbash from boards, per GDD).
            var installedRoot = new GameObject("Installed");
            installedRoot.transform.SetParent(sluiceObject.transform, false);
            BoxCollider collider = installedRoot.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.5f, 0f);
            collider.size = new Vector3(1.36f, 0.74f, 0.78f);

            var installedPairs = new List<SluiceMaterialPair>();
            AddSluicePart(installedRoot.transform, "Floor", new Vector3(0f, 0.32f, 0f), new Vector3(1.24f, 0.08f, 0.62f), materials["WoodDark"], installedPairs);
            AddSluicePart(installedRoot.transform, "WallLeft", new Vector3(0f, 0.46f, 0.31f), new Vector3(1.24f, 0.24f, 0.07f), materials["Wood"], installedPairs);
            AddSluicePart(installedRoot.transform, "WallRight", new Vector3(0f, 0.46f, -0.31f), new Vector3(1.24f, 0.24f, 0.07f), materials["Wood"], installedPairs);
            AddSluicePart(installedRoot.transform, "PostFL", new Vector3(-0.59f, 0.26f, -0.31f), new Vector3(0.09f, 0.42f, 0.09f), materials["WoodDark"], installedPairs);
            AddSluicePart(installedRoot.transform, "PostFR", new Vector3(-0.59f, 0.26f, 0.31f), new Vector3(0.09f, 0.42f, 0.09f), materials["WoodDark"], installedPairs);
            AddSluicePart(installedRoot.transform, "PostBL", new Vector3(0.59f, 0.26f, -0.31f), new Vector3(0.09f, 0.42f, 0.09f), materials["WoodDark"], installedPairs);
            AddSluicePart(installedRoot.transform, "PostBR", new Vector3(0.59f, 0.26f, 0.31f), new Vector3(0.09f, 0.42f, 0.09f), materials["WoodDark"], installedPairs);
            installedRoot.SetActive(false);

            // Placement ghost root (no colliders).
            var ghostRoot = new GameObject("Ghost");
            ghostRoot.transform.SetParent(sluiceObject.transform, false);
            var ghostPairs = new List<SluiceMaterialPair>();
            AddSluicePart(ghostRoot.transform, "GhostFloor", new Vector3(0f, 0.32f, 0f), new Vector3(1.24f, 0.08f, 0.62f), materials["GhostFree"], ghostPairs);
            AddSluicePart(ghostRoot.transform, "GhostWallLeft", new Vector3(0f, 0.46f, 0.31f), new Vector3(1.24f, 0.24f, 0.07f), materials["GhostFree"], ghostPairs);
            AddSluicePart(ghostRoot.transform, "GhostWallRight", new Vector3(0f, 0.46f, -0.31f), new Vector3(1.24f, 0.24f, 0.07f), materials["GhostFree"], ghostPairs);
            ghostRoot.SetActive(false);

            var installedRenderers = new Renderer[installedPairs.Count];
            var normalMaterials = new Material[installedPairs.Count];
            for (int i = 0; i < installedPairs.Count; i++)
            {
                installedRenderers[i] = installedPairs[i].Renderer;
                normalMaterials[i] = installedPairs[i].Material;
            }

            var ghostRenderers = new Renderer[ghostPairs.Count];
            for (int i = 0; i < ghostPairs.Count; i++)
            {
                ghostRenderers[i] = ghostPairs[i].Renderer;
            }

            SluiceView view = sluiceObject.AddComponent<SluiceView>();
            view.Configure(
                installedRoot,
                ghostRoot,
                installedRenderers,
                normalMaterials,
                ghostRenderers,
                materials["RemovalHighlight"],
                materials["GhostFree"],
                materials["GhostBlocked"]);
            view.Initialize();
            return view;
        }

        private static void AddSluicePart(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, List<SluiceMaterialPair> pairs)
        {
            GameObject part = CreateBox(parent, name, localPosition, size, material, false);
            pairs.Add(new SluiceMaterialPair
            {
                Renderer = part.GetComponent<MeshRenderer>(),
                Material = material
            });
        }

        private static NuggetView BuildNugget(Transform parent, string name, Vector3 worldPosition, long goldDg, float groundY, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var nuggetObject = new GameObject(name);
            nuggetObject.transform.SetParent(parent, false);
            nuggetObject.transform.position = worldPosition;

            SphereCollider sphere = nuggetObject.AddComponent<SphereCollider>();
            sphere.center = Vector3.zero;
            sphere.radius = 0.17f;

            NuggetView view = nuggetObject.AddComponent<NuggetView>();
            view.Configure(goldDg);

            // Act 2 nuggets carry 18-40 g: cap the visual size so rich nuggets stay believable gold lumps.
            float targetHeight = Mathf.Min(0.42f, 0.15f + ((goldDg - 25L) * 0.0016f));
            GameObject visual = PlaceModel(nuggetObject.transform, QuaterniusModelFolder + "GoldRocks.obj", "GoldRocks_Visual",
                new Vector3(worldPosition.x, groundY, worldPosition.z), targetHeight, goldDg * 2.3f, palette, materials["Stone"]);

            return view;
        }

        private static Camera BuildPlayer(
            BalanceConfig balance,
            WaterZone waterZone,
            Dictionary<string, Material> materials,
            Dictionary<string, Material> palette,
            out FirstPersonWalker walker,
            out PlayerTools playerTools,
            out FirstPersonViewTools viewTools,
            out Transform panView,
            out GameObject panContent,
            out Transform shovelView,
            out GameObject shovelArm,
            out Transform shovelPivot)
        {
            var playerObject = new GameObject("Player");
            // Ignore Raycast layer: interaction rays must never hit the player's own CharacterController.
            playerObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            playerObject.transform.position = new Vector3(-7.0f, 0.02f, -5.2f);
            playerObject.transform.rotation = Quaternion.Euler(0f, 14f, 0f);

            playerObject.AddComponent<CharacterController>();

            var cameraObject = new GameObject("PlayerCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(playerObject.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, balance.EyeHeight, 0f);
            Camera cameraComponent = cameraObject.AddComponent<Camera>();
            cameraComponent.clearFlags = CameraClearFlags.Skybox;
            cameraComponent.backgroundColor = new Color(0.615f, 0.698f, 0.749f, 1f);
            cameraComponent.fieldOfView = balance.FieldOfView;
            cameraComponent.nearClipPlane = 0.05f;
            cameraComponent.farClipPlane = 140f;
            cameraObject.AddComponent<AudioListener>();
            AddUrpCameraData(cameraObject);
            EnablePostProcessing(cameraObject);

            // First-person view models (decor only, view layer = Ignore Raycast).
            // The wooden gold pan is a generated mesh (the Quaternius "Pan" was a frying pan with a long handle).
            GameObject sandContent;
            Transform panRoot = CreateGoldPanView(cameraObject.transform, materials, out sandContent);

            // Shovel and the sleeve/hand share one shoulder pivot so the digging swing moves them together.
            var shovelPivotObject = new GameObject("ShovelPivot");
            shovelPivotObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            shovelPivotObject.transform.SetParent(cameraObject.transform, false);
            Transform shovelRoot = CreateViewModel(shovelPivotObject.transform, "ShovelView", QuaterniusModelFolder + "Shovel.obj",
                new Vector3(0.45f, -0.42f, 0.52f), new Vector3(58f, 8f, 204f), 0.21f, palette, materials["Wood"]);
            GameObject armRoot = CreateShovelArm(shovelPivotObject.transform, materials);
            panRoot.gameObject.SetActive(false);
            shovelRoot.gameObject.SetActive(false);
            armRoot.SetActive(false);

            walker = playerObject.AddComponent<FirstPersonWalker>();
            walker.Configure(balance, cameraObject.transform, waterZone);
            playerTools = playerObject.AddComponent<PlayerTools>();
            viewTools = playerObject.AddComponent<FirstPersonViewTools>();
            panView = panRoot;
            panContent = sandContent;
            shovelView = shovelRoot;
            shovelArm = armRoot;
            shovelPivot = shovelPivotObject.transform;

            return cameraComponent;
        }

        // ------------------------------------------------------------------ First-person view models

        private static Transform CreateGoldPanView(Transform camera, Dictionary<string, Material> materials, out GameObject panContent)
        {
            Mesh panMesh = SaveGeneratedMesh("GoldPan", BuildGoldPanMesh());
            Mesh sandMesh = SaveGeneratedMesh("GoldPanSand", BuildGoldPanSandMesh());

            var root = new GameObject("PanView");
            root.layer = LayerMask.NameToLayer("Ignore Raycast");
            root.transform.SetParent(camera, false);
            // Tilted so the inner dish faces the player: negative X pitches the open side up toward the camera,
            // positive Y turns the dish toward the camera at its lower-right position.
            root.transform.localPosition = new Vector3(0.375f, -0.222f, 0.52f);
            root.transform.localRotation = Quaternion.Euler(-48f, 24f, -6f);
            root.transform.localScale = Vector3.one * 0.245f;

            var filter = root.AddComponent<MeshFilter>();
            filter.sharedMesh = panMesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { materials["Wood"], materials["WoodInner"], materials["WoodDark"] };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // Sand and a few gold specks in the dish appear while the pan holds a portion.
            var sand = new GameObject("PanSand");
            sand.layer = root.layer;
            sand.transform.SetParent(root.transform, false);
            var sandFilter = sand.AddComponent<MeshFilter>();
            sandFilter.sharedMesh = sandMesh;
            var sandRenderer = sand.AddComponent<MeshRenderer>();
            sandRenderer.sharedMaterial = materials["DepositSand"];
            sandRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sandRenderer.receiveShadows = false;

            Vector3[] specks =
            {
                new Vector3(0.11f, -0.031f, 0.06f),
                new Vector3(-0.09f, -0.031f, 0.10f),
                new Vector3(0.03f, -0.031f, -0.12f),
                new Vector3(-0.14f, -0.031f, -0.05f),
                new Vector3(0.16f, -0.031f, -0.07f)
            };
            for (int i = 0; i < specks.Length; i++)
            {
                GameObject speck = CreateViewPrimitive(PrimitiveType.Sphere, "GoldSpeck_" + i, sand.transform, materials["Gold"]);
                speck.transform.localPosition = specks[i];
                speck.transform.localScale = new Vector3(0.06f, 0.02f, 0.06f) * (0.8f + (0.12f * (i % 3)));
            }

            sand.SetActive(false);
            panContent = sand;
            return root.transform;
        }

        private static GameObject CreateShovelArm(Transform pivot, Dictionary<string, Material> materials)
        {
            var armRoot = new GameObject("ShovelArm");
            armRoot.layer = LayerMask.NameToLayer("Ignore Raycast");
            armRoot.transform.SetParent(pivot, false);

            // Camera-space positions: the fist sits on the lower part of the shaft, the sleeve leaves the view.
            Vector3 handPosition = new Vector3(0.30f, -0.27f, 0.43f);
            Vector3 shoulderPosition = new Vector3(0.57f, -0.54f, 0.09f);
            Vector3 armDirection = shoulderPosition - handPosition;
            Quaternion armRotation = Quaternion.FromToRotation(Vector3.up, armDirection.normalized);

            GameObject sleeve = CreateViewPrimitive(PrimitiveType.Capsule, "Sleeve", armRoot.transform, materials["TentGreen"]);
            sleeve.transform.localPosition = handPosition + (armDirection * 0.5f);
            sleeve.transform.localRotation = armRotation;
            sleeve.transform.localScale = new Vector3(0.058f, armDirection.magnitude * 0.5f, 0.058f);

            GameObject cuff = CreateViewPrimitive(PrimitiveType.Capsule, "Cuff", armRoot.transform, materials["TentLight"]);
            cuff.transform.localPosition = handPosition + (armDirection.normalized * 0.055f);
            cuff.transform.localRotation = armRotation;
            cuff.transform.localScale = new Vector3(0.066f, 0.026f, 0.066f);

            GameObject palm = CreateViewPrimitive(PrimitiveType.Sphere, "Hand", armRoot.transform, materials["Hand"]);
            palm.transform.localPosition = handPosition;
            palm.transform.localRotation = Quaternion.Euler(30f, 30f, -40f);
            palm.transform.localScale = new Vector3(0.08f, 0.066f, 0.094f);

            GameObject thumb = CreateViewPrimitive(PrimitiveType.Capsule, "Thumb", armRoot.transform, materials["Hand"]);
            thumb.transform.localPosition = handPosition + new Vector3(-0.03f, 0.028f, 0.03f);
            thumb.transform.localRotation = Quaternion.Euler(65f, 25f, -35f);
            thumb.transform.localScale = new Vector3(0.036f, 0.048f, 0.036f);
            return armRoot;
        }

        private static GameObject CreateViewPrimitive(PrimitiveType type, string name, Transform parent, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            go.transform.SetParent(parent, false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static Mesh SaveGeneratedMesh(string name, Mesh mesh)
        {
            EnsureFolder("Assets/_Project/Art");
            EnsureFolder("Assets/_Project/Art/Generated");
            string path = "Assets/_Project/Art/Generated/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                existing.name = name;
                EditorUtility.SetDirty(existing);
                return existing;
            }

            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh BuildGoldPanMesh()
        {
            const int segments = 18;
            // Profile from the inner bottom centre, up over the rim and back to the outer bottom centre.
            // Slots: 0 = outer wood, 1 = lighter inner wood, 2 = dark rim.
            float[] radius = { 0.00f, 0.30f, 0.34f, 0.42f, 0.445f, 0.445f, 0.49f, 0.49f, 0.47f, 0.395f, 0.33f, 0.00f };
            float[] height = { -0.044f, -0.044f, -0.034f, 0.030f, 0.078f, 0.096f, 0.096f, 0.078f, 0.030f, -0.058f, -0.090f, -0.096f };
            int[] slot = { 1, 1, 1, 1, 2, 2, 2, 0, 0, 0, 0 };

            var vertices = new List<Vector3>[3];
            var triangles = new List<int>[3];
            for (int s = 0; s < 3; s++)
            {
                vertices[s] = new List<Vector3>();
                triangles[s] = new List<int>();
            }

            for (int strip = 0; strip < slot.Length; strip++)
            {
                float rA = radius[strip];
                float yA = height[strip];
                float rB = radius[strip + 1];
                float yB = height[strip + 1];
                int materialIndex = slot[strip];
                float normalRadial = -(yB - yA);
                float normalY = rB - rA;
                for (int seg = 0; seg < segments; seg++)
                {
                    float a0 = (Mathf.PI * 2f * seg) / segments;
                    float a1 = (Mathf.PI * 2f * (seg + 1)) / segments;
                    Vector3 a0p = new Vector3(rA * Mathf.Cos(a0), yA, rA * Mathf.Sin(a0));
                    Vector3 a1p = new Vector3(rA * Mathf.Cos(a1), yA, rA * Mathf.Sin(a1));
                    Vector3 b0p = new Vector3(rB * Mathf.Cos(a0), yB, rB * Mathf.Sin(a0));
                    Vector3 b1p = new Vector3(rB * Mathf.Cos(a1), yB, rB * Mathf.Sin(a1));
                    float midAngle = (a0 + a1) * 0.5f;
                    Vector3 desired = new Vector3(normalRadial * Mathf.Cos(midAngle), normalY, normalRadial * Mathf.Sin(midAngle)).normalized;
                    AddFacet(vertices[materialIndex], triangles[materialIndex], a0p, b0p, b1p, desired);
                    AddFacet(vertices[materialIndex], triangles[materialIndex], a0p, b1p, a1p, desired);
                }
            }

            var combinedVertices = new List<Vector3>();
            var submeshIndices = new int[3][];
            for (int s = 0; s < 3; s++)
            {
                int offset = combinedVertices.Count;
                combinedVertices.AddRange(vertices[s]);
                var indices = new int[triangles[s].Count];
                for (int i = 0; i < indices.Length; i++)
                {
                    indices[i] = triangles[s][i] + offset;
                }

                submeshIndices[s] = indices;
            }

            var mesh = new Mesh();
            mesh.subMeshCount = 3;
            mesh.SetVertices(combinedVertices);
            for (int s = 0; s < 3; s++)
            {
                mesh.SetTriangles(submeshIndices[s], s);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddFacet(List<Vector3> vertices, List<int> triangles, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 desiredNormal)
        {
            Vector3 normal = Vector3.Cross(p1 - p0, p2 - p0);
            if (normal.sqrMagnitude < 1e-12f)
            {
                return;
            }

            if (Vector3.Dot(normal, desiredNormal) < 0f)
            {
                Vector3 swap = p1;
                p1 = p2;
                p2 = swap;
            }

            int start = vertices.Count;
            vertices.Add(p0);
            vertices.Add(p1);
            vertices.Add(p2);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        private static Mesh BuildGoldPanSandMesh()
        {
            const int segments = 18;
            const float radius = 0.30f;
            const float y = -0.036f;
            var vertices = new List<Vector3> { new Vector3(0f, y, 0f) };
            for (int seg = 0; seg < segments; seg++)
            {
                float angle = (Mathf.PI * 2f * seg) / segments;
                vertices.Add(new Vector3(radius * Mathf.Cos(angle), y, radius * Mathf.Sin(angle)));
            }

            var triangles = new List<int>();
            for (int seg = 0; seg < segments; seg++)
            {
                int ringA = 1 + seg;
                int ringB = 1 + ((seg + 1) % segments);
                triangles.Add(0);
                triangles.Add(ringB);
                triangles.Add(ringA);
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform CreateViewModel(Transform camera, string name, string assetPath, Vector3 localPosition, Vector3 localEuler, float uniformScale, Dictionary<string, Material> palette, Material fallback)
        {
            var root = new GameObject(name);
            root.layer = LayerMask.NameToLayer("Ignore Raycast");
            root.transform.SetParent(camera, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.Euler(localEuler);
            root.transform.localScale = Vector3.one * uniformScale;

            GameObject prefab = LoadAsset(assetPath);
            if (prefab == null)
            {
                return root.transform;
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            model.name = name + "_Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            ApplyPalette(model, palette, fallback, castShadows: false, receiveShadows: false);
            SetLayerRecursive(model, root.layer);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            return root.transform;
        }

        // ------------------------------------------------------------------ Stage 3.2 world content

        private static HeapView BuildHeapTemplate(Transform parent, Dictionary<string, Material> materials)
        {
            var root = new GameObject("HeapTemplate");
            root.transform.SetParent(parent, false);
            SphereCollider collider = root.AddComponent<SphereCollider>();
            collider.center = new Vector3(0f, 0.2f, 0f);
            collider.radius = 0.46f;

            Mesh domeMesh = SaveGeneratedMesh("HeapDome", BuildHeapDomeMesh());
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var filter = visual.AddComponent<MeshFilter>();
            filter.sharedMesh = domeMesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials["DepositSand"];
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;

            HeapView view = root.AddComponent<HeapView>();
            view.Configure(visual.transform);
            view.SetAmount(1, 10);
            root.SetActive(false);
            return view;
        }

        private static Mesh BuildHeapDomeMesh()
        {
            const int segments = 12;
            const int rings = 5;
            const float radius = 0.62f;
            const float height = 0.42f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int ring = 0; ring < rings; ring++)
            {
                float v0 = (float)ring / rings;
                float v1 = (float)(ring + 1) / rings;
                float y0 = height * Mathf.Cos(v0 * Mathf.PI * 0.5f);
                float r0 = radius * Mathf.Sin(v0 * Mathf.PI * 0.5f);
                float y1 = height * Mathf.Cos(v1 * Mathf.PI * 0.5f);
                float r1 = radius * Mathf.Sin(v1 * Mathf.PI * 0.5f);
                for (int seg = 0; seg < segments; seg++)
                {
                    float a0 = (Mathf.PI * 2f * seg) / segments;
                    float a1 = (Mathf.PI * 2f * (seg + 1)) / segments;
                    Vector3 p00 = new Vector3(r0 * Mathf.Cos(a0), y0, r0 * Mathf.Sin(a0));
                    Vector3 p01 = new Vector3(r0 * Mathf.Cos(a1), y0, r0 * Mathf.Sin(a1));
                    Vector3 p10 = new Vector3(r1 * Mathf.Cos(a0), y1, r1 * Mathf.Sin(a0));
                    Vector3 p11 = new Vector3(r1 * Mathf.Cos(a1), y1, r1 * Mathf.Sin(a1));
                    float mid = (a0 + a1) * 0.5f;
                    Vector3 desired = new Vector3(Mathf.Cos(mid), 0.85f, Mathf.Sin(mid)).normalized;
                    AddFacet(vertices, triangles, p00, p10, p11, desired);
                    AddFacet(vertices, triangles, p00, p11, p01, desired);
                }
            }

            for (int seg = 0; seg < segments; seg++)
            {
                float a0 = (Mathf.PI * 2f * seg) / segments;
                float a1 = (Mathf.PI * 2f * (seg + 1)) / segments;
                Vector3 p0 = new Vector3(radius * Mathf.Cos(a0), 0f, radius * Mathf.Sin(a0));
                Vector3 p1 = new Vector3(radius * Mathf.Cos(a1), 0f, radius * Mathf.Sin(a1));
                AddFacet(vertices, triangles, Vector3.zero, p1, p0, Vector3.down);
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static NuggetView BuildMiniNuggetTemplate(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var root = new GameObject("MiniNuggetTemplate");
            root.transform.SetParent(parent, false);
            SphereCollider sphere = root.AddComponent<SphereCollider>();
            sphere.center = Vector3.zero;
            sphere.radius = 0.15f;

            NuggetView view = root.AddComponent<NuggetView>();
            view.Configure(25L);
            view.ConfigureHighlight(materials["Highlight"]);
            PlaceModel(root.transform, QuaterniusModelFolder + "GoldRocks.obj", "GoldRocks_Visual", Vector3.zero, 0.12f, 40f, palette, materials["Stone"], false, false);
            root.SetActive(false);
            return view;
        }

        private static FishView BuildFish(
            Transform parent,
            Dictionary<string, Material> materials,
            out Transform fishVisual,
            out SphereCollider fishCollider,
            out ParticleSystem splash,
            out ParticleSystem ripple)
        {
            var root = new GameObject("GoldenFish");
            root.transform.SetParent(parent, false);
            FishView view = root.AddComponent<FishView>();

            fishCollider = root.AddComponent<SphereCollider>();
            fishCollider.center = Vector3.zero;
            fishCollider.radius = 0.55f;
            fishCollider.enabled = false;

            var visualObject = new GameObject("Visual");
            visualObject.transform.SetParent(root.transform, false);
            fishVisual = visualObject.transform;

            GameObject fishModelPrefab = LoadAsset(QuaterniusModelFolder + "Fish.obj");
            if (fishModelPrefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fishModelPrefab, visualObject.transform);
                model.name = "Fish_Model";
                model.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                model.transform.localScale = Vector3.one * 0.105f;
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = renderer.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        mats[i] = materials["Gold"];
                    }

                    renderer.sharedMaterials = mats;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(collider);
                }
            }

            splash = CreateParticleSystem(root.transform, "SplashBurst", Vector3.zero, materials["ParticleStar"], false, false);
            splash.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var splashMain = splash.main;
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            splashMain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.0f);
            splashMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            splashMain.startColor = new Color(0.82f, 0.95f, 1f, 0.95f);
            splashMain.gravityModifier = 0.9f;
            splashMain.maxParticles = 36;
            var splashEmission = splash.emission;
            splashEmission.rateOverTime = 0f;
            splashEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
            var splashShape = splash.shape;
            splashShape.shapeType = ParticleSystemShapeType.Cone;
            splashShape.angle = 32f;
            splashShape.radius = 0.22f;

            ripple = CreateParticleSystem(root.transform, "RippleLoop", Vector3.zero, materials["ParticleStar"], true, false);
            ripple.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var rippleMain = ripple.main;
            rippleMain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            rippleMain.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            rippleMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            rippleMain.startColor = new Color(1f, 0.96f, 0.82f, 0.8f);
            rippleMain.gravityModifier = 0f;
            rippleMain.maxParticles = 24;
            var rippleEmission = ripple.emission;
            rippleEmission.rateOverTime = 7f;
            var rippleShape = ripple.shape;
            rippleShape.shapeType = ParticleSystemShapeType.Circle;
            rippleShape.radius = 0.4f;

            visualObject.SetActive(false);
            return view;
        }

        private static GameObject BuildRichHint(Transform parent, Dictionary<string, Material> materials)
        {
            var hint = new GameObject("RichHint");
            hint.transform.SetParent(parent, false);
            hint.transform.position = new Vector3(5.0f, NorthBankTopY + 0.35f, 15.05f);
            ParticleSystem sparkles = CreateParticleSystem(hint.transform, "RichSparkles", hint.transform.position, materials["ParticleSpark"], true, true);
            var main = sparkles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new Color(1f, 0.84f, 0.36f, 1f);
            main.gravityModifier = -0.02f;
            main.maxParticles = 40;
            var emission = sparkles.emission;
            emission.rateOverTime = 9f;
            var shape = sparkles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.4f, 0.9f, 1.4f);
            var colorOverLife = sparkles.colorOverLifetime;
            colorOverLife.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.82f, 0.4f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = gradient;
            hint.SetActive(false);
            return hint;
        }

        // ------------------------------------------------------------------ Audio / FX

        private static AudioSource AddSource(GameObject host, string name, string clipPath, bool loop, bool playOnAwake, float volume)
        {
            var sourceObject = new GameObject(name);
            sourceObject.transform.SetParent(host.transform, false);
            AudioSource source = sourceObject.AddComponent<AudioSource>();
            if (!string.IsNullOrEmpty(clipPath))
            {
                source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                if (source.clip == null)
                {
                    Debug.LogWarning("[Act01SceneBuilder] Audio clip missing: " + clipPath);
                }
            }

            source.loop = loop;
            source.playOnAwake = playOnAwake;
            source.volume = volume;
            source.spatialBlend = 0f;
            source.priority = 80;
            return source;
        }

        private static AudioClip[] LoadClips(params string[] paths)
        {
            var clips = new List<AudioClip>();
            for (int i = 0; i < paths.Length; i++)
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
                if (clip != null)
                {
                    clips.Add(clip);
                }
                else
                {
                    Debug.LogWarning("[Act01SceneBuilder] Audio clip missing: " + paths[i]);
                }
            }

            return clips.ToArray();
        }

        private static StageAudio BuildAudio(GameSession session, FirstPersonWalker walker)
        {
            var audioObject = new GameObject("StageAudio");
            AudioSource river = AddSource(audioObject, "RiverAmbience", RiverClipPath, true, true, 0.34f);
            AudioSource forest = AddSource(audioObject, "ForestAmbience", ForestClipPath, true, true, 0.2f);
            AudioSource music = AddSource(audioObject, "Music", MusicClipPath, true, true, 0.12f);
            AudioSource sfx = AddSource(audioObject, "Sfx", null, false, false, 1f);
            sfx.priority = 32;

            const string impact = "Assets/ThirdParty/KenneyAudio/Impact/";
            const string rpg = "Assets/ThirdParty/KenneyAudio/RPG/";
            const string ui = "Assets/ThirdParty/KenneyAudio/Interface/";
            AudioClip[] digClips = LoadClips(impact + "impactMining_000.ogg", impact + "impactMining_001.ogg", impact + "impactMining_002.ogg", impact + "impactMining_003.ogg", impact + "impactSoft_heavy_000.ogg");
            AudioClip[] coinClips = LoadClips(rpg + "handleCoins.ogg", rpg + "handleCoins2.ogg", rpg + "metalClick.ogg");
            AudioClip[] stepClips = LoadClips(impact + "footstep_grass_000.ogg", impact + "footstep_grass_001.ogg", impact + "footstep_grass_002.ogg", impact + "footstep_grass_003.ogg", impact + "footstep_wood_000.ogg", impact + "footstep_wood_001.ogg");
            AudioClip[] uiClips = LoadClips(ui + "click_001.ogg", ui + "select_001.ogg", ui + "tick_001.ogg");
            AudioClip[] sluiceClips = LoadClips(impact + "impactWood_medium_000.ogg", impact + "impactTin_medium_000.ogg", impact + "impactSoft_medium_000.ogg");

            StageAudio stageAudio = audioObject.AddComponent<StageAudio>();
            stageAudio.Configure(session, walker, river, forest, music, sfx, digClips, coinClips, stepClips, uiClips, sluiceClips);
            return stageAudio;
        }

        private static ParticleSystem CreateParticleSystem(Transform parent, string name, Vector3 position, Material material, bool looping, bool playOnAwake)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = looping;
            main.playOnAwake = playOnAwake;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.enabled = true;
            var shape = ps.shape;
            shape.enabled = true;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static void BuildFx(GameSession session, Camera playerCamera, DepositView[] deposits, Dictionary<string, Material> materials)
        {
            var fxObject = new GameObject("StageFx");
            fxObject.transform.position = Vector3.zero;

            // Dig dust burst (triggered on CellChanged).
            ParticleSystem dig = CreateParticleSystem(fxObject.transform, "DigBurst", new Vector3(2.8f, 0.6f, 1f), materials["ParticleDirt"], false, false);
            dig.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var digMain = dig.main;
            digMain.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            digMain.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.3f);
            digMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
            digMain.startColor = new Color(0.82f, 0.72f, 0.52f, 0.95f);
            digMain.gravityModifier = 1.1f;
            digMain.maxParticles = 40;
            digMain.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var digEmission = dig.emission;
            digEmission.rateOverTime = 0f;
            digEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
            var digShape = dig.shape;
            digShape.shapeType = ParticleSystemShapeType.Cone;
            digShape.angle = 34f;
            digShape.radius = 0.08f;

            // Gold sparkle burst (triggered on gold credit).
            ParticleSystem gold = CreateParticleSystem(fxObject.transform, "GoldBurst", new Vector3(0f, 2f, 0f), materials["ParticleSpark"], false, false);
            var goldMain = gold.main;
            goldMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            goldMain.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.0f);
            goldMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            goldMain.startColor = new Color(1f, 0.84f, 0.42f, 1f);
            goldMain.gravityModifier = -0.12f;
            goldMain.maxParticles = 40;
            goldMain.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var goldEmission = gold.emission;
            goldEmission.rateOverTime = 0f;
            goldEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
            var goldShape = gold.shape;
            goldShape.shapeType = ParticleSystemShapeType.Sphere;
            goldShape.radius = 0.32f;
            var goldColor = gold.colorOverLifetime;
            goldColor.enabled = true;
            var goldGradient = new Gradient();
            goldGradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.85f, 0.5f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            goldColor.color = goldGradient;

            // Soft glints drifting over the water.
            ParticleSystem sparkles = CreateParticleSystem(fxObject.transform, "WaterSparkles", new Vector3(RiverCenterX, -0.02f, RiverCenterZ), materials["ParticleStar"], true, true);
            var sparkMain = sparkles.main;
            sparkMain.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.0f);
            sparkMain.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.06f);
            sparkMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            sparkMain.startColor = new Color(1f, 0.94f, 0.8f, 0.55f);
            sparkMain.gravityModifier = 0f;
            sparkMain.maxParticles = 40;
            sparkMain.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var sparkEmission = sparkles.emission;
            sparkEmission.rateOverTime = 3.5f;
            var sparkShape = sparkles.shape;
            sparkShape.shapeType = ParticleSystemShapeType.Box;
            sparkShape.scale = new Vector3(RiverSizeX - 3f, 0.02f, RiverSizeZ - 0.8f);
            var sparkColorOverLife = sparkles.colorOverLifetime;
            sparkColorOverLife.enabled = true;
            var sparkGradient = new Gradient();
            sparkGradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            sparkColorOverLife.color = sparkGradient;

            // Campfire flame.
            ParticleSystem fire = CreateParticleSystem(fxObject.transform, "CampfireFlame", new Vector3(-8.2f, 0.18f, -2.3f), materials["ParticleFlame"], true, true);
            fire.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var fireMain = fire.main;
            fireMain.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            fireMain.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            fireMain.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            fireMain.startColor = new Color(1f, 0.58f, 0.2f, 0.9f);
            fireMain.gravityModifier = -0.05f;
            fireMain.maxParticles = 30;
            fireMain.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var fireEmission = fire.emission;
            fireEmission.rateOverTime = 9f;
            var fireShape = fire.shape;
            fireShape.shapeType = ParticleSystemShapeType.Cone;
            fireShape.angle = 10f;
            fireShape.radius = 0.1f;
            var fireColor = fire.colorOverLifetime;
            fireColor.enabled = true;
            var fireGradient = new Gradient();
            fireGradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            fireColor.color = fireGradient;

            StageFx fx = fxObject.AddComponent<StageFx>();
            fx.Configure(session, playerCamera, dig, gold, deposits);
        }

        // ------------------------------------------------------------------ Primitives

        private static GameObject CreateBox(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, bool keepCollider, Quaternion? localRotation = null)
        {
            return CreatePrimitive(parent, name, PrimitiveType.Cube, localPosition, size, localRotation ?? Quaternion.identity, material, keepCollider);
        }

        private static GameObject CreatePrimitive(Transform parent, string name, PrimitiveType primitiveType, Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            if (material != null)
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
            }

            if (!keepCollider)
            {
                Collider collider = go.GetComponent<Collider>();
                if (collider != null)
                {
                    UnityEngine.Object.DestroyImmediate(collider);
                }
            }

            return go;
        }

        private static void CreateInvisibleWall(Transform parent, string name, Vector3 localPosition, Vector3 size, Quaternion localRotation)
        {
            var wallObject = new GameObject(name);
            wallObject.transform.SetParent(parent, false);
            wallObject.transform.localPosition = localPosition;
            wallObject.transform.localRotation = localRotation;
            BoxCollider collider = wallObject.AddComponent<BoxCollider>();
            collider.size = size;
        }
    }
}
