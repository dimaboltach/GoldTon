using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GoldTon;
using GoldTon.Audio;
using GoldTon.Economy;
using GoldTon.Player;
using GoldTon.UI;
using GoldTon.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GoldTon.Editor
{
    /// <summary>
    /// Builds the «Сердце горы» scene: a meadow with a camp, trees and the giant voxel mountain (MountainView
    /// generates the organic meshes at runtime), pickups (8 findings, 8 nuggets), the player rig with the pickaxe
    /// view model, HUD/menus, audio and particle effects.
    /// </summary>
    public static class Act01SceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Act01_Verkhovye.unity";
        private const string BalanceAssetPath = "Assets/_Project/Settings/BalanceConfig.asset";
        private const string MaterialFolder = "Assets/_Project/Materials/Stage1";
        private const string OutlineShaderPath = "Assets/_Project/Shaders/BorderlandsOutline.shader";
        private const string OutlineMaterialPath = "Assets/_Project/Materials/BorderlandsOutline.mat";
        private const string PCRendererPath = "Assets/_Project/Settings/PC_Renderer.asset";
        public const string PanelSettingsAssetPath = "Assets/_Project/UI/PanelSettings.asset";
        public const string HudUxmlPath = "Assets/_Project/UI/Hud.uxml";
        public const string HudUssPath = "Assets/_Project/UI/Hud.uss";
        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string UnlitShaderName = "Universal Render Pipeline/Unlit";
        private const string ParticleShaderName = "Legacy Shaders/Particles/Alpha Blended";
        private const string KenneyModelFolder = "Assets/ThirdParty/KenneyNatureKit/Models/";
        private const string QuaterniusModelFolder = "Assets/ThirdParty/QuaterniusPolyPizza/Models/";
        private const string KenneyVehiclesFolder = "Assets/ThirdParty/KenneyVehiclesFactory/Models/";
        private const string ParticleTexFolder = "Assets/ThirdParty/KenneyParticles/PNG/";
        private const string ForestClipPath = "Assets/ThirdParty/OGA/TinyWorlds/forest_ambience.mp3";
        private const string MusicClipPath = "Assets/ThirdParty/OGA/cynicmusic/town_theme_rpg.mp3";
        private const string RainClipPath = "Assets/ThirdParty/OGA/Kresiek/rain_loop.ogg";
        private const string HailClipPath = "Assets/ThirdParty/Freesound/Heklei/hail_loop.ogg";
        private const string BirdsClipPath = "Assets/ThirdParty/OGA/isaiah658/birds_ambient.ogg";
        private const string WindClipPath = "Assets/ThirdParty/Freesound/Qvantor/wind_loop.ogg";
        private const string BlizzardClipPath = "Assets/_Project/Audio/blizzard_loop.wav";
        private const string ThunderClipFolder = "Assets/ThirdParty/Freesound/Thunder/";

        private const float UpgradePriceGrowth = 1.35f;
        private const int UpgradeMaxLevel = 12;

        private static readonly int[] XpThresholds =
        {
            100, 250, 500, 850, 1300, 1900, 2700, 3700, 5000, 6700, 8900, 11700, 15200, 19500, 25000, 32000, 41000, 53000, 70000
        };

        // Money coins (1 kg = 1 coin), not grams of gold. v2.31: 24 cards — each weapon has separate power / radius /
        // speed cards; dynamite is the most expensive path (1700 / 1500 / 1400).
        private static readonly int[] UpgradeBasePrices = { 24, 16, 18, 360, 220, 240, 1700, 1500, 1400, 500, 380, 450, 800, 700, 900, 14, 33, 24, 60, 18, 27, 30, 33, 45 };

        // The big mountain (base radius 23 m around (0, 0, 8)) leaves the old small-world layout inside its foot,
        // so the camp, trees, boulders, decorations and the spawn are scaled around the mountain centre.
        private const float WorldScale = 1.8f;
        private static readonly Vector3 SpawnPosition = new Vector3(-5.4f, 0.06f, -23.5f);
        private const float SpawnYaw = 8f;
        // Processing yard at the foot of the mountain: crusher and truck sit on the dirt pad south of the camp.
        private static readonly Vector3 CrusherPosition = new Vector3(-4.5f, 0f, -27.5f);
        private static readonly Vector3 TruckParkedPosition = new Vector3(0.6f, 0f, -29.2f);
        private static readonly Vector3 TruckExitPosition = new Vector3(0.6f, 0f, -46f);
        // v2.28: the style pavilion, the findings stand and the camp tent were moved far away from the loop road into
        // the quiet western / north-western part of the camp meadow (previously the pavilion stood ~3 m from asphalt).
        private static readonly Vector3 StylePavilionPosition = new Vector3(-25.0f, 0f, -22.0f);
        private static readonly Vector3 TentPosition = new Vector3(-30.0f, 0f, -26.5f);

        // Legacy camp/decor coordinates were authored relative to the old mountain centre (z = 8) and scaled 1.8x.
        // They deliberately keep that fixed anchor: the camp stays in the south while the mountain itself grew north.
        private const float LegacyMountainCenterZ = 8f;

        private static Vector3 WorldPos(float x, float z)
        {
            return new Vector3(x * WorldScale, 0f, LegacyMountainCenterZ + ((z - LegacyMountainCenterZ) * WorldScale));
        }

        [MenuItem("GoldTon/Heart of the Mountain/Rebuild Scene")]
        public static void Build()
        {
            try
            {
                BuildInternal();
                Debug.Log("[Act01SceneBuilder] «Сердце горы» scene rebuilt successfully.");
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

            PlayerSettings.productName = "Сердце горы";
            PlayerSettings.companyName = "GoldTon";
            PlayerSettings.bundleVersion = "2.32.0";

            BalanceConfig balance = EnsureBalanceConfig();
            Dictionary<string, Material> materials = EnsureMaterials();
            Dictionary<string, Material> palette = BuildPalette(materials);
            EnsureBorderlandsOutline();
            PanelSettings panelSettings = EnsurePanelSettings();
            VisualTreeAsset hudUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            StyleSheet hudUss = AssetDatabase.LoadAssetAtPath<StyleSheet>(HudUssPath);
            if (hudUxml == null) throw new InvalidOperationException("Hud.uxml is missing at " + HudUxmlPath);
            if (hudUss == null) throw new InvalidOperationException("Hud.uss is missing at " + HudUssPath);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light sun = ConfigureRenderSettings(materials);
            Transform environment = new GameObject("Environment").transform;
            BuildPostProcessing(environment);
            BackdropView backdrop = BuildTerrain(environment, materials, palette);
            BuildCamp(environment, materials, palette);
            BuildDecor(environment, materials, palette);
            YardView yard = BuildYard(environment, materials, palette);
            BuildWeather(environment, sun, backdrop, materials);
            VillageView village = BuildVillage(environment, materials);

            // The mountain: runtime-generated organic voxel meshes.
            var mountainObject = new GameObject("Mountain");
            MountainView mountain = mountainObject.AddComponent<MountainView>();
            Material[] rockPalette =
            {
                materials["RockSoil"], materials["RockSandstone"], materials["RockClay"], materials["RockShale"], materials["RockGranite"],
                materials["RockBasalt"], materials["RockGoldVein"], materials["RockCrystal"], materials["RockHeartGold"],
                materials["RockGrass"]
            };
            mountain.Configure(rockPalette, MountainGrid.DefaultSeed);
            mountain.ConfigureSnowMaterial(materials["MountainSnow"]);

            // Pickups: 8 findings and 8 nuggets, all hidden inside the caves and the Heart chamber (never outside).
            var layoutGrid = new MountainGrid(MountainGrid.DefaultSeed);
            Vector3[] artifactPositions = MountainLayout.GetArtifactPositions(layoutGrid);
            var artifacts = new ArtifactView[artifactPositions.Length];
            for (int i = 0; i < artifactPositions.Length; i++)
            {
                artifacts[i] = BuildArtifact(environment, "Artifact_" + i, i, artifactPositions[i], materials);
            }

            Vector3[] nuggetPositions = MountainLayout.GetNuggetPositions(layoutGrid);
            var nuggets = new NuggetView[MountainLayout.NuggetCount];
            for (int i = 0; i < MountainLayout.NuggetCount; i++)
            {
                nuggets[i] = BuildNugget(environment, "Nugget_" + i, nuggetPositions[i], MountainLayout.NuggetGoldDg[i], materials, palette);
            }

            var dynamicRoot = new GameObject("Dynamic").transform;
            dynamicRoot.SetParent(environment, false);
            GameObject dynamiteTemplate = BuildDynamiteTemplate(dynamicRoot, materials);
            GameObject torchTemplate = BuildTorchTemplate(dynamicRoot, materials);
            GameObject ladderTemplate = BuildLadderTemplate(dynamicRoot, materials);

            // Player rig with the miner body (casts a shadow, visible when looking down) and all seven tool view models.
            Camera playerCamera = BuildPlayer(balance, materials, palette, out FirstPersonWalker walker, out PlayerTools playerTools, out FirstPersonViewTools viewTools, out Transform pickPivot, out GameObject[] toolModels);

            // Stage FX.
            StageFx fx = BuildFx(environment, materials);

            // Session (composition root).
            var sessionObject = new GameObject("GameSession");
            GameSession session = sessionObject.AddComponent<GameSession>();
            session.Configure(balance, walker, playerTools, playerCamera, mountain, fx, nuggets, artifacts);
            session.ConfigureRespawn(SpawnPosition, SpawnYaw);
            session.ConfigureDynamite(dynamiteTemplate, dynamicRoot);
            session.ConfigurePlaceables(torchTemplate, ladderTemplate);
            session.ConfigureYard(yard, CrusherPosition);
            session.ConfigureStory(village);
            ArtifactStandView artifactStand = BuildArtifactStand(environment, materials);
            session.ConfigureArtifactStand(artifactStand);
            BuildStylePavilion(environment, materials, session);
            BuildMerchant(environment, materials, session);
            sessionObject.AddComponent<PilotPerfProbe>();
            viewTools.Configure(session, pickPivot, toolModels);

            // HUD and menus.
            var hudObject = new GameObject("HUD");
            StageAudio stageAudio = BuildAudio(session, walker);
            UIDocument document = hudObject.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = hudUxml;
            HudView hudView = hudObject.AddComponent<HudView>();
            hudView.Configure(session, hudUss);
            MenuView menuView = hudObject.AddComponent<MenuView>();
            menuView.Configure(session, hudUss, stageAudio);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException("Failed to save scene at " + ScenePath);
            }

            EnsureSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ------------------------------------------------------------------ World

        private static Light ConfigureRenderSettings(Dictionary<string, Material> materials)
        {
            var lightObject = new GameObject("Sun");
            lightObject.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.9f, 0.76f);
            light.intensity = 1.45f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.8f;
            AddUrpLightData(lightObject);

            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var sky = new Material(skyShader) { name = "MountainSky" };
                sky.SetFloat("_SunSize", 0.03f);
                sky.SetFloat("_SunSizeConvergence", 8f);
                sky.SetFloat("_AtmosphereThickness", 1.0f);
                sky.SetColor("_SkyTint", new Color(0.5f, 0.58f, 0.72f));
                sky.SetColor("_GroundColor", new Color(0.5f, 0.5f, 0.44f));
                sky.SetFloat("_Exposure", 1.14f);
                AssetDatabase.DeleteAsset(MaterialFolder + "/MountainSky.mat");
                AssetDatabase.CreateAsset(sky, MaterialFolder + "/MountainSky.mat");
                RenderSettings.skybox = sky;
            }

            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.72f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.55f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.3f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.78f, 0.82f, 0.8f);
            RenderSettings.fogStartDistance = 88f;
            RenderSettings.fogEndDistance = 340f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.55f;
            return light;
        }

        private static BackdropView BuildTerrain(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            // v2.30: the catch-all floor box sits far below the carved lake/river basin, so it can never show through
            // or under the water; the backdrop terrain mesh itself now meets the meadow at y=0 and forms real banks.
            CreateBox(parent, "Ground", new Vector3(0f, -6.5f, 22f), new Vector3(380f, 1f, 380f), materials["GroundGrass"], false);
            // v2.28: the playable meadow (x ±48, z -38..76) is split into four flat slabs AROUND the mountain grid
            // rectangle (x ±40, z -18..62). The old single solid box would cut straight through tunnels dug under the
            // mountain at y = 0. The southern slab keeps the historical «PlayGround» name and covers camp/yard/village.
            CreateBox(parent, "PlayGround", new Vector3(0f, -0.5f, -28.25f), new Vector3(96.8f, 1f, 20.5f), materials["GroundGrass"], true);
            CreateBox(parent, "PlayGroundNorth", new Vector3(0f, -0.5f, 69.25f), new Vector3(96.8f, 1f, 14.5f), materials["GroundGrass"], true);
            CreateBox(parent, "PlayGroundWest", new Vector3(-44.2f, -0.5f, 22f), new Vector3(8.4f, 1f, 80f), materials["GroundGrass"], true);
            CreateBox(parent, "PlayGroundEast", new Vector3(44.2f, -0.5f, 22f), new Vector3(8.4f, 1f, 80f), materials["GroundGrass"], true);
            // Trampled dirt patch around the camp (covers the spawn, merchant and campfire area).
            Vector3 dirtCenter = new Vector3(-12.2f, 0.004f, -25.6f);
            CreateBox(parent, "CampDirt", dirtCenter, new Vector3(26.5f, 0.008f, 13.4f), materials["PathDirt"], false);

            // Far scenery (feedback 17.12.2026: «вдалеке пусто, как маленький рабочий участок»): instead of a flat
            // meadow with five isolated rocks, BackdropView procedurally builds low-poly rolling hills covered in
            // conifer / broadleaf / autumn forest, a ring of snow-capped mountain massifs, a waterfall cliff with a
            // river and lake, and slowly drifting clouds — all outside the play-area walls, with no colliders.
            var backdropObject = new GameObject("Backdrop");
            backdropObject.transform.SetParent(parent, false);
            BackdropView backdrop = backdropObject.AddComponent<BackdropView>();
            backdrop.Configure(BackdropMaterials(materials));

            // Lush playable meadow (feedback 17.12.2026): a mosaic of grass colour patches, ~5200 grass tufts and
            // wildflowers; hidden automatically while a village film plays.
            var meadowObject = new GameObject("Meadow");
            meadowObject.transform.SetParent(parent, false);
            meadowObject.AddComponent<MeadowView>().Configure(MeadowMaterials(materials));

            // Invisible play-area boundary (x -48..48, z -38..76): a wide meadow around the enlarged mountain.
            CreateInvisibleWall(parent, "Boundary_West", new Vector3(-48f, 5f, 19f), new Vector3(1f, 12f, 116f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_East", new Vector3(48f, 5f, 19f), new Vector3(1f, 12f, 116f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_South", new Vector3(0f, 5f, -38f), new Vector3(97f, 12f, 1f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_North", new Vector3(0f, 5f, 76f), new Vector3(97f, 12f, 1f), Quaternion.identity);
            BuildPerimeterFence(parent, materials);
            return backdrop;
        }

        private static WeatherView BuildWeather(Transform parent, Light sun, BackdropView backdrop, Dictionary<string, Material> materials)
        {
            var weatherObject = new GameObject("Weather");
            weatherObject.transform.SetParent(parent, false);
            WeatherView weather = weatherObject.AddComponent<WeatherView>();
            weather.Configure(sun, backdrop, materials["WeatherParticle"], SnowMaterials(materials), materials["MountainSnow"]);
            return weather;
        }

        private static void BuildCamp(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var camp = new GameObject("Camp").transform;
            camp.SetParent(parent, false);
            Material fallback = materials["DefaultMat"];

            // v2.29 camp layout: the formerly isolated barrel, crate and stump now form a coherent campfire / camp-work
            // corner around the fire together with logs, a log stack, a pan and a pickaxe; the tent area gets a second
            // small tent and its own props, and paths + lanterns tie the whole camp together.
            CreateBox(camp, "TentPad", new Vector3(TentPosition.x, 0.003f, TentPosition.z), new Vector3(5.8f, 0.006f, 5.4f), materials["PathDirt"], false);
            PlaceModel(camp, QuaterniusModelFolder + "Tent.obj", "Tent", TentPosition, 2.1f, 30f, palette, fallback, true, true);

            // Second small tent on its own pad (Kenney Nature Kit) — a lived-in miners' camp instead of one lonely tent.
            Vector3 smallTentPos = new Vector3(-32.4f, 0f, -29.9f);
            CreateBox(camp, "SmallTentPad", new Vector3(smallTentPos.x, 0.003f, smallTentPos.z), new Vector3(4.0f, 0.006f, 3.6f), materials["PathDirt"], false);
            PlaceModel(camp, KenneyModelFolder + "tent_smallClosed.fbx", "SmallTent", smallTentPos, 1.78f, -18f, palette, fallback, true, true);

            // Tent-side props: supply crate, water barrel and a sitting log beside the big tent.
            PlaceModel(camp, QuaterniusModelFolder + "Crate.obj", "TentCrate", new Vector3(-28.05f, 0f, -25.05f), 0.58f, 14f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "Barrel.obj", "TentBarrel", new Vector3(-32.15f, 0f, -26.55f), 0.9f, 25f, palette, fallback, true, true);
            PlaceModel(camp, KenneyModelFolder + "log.fbx", "TentLog", new Vector3(-31.15f, 0f, -24.25f), 0.4f, 24f, palette, fallback, true, true);

            // Trampled trail from the main camp dirt to the style pavilion and on to the tents.
            CreateBox(camp, "WestPath", new Vector3(-21.9f, 0.0025f, -23.65f), new Vector3(8.8f, 0.005f, 1.65f), materials["PathDirt"], false, Quaternion.Euler(0f, -5f, 0f));
            CreateBox(camp, "TentPath", new Vector3(-28.5f, 0.0025f, -25.1f), new Vector3(6.6f, 0.005f, 1.45f), materials["PathDirt"], false, Quaternion.Euler(0f, 28f, 0f));

            // --- Campfire / camp-work corner
            Vector3 firePos = WorldPos(-6.4f, -8.5f);
            PlaceModel(camp, KenneyModelFolder + "campfire_stones.fbx", "CampfireStones", firePos, 0.18f, 0f, palette, fallback, false, false);
            PlaceModel(camp, QuaterniusModelFolder + "Bonfire.obj", "Bonfire", firePos, 0.3f, 0f, palette, fallback, true, false);

            // Seating logs are arranged around the fire (east and south-west; the mossy stump is the third seat).
            PlaceModel(camp, KenneyModelFolder + "log.fbx", "SitLog", new Vector3(firePos.x + 1.62f, 0f, firePos.z + 0.28f), 0.42f, 14f, palette, fallback, true, true);
            PlaceModel(camp, KenneyModelFolder + "log_large.fbx", "SitLogSW", new Vector3(firePos.x - 0.86f, 0f, firePos.z - 1.42f), 0.5f, 62f, palette, fallback, true, true);

            // The mossy stump is now part of the fire circle (north-west of the fire) with a gold-panning pan on top.
            Vector3 stumpPos = new Vector3(firePos.x - 1.25f, 0f, firePos.z + 0.98f);
            GameObject stumpObject = PlaceModel(camp, QuaterniusModelFolder + "TreeStumpMoss.obj", "Stump", stumpPos, 0.55f, 40f, palette, fallback, true, true);
            // v2.30: put the pan exactly onto the stump's visible top (the old hardcoded y=0.55 left it hovering).
            float stumpTopY = 0.48f;
            if (stumpObject != null)
            {
                Renderer[] stumpRenderers = stumpObject.GetComponentsInChildren<Renderer>();
                float measuredTop = float.MinValue;
                for (int r = 0; r < stumpRenderers.Length; r++)
                {
                    if (stumpRenderers[r] != null && stumpRenderers[r].bounds.max.y > measuredTop)
                    {
                        measuredTop = stumpRenderers[r].bounds.max.y;
                    }
                }

                if (measuredTop > float.MinValue && measuredTop < 2f)
                {
                    stumpTopY = measuredTop;
                }
            }

            PlaceModel(camp, QuaterniusModelFolder + "Pan.obj", "StumpPan", new Vector3(stumpPos.x + 0.01f, stumpTopY - 0.012f, stumpPos.z), 0.085f, 24f, palette, fallback, true, false);

            // Barrel + two stacked crates right beside the stump: one tight supply cluster instead of loose props.
            Vector3 barrelPos = new Vector3(firePos.x - 2.35f, 0f, firePos.z + 0.2f);
            PlaceModel(camp, QuaterniusModelFolder + "Barrel.obj", "Barrel", barrelPos, 1.0f, 18f, palette, fallback, true, true);
            Vector3 cratePos = new Vector3(firePos.x - 2.52f, 0f, firePos.z - 0.72f);
            PlaceModel(camp, QuaterniusModelFolder + "Crate.obj", "Crate", cratePos, 0.68f, -18f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "Crate.obj", "CrateTop", new Vector3(cratePos.x + 0.03f, 0.68f, cratePos.z + 0.04f), 0.42f, 16f, palette, fallback, true, true);

            // Chopped firewood stack completes the corner (Kenney log_stack).
            PlaceModel(camp, KenneyModelFolder + "log_stack.fbx", "LogStack", new Vector3(firePos.x - 3.45f, 0f, firePos.z - 1.18f), 0.74f, 6f, palette, fallback, true, true);

            // A camp pickaxe leaning by the crate (Quaternius textured model, atlas mapped to PickaxeWoodMat).
            var pickPalette = new Dictionary<string, Material> { { "Atlas", materials["PickaxeWoodMat"] } };
            PlaceModel(camp, QuaterniusModelFolder + "PickaxeWood.obj", "CampPickaxe", new Vector3(cratePos.x - 0.62f, 0f, cratePos.z + 0.42f), 0.62f, 28f, pickPalette, materials["PickaxeWoodMat"], true, false);

            // Warm camp lantern near the tents / pavilion corner (the middle-of-camp lantern and sign were removed in v2.30).
            BuildCampLantern(camp, "CampLanternPavilion", new Vector3(-28.35f, 0f, -24.85f), materials);

            var fireLightObject = new GameObject("CampfireLight");
            fireLightObject.transform.SetParent(camp, false);
            fireLightObject.transform.position = new Vector3(firePos.x, 0.55f, firePos.z);
            Light fireLight = fireLightObject.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.62f, 0.3f);
            fireLight.intensity = 2.4f;
            fireLight.range = 8f;
            fireLight.shadows = LightShadows.None;
            AddUrpLightData(fireLightObject);
        }

        /// <summary>v2.29: small wooden lantern post with a glowing lamp and a warm point light (no shadows).</summary>
        private static void BuildCampLantern(Transform parent, string name, Vector3 basePosition, Dictionary<string, Material> materials)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = basePosition;
            CreateBox(root, "Post", new Vector3(0f, 1.05f, 0f), new Vector3(0.12f, 2.1f, 0.12f), materials["WoodDark"], true);
            CreateBox(root, "Arm", new Vector3(0.18f, 2.02f, 0f), new Vector3(0.48f, 0.08f, 0.08f), materials["WoodDark"], false);
            CreateBox(root, "CageTop", new Vector3(0.38f, 1.97f, 0f), new Vector3(0.28f, 0.06f, 0.28f), materials["IronDark"], false);
            CreateBox(root, "Lamp", new Vector3(0.38f, 1.74f, 0f), new Vector3(0.2f, 0.3f, 0.2f), materials["EmissionSpark"], false);
            CreateBox(root, "CageBottom", new Vector3(0.38f, 1.56f, 0f), new Vector3(0.26f, 0.05f, 0.26f), materials["IronDark"], false);

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(root, false);
            lightObject.transform.localPosition = new Vector3(0.38f, 1.82f, 0f);
            Light lamp = lightObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.74f, 0.42f);
            lamp.intensity = 1.55f;
            lamp.range = 7.5f;
            lamp.shadows = LightShadows.None;
            AddUrpLightData(lightObject);
        }

        private static void BuildDecor(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var decor = new GameObject("Decor").transform;
            decor.SetParent(parent, false);
            Material fallback = materials["DefaultMat"];
            var rng = new System.Random(20261216);
            // All playable-area trees are built by ForestView as detailed procedural low-poly meshes (more polygons,
            // root flares, limbs, multi-puff crowns / layered spruce boughs); trunk colliders stay individual objects.
            var treeSpecs = new List<TreeSpec>();

            // A ring of trees just outside the enlarged mountain foot (radius ~40-43 m), keeping the camp, the yard
            // road and the southern film corridor clear.
            string[] ringModels = { "tree_tall", "tree_oak", "tree_default_fall", "tree_oak_fall", "tree_default", "tree_detailed" };
            for (int i = 0; i < 26; i++)
            {
                float angle = ((i / 26f) * Mathf.PI * 2f) + 0.23f;
                float ringRadius = 40.0f + ((i % 3) * 1.55f);
                float tx = MountainGrid.MountainCenter.x + (Mathf.Cos(angle) * ringRadius);
                float tz = MountainGrid.MountainCenter.z + (Mathf.Sin(angle) * ringRadius);
                if (tx < -46.8f || tx > 46.8f || tz < -36.8f || tz > 74.6f) continue;
                if (tx > -34f && tx < 14.5f && tz < -12.5f) continue;       // camp + yard + southern approach stay open
                if (tx > 7f && tx < 29f && tz > -36f && tz < -6f) continue;  // village film corridor stays open
                string ringModel = ringModels[i % ringModels.Length];
                float treeHeight = (5.8f + ((i % 4) * 0.55f)) * 1.55f;
                AddDetailedTree(treeSpecs, ringModel, new Vector3(tx, 0f, tz), treeHeight, (i * 47f) % 360f, decor, "Tree_" + i, true);
            }

            // Dense mixed forest around the mountain + explicit tree lines along the south road, around the hillock
            // and behind it (feedback 17.12.2026: «очень мало растительности, там, где машина уезжает, вообще деревьев
            // нет; намного больше деревьев различных»). More species, taller trees, ~170 trees in total.
            string[] forestModels =
            {
                "tree_tall", "tree_oak", "tree_default_fall", "tree_oak_fall", "tree_default", "tree_simple_fall",
                "tree_detailed", "tree_fat", "tree_thin", "tree_pineSmallA", "tree_pineSmallC", "tree_oak_fall"
            };
            var forestRng = new System.Random(77123);
            int placedForest = 0;
            int forestAttempts = 0;
            while (placedForest < 115 && forestAttempts < 3600)
            {
                forestAttempts++;
                float angle = (float)(forestRng.NextDouble() * Math.PI * 2.0);
                float radius = 39.2f + ((float)forestRng.NextDouble() * 8.2f);
                float x = MountainGrid.MountainCenter.x + (Mathf.Cos(angle) * radius);
                float z = MountainGrid.MountainCenter.z + (Mathf.Sin(angle) * radius * 0.92f);
                if (Mathf.Abs(x) > 46.6f || z < -36.4f || z > 74.4f)
                {
                    continue;
                }

                // Camp + yard + southern approach / village film set stay open.
                if (x > -34f && x < 14.5f && z < -12.5f)
                {
                    continue;
                }

                if (x > 7f && x < 29f && z > -36f && z < -6f)
                {
                    continue;
                }

                float height = 5.4f + ((float)forestRng.NextDouble() * 4.4f);
                float yaw = (float)(forestRng.NextDouble() * 360.0);
                string model = forestModels[placedForest % forestModels.Length];
                AddDetailedTree(treeSpecs, model, new Vector3(x, 0f, z), height, yaw, decor, "ForestTree_" + placedForest, true);
                placedForest++;
            }

            // Tree lines along the road south (both sides), around the hillock and a tall backdrop forest behind it.
            (float x, float z, string model, float h)[] roadTrees =
            {
                // West side of the road (outside the dirt road, clear of the camp).
                (-12.5f, -32.8f, "tree_tall", 7.6f), (-12.8f, -36.8f, "tree_oak", 8.4f), (-12.3f, -40.8f, "tree_default_fall", 7.0f),
                (-12.6f, -44.8f, "tree_oak_fall", 8.8f), (-13.0f, -48.8f, "tree_detailed", 7.4f), (-12.4f, -52.8f, "tree_pineSmallC", 6.2f),
                (-17.2f, -34.2f, "tree_oak", 9.0f), (-17.8f, -38.6f, "tree_tall", 8.2f), (-17.0f, -43.2f, "tree_fat", 7.6f),
                (-17.9f, -47.6f, "tree_oak_fall", 9.4f), (-17.1f, -52.2f, "tree_default", 8.0f), (-18.0f, -56.4f, "tree_tall", 8.8f),
                (-22.8f, -33.4f, "tree_thin", 7.2f), (-23.6f, -37.8f, "tree_oak", 9.2f), (-22.6f, -42.6f, "tree_detailed", 8.2f),
                (-23.9f, -47.0f, "tree_tall", 9.6f), (-22.9f, -51.6f, "tree_oak_fall", 8.4f), (-23.8f, -56.0f, "tree_default_fall", 8.6f),
                (-29.0f, -36.0f, "tree_tall", 9.8f), (-29.6f, -41.2f, "tree_oak", 8.8f), (-28.6f, -46.4f, "tree_fat", 8.4f), (-29.8f, -52.0f, "tree_detailed", 9.2f),
                // East side, beyond the return lane and south of the film corridor.
                (13.0f, -37.8f, "tree_oak", 8.6f), (13.4f, -42.0f, "tree_tall", 8.0f), (12.8f, -46.2f, "tree_default_fall", 7.6f),
                (13.6f, -50.4f, "tree_oak_fall", 9.2f), (13.0f, -54.6f, "tree_detailed", 8.2f),
                (18.0f, -38.2f, "tree_tall", 9.0f), (18.6f, -43.2f, "tree_fat", 8.0f), (17.8f, -48.2f, "tree_oak", 9.4f), (18.8f, -53.2f, "tree_pineSmallA", 6.6f),
                (24.0f, -39.2f, "tree_oak_fall", 8.8f), (24.6f, -44.8f, "tree_tall", 9.6f), (23.8f, -50.4f, "tree_default", 8.4f), (25.0f, -55.4f, "tree_pineSmallC", 6.8f),
                (30.2f, -38.4f, "tree_detailed", 8.6f), (31.0f, -44.0f, "tree_oak", 9.0f), (30.4f, -49.8f, "tree_tall", 9.2f), (31.4f, -55.0f, "tree_oak_fall", 8.8f),
                // Tall backdrop grove right behind the hillock (closes the southern horizon).
                (-14.0f, -59.5f, "tree_tall", 10.4f), (-9.2f, -58.2f, "tree_oak", 9.6f), (-4.6f, -60.4f, "tree_tall", 11.0f),
                (0.0f, -59.0f, "tree_oak_fall", 10.2f), (4.8f, -60.6f, "tree_fat", 9.8f), (9.6f, -58.6f, "tree_tall", 10.8f),
                (14.4f, -60.2f, "tree_oak", 10.0f), (19.4f, -59.0f, "tree_tall", 10.6f), (24.2f, -60.8f, "tree_detailed", 9.6f),
                (-7.0f, -63.6f, "tree_tall", 11.4f), (-1.8f, -64.2f, "tree_oak", 10.8f), (3.6f, -64.0f, "tree_tall", 11.6f),
                (9.0f, -63.8f, "tree_oak_fall", 10.6f), (14.8f, -64.4f, "tree_tall", 11.2f), (20.6f, -63.4f, "tree_fat", 10.2f)
            };
            for (int i = 0; i < roadTrees.Length; i++)
            {
                var rt = roadTrees[i];
                if (rt.h <= 0.1f)
                {
                    continue;
                }

                AddDetailedTree(treeSpecs, rt.model, new Vector3(rt.x, 0f, rt.z), rt.h, (i * 53f) % 360f, decor, "RoadTree_" + i, rt.z > -38f);
            }

            // Extra loose trees on the free south-east and south-west meadow patches outside the clearings.
            (float x, float z, string model, float h)[] southTrees =
            {
                (31.5f, -13.5f, "tree_oak", 8.0f), (34.0f, -18.0f, "tree_tall", 8.8f), (31.0f, -22.5f, "tree_detailed", 7.6f),
                (35.0f, -27.0f, "tree_oak_fall", 8.4f), (32.0f, -31.5f, "tree_tall", 9.0f), (34.5f, -35.5f, "tree_default_fall", 7.8f),
                (-31.0f, -22.0f, "tree_tall", 8.6f), (-34.5f, -26.8f, "tree_oak", 8.2f), (-31.8f, -31.0f, "tree_detailed", 8.8f),
                (-35.0f, -34.5f, "tree_oak_fall", 8.0f), (-34.0f, -13.0f, "tree_tall", 8.4f), (-31.5f, -17.5f, "tree_fat", 7.8f)
            };
            for (int i = 0; i < southTrees.Length; i++)
            {
                var st = southTrees[i];
                AddDetailedTree(treeSpecs, st.model, new Vector3(st.x, 0f, st.z), st.h, (i * 71f) % 360f, decor, "SouthTree_" + i, true);
            }

            // Processing yard (crusher + truck + road): keep scatter away from the yard pad east of the camp.
            // (see PlaceRingScatter below)

            // Big boulders at the foot of the enlarged mountain (ring radius ~39-40 m, clear of the camp sector).
            (float angleDeg, string model, float h, float yaw)[] boulders =
            {
                (-35f, "rock_largeC", 1.8f, 30f), (10f, "rock_largeE", 1.7f, 120f), (50f, "rock_largeA", 1.9f, 75f),
                (95f, "rock_largeC", 1.7f, 200f), (140f, "rock_largeE", 1.8f, 310f), (180f, "rock_largeA", 1.6f, 250f),
                (225f, "rock_largeC", 1.9f, 40f)
            };
            for (int i = 0; i < boulders.Length; i++)
            {
                var b = boulders[i];
                float ang = b.angleDeg * Mathf.Deg2Rad;
                float rad = 39.4f + ((i % 3) * 0.7f);
                var boulderPos = new Vector3(
                    MountainGrid.MountainCenter.x + (Mathf.Cos(ang) * rad),
                    0f,
                    MountainGrid.MountainCenter.z + (Mathf.Sin(ang) * rad));
                PlaceModel(decor, KenneyModelFolder + b.model + ".fbx", "Boulder_" + i, boulderPos, b.h * 1.7f, b.yaw, palette, fallback, true, true);
            }

            // Lush ground cover (feedback 17.12.2026: «травы практически нет, хочется намного больше растительности»):
            // ring around the mountain PLUS dedicated patches in the south meadow, so grass, wild plants, bushes,
            // flowers, pebbles and mushrooms cover the whole playable area — low-poly, just far denser.
            string[] bushModels = { "plant_bush", "plant_bushDetailed", "plant_bushSmall", "plant_bushLarge" };
            string[] grassModels = { "grass", "grass_large", "grass_leafs" };
            string[] plantModels = { "plant_flatShort", "plant_flatTall", "plant_bushDetailed", "plant_bushLarge" };
            string[] flowerModels = { "flower_yellowA", "flower_purpleA", "flower_redA" };
            string[] pebbleModels = { "rock_smallA", "rock_smallC", "rock_smallE", "rock_smallF", "stone_smallA" };
            string[] mushroomModels = { "mushroom_red", "mushroom_tan" };
            PlaceRingScatter(decor, rng, "Bush", bushModels, 220, 38.8f, 46.8f, 0.65f, 1.25f, palette, fallback);
            PlaceRingScatter(decor, rng, "Plant", plantModels, 300, 38.4f, 46.8f, 0.35f, 0.8f, palette, fallback);
            PlaceRingScatter(decor, rng, "Grass", grassModels, 1320, 38.2f, 46.6f, 0.28f, 0.56f, palette, fallback);
            PlaceRingScatter(decor, rng, "Flower", flowerModels, 330, 38.2f, 46.5f, 0.3f, 0.46f, palette, fallback);
            PlaceRingScatter(decor, rng, "Pebble", pebbleModels, 170, 38.2f, 46.2f, 0.24f, 0.48f, palette, fallback);
            PlaceRingScatter(decor, rng, "Mushroom", mushroomModels, 44, 38.4f, 46.0f, 0.16f, 0.3f, palette, fallback);

            // South meadow patches (around the camp, along the road edges, near the yard fence posts).
            PlaceSouthScatter(decor, rng, "SouthGrass", grassModels, 360, 0.28f, 0.54f, palette, fallback);
            PlaceSouthScatter(decor, rng, "SouthPlant", plantModels, 80, 0.34f, 0.74f, palette, fallback);
            PlaceSouthScatter(decor, rng, "SouthBush", bushModels, 36, 0.6f, 1.1f, palette, fallback);
            PlaceSouthScatter(decor, rng, "SouthFlower", flowerModels, 100, 0.3f, 0.44f, palette, fallback);
            PlaceSouthScatter(decor, rng, "SouthPebble", pebbleModels, 40, 0.22f, 0.44f, palette, fallback);
            PlaceSouthScatter(decor, rng, "SouthMushroom", mushroomModels, 22, 0.16f, 0.3f, palette, fallback);

            // Detailed procedural near forest (combined quadrant meshes; ~2-4x the triangles of the old tree models).
            var forestObject = new GameObject("NearForest");
            forestObject.transform.SetParent(decor, false);
            forestObject.AddComponent<ForestView>().Configure(ForestMaterials(materials), treeSpecs.ToArray());
        }

        private static TreeSpecies SpeciesForModel(string model)
        {
            if (string.IsNullOrEmpty(model)) return TreeSpecies.OakGreen;
            if (model.Contains("pine")) return TreeSpecies.Spruce;
            if (model.Contains("tall") || model.Contains("thin") || model.Contains("simple_fall")) return TreeSpecies.Poplar;
            if (model.Contains("oak_fall") || model.Contains("default_fall")) return TreeSpecies.OakAutumn;
            if (model.Contains("fat") || model.Contains("detailed")) return TreeSpecies.BigOak;
            if (model.Contains("oak")) return TreeSpecies.OakGreen;
            return TreeSpecies.Birch;
        }

        /// <summary>
        /// True where no tree may stand: inside the yard bowl with the hillock loop road (x ±16, z −65…−23.5) or closer
        /// than 8.5 m to the continuation country road (feedback 17.12.2026: old «grove behind the hillock» trees ended
        /// up growing out of the new asphalt loop and the road tail).
        /// </summary>
        private static bool IsOnOrNearRoadNetwork(float x, float z)
        {
            if (x > -16f && x < 16f && z > -65f && z < -23.5f)
            {
                return true;
            }

            return GoldTon.World.RoadMap.Distance(x, z) < 8.5f;
        }

        private static void AddDetailedTree(List<TreeSpec> specs, string model, Vector3 position, float height, float yaw, Transform colliderParent, string name, bool collider)
        {
            if (IsOnOrNearRoadNetwork(position.x, position.z))
            {
                // No trees on the road or right in front of it; the road keeps a clean asphalt corridor with lawns.
                return;
            }

            // Near trees live only inside the playable meadow; everything beyond the walls is filled by the
            // BackdropView forest (so the two sets never grow into each other at the boundary).
            if (position.x < -47.2f || position.x > 47.2f || position.z < -37.2f || position.z > 75.2f)
            {
                return;
            }

            // No two trunks/crowns may merge into one mess (feedback 18.12.2026: «есть деревья, которые входят друг
            // в друга»). Keep a minimum gap proportional to both crown sizes.
            for (int i = 0; i < specs.Count; i++)
            {
                TreeSpec other = specs[i];
                float dx = other.Position.x - position.x;
                float dz = other.Position.z - position.z;
                float minDist = Mathf.Max(3.2f, (height + other.Height) * 0.34f);
                if ((dx * dx) + (dz * dz) < minDist * minDist)
                {
                    return;
                }
            }

            specs.Add(new TreeSpec
            {
                Position = position,
                Height = height,
                YawDeg = yaw,
                Species = (int)SpeciesForModel(model)
            });
            if (collider)
            {
                AddTrunkCollider(colliderParent, name, position, height);
            }
        }

        private static Material[] ForestMaterials(Dictionary<string, Material> materials)
        {
            return new[]
            {
                materials["WoodDark"], materials["Birch"], materials["LeafGreen"], materials["LeafDark"],
                materials["LeafLight"], materials["LeafFall"], materials["LeafGold"]
            };
        }

        private static Material[] MeadowMaterials(Dictionary<string, Material> materials)
        {
            return new[]
            {
                materials["MeadowGrass"], materials["MeadowGrassLight"], materials["MeadowGrassDark"], materials["MeadowGrassDry"],
                materials["ColorYellow"], materials["ColorPurple"], materials["ColorRed"], materials["EyeWhite"]
            };
        }

        /// <summary>Low-poly ground cover scattered over the south meadow, skipping the camp dirt, the yard/road and the film corridor.</summary>
        private static void PlaceSouthScatter(Transform parent, System.Random rng, string prefix, string[] models, int count, float heightMin, float heightMax, Dictionary<string, Material> palette, Material fallback)
        {
            int placed = 0;
            int attempts = 0;
            while (placed < count && attempts < count * 40)
            {
                attempts++;
                float x = -37.0f + ((float)rng.NextDouble() * 74.0f);
                float z = -37.0f + ((float)rng.NextDouble() * 30.0f);
                // v2.28: the mountain grid cap now starts at z = -18 (x ±40) and the rock foot is ~37 m from its centre.
                if (z > -18.8f && Mathf.Abs(x) < 40.6f)
                {
                    continue;
                }

                float footDistance = Mathf.Sqrt((x * x) + ((z - MountainGrid.MountainCenter.z) * (z - MountainGrid.MountainCenter.z)));
                if (footDistance < 37.4f)
                {
                    continue;
                }

                // Camp dirt rectangle (v2.28 expanded).
                if (x > -25.8f && x < 1.3f && z > -32.6f && z < -18.7f)
                {
                    continue;
                }

                // Camp tent (moved west) and style pavilion pad stay free of clutter.
                if (x > -34.2f && x < -20.8f && z > -34.8f && z < -18.4f)
                {
                    continue;
                }

                // Yard, turnaround and the asphalt loop road heading south.
                if (x > -13.5f && x < 13.5f && z < -22f)
                {
                    continue;
                }

                // Clear corridor for the intro/finale village film camera (north of the hidden film set).
                if (x > 7f && x < 28f && z > -34f && z < -6f)
                {
                    continue;
                }

                string model = models[rng.Next(models.Length)];
                float height = heightMin + ((float)rng.NextDouble() * (heightMax - heightMin));
                float yaw = (float)(rng.NextDouble() * 360.0);
                PlaceModel(parent, KenneyModelFolder + model + ".fbx", prefix + "_" + placed, new Vector3(x, 0f, z), height, yaw, palette, fallback, true, false);
                placed++;
            }
        }

        private static void PlaceRingScatter(Transform parent, System.Random rng, string prefix, string[] models, int count, float minRadius, float maxRadius, float heightMin, float heightMax, Dictionary<string, Material> palette, Material fallback)
        {
            int placed = 0;
            int attempts = 0;
            while (placed < count && attempts < count * 30)
            {
                attempts++;
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float radius = minRadius + ((float)rng.NextDouble() * (maxRadius - minRadius));
                float x = MountainGrid.MountainCenter.x + (Mathf.Cos(angle) * radius);
                float z = MountainGrid.MountainCenter.z + (Mathf.Sin(angle) * radius);
                // Keep the camp, the spawn, the yard, the pavilion/tent and the village corridor clear.
                if (x > -34f && x < 14.5f && z < -12.5f)
                {
                    continue;
                }

                if (x > 7f && x < 29f && z > -36f && z < -6f)
                {
                    continue;
                }

                if (Mathf.Abs(x) > 47.2f || z < -37.2f || z > 75.2f)
                {
                    continue;
                }

                // Leave a clear belt right at the mountain foot so the start is readable.
                float fx = x - MountainGrid.MountainCenter.x;
                float fz = z - MountainGrid.MountainCenter.z;
                if ((fx * fx) + (fz * fz) < 37.8f * 37.8f)
                {
                    continue;
                }

                string model = models[rng.Next(models.Length)];
                float height = heightMin + ((float)rng.NextDouble() * (heightMax - heightMin));
                float yaw = (float)(rng.NextDouble() * 360.0);
                PlaceModel(parent, KenneyModelFolder + model + ".fbx", prefix + "_" + placed, new Vector3(x, 0f, z), height, yaw, palette, fallback, true, false);
                placed++;
            }
        }

        // ------------------------------------------------------------------ Processing yard (crusher, trucks, road)

        private static YardView BuildYard(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var yard = new GameObject("Yard").transform;
            yard.SetParent(parent, false);

            // Wide dirt pad around the crusher + a proper road heading south: the truck leaves forward, curves around
            // the hillock, disappears behind it and comes back forward along the east turnaround lane.
            CreateBox(yard, "YardPad", new Vector3(-1.6f, 0.005f, -28.5f), new Vector3(18.5f, 0.01f, 8.0f), materials["PathDirt"], false);
            CreateBox(yard, "YardTurnPad", new Vector3(4.4f, 0.0065f, -28.6f), new Vector3(11.5f, 0.012f, 7.2f), materials["PathDirt"], false);
            // Asphalt road: feedback 17.12.2026 — the hillock must not stand on a paved slab and there must be no
            // grass on the road. The asphalt is now a proper ring road AROUND the hillock island (built at runtime by
            // BackdropView.BuildYardLoop with edge lines, dashed centreline and skirts) plus the country road tail;
            // the square YardRoad slab was removed.

            // Grassy hillock island inside the loop (smaller, so there is a clear grass gap to the asphalt edges).
            CreatePrimitive(yard, "HillockA", PrimitiveType.Sphere, new Vector3(0f, -0.35f, -47.3f), new Vector3(6.6f, 6.4f, 6.2f), Quaternion.identity, materials["GroundGrass"], false);
            CreatePrimitive(yard, "HillockB", PrimitiveType.Sphere, new Vector3(1.7f, -0.4f, -48.0f), new Vector3(3.8f, 3.6f, 3.8f), Quaternion.identity, materials["LeafGreen"], false);
            // Three small trees on the island, spaced so their crowns do not merge into each other.
            var hillTrees = new List<TreeSpec>
            {
                new TreeSpec { Position = new Vector3(0.0f, 2.35f, -47.6f), Height = 3.4f, YawDeg = 40f, Species = (int)TreeSpecies.OakGreen },
                new TreeSpec { Position = new Vector3(-2.0f, 1.65f, -46.8f), Height = 3.2f, YawDeg = 150f, Species = (int)TreeSpecies.Spruce },
                new TreeSpec { Position = new Vector3(1.9f, 1.8f, -47.4f), Height = 3.0f, YawDeg = 260f, Species = (int)TreeSpecies.OakAutumn }
            };
            var hillForest = new GameObject("HillockTrees");
            hillForest.transform.SetParent(yard, false);
            hillForest.AddComponent<ForestView>().Configure(ForestMaterials(materials), hillTrees.ToArray());

            // Roadside lantern posts along both outer sides of the loop road: grounded bases, tall wooden posts and a
            // framed lamp housing attached to the top (v2.30: previously the bright cubes looked like they floated).
            for (int p = 0; p < 6; p++)
            {
                float pz = -33.8f - (p * 3.3f);
                BuildRoadLantern(yard, "RoadLanternL_" + p, new Vector3(-12.0f, 0.02f, pz), materials);
                BuildRoadLantern(yard, "RoadLanternR_" + p, new Vector3(12.2f, 0.02f, pz + 1.2f), materials);
            }

            // --- Crusher machine
            var crusher = new GameObject("Crusher");
            crusher.transform.SetParent(yard, false);
            crusher.transform.position = CrusherPosition;
            var head = new GameObject("CrusherHead").transform;
            head.SetParent(crusher.transform, false);

            // Kenney Factory Kit (CC0, kenney.nl / shorepine/kenney mirror): fortified machine body + big square hopper,
            // with rotating drive cogs on the front. Plus our own output tray, sign and canopy.
            var kenneyFactory = new Dictionary<string, Material> { { "colormap", materials["KenneyFactoryMat"] } };
            CreateBox(crusher.transform, "Base", new Vector3(0f, 0.25f, 0f), new Vector3(3.05f, 0.5f, 2.55f), materials["IronDark"], false);

            var machineVisual = new GameObject("MachineVisual").transform;
            machineVisual.SetParent(head, false);
            machineVisual.localPosition = new Vector3(0f, 0.5f, -0.12f);
            InstantiateLocalModel(machineVisual, KenneyVehiclesFolder + "machine-fortified.obj", "KenneyMachineFortified", 1.55f, kenneyFactory, materials["KenneyFactoryMat"], 0);

            var hopperVisual = new GameObject("HopperVisual").transform;
            hopperVisual.SetParent(head, false);
            hopperVisual.localPosition = new Vector3(0f, 1.88f, -0.12f);
            InstantiateLocalModel(hopperVisual, KenneyVehiclesFolder + "hopper-high-square.obj", "KenneyHopperHighSquare", 1.5f, kenneyFactory, materials["KenneyFactoryMat"], 0);

            // Rotating drive cogs on the front face (Kenney Factory Kit cogs spin around their axle while crushing).
            var drum = new GameObject("Drum").transform;
            drum.SetParent(head, false);
            drum.localPosition = new Vector3(0f, 1.28f, 0.86f);
            drum.localRotation = Quaternion.Euler(90f, 0f, 0f);
            InstantiateKenneyModel(drum, "cog-b", new Vector3(0f, 0.02f, -0.12f), new Vector3(0f, 0f, 90f), 1.18f, materials["KenneyFactoryMat"]);
            InstantiateKenneyModel(drum, "cog-a", new Vector3(0.52f, 0.48f, -0.2f), new Vector3(0f, 0f, 25f), 0.64f, materials["KenneyFactoryMat"]);
            InstantiateKenneyModel(drum, "cog-c", new Vector3(-0.52f, 0.48f, -0.2f), new Vector3(0f, 0f, -15f), 0.64f, materials["KenneyFactoryMat"]);

            // Small output tray and chute at the front foot of the machine.
            CreateBox(head, "Tray", new Vector3(0f, 0.62f, 1.32f), new Vector3(1.0f, 0.08f, 0.58f), materials["Steel"], false);
            CreateBox(head, "TrayLipL", new Vector3(-0.5f, 0.7f, 1.32f), new Vector3(0.06f, 0.18f, 0.58f), materials["IronDark"], false);
            CreateBox(head, "TrayLipR", new Vector3(0.5f, 0.7f, 1.32f), new Vector3(0.06f, 0.18f, 0.58f), materials["IronDark"], false);

            // Orange safety bollards from the same kit.
            InstantiateKenneyModel(yard, "warning-orange", new Vector3(-3.55f, 0f, -25.9f), Vector3.zero, 0.75f, materials["KenneyFactoryMat"]);
            InstantiateKenneyModel(yard, "warning-orange", new Vector3(2.5f, 0f, -26.0f), new Vector3(0f, 30f, 0f), 0.75f, materials["KenneyFactoryMat"]);

            // v2.29: ore-storage staging area west of the crusher — crates, barrels, firewood, an ore heap and a shovel
            // right beside the machine, so the processing yard reads as a working place instead of an empty pad.
            Material fallback = materials["DefaultMat"];
            Vector3 storageCrate = new Vector3(-8.6f, 0f, -26.5f);
            PlaceModel(yard, QuaterniusModelFolder + "Crate.obj", "YardCrateA", storageCrate, 0.72f, -12f, palette, fallback, true, true);
            PlaceModel(yard, QuaterniusModelFolder + "Crate.obj", "YardCrateTop", new Vector3(storageCrate.x + 0.04f, 0.72f, storageCrate.z + 0.03f), 0.42f, 10f, palette, fallback, true, true);
            PlaceModel(yard, QuaterniusModelFolder + "Crate.obj", "YardCrateB", new Vector3(-9.35f, 0f, -26.2f), 0.56f, 20f, palette, fallback, true, true);
            PlaceModel(yard, QuaterniusModelFolder + "Barrel.obj", "YardBarrelA", new Vector3(-8.92f, 0f, -27.55f), 0.95f, 14f, palette, fallback, true, true);
            PlaceModel(yard, QuaterniusModelFolder + "Barrel.obj", "YardBarrelB", new Vector3(-9.68f, 0f, -27.26f), 0.82f, -22f, palette, fallback, true, true);
            PlaceModel(yard, KenneyModelFolder + "log_stack.fbx", "YardLogStack", new Vector3(-8.35f, 0f, -28.45f), 0.76f, 4f, palette, fallback, true, true);
            var orePalette = new Dictionary<string, Material> { { "Gold", materials["Gold"] }, { "Stone", materials["Stone"] } };
            PlaceModel(yard, QuaterniusModelFolder + "GoldRocks.obj", "YardOrePile", new Vector3(-9.48f, 0f, -28.42f), 0.42f, 35f, orePalette, materials["Stone"], true, true);
            PlaceModel(yard, QuaterniusModelFolder + "Shovel.obj", "YardShovel", new Vector3(-8.86f, 0f, -29.02f), 0.86f, 16f, palette, fallback, true, false);

            // Canopy over the machine + sign board. The posts have real colliders (feedback: you could walk through them).
            Material wood = materials["WoodDark"];
            CreateBox(crusher.transform, "PostFL", new Vector3(-1.7f, 1.75f, 1.2f), new Vector3(0.12f, 3.5f, 0.12f), wood, true);
            CreateBox(crusher.transform, "PostFR", new Vector3(1.7f, 1.75f, 1.2f), new Vector3(0.12f, 3.5f, 0.12f), wood, true);
            CreateBox(crusher.transform, "PostBL", new Vector3(-1.7f, 1.75f, -1.4f), new Vector3(0.12f, 3.5f, 0.12f), wood, true);
            CreateBox(crusher.transform, "PostBR", new Vector3(1.7f, 1.75f, -1.4f), new Vector3(0.12f, 3.5f, 0.12f), wood, true);
            CreateBox(crusher.transform, "Roof", new Vector3(0f, 3.56f, -0.1f), new Vector3(4.2f, 0.14f, 3.2f), materials["TentGreen"], false);
            CreateBox(crusher.transform, "Sign", new Vector3(0f, 3.08f, 0.95f), new Vector3(1.8f, 0.46f, 0.08f), materials["WoodInner"], false);
            CreateBox(crusher.transform, "SignMark", new Vector3(0f, 3.08f, 1.0f), new Vector3(0.5f, 0.16f, 0.04f), materials["AccentRed"], false);

            var colliderObject = new GameObject("CrusherCollider");
            colliderObject.transform.SetParent(crusher.transform, false);
            colliderObject.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            BoxCollider box = colliderObject.AddComponent<BoxCollider>();
            box.size = new Vector3(3.05f, 2.7f, 2.5f);

            // World-space progress bar mounted on the front of the crusher (visible from the player's side).
            var progressBack = CreateBox(crusher.transform, "CrushProgressBack", new Vector3(0f, 3.02f, 1.26f), new Vector3(2.04f, 0.28f, 0.08f), materials["IronDark"], false);
            progressBack.SetActive(false);
            var progressFill = CreateBox(crusher.transform, "CrushProgressFill", new Vector3(-0.95f, 3.02f, 1.31f), new Vector3(0.001f, 0.16f, 0.06f), materials["Highlight"], false);
            progressFill.SetActive(false);

            // Dust and sparks from the hopper while crushing.
            ParticleSystem dust = CreateParticleSystem(yard, "CrusherDust", new Vector3(CrusherPosition.x, 3.35f, CrusherPosition.z), materials["ParticleDirt"], true, false);
            dust.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var dustMain = dust.main;
            dustMain.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            dustMain.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2.0f);
            dustMain.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            dustMain.startColor = new Color(0.78f, 0.7f, 0.56f, 0.75f);
            dustMain.gravityModifier = 0.25f;
            dustMain.maxParticles = 80;
            var dustEmission = dust.emission;
            dustEmission.rateOverTime = 24f;
            var dustShape = dust.shape;
            dustShape.shapeType = ParticleSystemShapeType.Cone;
            dustShape.angle = 30f;
            dustShape.radius = 0.45f;

            ParticleSystem sparks = CreateParticleSystem(yard, "CrusherSparks", new Vector3(CrusherPosition.x, 1.1f, CrusherPosition.z + 1.0f), materials["ParticleSpark"], true, false);
            sparks.transform.rotation = Quaternion.Euler(-70f, 0f, 0f);
            var sparkMain = sparks.main;
            sparkMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            sparkMain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
            sparkMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            sparkMain.startColor = new Color(1f, 0.84f, 0.42f, 1f);
            sparkMain.gravityModifier = 1.2f;
            sparkMain.maxParticles = 60;
            var sparkEmission = sparks.emission;
            sparkEmission.rateOverTime = 16f;
            var sparkShape = sparks.shape;
            sparkShape.shapeType = ParticleSystemShapeType.Cone;
            sparkShape.angle = 34f;
            sparkShape.radius = 0.12f;

            // --- Main truck (front along +X, rotated to face south so the golden cargo is seen from the yard side)
            var truck = new GameObject("Truck");
            truck.transform.SetParent(yard, false);
            truck.transform.position = TruckParkedPosition;
            truck.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            BuildTruckModel(truck.transform, materials, out Transform cargo);
            AddBoxCollider(truck.transform, "TruckCollider", new Vector3(0f, 1.15f, 0f), new Vector3(4.9f, 2.3f, 2.75f));

            // --- Two more trucks for the finale convoy (inactive until the last three loads are ready).
            var convoyTrucks = new Transform[2];
            var convoyCargos = new Transform[2];
            for (int c = 0; c < 2; c++)
            {
                var extra = new GameObject("ConvoyTruck" + (c + 1));
                extra.transform.SetParent(yard, false);
                extra.transform.position = new Vector3(TruckParkedPosition.x, 0f, TruckParkedPosition.z - 6.4f - (c * 5.2f));
                extra.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                BuildTruckModel(extra.transform, materials, out Transform extraCargo);
                AddBoxCollider(extra.transform, "TruckCollider", new Vector3(0f, 1.15f, 0f), new Vector3(4.9f, 2.3f, 2.75f));
                extra.SetActive(false);
                convoyTrucks[c] = extra.transform;
                convoyCargos[c] = extraCargo;
            }

            YardView view = yard.gameObject.AddComponent<YardView>();
            view.Configure(
                head,
                drum,
                truck.transform,
                cargo,
                TruckParkedPosition,
                TruckExitPosition,
                convoyTrucks,
                convoyCargos,
                progressBack.transform,
                progressFill.transform,
                dust,
                sparks,
                truck.transform,
                materials["Gold"],
                materials["Highlight"]);
            return view;
        }

        private static void AddBoxCollider(Transform parent, string name, Vector3 localCenter, Vector3 size)
        {
            var colliderObject = new GameObject(name);
            colliderObject.transform.SetParent(parent, false);
            colliderObject.transform.localPosition = localCenter;
            BoxCollider box = colliderObject.AddComponent<BoxCollider>();
            box.size = size;
        }

        private static void BuildTruckModel(Transform root, Dictionary<string, Material> m, out Transform cargo)
        {
            // Kenney Car Kit «Truck Flat» (CC0, kenney.nl / shorepine/kenney mirror): real low-poly flatbed truck
            // (3868 verts) with the original colormap atlas. Model front is +Z; rotate +90° around Y so it faces +X.
            var visual = new GameObject("TruckFlatVisual").transform;
            visual.SetParent(root, false);
            visual.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var carPalette = new Dictionary<string, Material> { { "colormap", m["KenneyCarMat"] } };
            InstantiateLocalModel(visual, KenneyVehiclesFolder + "truck-flat.obj", "KenneyTruckFlat", 2.32f, carPalette, m["KenneyCarMat"], 0);

            // Golden cargo heap on the flatbed (rear = -X).
            var cargoRoot = new GameObject("Cargo").transform;
            cargoRoot.SetParent(root, false);
            cargoRoot.localPosition = new Vector3(-0.86f, 1.0f, 0f);
            CreateBox(cargoRoot, "GoldBed", new Vector3(0f, 0.12f, 0f), new Vector3(2.5f, 0.2f, 1.95f), m["Gold"], false);
            CreateBox(cargoRoot, "GoldPile", new Vector3(-0.15f, 0.44f, 0f), new Vector3(1.85f, 0.5f, 1.62f), m["Gold"], false, Quaternion.Euler(0f, 6f, 0f));
            CreateBox(cargoRoot, "GoldTop", new Vector3(-0.08f, 0.74f, 0.05f), new Vector3(1.2f, 0.24f, 1.05f), m["Highlight"], false, Quaternion.Euler(0f, 18f, 0f));
            CreatePrimitive(cargoRoot, "GoldMoundA", PrimitiveType.Sphere, new Vector3(0.72f, 0.5f, 0.34f), new Vector3(1.05f, 0.6f, 0.95f), Quaternion.identity, m["Highlight"], false);
            CreatePrimitive(cargoRoot, "GoldMoundB", PrimitiveType.Sphere, new Vector3(0.52f, 0.46f, -0.48f), new Vector3(0.9f, 0.55f, 0.85f), Quaternion.identity, m["Gold"], false);
            cargo = cargoRoot;
        }

        /// <summary>
        /// Instantiates a converted Kenney GLB→OBJ model under a parent in local space with a uniform scale (for flat
        /// parts like cogs where normalising by height would be wrong), mapped to its colormap material and stripped of
        /// imported colliders.
        /// </summary>
        private static GameObject InstantiateKenneyModel(Transform parent, string modelName, Vector3 localPosition, Vector3 localEuler, float uniformScale, Material material)
        {
            string assetPath = KenneyVehiclesFolder + modelName + ".obj";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] Kenney model missing: " + assetPath);
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = modelName;
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.Euler(localEuler);
            instance.transform.localScale = Vector3.one * uniformScale;
            ApplyPalette(instance, new Dictionary<string, Material> { { "colormap", material } }, material, true, true);
            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            return instance;
        }

        // ------------------------------------------------------------------ Village (story layer)

        private static readonly Vector3 VillageCenter = new Vector3(17f, 0f, -24f);

        private static VillageView BuildVillage(Transform parent, Dictionary<string, Material> materials)
        {
            var village = new GameObject("Village").transform;
            village.SetParent(parent, false);
            village.position = VillageCenter;

            // Everything visible lives under "Stage": the stage is hidden during gameplay and shown only by the
            // cinematic camera (intro film and the finale film).
            var stage = new GameObject("Stage").transform;
            stage.SetParent(village, false);

            // Packed earth square, the path from the camp and a dry cracked patch around the well.
            CreateBox(stage, "VillagePad", new Vector3(0f, 0.005f, 0f), new Vector3(17f, 0.01f, 12.5f), materials["PathDirt"], false);
            CreateBox(stage, "VillagePath", new Vector3(-22.5f, 0.006f, 2.5f), new Vector3(32f, 0.012f, 2.4f), materials["PathDirt"], false, Quaternion.Euler(0f, 6f, 0f));

            Material wall = materials["VillageWall"];
            Material thatch = materials["Thatch"];
            Material thatchDark = materials["ThatchDark"];
            Material dark = materials["WoodDark"];
            (float x, float z, float scale, float yaw)[] huts =
            {
                (-5.2f, 3.6f, 1.0f, 200f), (5.4f, 3.4f, 0.92f, 160f), (-5.6f, -3.8f, 0.95f, 225f), (5.2f, -4.0f, 1.05f, 140f), (-0.2f, -6.0f, 0.8f, 180f)
            };
            for (int i = 0; i < huts.Length; i++)
            {
                BuildHut(stage, "Hut_" + i, new Vector3(huts[i].x, 0f, huts[i].z), huts[i].yaw, huts[i].scale, wall, thatch, thatchDark, dark, materials);
            }

            // The well in the middle of the village: stone base (with collider), rim blocks and the water disc.
            var well = new GameObject("Well");
            well.transform.SetParent(stage, false);
            well.transform.localPosition = Vector3.zero;
            CreatePrimitive(well.transform, "WellBase", PrimitiveType.Cylinder, new Vector3(0f, 0.3f, 0f), new Vector3(2.9f, 0.3f, 2.9f), Quaternion.identity, materials["StoneDark"], true);
            for (int b = 0; b < 8; b++)
            {
                float angle = b * (Mathf.PI * 0.25f);
                float radius = 1.28f;
                CreateBox(well.transform, "Rim" + b, new Vector3(Mathf.Cos(angle) * radius, 0.76f, Mathf.Sin(angle) * radius), new Vector3(1.0f, 0.56f, 0.5f), materials["Stone"], false, Quaternion.Euler(0f, -(angle * Mathf.Rad2Deg) + 90f, 0f));
            }

            // Two wooden posts and a crossbar over the well (with a rope hanging down).
            CreateBox(well.transform, "WellPostL", new Vector3(-1.4f, 1.7f, 0f), new Vector3(0.14f, 2.6f, 0.14f), dark, true);
            CreateBox(well.transform, "WellPostR", new Vector3(1.4f, 1.7f, 0f), new Vector3(0.14f, 2.6f, 0.14f), dark, true);
            CreateBox(well.transform, "WellBeam", new Vector3(0f, 2.95f, 0f), new Vector3(3.2f, 0.13f, 0.13f), dark, false);
            CreateBox(well.transform, "WellRope", new Vector3(0.15f, 2.05f, 0f), new Vector3(0.035f, 1.7f, 0.035f), materials["ColorTan"], false);
            CreatePrimitive(well.transform, "WellBucket", PrimitiveType.Cylinder, new Vector3(0.15f, 1.2f, 0f), new Vector3(0.34f, 0.22f, 0.34f), Quaternion.identity, materials["Wood"], false);

            GameObject water = CreatePrimitive(well.transform, "Water", PrimitiveType.Cylinder, new Vector3(0f, 0.92f, 0f), new Vector3(2.05f, 0.02f, 2.05f), Quaternion.identity, materials["Water"], false);
            water.SetActive(false);

            // Villagers around the well (dark skin, bright wraps, faces with eyes; they hop when the water arrives).
            (float x, float z, Material wrap, float yawOffset)[] villagerDefs =
            {
                (-2.7f, 1.9f, materials["AccentRed"], 0f), (2.9f, 1.6f, materials["ColorYellow"], 0f),
                (-2.4f, -2.2f, materials["TentGreen"], 0f), (2.5f, -2.4f, materials["ColorPurple"], 0f)
            };
            var villagers = new Transform[villagerDefs.Length];
            for (int i = 0; i < villagerDefs.Length; i++)
            {
                Vector3 position = new Vector3(villagerDefs[i].x, 0f, villagerDefs[i].z);
                float yaw = Mathf.Atan2(-position.x, -position.z) * Mathf.Rad2Deg + villagerDefs[i].yawOffset;
                villagers[i] = BuildVillager(stage, "Villager_" + i, position, yaw, villagerDefs[i].wrap, materials);
            }

            // God: a giant glowing low-poly figure floating above the roofs (hidden until the finale film).
            Transform god = BuildGod(stage, materials);

            // Dedicated cinematic camera: disabled during gameplay, enabled only for the films.
            var cameraObject = new GameObject("CinematicCamera");
            cameraObject.transform.SetParent(village, false);
            cameraObject.transform.position = VillageCenter + new Vector3(-7f, 3f, 10f);
            Camera cinematic = cameraObject.AddComponent<Camera>();
            cinematic.enabled = false;
            cinematic.clearFlags = CameraClearFlags.Skybox;
            cinematic.backgroundColor = new Color(0.615f, 0.698f, 0.749f, 1f);
            cinematic.fieldOfView = 50f;
            cinematic.nearClipPlane = 0.1f;
            cinematic.farClipPlane = 260f;

            VillageView view = village.gameObject.AddComponent<VillageView>();
            view.Configure(stage, water.transform, god, villagers, cinematic);
            return view;
        }

        private static readonly Vector3 MerchantPosition = new Vector3(-9.6f, 0f, -19.4f);

        /// <summary>
        /// Trade stall in the camp (feedback 18.12.2026: «я не вижу магазин, где я могу покупать вещи»): a small
        /// striped-awning kiosk with a counter, crates, a golden-coin sign and a low-poly merchant (same figure style
        /// as the villagers) who turns to the player, waves and opens the shop / upgrades screen on E with a phrase.
        /// </summary>
        private static void BuildMerchant(Transform parent, Dictionary<string, Material> materials, GameSession session)
        {
            var root = new GameObject("Merchant").transform;
            root.SetParent(parent, false);
            root.position = MerchantPosition;
            Vector3 toSpawn = SpawnPosition - MerchantPosition;
            toSpawn.y = 0f;
            float yaw = Mathf.Atan2(toSpawn.x, toSpawn.z) * Mathf.Rad2Deg;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            Material wood = materials["WoodDark"];
            Material woodLight = materials["Wood"];
            Material tent = materials["TentGreen"];
            Material tentLight = materials["TentLight"];

            // Counter with a real collider, trim and a top board.
            CreateBox(root, "Counter", new Vector3(0f, 0.48f, 0.72f), new Vector3(2.3f, 0.96f, 0.55f), wood, true);
            CreateBox(root, "CounterTop", new Vector3(0f, 0.99f, 0.72f), new Vector3(2.5f, 0.09f, 0.68f), woodLight, false);
            CreateBox(root, "CounterTrim", new Vector3(0f, 0.22f, 1.0f), new Vector3(2.3f, 0.16f, 0.03f), materials["ColorYellow"], false);
            // Crates and a clay pot beside the counter.
            CreateBox(root, "CrateA", new Vector3(-1.55f, 0.28f, 0.4f), new Vector3(0.55f, 0.56f, 0.55f), woodLight, false);
            CreateBox(root, "CrateB", new Vector3(-1.55f, 0.78f, 0.4f), new Vector3(0.42f, 0.42f, 0.42f), wood, false);
            CreatePrimitive(root, "PotA", PrimitiveType.Cylinder, new Vector3(1.55f, 0.26f, 0.5f), new Vector3(0.5f, 0.28f, 0.5f), Quaternion.identity, materials["RockClay"], false);
            // Posts and a striped cloth awning.
            CreateBox(root, "PostL", new Vector3(-1.15f, 1.45f, 0.92f), new Vector3(0.12f, 2.9f, 0.12f), wood, false);
            CreateBox(root, "PostR", new Vector3(1.15f, 1.45f, 0.92f), new Vector3(0.12f, 2.9f, 0.12f), wood, false);
            CreateBox(root, "AwningA", new Vector3(0f, 3.0f, 0.2f), new Vector3(2.95f, 0.08f, 1.95f), tent, false, Quaternion.Euler(-8f, 0f, 0f));
            CreateBox(root, "AwningB", new Vector3(0f, 2.92f, 0.72f), new Vector3(2.95f, 0.07f, 0.44f), tentLight, false, Quaternion.Euler(-8f, 0f, 0f));
            // Hanging sign with a golden coin emblem.
            CreateBox(root, "Sign", new Vector3(0f, 2.44f, 0.98f), new Vector3(1.55f, 0.44f, 0.07f), woodLight, false);
            CreatePrimitive(root, "Coin", PrimitiveType.Cylinder, new Vector3(0f, 2.44f, 1.03f), new Vector3(0.34f, 0.035f, 0.34f), Quaternion.Euler(90f, 0f, 0f), materials["Gold"], false);

            // The merchant figure (dark skin, green tunic, yellow sash and head wrap, tan apron) with arm pivots.
            var npc = new GameObject("MerchantNpc");
            npc.transform.SetParent(root, false);
            npc.transform.localPosition = new Vector3(0f, 0f, 0.12f);
            Transform armR = BuildMerchantBody(npc.transform, materials);
            MerchantNpcView view = npc.AddComponent<MerchantNpcView>();
            view.Configure(session, armR);
            session.ConfigureMerchant(view, MerchantPosition);
        }

        private static Transform BuildMerchantBody(Transform root, Dictionary<string, Material> m)
        {
            Material skin = m["SkinDark"];
            CreateBox(root, "LegL", new Vector3(-0.11f, 0.42f, 0f), new Vector3(0.15f, 0.84f, 0.17f), m["Trousers"], false);
            CreateBox(root, "LegR", new Vector3(0.11f, 0.42f, 0f), new Vector3(0.15f, 0.84f, 0.17f), m["Trousers"], false);
            CreateBox(root, "FootL", new Vector3(-0.11f, 0.05f, 0.05f), new Vector3(0.17f, 0.1f, 0.27f), m["Boots"], false);
            CreateBox(root, "FootR", new Vector3(0.11f, 0.05f, 0.05f), new Vector3(0.17f, 0.1f, 0.27f), m["Boots"], false);
            CreateBox(root, "Tunic", new Vector3(0f, 1.08f, 0f), new Vector3(0.5f, 0.62f, 0.3f), m["TentGreen"], false);
            CreateBox(root, "Sash", new Vector3(0f, 1.33f, 0.01f), new Vector3(0.52f, 0.1f, 0.32f), m["ColorYellow"], false);
            CreateBox(root, "Apron", new Vector3(0f, 0.97f, 0.166f), new Vector3(0.36f, 0.6f, 0.03f), m["ColorTan"], false);
            CreateBox(root, "Necklace", new Vector3(0f, 1.4f, 0.155f), new Vector3(0.3f, 0.05f, 0.04f), m["Highlight"], false);
            // Neck bridging the tunic and the head (feedback 18.12.2026: the head looked detached from the torso).
            CreateBox(root, "Neck", new Vector3(0f, 1.43f, 0f), new Vector3(0.16f, 0.16f, 0.16f), skin, false);

            Transform armL = NewPivot(root, "ArmLPivot", new Vector3(-0.32f, 1.34f, 0f));
            CreateBox(armL, "ArmL", new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.46f, 0.15f), skin, false, Quaternion.Euler(0f, 0f, -7f));
            CreateBox(armL, "HandL", new Vector3(-0.035f, -0.49f, 0.02f), new Vector3(0.11f, 0.12f, 0.13f), skin, false);
            Transform armR = NewPivot(root, "ArmRPivot", new Vector3(0.32f, 1.34f, 0f));
            CreateBox(armR, "ArmR", new Vector3(0f, -0.22f, 0f), new Vector3(0.13f, 0.46f, 0.15f), skin, false, Quaternion.Euler(0f, 0f, 7f));
            CreateBox(armR, "HandR", new Vector3(0.035f, -0.49f, 0.02f), new Vector3(0.11f, 0.12f, 0.13f), skin, false);

            CreateBox(root, "Head", new Vector3(0f, 1.66f, 0f), new Vector3(0.36f, 0.38f, 0.34f), skin, false);
            CreateBox(root, "EarL", new Vector3(-0.195f, 1.66f, 0f), new Vector3(0.05f, 0.11f, 0.08f), skin, false);
            CreateBox(root, "EarR", new Vector3(0.195f, 1.66f, 0f), new Vector3(0.05f, 0.11f, 0.08f), skin, false);
            CreateBox(root, "Hair", new Vector3(0f, 1.855f, -0.01f), new Vector3(0.38f, 0.1f, 0.36f), m["BarePole"], false);
            CreateBox(root, "EyeWhiteL", new Vector3(-0.085f, 1.69f, 0.172f), new Vector3(0.094f, 0.07f, 0.02f), m["EyeWhite"], false);
            CreateBox(root, "EyeWhiteR", new Vector3(0.085f, 1.69f, 0.172f), new Vector3(0.094f, 0.07f, 0.02f), m["EyeWhite"], false);
            CreateBox(root, "PupilL", new Vector3(-0.08f, 1.69f, 0.184f), new Vector3(0.046f, 0.06f, 0.015f), m["Boots"], false);
            CreateBox(root, "PupilR", new Vector3(0.08f, 1.69f, 0.184f), new Vector3(0.046f, 0.06f, 0.015f), m["Boots"], false);
            CreateBox(root, "BrowL", new Vector3(-0.085f, 1.75f, 0.172f), new Vector3(0.1f, 0.028f, 0.02f), m["Boots"], false, Quaternion.Euler(0f, 0f, 6f));
            CreateBox(root, "BrowR", new Vector3(0.085f, 1.75f, 0.172f), new Vector3(0.1f, 0.028f, 0.02f), m["Boots"], false, Quaternion.Euler(0f, 0f, -6f));
            CreateBox(root, "Nose", new Vector3(0f, 1.635f, 0.185f), new Vector3(0.07f, 0.09f, 0.06f), skin, false);
            CreateBox(root, "Mouth", new Vector3(0f, 1.545f, 0.172f), new Vector3(0.16f, 0.045f, 0.02f), m["ColorRedDark"], false);
            // Bright merchant head wrap.
            CreateBox(root, "HeadWrap", new Vector3(0f, 1.9f, 0f), new Vector3(0.4f, 0.11f, 0.4f), m["ColorYellow"], false);
            CreateBox(root, "HeadWrapBand", new Vector3(0f, 1.86f, 0.01f), new Vector3(0.41f, 0.045f, 0.41f), m["AccentRed"], false);
            CreateBox(root, "HeadWrapKnot", new Vector3(0.2f, 1.88f, -0.08f), new Vector3(0.1f, 0.14f, 0.1f), m["ColorYellow"], false, Quaternion.Euler(0f, 0f, -20f));
            return armR;
        }

        private static void BuildHut(Transform parent, string name, Vector3 localPosition, float yaw, float scale, Material wall, Material thatch, Material thatchDark, Material dark, Dictionary<string, Material> m)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * scale;

            CreateBox(root.transform, "Floor", new Vector3(0f, 0.12f, 0f), new Vector3(3.4f, 0.24f, 3.0f), m["StoneDark"], false);
            CreateBox(root.transform, "Walls", new Vector3(0f, 1.25f, 0f), new Vector3(3.1f, 2.1f, 2.7f), wall, true);
            // Low-poly thatched gable roof: two tilted slabs and a ridge log.
            CreateBox(root.transform, "RoofA", new Vector3(0f, 2.62f, -0.72f), new Vector3(3.9f, 0.16f, 2.05f), thatch, false, Quaternion.Euler(-29f, 0f, 0f));
            CreateBox(root.transform, "RoofB", new Vector3(0f, 2.62f, 0.72f), new Vector3(3.9f, 0.16f, 2.05f), thatch, false, Quaternion.Euler(29f, 0f, 0f));
            CreatePrimitive(root.transform, "Ridge", PrimitiveType.Cylinder, new Vector3(0f, 3.12f, 0f), new Vector3(0.5f, 2.0f, 0.5f), Quaternion.Euler(0f, 0f, 90f), thatchDark, false);
            CreateBox(root.transform, "RoofCap", new Vector3(0f, 3.42f, 0f), new Vector3(4.05f, 0.12f, 0.42f), thatchDark, false, Quaternion.Euler(0f, 0f, 0f));

            // Door and shuttered window on the front (+Z) wall; a clay pot by the door.
            CreateBox(root.transform, "Door", new Vector3(0f, 0.98f, 1.37f), new Vector3(0.84f, 1.66f, 0.07f), dark, false);
            CreateBox(root.transform, "Window", new Vector3(0.95f, 1.48f, 1.37f), new Vector3(0.52f, 0.46f, 0.06f), m["IronDark"], false);
            CreateBox(root.transform, "WindowBar", new Vector3(0.95f, 1.48f, 1.41f), new Vector3(0.05f, 0.5f, 0.05f), dark, false);
            CreatePrimitive(root.transform, "Pot", PrimitiveType.Cylinder, new Vector3(-1.9f, 0.3f, 1.2f), new Vector3(0.52f, 0.3f, 0.52f), Quaternion.identity, m["RockClay"], false);
        }

        private static Transform BuildVillager(Transform parent, string name, Vector3 localPosition, float yaw, Material wrap, Dictionary<string, Material> m)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Material skin = m["SkinDark"];
            Material eyeWhite = m["EyeWhite"];
            Material pupil = m["Boots"];
            Material hair = m["BarePole"];
            // Legs + feet on hip pivots, arms + hands on shoulder pivots, so VillageView can make them walk and cheer
            // in the intro / finale films (feedback 17.12.2026: «чтобы персы что-то делали в видосе — ходили хотя бы»).
            Transform legL = NewPivot(root.transform, "LegLPivot", new Vector3(-0.11f, 0.84f, 0f));
            CreateBox(legL, "LegL", new Vector3(0f, -0.42f, 0f), new Vector3(0.15f, 0.84f, 0.17f), m["Trousers"], false);
            CreateBox(legL, "FootL", new Vector3(0f, -0.79f, 0.05f), new Vector3(0.17f, 0.1f, 0.27f), m["Boots"], false);
            Transform legR = NewPivot(root.transform, "LegRPivot", new Vector3(0.11f, 0.84f, 0f));
            CreateBox(legR, "LegR", new Vector3(0f, -0.42f, 0f), new Vector3(0.15f, 0.84f, 0.17f), m["Trousers"], false);
            CreateBox(legR, "FootR", new Vector3(0f, -0.79f, 0.05f), new Vector3(0.17f, 0.1f, 0.27f), m["Boots"], false);
            // Bright wrap, sash and bead necklace.
            CreateBox(root.transform, "Wrap", new Vector3(0f, 1.08f, 0f), new Vector3(0.48f, 0.62f, 0.28f), wrap, false);
            CreateBox(root.transform, "WrapSash", new Vector3(0f, 1.33f, 0.01f), new Vector3(0.5f, 0.1f, 0.3f), m["ColorYellow"], false);
            CreateBox(root.transform, "WrapHem", new Vector3(0f, 0.8f, 0.01f), new Vector3(0.5f, 0.06f, 0.3f), m["WoodDark"], false);
            CreateBox(root.transform, "Necklace", new Vector3(0f, 1.4f, 0.145f), new Vector3(0.3f, 0.05f, 0.04f), m["Highlight"], false);
            // Neck between the wrap and the head (feedback 18.12.2026: «у персонажа нет шеи» — heads floated above the torso).
            CreateBox(root.transform, "Neck", new Vector3(0f, 1.43f, 0f), new Vector3(0.16f, 0.16f, 0.16f), skin, false);
            // Arms with elbows and hands on shoulder pivots (cheering raises the pivots around Z).
            Transform armL = NewPivot(root.transform, "ArmLPivot", new Vector3(-0.31f, 1.34f, 0f));
            CreateBox(armL, "ArmL", new Vector3(0f, -0.22f, 0f), new Vector3(0.12f, 0.46f, 0.14f), skin, false, Quaternion.Euler(0f, 0f, -8f));
            CreateBox(armL, "HandL", new Vector3(-0.035f, -0.49f, 0.02f), new Vector3(0.11f, 0.12f, 0.13f), skin, false);
            Transform armR = NewPivot(root.transform, "ArmRPivot", new Vector3(0.31f, 1.34f, 0f));
            CreateBox(armR, "ArmR", new Vector3(0f, -0.22f, 0f), new Vector3(0.12f, 0.46f, 0.14f), skin, false, Quaternion.Euler(0f, 0f, 8f));
            CreateBox(armR, "HandR", new Vector3(0.035f, -0.49f, 0.02f), new Vector3(0.11f, 0.12f, 0.13f), skin, false);
            // Head with ears, hair, eyes (whites + pupils + brows), nose and mouth (feedback: «у них даже глаз нет»).
            CreateBox(root.transform, "Head", new Vector3(0f, 1.66f, 0f), new Vector3(0.36f, 0.38f, 0.34f), skin, false);
            CreateBox(root.transform, "EarL", new Vector3(-0.195f, 1.66f, 0f), new Vector3(0.05f, 0.11f, 0.08f), skin, false);
            CreateBox(root.transform, "EarR", new Vector3(0.195f, 1.66f, 0f), new Vector3(0.05f, 0.11f, 0.08f), skin, false);
            CreateBox(root.transform, "Hair", new Vector3(0f, 1.855f, -0.01f), new Vector3(0.38f, 0.1f, 0.36f), hair, false);
            CreateBox(root.transform, "EyeWhiteL", new Vector3(-0.085f, 1.69f, 0.172f), new Vector3(0.094f, 0.07f, 0.02f), eyeWhite, false);
            CreateBox(root.transform, "EyeWhiteR", new Vector3(0.085f, 1.69f, 0.172f), new Vector3(0.094f, 0.07f, 0.02f), eyeWhite, false);
            CreateBox(root.transform, "PupilL", new Vector3(-0.08f, 1.69f, 0.184f), new Vector3(0.046f, 0.06f, 0.015f), pupil, false);
            CreateBox(root.transform, "PupilR", new Vector3(0.08f, 1.69f, 0.184f), new Vector3(0.046f, 0.06f, 0.015f), pupil, false);
            CreateBox(root.transform, "BrowL", new Vector3(-0.085f, 1.745f, 0.172f), new Vector3(0.1f, 0.028f, 0.02f), pupil, false, Quaternion.Euler(0f, 0f, 8f));
            CreateBox(root.transform, "BrowR", new Vector3(0.085f, 1.745f, 0.172f), new Vector3(0.1f, 0.028f, 0.02f), pupil, false, Quaternion.Euler(0f, 0f, -8f));
            CreateBox(root.transform, "Nose", new Vector3(0f, 1.635f, 0.185f), new Vector3(0.07f, 0.09f, 0.06f), skin, false);
            CreateBox(root.transform, "Mouth", new Vector3(0f, 1.545f, 0.172f), new Vector3(0.14f, 0.035f, 0.02f), pupil, false);
            // Colourful head wrap.
            CreateBox(root.transform, "HeadWrap", new Vector3(0f, 1.9f, 0f), new Vector3(0.4f, 0.11f, 0.4f), wrap, false);
            CreateBox(root.transform, "HeadWrapKnot", new Vector3(0.2f, 1.88f, -0.08f), new Vector3(0.1f, 0.14f, 0.1f), wrap, false, Quaternion.Euler(0f, 0f, -20f));
            return root.transform;
        }

        private static Transform BuildGod(Transform parent, Dictionary<string, Material> m)
        {
            var root = new GameObject("God");
            root.transform.SetParent(parent, false);
            // Giant figure hovering above the village, facing north toward the mountain and the camp.
            root.transform.position = new Vector3(17f, 12.5f, -35f);
            root.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            root.transform.localScale = Vector3.one * 0.7f;

            Material robe = m["GodRobe"];
            Material gold = m["GodGold"];
            Material skin = m["SkinDark"];
            CreatePrimitive(root.transform, "RobeLow", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(8.5f, 4.5f, 7.5f), Quaternion.identity, robe, false);
            CreatePrimitive(root.transform, "RobeMid", PrimitiveType.Cylinder, new Vector3(0f, 6.2f, 0f), new Vector3(5.4f, 3.2f, 5.0f), Quaternion.identity, robe, false);
            CreateBox(root.transform, "Sash", new Vector3(0f, 4.4f, 0f), new Vector3(7.6f, 1.0f, 6.8f), gold, false);
            CreateBox(root.transform, "Chest", new Vector3(0f, 9.1f, 0f), new Vector3(4.8f, 3.2f, 3.6f), robe, false);
            CreateBox(root.transform, "Collar", new Vector3(0f, 11.1f, 0f), new Vector3(5.6f, 0.8f, 4.2f), gold, false);
            CreateBox(root.transform, "ArmL", new Vector3(-4.2f, 8.4f, 0.4f), new Vector3(2.6f, 1.7f, 2.8f), robe, false, Quaternion.Euler(0f, 0f, -22f));
            CreateBox(root.transform, "ArmR", new Vector3(4.2f, 8.4f, 0.4f), new Vector3(2.6f, 1.7f, 2.8f), robe, false, Quaternion.Euler(0f, 0f, 22f));
            CreateBox(root.transform, "HandL", new Vector3(-5.3f, 6.9f, 0.8f), new Vector3(1.3f, 1.1f, 1.4f), skin, false);
            CreateBox(root.transform, "HandR", new Vector3(5.3f, 6.9f, 0.8f), new Vector3(1.3f, 1.1f, 1.4f), skin, false);
            CreateBox(root.transform, "Head", new Vector3(0f, 13.1f, 0f), new Vector3(2.8f, 3.0f, 2.8f), skin, false);
            CreateBox(root.transform, "Eyes", new Vector3(0f, 13.5f, 1.42f), new Vector3(1.5f, 0.22f, 0.08f), m["Highlight"], false);
            CreateBox(root.transform, "Beard", new Vector3(0f, 11.9f, 1.1f), new Vector3(2.1f, 1.7f, 0.9f), m["GodRobe"], false);
            CreateBox(root.transform, "Halo", new Vector3(0f, 15.2f, -0.5f), new Vector3(5.0f, 0.6f, 5.0f), gold, false, Quaternion.Euler(18f, 0f, 0f));
            CreateBox(root.transform, "HaloRingA", new Vector3(0f, 15.6f, -0.7f), new Vector3(5.8f, 0.24f, 0.5f), gold, false);
            CreateBox(root.transform, "HaloRingB", new Vector3(0f, 15.6f, -0.7f), new Vector3(0.5f, 0.24f, 5.8f), gold, false);
            root.SetActive(false);
            return root.transform;
        }

        // v2.28: moved from the yard-road edge (0.6, -18) to the quiet north-western camp meadow (~23 m from the loop road).
        private static readonly Vector3 ArtifactStandPosition = new Vector3(-16.5f, 0f, -16.6f);

        private static ArtifactView BuildArtifact(Transform parent, string name, int index, Vector3 floorContact, Dictionary<string, Material> materials)
        {
            var artifactObject = new GameObject(name);
            artifactObject.transform.SetParent(parent, false);
            // The model is centered around its local origin (~0.5 m tall): lift the root so it rests on the voxel floor.
            artifactObject.transform.position = floorContact + (Vector3.up * 0.26f);
            SphereCollider collider = artifactObject.AddComponent<SphereCollider>();
            collider.center = Vector3.zero;
            collider.radius = 0.34f;
            ArtifactView view = artifactObject.AddComponent<ArtifactView>();
            view.Configure(index, materials["Highlight"]);
            GameObject model = BuildArtifactModel(artifactObject.transform, index, materials);
            SetLayerRecursive(model, LayerMask.NameToLayer("Ignore Raycast"));
            return view;
        }

        /// <summary>
        /// Eight unique low-poly finding models (v2.23): golden pick, compass, crystal lamp, golden scales, lucky
        /// horseshoe, wind feather, drill talisman and wisdom ingot. Centered around local origin, ~0.5 m tall.
        /// </summary>
        private static GameObject BuildArtifactModel(Transform parent, int index, Dictionary<string, Material> m)
        {
            var model = new GameObject("ArtifactModel_" + index);
            model.transform.SetParent(parent, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            Transform t = model.transform;
            Material gold = m["Gold"];
            Material highlight = m["Highlight"];
            Material dark = m["IronDark"];
            Material steel = m["Steel"];
            Material crystal = m["RockCrystal"];
            Material wood = m["WoodDark"];
            Material red = m["AccentRed"];
            switch (index)
            {
                case 0: // Золотая кирка
                    CreateBox(t, "Shaft", new Vector3(-0.02f, -0.02f, 0f), new Vector3(0.055f, 0.4f, 0.055f), gold, false, Quaternion.Euler(0f, 0f, 24f));
                    CreateBox(t, "Head", new Vector3(0.06f, 0.16f, 0f), new Vector3(0.34f, 0.07f, 0.075f), highlight, false, Quaternion.Euler(0f, 0f, 8f));
                    CreateBox(t, "TipL", new Vector3(-0.12f, 0.18f, 0f), new Vector3(0.1f, 0.05f, 0.055f), gold, false, Quaternion.Euler(0f, 0f, 24f));
                    CreateBox(t, "TipR", new Vector3(0.24f, 0.11f, 0f), new Vector3(0.1f, 0.05f, 0.055f), gold, false, Quaternion.Euler(0f, 0f, 24f));
                    break;
                case 1: // Компас старателя
                    CreatePrimitive(t, "Case", PrimitiveType.Cylinder, new Vector3(0f, -0.08f, 0f), new Vector3(0.4f, 0.035f, 0.4f), Quaternion.identity, gold, false);
                    CreatePrimitive(t, "Rim", PrimitiveType.Cylinder, new Vector3(0f, -0.045f, 0f), new Vector3(0.3f, 0.02f, 0.3f), Quaternion.identity, m["EyeWhite"], false);
                    CreateBox(t, "Needle", new Vector3(0.02f, -0.02f, 0f), new Vector3(0.28f, 0.03f, 0.045f), red, false, Quaternion.Euler(0f, 38f, 0f));
                    CreatePrimitive(t, "Pivot", PrimitiveType.Sphere, new Vector3(0f, 0.0f, 0f), new Vector3(0.07f, 0.05f, 0.07f), Quaternion.identity, highlight, false);
                    CreatePrimitive(t, "Ring", PrimitiveType.Sphere, new Vector3(0f, 0.09f, -0.17f), new Vector3(0.08f, 0.08f, 0.06f), Quaternion.identity, highlight, false);
                    break;
                case 2: // Фонарь-кристалл
                    CreateBox(t, "Base", new Vector3(0f, -0.21f, 0f), new Vector3(0.26f, 0.07f, 0.26f), dark, false);
                    CreateBox(t, "Top", new Vector3(0f, 0.21f, 0f), new Vector3(0.22f, 0.06f, 0.22f), dark, false);
                    for (int c = 0; c < 4; c++)
                    {
                        float sx = (c == 0 || c == 3) ? -0.115f : 0.115f;
                        float sz = (c < 2) ? -0.115f : 0.115f;
                        CreateBox(t, "Bar" + c, new Vector3(sx, 0f, sz), new Vector3(0.035f, 0.4f, 0.035f), steel, false);
                    }

                    CreatePrimitive(t, "Crystal", PrimitiveType.Sphere, new Vector3(0f, 0.0f, 0f), new Vector3(0.19f, 0.3f, 0.19f), Quaternion.identity, crystal, false);
                    CreateBox(t, "Glow", new Vector3(0f, 0.02f, 0f), new Vector3(0.05f, 0.16f, 0.24f), highlight, false);
                    break;
                case 3: // Золотые весы
                    CreateBox(t, "Base", new Vector3(0f, -0.21f, 0f), new Vector3(0.36f, 0.06f, 0.18f), gold, false);
                    CreatePrimitive(t, "Post", PrimitiveType.Cylinder, new Vector3(0f, -0.02f, 0f), new Vector3(0.055f, 0.21f, 0.055f), Quaternion.identity, highlight, false);
                    CreateBox(t, "Beam", new Vector3(0f, 0.17f, 0f), new Vector3(0.44f, 0.045f, 0.045f), gold, false);
                    CreatePrimitive(t, "PanL", PrimitiveType.Cylinder, new Vector3(-0.2f, -0.01f, 0f), new Vector3(0.17f, 0.025f, 0.17f), Quaternion.identity, highlight, false);
                    CreatePrimitive(t, "PanR", PrimitiveType.Cylinder, new Vector3(0.2f, -0.01f, 0f), new Vector3(0.17f, 0.025f, 0.17f), Quaternion.identity, highlight, false);
                    CreateBox(t, "ChainL", new Vector3(-0.2f, 0.08f, 0f), new Vector3(0.025f, 0.17f, 0.025f), gold, false);
                    CreateBox(t, "ChainR", new Vector3(0.2f, 0.08f, 0f), new Vector3(0.025f, 0.17f, 0.025f), gold, false);
                    break;
                case 4: // Подкова удачи
                    CreateBox(t, "LegL", new Vector3(-0.14f, 0.02f, 0f), new Vector3(0.075f, 0.3f, 0.075f), gold, false);
                    CreateBox(t, "LegR", new Vector3(0.14f, 0.02f, 0f), new Vector3(0.075f, 0.3f, 0.075f), gold, false);
                    CreateBox(t, "Arc", new Vector3(0f, -0.14f, 0f), new Vector3(0.35f, 0.085f, 0.075f), gold, false);
                    CreateBox(t, "TipL", new Vector3(-0.14f, 0.19f, 0f), new Vector3(0.09f, 0.07f, 0.085f), highlight, false);
                    CreateBox(t, "TipR", new Vector3(0.14f, 0.19f, 0f), new Vector3(0.09f, 0.07f, 0.085f), highlight, false);
                    CreatePrimitive(t, "NailA", PrimitiveType.Sphere, new Vector3(-0.14f, 0.03f, 0.05f), new Vector3(0.045f, 0.045f, 0.03f), Quaternion.identity, highlight, false);
                    CreatePrimitive(t, "NailB", PrimitiveType.Sphere, new Vector3(0.14f, 0.03f, 0.05f), new Vector3(0.045f, 0.045f, 0.03f), Quaternion.identity, highlight, false);
                    break;
                case 5: // Перо ветра
                    CreateBox(t, "Quill", new Vector3(-0.01f, -0.01f, 0f), new Vector3(0.035f, 0.44f, 0.035f), highlight, false, Quaternion.Euler(0f, 0f, 30f));
                    CreateBox(t, "VaneL", new Vector3(0.07f, 0.04f, 0f), new Vector3(0.12f, 0.26f, 0.03f), m["EyeWhite"], false, Quaternion.Euler(0f, 0f, 30f));
                    CreateBox(t, "VaneR", new Vector3(0.0f, 0.08f, 0f), new Vector3(0.1f, 0.24f, 0.028f), crystal, false, Quaternion.Euler(0f, 0f, 30f));
                    CreateBox(t, "VaneTip", new Vector3(0.16f, 0.23f, 0f), new Vector3(0.08f, 0.1f, 0.025f), m["EyeWhite"], false, Quaternion.Euler(0f, 0f, 30f));
                    break;
                case 6: // Буровой талисман
                    CreatePrimitive(t, "Shaft", PrimitiveType.Cylinder, new Vector3(0f, 0.0f, 0f), new Vector3(0.09f, 0.3f, 0.09f), Quaternion.Euler(0f, 0f, 22f), steel, false);
                    CreatePrimitive(t, "Ring", PrimitiveType.Cylinder, new Vector3(0.05f, 0.12f, 0f), new Vector3(0.13f, 0.035f, 0.13f), Quaternion.Euler(0f, 0f, 22f), highlight, false);
                    CreatePrimitive(t, "Ring2", PrimitiveType.Cylinder, new Vector3(-0.03f, -0.08f, 0f), new Vector3(0.12f, 0.03f, 0.12f), Quaternion.Euler(0f, 0f, 22f), dark, false);
                    CreatePrimitive(t, "Tip", PrimitiveType.Sphere, new Vector3(-0.13f, -0.21f, 0f), new Vector3(0.09f, 0.12f, 0.09f), Quaternion.identity, crystal, false);
                    CreateBox(t, "Spiral", new Vector3(0.01f, 0.0f, 0f), new Vector3(0.16f, 0.05f, 0.16f), dark, false, Quaternion.Euler(0f, 0f, 22f));
                    break;
                default: // Слиток мудрости
                    CreateBox(t, "IngotL", new Vector3(-0.13f, -0.12f, 0f), new Vector3(0.25f, 0.11f, 0.19f), gold, false);
                    CreateBox(t, "IngotR", new Vector3(0.13f, -0.12f, 0f), new Vector3(0.25f, 0.11f, 0.19f), highlight, false);
                    CreateBox(t, "IngotTop", new Vector3(0f, 0.0f, 0f), new Vector3(0.26f, 0.11f, 0.19f), gold, false, Quaternion.Euler(0f, 12f, 0f));
                    CreatePrimitive(t, "Gem", PrimitiveType.Sphere, new Vector3(0f, 0.17f, 0f), new Vector3(0.16f, 0.16f, 0.16f), Quaternion.identity, crystal, false);
                    break;
            }

            return model;
        }

        private static ArtifactStandView BuildArtifactStand(Transform parent, Dictionary<string, Material> materials)
        {
            var root = new GameObject("ArtifactStand");
            root.transform.SetParent(parent, false);
            root.transform.position = ArtifactStandPosition;
            Vector3 toSpawn = SpawnPosition - ArtifactStandPosition;
            toSpawn.y = 0f;
            if (toSpawn.sqrMagnitude > 0.01f)
            {
                root.transform.rotation = Quaternion.LookRotation(toSpawn.normalized, Vector3.up);
            }

            Transform t = root.transform;
            Material wood = materials["Wood"];
            Material woodDark = materials["WoodDark"];
            Material woodInner = materials["WoodInner"];
            Material gold = materials["Gold"];
            Material highlight = materials["Highlight"];
            // Base platform, back board, posts, roof beam and eight pedestals facing the spawn.
            CreateBox(t, "Platform", new Vector3(0f, 0.125f, 0f), new Vector3(5.6f, 0.25f, 1.4f), wood, false);
            CreateBox(t, "Board", new Vector3(0f, 1.45f, -0.46f), new Vector3(5.3f, 2.35f, 0.14f), woodDark, false);
            CreateBox(t, "PostL", new Vector3(-2.68f, 1.48f, -0.46f), new Vector3(0.2f, 2.96f, 0.2f), wood, false);
            CreateBox(t, "PostR", new Vector3(2.68f, 1.48f, -0.46f), new Vector3(0.2f, 2.96f, 0.2f), wood, false);
            CreateBox(t, "RoofBeam", new Vector3(0f, 2.98f, -0.34f), new Vector3(6.0f, 0.2f, 0.9f), woodDark, false);
            CreateBox(t, "TitlePlate", new Vector3(0f, 2.68f, -0.37f), new Vector3(2.2f, 0.34f, 0.08f), gold, false);
            CreateBox(t, "TitleMark", new Vector3(0f, 2.68f, -0.32f), new Vector3(1.7f, 0.07f, 0.05f), highlight, false);
            var displays = new GameObject[ArtifactCatalog.Count];
            for (int i = 0; i < ArtifactCatalog.Count; i++)
            {
                float x = -2.45f + (i * 0.70f);
                CreateBox(t, "Pedestal_" + i, new Vector3(x, 0.625f, 0.12f), new Vector3(0.5f, 0.75f, 0.5f), woodInner, false);
                CreateBox(t, "PedestalCap_" + i, new Vector3(x, 1.0f, 0.12f), new Vector3(0.56f, 0.06f, 0.56f), wood, false);
                CreateBox(t, "Plaque_" + i, new Vector3(x, 0.56f, 0.385f), new Vector3(0.36f, 0.14f, 0.03f), gold, false);
                var display = new GameObject("ArtifactDisplay_" + i);
                display.transform.SetParent(t, false);
                display.transform.localPosition = new Vector3(x, 1.3f, 0.12f);
                display.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                display.transform.localScale = Vector3.one * 0.8f;
                BuildArtifactModel(display.transform, i, materials);
                display.SetActive(false);
                displays[i] = display;
            }

            // v2.29: the whole stand is solid — the player can no longer walk through its platform, pedestals or board.
            AddBoxCollider(t, "ArtifactStandCollider", new Vector3(0f, 1.36f, 0f), new Vector3(5.86f, 2.72f, 1.58f));

            ArtifactStandView view = root.AddComponent<ArtifactStandView>();
            view.Configure(displays);
            return view;
        }

        /// <summary>
        /// v2.26: standalone «Павильон стиля» in the camp (east of the spawn, between the artifact stand and the yard
        /// road) — an open purple-roofed gazebo with gold trim, a big mirror, a mannequin in a red hat, folded clothes
        /// and glowing lanterns. Walking up shows «E — сменить внешность»; E opens the character customization screen.
        /// </summary>
        private static void BuildStylePavilion(Transform parent, Dictionary<string, Material> materials, GameSession session)
        {
            var root = new GameObject("StylePavilion").transform;
            root.SetParent(parent, false);
            root.position = StylePavilionPosition;
            Vector3 toSpawn = SpawnPosition - StylePavilionPosition;
            toSpawn.y = 0f;
            if (toSpawn.sqrMagnitude > 0.01f)
            {
                root.rotation = Quaternion.LookRotation(toSpawn.normalized, Vector3.up);
            }

            Material wood = materials["Wood"];
            Material woodDark = materials["WoodDark"];
            Material woodInner = materials["WoodInner"];
            Material purple = materials["ColorPurple"];
            Material yellow = materials["ColorYellow"];
            Material tan = materials["ColorTan"];
            Material gold = materials["Gold"];
            Material highlight = materials["Highlight"];
            Material iron = materials["Iron"];
            Material accent = materials["AccentRed"];
            Material glow = materials["EmissionSpark"];
            Material dirt = materials["PathDirt"];

            // Dirt pad, wooden platform and gold front trim.
            CreateBox(root, "Pad", new Vector3(0f, 0.004f, 0f), new Vector3(5.8f, 0.008f, 4.4f), dirt, false);
            CreateBox(root, "Platform", new Vector3(0f, 0.09f, 0f), new Vector3(4.0f, 0.18f, 3.0f), wood, false);
            CreateBox(root, "PlatformTrim", new Vector3(0f, 0.19f, 1.48f), new Vector3(4.08f, 0.06f, 0.12f), gold, false);

            // Four corner posts.
            float px = 1.78f;
            float pz = 1.28f;
            CreateBox(root, "PostFL", new Vector3(-px, 1.58f, pz), new Vector3(0.16f, 3.0f, 0.16f), woodDark, false);
            CreateBox(root, "PostFR", new Vector3(px, 1.58f, pz), new Vector3(0.16f, 3.0f, 0.16f), woodDark, false);
            CreateBox(root, "PostBL", new Vector3(-px, 1.58f, -pz), new Vector3(0.16f, 3.0f, 0.16f), woodDark, false);
            CreateBox(root, "PostBR", new Vector3(px, 1.58f, -pz), new Vector3(0.16f, 3.0f, 0.16f), woodDark, false);

            // Purple backdrop curtains with gold trim; side curtains are pulled back with gold ties.
            CreateBox(root, "BackCurtain", new Vector3(0f, 1.56f, -pz + 0.06f), new Vector3(3.45f, 2.65f, 0.08f), purple, false);
            CreateBox(root, "BackTrimTop", new Vector3(0f, 2.86f, -pz + 0.11f), new Vector3(3.5f, 0.14f, 0.08f), gold, false);
            CreateBox(root, "BackTrimBottom", new Vector3(0f, 0.28f, -pz + 0.11f), new Vector3(3.5f, 0.12f, 0.08f), gold, false);
            CreateBox(root, "SideCurtainL", new Vector3(-px + 0.1f, 1.56f, -0.88f), new Vector3(0.08f, 2.65f, 0.62f), purple, false);
            CreateBox(root, "SideCurtainR", new Vector3(px - 0.1f, 1.56f, -0.88f), new Vector3(0.08f, 2.65f, 0.62f), purple, false);
            CreateBox(root, "SideTieL", new Vector3(-px + 0.1f, 1.42f, -0.7f), new Vector3(0.12f, 0.12f, 0.42f), gold, false);
            CreateBox(root, "SideTieR", new Vector3(px - 0.1f, 1.42f, -0.7f), new Vector3(0.12f, 0.12f, 0.42f), gold, false);

            // Tall gold-framed mirror on the left half of the back curtain with two glints.
            CreateBox(root, "MirrorFrame", new Vector3(-0.72f, 1.62f, -1.19f), new Vector3(1.12f, 2.08f, 0.1f), gold, false);
            CreateBox(root, "MirrorGlass", new Vector3(-0.72f, 1.62f, -1.125f), new Vector3(0.9f, 1.86f, 0.035f), iron, false);
            CreateBox(root, "MirrorGlintA", new Vector3(-0.95f, 2.02f, -1.095f), new Vector3(0.46f, 0.055f, 0.025f), highlight, false, Quaternion.Euler(0f, 0f, -32f));
            CreateBox(root, "MirrorGlintB", new Vector3(-1.02f, 1.86f, -1.095f), new Vector3(0.2f, 0.04f, 0.025f), highlight, false, Quaternion.Euler(0f, 0f, -32f));

            // Style mannequin on the right: stand, tan torso, red scarf, wooden head and a big red hat with a gold band.
            CreateBox(root, "MannequinBase", new Vector3(0.92f, 0.25f, -0.82f), new Vector3(0.46f, 0.08f, 0.46f), woodDark, false);
            CreateBox(root, "MannequinPole", new Vector3(0.92f, 0.78f, -0.82f), new Vector3(0.08f, 1.08f, 0.08f), woodDark, false);
            CreateBox(root, "MannequinTorso", new Vector3(0.92f, 1.45f, -0.82f), new Vector3(0.46f, 0.62f, 0.28f), tan, false);
            CreateBox(root, "MannequinScarf", new Vector3(0.92f, 1.72f, -0.82f), new Vector3(0.5f, 0.09f, 0.31f), accent, false);
            CreateBox(root, "MannequinHead", new Vector3(0.92f, 1.92f, -0.82f), new Vector3(0.28f, 0.28f, 0.28f), woodInner, false);
            CreateBox(root, "HatBrim", new Vector3(0.92f, 2.09f, -0.82f), new Vector3(0.58f, 0.045f, 0.58f), accent, false);
            CreateBox(root, "HatCrown", new Vector3(0.92f, 2.19f, -0.82f), new Vector3(0.32f, 0.17f, 0.32f), accent, false);
            CreateBox(root, "HatBand", new Vector3(0.92f, 2.125f, -0.82f), new Vector3(0.335f, 0.045f, 0.335f), gold, false);

            // Accessory crate with folded clothes (left front).
            CreateBox(root, "StyleCrate", new Vector3(-1.35f, 0.42f, 0.55f), new Vector3(0.56f, 0.48f, 0.56f), woodInner, false);
            CreateBox(root, "StyleClothPurple", new Vector3(-1.35f, 0.72f, 0.55f), new Vector3(0.46f, 0.14f, 0.46f), purple, false);
            CreateBox(root, "StyleClothYellow", new Vector3(-1.36f, 0.83f, 0.55f), new Vector3(0.36f, 0.1f, 0.36f), yellow, false);

            // Front beam, hanging gold sign with a hat + sparkle emblem, and glowing lanterns on the front posts.
            CreateBox(root, "FrontBeam", new Vector3(0f, 2.96f, pz), new Vector3(3.92f, 0.2f, 0.2f), woodDark, false);
            CreateBox(root, "SignHangerL", new Vector3(-0.85f, 2.85f, pz + 0.14f), new Vector3(0.05f, 0.14f, 0.05f), woodDark, false);
            CreateBox(root, "SignHangerR", new Vector3(0.85f, 2.85f, pz + 0.14f), new Vector3(0.05f, 0.14f, 0.05f), woodDark, false);
            CreateBox(root, "SignBack", new Vector3(0f, 2.56f, pz + 0.14f), new Vector3(2.35f, 0.52f, 0.1f), woodDark, false);
            CreateBox(root, "SignPlate", new Vector3(0f, 2.56f, pz + 0.2f), new Vector3(2.05f, 0.34f, 0.05f), gold, false);
            CreateBox(root, "SignHatBrim", new Vector3(-0.62f, 2.52f, pz + 0.235f), new Vector3(0.34f, 0.045f, 0.02f), woodDark, false);
            CreateBox(root, "SignHatCrown", new Vector3(-0.62f, 2.585f, pz + 0.235f), new Vector3(0.2f, 0.085f, 0.02f), woodDark, false);
            CreateBox(root, "SignSparkA", new Vector3(0f, 2.56f, pz + 0.235f), new Vector3(0.42f, 0.07f, 0.02f), woodDark, false);
            CreateBox(root, "SignSparkB", new Vector3(0f, 2.56f, pz + 0.235f), new Vector3(0.07f, 0.24f, 0.02f), woodDark, false);
            CreateBox(root, "SignSparkC", new Vector3(0.58f, 2.56f, pz + 0.235f), new Vector3(0.22f, 0.06f, 0.02f), woodDark, false, Quaternion.Euler(0f, 0f, 35f));
            CreateBox(root, "SignSparkD", new Vector3(0.58f, 2.56f, pz + 0.235f), new Vector3(0.22f, 0.06f, 0.02f), woodDark, false, Quaternion.Euler(0f, 0f, -35f));
            CreateBox(root, "LanternFrameL", new Vector3(-px, 2.38f, pz + 0.06f), new Vector3(0.3f, 0.36f, 0.3f), woodDark, false);
            CreateBox(root, "LanternGlowL", new Vector3(-px, 2.38f, pz + 0.1f), new Vector3(0.2f, 0.26f, 0.24f), glow, false);
            CreateBox(root, "LanternFrameR", new Vector3(px, 2.38f, pz + 0.06f), new Vector3(0.3f, 0.36f, 0.3f), woodDark, false);
            CreateBox(root, "LanternGlowR", new Vector3(px, 2.38f, pz + 0.1f), new Vector3(0.2f, 0.26f, 0.24f), glow, false);

            // Purple pitched roof with a gold valance, dark ridge beam and gold finials.
            const float roofPitch = 28f;
            CreateBox(root, "RoofFront", new Vector3(0f, 3.38f, 0.83f), new Vector3(4.6f, 0.12f, 1.95f), purple, false, Quaternion.Euler(roofPitch, 0f, 0f));
            CreateBox(root, "RoofBack", new Vector3(0f, 3.38f, -0.83f), new Vector3(4.6f, 0.12f, 1.95f), purple, false, Quaternion.Euler(-roofPitch, 0f, 0f));
            CreateBox(root, "RoofValance", new Vector3(0f, 2.86f, 1.68f), new Vector3(4.64f, 0.2f, 0.08f), yellow, false);
            CreateBox(root, "RoofValanceBack", new Vector3(0f, 2.86f, -1.68f), new Vector3(4.64f, 0.2f, 0.08f), yellow, false);
            CreateBox(root, "RidgeBeam", new Vector3(0f, 3.86f, 0f), new Vector3(4.8f, 0.16f, 0.2f), woodDark, false);
            CreateBox(root, "RidgeFinialL", new Vector3(-2.35f, 3.94f, 0f), new Vector3(0.22f, 0.22f, 0.24f), gold, false);
            CreateBox(root, "RidgeFinialR", new Vector3(2.35f, 3.94f, 0f), new Vector3(0.22f, 0.22f, 0.24f), gold, false);

            // v2.27: the stylist NPC stands at the right-front of the pavilion and greets customers like the merchant:
            // he turns to the player, waves on E, says a style phrase and opens the character customization screen.
            var npcGo = new GameObject("StyleNpc");
            npcGo.transform.SetParent(root, false);
            npcGo.transform.localPosition = new Vector3(1.18f, 0.18f, 0.62f);
            npcGo.transform.localRotation = Quaternion.identity;
            Transform armR = BuildStylistBody(npcGo.transform, materials);
            MerchantNpcView npcView = npcGo.AddComponent<MerchantNpcView>();
            npcView.Configure(session, armR);
            session.ConfigureStylePavilion(StylePavilionPosition, npcView, npcGo.transform.position);

            // v2.29 collision: the pavilion platform, corner posts, back/side curtains, mirror, mannequin, accessory
            // crate and the stylist himself are solid (the open front stays walkable so the player can step inside).
            AddBoxCollider(root, "PavilionFloorCollider", new Vector3(0f, 0.09f, 0f), new Vector3(4.08f, 0.18f, 3.08f));
            AddBoxCollider(root, "PavilionPostFL", new Vector3(-px, 1.58f, pz), new Vector3(0.2f, 3.0f, 0.2f));
            AddBoxCollider(root, "PavilionPostFR", new Vector3(px, 1.58f, pz), new Vector3(0.2f, 3.0f, 0.2f));
            AddBoxCollider(root, "PavilionPostBL", new Vector3(-px, 1.58f, -pz), new Vector3(0.2f, 3.0f, 0.2f));
            AddBoxCollider(root, "PavilionPostBR", new Vector3(px, 1.58f, -pz), new Vector3(0.2f, 3.0f, 0.2f));
            AddBoxCollider(root, "PavilionBackWallCollider", new Vector3(0f, 1.56f, -pz + 0.06f), new Vector3(3.56f, 2.72f, 0.18f));
            AddBoxCollider(root, "PavilionSideWallLCollider", new Vector3(-px + 0.1f, 1.56f, -0.92f), new Vector3(0.18f, 2.66f, 0.72f));
            AddBoxCollider(root, "PavilionSideWallRCollider", new Vector3(px - 0.1f, 1.56f, -0.92f), new Vector3(0.18f, 2.66f, 0.72f));
            AddBoxCollider(root, "PavilionMannequinCollider", new Vector3(0.92f, 1.16f, -0.82f), new Vector3(0.58f, 2.16f, 0.58f));
            AddBoxCollider(root, "PavilionCrateCollider", new Vector3(-1.35f, 0.46f, 0.55f), new Vector3(0.62f, 0.92f, 0.62f));
            AddBoxCollider(root, "PavilionStylistCollider", new Vector3(1.18f, 1.14f, 0.62f), new Vector3(0.58f, 1.95f, 0.54f));
        }

        /// <summary>
        /// v2.27: flamboyant camp stylist — a tall slim fashion designer with his own palette (teal tailcoat with gold
        /// lapels and buttons, cream waistcoat, plum trousers, gold-tipped shoes, tilted berry beret with a gold plume,
        /// handlebar moustache, goatee, gold spectacles, a yellow measuring tape around his neck and a cane). Unique
        /// low-poly model and materials, unlike the merchant/villagers; right arm pivot is returned for waving.
        /// </summary>
        private static Transform BuildStylistBody(Transform root, Dictionary<string, Material> m)
        {
            Material coat = m["StyleCoat"];
            Material trim = m["StyleCoatTrim"];
            Material vest = m["StyleVest"];
            Material trousers = m["StyleTrousers"];
            Material beret = m["StyleBeret"];
            Material skin = m["StyleSkin"];
            Material hair = m["StyleHair"];
            Material tape = m["StyleTape"];
            Material gold = m["Gold"];
            Material shoes = m["WoodDark"];
            Material eyeWhite = m["EyeWhite"];
            Material dark = m["BarePole"];
            Material mouth = m["ColorRedDark"];

            // Long slim legs and polished shoes with gold toe caps.
            CreateBox(root, "LegL", new Vector3(-0.10f, 0.50f, 0f), new Vector3(0.14f, 0.92f, 0.16f), trousers, false);
            CreateBox(root, "LegR", new Vector3(0.10f, 0.50f, 0f), new Vector3(0.14f, 0.92f, 0.16f), trousers, false);
            CreateBox(root, "ShoeL", new Vector3(-0.10f, 0.06f, 0.055f), new Vector3(0.17f, 0.11f, 0.31f), shoes, false);
            CreateBox(root, "ShoeR", new Vector3(0.10f, 0.06f, 0.055f), new Vector3(0.17f, 0.11f, 0.31f), shoes, false);
            CreateBox(root, "ShoeTipL", new Vector3(-0.10f, 0.075f, 0.215f), new Vector3(0.13f, 0.07f, 0.09f), gold, false);
            CreateBox(root, "ShoeTipR", new Vector3(0.10f, 0.075f, 0.215f), new Vector3(0.13f, 0.07f, 0.09f), gold, false);

            // Flared teal tailcoat with long back tails and gold trim.
            CreateBox(root, "Coat", new Vector3(0f, 1.23f, 0f), new Vector3(0.46f, 0.66f, 0.28f), coat, false);
            CreateBox(root, "CoatHem", new Vector3(0f, 0.92f, 0.005f), new Vector3(0.50f, 0.13f, 0.31f), coat, false);
            CreateBox(root, "TailL", new Vector3(-0.12f, 0.76f, -0.165f), new Vector3(0.18f, 0.52f, 0.07f), coat, false, Quaternion.Euler(6f, 0f, 0f));
            CreateBox(root, "TailR", new Vector3(0.12f, 0.76f, -0.165f), new Vector3(0.18f, 0.52f, 0.07f), coat, false, Quaternion.Euler(6f, 0f, 0f));
            CreateBox(root, "TailTrimL", new Vector3(-0.12f, 0.49f, -0.19f), new Vector3(0.19f, 0.055f, 0.08f), trim, false);
            CreateBox(root, "TailTrimR", new Vector3(0.12f, 0.49f, -0.19f), new Vector3(0.19f, 0.055f, 0.08f), trim, false);

            // Cream waistcoat, gold lapels and three gold buttons.
            CreateBox(root, "Vest", new Vector3(0f, 1.23f, 0.145f), new Vector3(0.22f, 0.50f, 0.035f), vest, false);
            CreateBox(root, "LapelL", new Vector3(-0.155f, 1.41f, 0.148f), new Vector3(0.075f, 0.28f, 0.028f), trim, false, Quaternion.Euler(0f, 0f, -18f));
            CreateBox(root, "LapelR", new Vector3(0.155f, 1.41f, 0.148f), new Vector3(0.075f, 0.28f, 0.028f), trim, false, Quaternion.Euler(0f, 0f, 18f));
            CreateBox(root, "ButtonA", new Vector3(0f, 1.08f, 0.172f), new Vector3(0.045f, 0.045f, 0.025f), gold, false);
            CreateBox(root, "ButtonB", new Vector3(0f, 1.20f, 0.172f), new Vector3(0.045f, 0.045f, 0.025f), gold, false);
            CreateBox(root, "ButtonC", new Vector3(0f, 1.32f, 0.172f), new Vector3(0.045f, 0.045f, 0.025f), gold, false);

            // Yellow measuring tape draped around the neck with dark tick marks.
            CreateBox(root, "TapeL", new Vector3(-0.105f, 1.40f, 0.17f), new Vector3(0.055f, 0.34f, 0.026f), tape, false, Quaternion.Euler(0f, 0f, 11f));
            CreateBox(root, "TapeR", new Vector3(0.105f, 1.40f, 0.17f), new Vector3(0.055f, 0.34f, 0.026f), tape, false, Quaternion.Euler(0f, 0f, -11f));
            CreateBox(root, "TapeTickL1", new Vector3(-0.085f, 1.48f, 0.188f), new Vector3(0.038f, 0.018f, 0.02f), hair, false, Quaternion.Euler(0f, 0f, 11f));
            CreateBox(root, "TapeTickL2", new Vector3(-0.107f, 1.37f, 0.188f), new Vector3(0.038f, 0.018f, 0.02f), hair, false, Quaternion.Euler(0f, 0f, 11f));
            CreateBox(root, "TapeTickR1", new Vector3(0.085f, 1.48f, 0.188f), new Vector3(0.038f, 0.018f, 0.02f), hair, false, Quaternion.Euler(0f, 0f, -11f));
            CreateBox(root, "TapeTickR2", new Vector3(0.107f, 1.37f, 0.188f), new Vector3(0.038f, 0.018f, 0.02f), hair, false, Quaternion.Euler(0f, 0f, -11f));

            // Neck, head, ears and sideburns.
            CreateBox(root, "Neck", new Vector3(0f, 1.58f, 0f), new Vector3(0.14f, 0.14f, 0.14f), skin, false);
            CreateBox(root, "Head", new Vector3(0f, 1.77f, 0f), new Vector3(0.34f, 0.37f, 0.33f), skin, false);
            CreateBox(root, "EarL", new Vector3(-0.185f, 1.77f, 0f), new Vector3(0.045f, 0.10f, 0.075f), skin, false);
            CreateBox(root, "EarR", new Vector3(0.185f, 1.77f, 0f), new Vector3(0.045f, 0.10f, 0.075f), skin, false);
            CreateBox(root, "HairBack", new Vector3(0f, 1.83f, -0.165f), new Vector3(0.34f, 0.20f, 0.035f), hair, false);
            CreateBox(root, "SideburnL", new Vector3(-0.176f, 1.82f, -0.01f), new Vector3(0.03f, 0.14f, 0.11f), hair, false);
            CreateBox(root, "SideburnR", new Vector3(0.176f, 1.82f, -0.01f), new Vector3(0.03f, 0.14f, 0.11f), hair, false);

            // Eyes, gold spectacles frames, brows, nose, mouth, handlebar moustache and goatee.
            CreateBox(root, "EyeWhiteL", new Vector3(-0.078f, 1.81f, 0.168f), new Vector3(0.082f, 0.058f, 0.02f), eyeWhite, false);
            CreateBox(root, "EyeWhiteR", new Vector3(0.078f, 1.81f, 0.168f), new Vector3(0.082f, 0.058f, 0.02f), eyeWhite, false);
            CreateBox(root, "PupilL", new Vector3(-0.074f, 1.81f, 0.18f), new Vector3(0.036f, 0.045f, 0.015f), dark, false);
            CreateBox(root, "PupilR", new Vector3(0.074f, 1.81f, 0.18f), new Vector3(0.036f, 0.045f, 0.015f), dark, false);
            CreateBox(root, "GlassesTopL", new Vector3(-0.082f, 1.842f, 0.183f), new Vector3(0.125f, 0.02f, 0.02f), trim, false);
            CreateBox(root, "GlassesBottomL", new Vector3(-0.082f, 1.778f, 0.183f), new Vector3(0.125f, 0.02f, 0.02f), trim, false);
            CreateBox(root, "GlassesOuterL", new Vector3(-0.146f, 1.81f, 0.183f), new Vector3(0.02f, 0.084f, 0.02f), trim, false);
            CreateBox(root, "GlassesInnerL", new Vector3(-0.018f, 1.81f, 0.183f), new Vector3(0.02f, 0.084f, 0.02f), trim, false);
            CreateBox(root, "GlassesTopR", new Vector3(0.082f, 1.842f, 0.183f), new Vector3(0.125f, 0.02f, 0.02f), trim, false);
            CreateBox(root, "GlassesBottomR", new Vector3(0.082f, 1.778f, 0.183f), new Vector3(0.125f, 0.02f, 0.02f), trim, false);
            CreateBox(root, "GlassesOuterR", new Vector3(0.146f, 1.81f, 0.183f), new Vector3(0.02f, 0.084f, 0.02f), trim, false);
            CreateBox(root, "GlassesInnerR", new Vector3(0.018f, 1.81f, 0.183f), new Vector3(0.02f, 0.084f, 0.02f), trim, false);
            CreateBox(root, "GlassesBridge", new Vector3(0f, 1.822f, 0.183f), new Vector3(0.042f, 0.018f, 0.02f), trim, false);
            CreateBox(root, "BrowL", new Vector3(-0.082f, 1.875f, 0.171f), new Vector3(0.1f, 0.028f, 0.02f), hair, false, Quaternion.Euler(0f, 0f, 8f));
            CreateBox(root, "BrowR", new Vector3(0.082f, 1.875f, 0.171f), new Vector3(0.1f, 0.028f, 0.02f), hair, false, Quaternion.Euler(0f, 0f, -8f));
            CreateBox(root, "Nose", new Vector3(0f, 1.745f, 0.185f), new Vector3(0.06f, 0.085f, 0.055f), skin, false);
            CreateBox(root, "Mouth", new Vector3(0f, 1.635f, 0.167f), new Vector3(0.12f, 0.028f, 0.02f), mouth, false);
            CreateBox(root, "MoustacheL", new Vector3(-0.062f, 1.678f, 0.183f), new Vector3(0.10f, 0.036f, 0.03f), hair, false, Quaternion.Euler(0f, 0f, -18f));
            CreateBox(root, "MoustacheR", new Vector3(0.062f, 1.678f, 0.183f), new Vector3(0.10f, 0.036f, 0.03f), hair, false, Quaternion.Euler(0f, 0f, 18f));
            CreateBox(root, "MoustacheTipL", new Vector3(-0.118f, 1.706f, 0.18f), new Vector3(0.04f, 0.03f, 0.028f), hair, false, Quaternion.Euler(0f, 0f, -55f));
            CreateBox(root, "MoustacheTipR", new Vector3(0.118f, 1.706f, 0.18f), new Vector3(0.04f, 0.03f, 0.028f), hair, false, Quaternion.Euler(0f, 0f, 55f));
            CreateBox(root, "Goatee", new Vector3(0f, 1.60f, 0.17f), new Vector3(0.075f, 0.085f, 0.04f), hair, false);

            // Gold-trimmed band, tilted berry beret with a gold stalk and a two-part feather plume.
            CreateBox(root, "BeretBand", new Vector3(0f, 1.98f, 0f), new Vector3(0.37f, 0.055f, 0.36f), trim, false);
            CreateBox(root, "BeretLower", new Vector3(0.03f, 2.045f, -0.015f), new Vector3(0.48f, 0.13f, 0.46f), beret, false, Quaternion.Euler(0f, 0f, -8f));
            CreateBox(root, "BeretTop", new Vector3(0.065f, 2.12f, -0.02f), new Vector3(0.36f, 0.10f, 0.34f), beret, false, Quaternion.Euler(0f, 0f, -10f));
            CreateBox(root, "BeretStalk", new Vector3(0.07f, 2.185f, -0.02f), new Vector3(0.04f, 0.055f, 0.04f), trim, false);
            CreateBox(root, "PlumeA", new Vector3(-0.23f, 2.16f, -0.06f), new Vector3(0.055f, 0.32f, 0.09f), trim, false, Quaternion.Euler(0f, 0f, 24f));
            CreateBox(root, "PlumeB", new Vector3(-0.29f, 2.31f, -0.06f), new Vector3(0.045f, 0.22f, 0.075f), gold, false, Quaternion.Euler(0f, 0f, 40f));

            // Left arm with a gold-knobbed cane; right arm is the pivot returned for waving at customers.
            Transform armL = NewPivot(root, "ArmLPivot", new Vector3(-0.29f, 1.44f, 0f));
            CreateBox(armL, "SleeveL", new Vector3(0f, -0.20f, 0f), new Vector3(0.12f, 0.42f, 0.14f), coat, false, Quaternion.Euler(0f, 0f, -6f));
            CreateBox(armL, "CuffL", new Vector3(0f, -0.42f, 0f), new Vector3(0.135f, 0.065f, 0.155f), trim, false);
            CreateBox(armL, "HandL", new Vector3(-0.02f, -0.52f, 0.02f), new Vector3(0.105f, 0.12f, 0.12f), skin, false);
            CreateBox(armL, "CaneStick", new Vector3(-0.02f, -0.95f, 0.07f), new Vector3(0.04f, 0.86f, 0.04f), hair, false);
            CreateBox(armL, "CaneKnob", new Vector3(-0.02f, -0.515f, 0.07f), new Vector3(0.09f, 0.09f, 0.09f), gold, false);
            CreateBox(armL, "CaneFerrule", new Vector3(-0.02f, -1.35f, 0.07f), new Vector3(0.055f, 0.07f, 0.055f), gold, false);

            Transform armR = NewPivot(root, "ArmRPivot", new Vector3(0.29f, 1.44f, 0f));
            CreateBox(armR, "SleeveR", new Vector3(0f, -0.20f, 0f), new Vector3(0.12f, 0.42f, 0.14f), coat, false, Quaternion.Euler(0f, 0f, 6f));
            CreateBox(armR, "CuffR", new Vector3(0f, -0.42f, 0f), new Vector3(0.135f, 0.065f, 0.155f), trim, false);
            CreateBox(armR, "HandR", new Vector3(0.02f, -0.52f, 0.02f), new Vector3(0.105f, 0.12f, 0.12f), skin, false);
            return armR;
        }

        private static NuggetView BuildNugget(Transform parent, string name, Vector3 floorContact, long goldDg, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            float targetHeight = Mathf.Min(0.42f, 0.16f + ((goldDg - 25L) * 0.0016f));
            var nuggetObject = new GameObject(name);
            nuggetObject.transform.SetParent(parent, false);
            // Rest the gold rock ON the cave floor (its center is half the model height above the voxel floor).
            nuggetObject.transform.position = floorContact + (Vector3.up * ((targetHeight * 0.5f) + 0.005f));
            SphereCollider sphere = nuggetObject.AddComponent<SphereCollider>();
            sphere.center = Vector3.zero;
            sphere.radius = Mathf.Max(0.2f, (targetHeight * 0.5f) + 0.06f);
            NuggetView view = nuggetObject.AddComponent<NuggetView>();
            view.Configure(goldDg);
            view.ConfigureHighlight(materials["Highlight"]);
            PlaceModel(nuggetObject.transform, QuaterniusModelFolder + "GoldRocks.obj", "GoldRocks_Visual", nuggetObject.transform.position, targetHeight, goldDg * 2.3f, palette, materials["Stone"]);
            return view;
        }

        private static GameObject BuildDynamiteTemplate(Transform parent, Dictionary<string, Material> materials)
        {
            var template = new GameObject("DynamiteTemplate");
            template.transform.SetParent(parent, false);
            template.transform.localPosition = Vector3.zero;
            CreateBox(template.transform, "StickA", new Vector3(-0.05f, 0f, 0f), new Vector3(0.07f, 0.26f, 0.07f), materials["AccentRed"], false);
            CreateBox(template.transform, "StickB", new Vector3(0.05f, 0f, 0f), new Vector3(0.07f, 0.26f, 0.07f), materials["AccentRed"], false);
            CreateBox(template.transform, "Band", new Vector3(0f, 0.03f, 0f), new Vector3(0.19f, 0.05f, 0.09f), materials["WoodDark"], false);
            CreateBox(template.transform, "Fuse", new Vector3(0f, 0.3f, 0f), new Vector3(0.025f, 0.1f, 0.025f), materials["Highlight"], false, Quaternion.Euler(0f, 0f, 18f));
            SetLayerRecursive(template, LayerMask.NameToLayer("Ignore Raycast"));
            template.SetActive(false);
            return template;
        }

        /// <summary>
        /// Placeable torch (G), v2.30: a Minecraft-style square wooden stick with a glowing block/flame head, a rising
        /// smoke trail and a looping ember-crackle sound, plus the warm flickering point light.
        /// </summary>
        private static GameObject BuildTorchTemplate(Transform parent, Dictionary<string, Material> materials)
        {
            var template = new GameObject("TorchTemplate");
            template.transform.SetParent(parent, false);
            template.transform.localPosition = Vector3.zero;

            // Minecraft-like torch: chunky square wooden stick with darker bands and a bright glowing head block.
            CreateBox(template.transform, "Stick", new Vector3(0f, 0.32f, 0f), new Vector3(0.09f, 0.64f, 0.09f), materials["Wood"], false);
            CreateBox(template.transform, "StickBandLow", new Vector3(0f, 0.08f, 0f), new Vector3(0.105f, 0.07f, 0.105f), materials["WoodDark"], false);
            CreateBox(template.transform, "StickBandTop", new Vector3(0f, 0.56f, 0f), new Vector3(0.105f, 0.07f, 0.105f), materials["WoodDark"], false);
            CreateBox(template.transform, "Head", new Vector3(0f, 0.70f, 0f), new Vector3(0.17f, 0.18f, 0.17f), materials["EmissionOrange"], false);
            CreateBox(template.transform, "HeadCore", new Vector3(0f, 0.735f, 0.025f), new Vector3(0.12f, 0.13f, 0.14f), materials["EmissionSpark"], false);
            CreatePrimitive(template.transform, "FlameTip", PrimitiveType.Sphere, new Vector3(0f, 0.82f, 0f), new Vector3(0.085f, 0.14f, 0.085f), Quaternion.identity, materials["EmissionSpark"], false);

            // Rising gray smoke trail (world-space particles emitted along the torch's outward normal).
            ParticleSystem smoke = CreateParticleSystem(template.transform, "TorchSmoke", Vector3.zero, materials["ParticleSmoke"], true, true);
            smoke.transform.localPosition = new Vector3(0f, 0.88f, 0f);
            smoke.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            smoke.transform.localScale = Vector3.one;
            var smokeMain = smoke.main;
            smokeMain.simulationSpace = ParticleSystemSimulationSpace.World;
            smokeMain.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.1f);
            smokeMain.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            smokeMain.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            smokeMain.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.45f, 0.45f, 0.55f), new Color(0.25f, 0.25f, 0.25f, 0.35f));
            smokeMain.gravityModifier = -0.05f;
            smokeMain.maxParticles = 26;
            var smokeEmission = smoke.emission;
            smokeEmission.enabled = true;
            smokeEmission.rateOverTime = 9.5f;
            var smokeShape = smoke.shape;
            smokeShape.enabled = true;
            smokeShape.shapeType = ParticleSystemShapeType.Cone;
            smokeShape.angle = 7f;
            smokeShape.radius = 0.025f;
            var smokeSize = smoke.sizeOverLifetime;
            smokeSize.enabled = true;
            smokeSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.45f, 1f), new Keyframe(1f, 1.45f)));
            var smokeColor = smoke.colorOverLifetime;
            smokeColor.enabled = true;
            var colorGradient = new Gradient();
            colorGradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.72f, 0.72f, 0.72f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.12f), new GradientAlphaKey(0f, 1f) });
            smokeColor.color = new ParticleSystem.MinMaxGradient(colorGradient);
            ParticleSystemRenderer smokeRenderer = smoke.GetComponent<ParticleSystemRenderer>();
            if (smokeRenderer != null)
            {
                smokeRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                smokeRenderer.sharedMaterial = materials["ParticleSmoke"];
                smokeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Looping ember crackle (procedural CC0 loop generated for the project).
            AudioClip embersClip = LoadClipOrWarn("Assets/_Project/Audio/torch_embers_loop.wav");
            var audioObject = new GameObject("EmberAudio");
            audioObject.transform.SetParent(template.transform, false);
            audioObject.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            AudioSource embers = audioObject.AddComponent<AudioSource>();
            embers.clip = embersClip;
            embers.loop = true;
            embers.playOnAwake = true;
            embers.spatialBlend = 1f;
            embers.volume = 0.42f;
            embers.pitch = 1f;
            embers.dopplerLevel = 0f;
            embers.rolloffMode = AudioRolloffMode.Linear;
            embers.minDistance = 1.1f;
            embers.maxDistance = 9f;
            embers.spread = 40f;

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(template.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.74f, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.64f, 0.32f);
            light.intensity = 2.6f;
            light.range = 9.5f;
            light.shadows = LightShadows.None;
            AddUrpLightData(lightObject);

            TorchLight torchLight = template.AddComponent<TorchLight>();
            torchLight.Configure(light, 2.6f, smoke, embers);
            SetLayerRecursive(template, LayerMask.NameToLayer("Ignore Raycast"));
            template.SetActive(false);
            return template;
        }

        /// <summary>Placeable 4 m wooden ladder (L): two rails and rungs, no colliders (climbing is handled by FirstPersonWalker).</summary>
        private static GameObject BuildLadderTemplate(Transform parent, Dictionary<string, Material> materials)
        {
            const float height = GameSession.LadderHeightMeters;
            const float width = GameSession.LadderWidthMeters;
            var template = new GameObject("LadderTemplate");
            template.transform.SetParent(parent, false);
            template.transform.localPosition = Vector3.zero;
            float railX = (width * 0.5f) - 0.035f;
            CreateBox(template.transform, "RailL", new Vector3(-railX, height * 0.5f, 0.035f), new Vector3(0.075f, height, 0.075f), materials["Wood"], false);
            CreateBox(template.transform, "RailR", new Vector3(railX, height * 0.5f, 0.035f), new Vector3(0.075f, height, 0.075f), materials["Wood"], false);
            int rung = 0;
            for (float y = 0.24f; y < height - 0.08f; y += 0.36f)
            {
                CreateBox(template.transform, "Rung" + rung, new Vector3(0f, y, 0.035f), new Vector3(width - 0.05f, 0.055f, 0.065f), materials["WoodInner"], false);
                rung++;
            }

            LadderView ladderView = template.AddComponent<LadderView>();
            ladderView.Configure(height, width);
            SetLayerRecursive(template, LayerMask.NameToLayer("Ignore Raycast"));
            template.SetActive(false);
            return template;
        }

        // ------------------------------------------------------------------ Player

        private static Camera BuildPlayer(
            BalanceConfig balance,
            Dictionary<string, Material> materials,
            Dictionary<string, Material> palette,
            out FirstPersonWalker walker,
            out PlayerTools playerTools,
            out FirstPersonViewTools viewTools,
            out Transform pickPivot,
            out GameObject[] toolModels)
        {
            var playerObject = new GameObject("Player");
            int viewLayer = LayerMask.NameToLayer("Ignore Raycast");
            playerObject.layer = viewLayer;
            playerObject.transform.position = SpawnPosition;
            playerObject.transform.rotation = Quaternion.Euler(0f, SpawnYaw, 0f);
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
            cameraComponent.farClipPlane = 460f;
            // The first-person tool renders through a second depth-cleared camera on its own layer, so the weapon/hands
            // never clip into walls, rocks or the cave ceiling when the player hugs geometry (feedback 20.12.2026).
            const int viewModelLayer = 31;
            cameraComponent.cullingMask = ~(1 << viewModelLayer);
            cameraObject.AddComponent<AudioListener>();
            // v2.32: the ink pass is injected before post-processing, so SMAA (spatial, no TAA ghosting) smooths the
            // outline and geometry edges right after it — crisp, stable lines in motion instead of crawling 1 px steps.
            AddUrpCameraData(cameraObject, true);
            EnablePostProcessing(cameraObject);

            var viewCameraObject = new GameObject("ViewModelCamera");
            viewCameraObject.transform.SetParent(cameraObject.transform, false);
            viewCameraObject.transform.localPosition = Vector3.zero;
            viewCameraObject.transform.localRotation = Quaternion.identity;
            Camera viewCamera = viewCameraObject.AddComponent<Camera>();
            viewCamera.clearFlags = CameraClearFlags.Nothing;
            viewCamera.backgroundColor = cameraComponent.backgroundColor;
            viewCamera.cullingMask = 1 << viewModelLayer;
            viewCamera.fieldOfView = balance.FieldOfView;
            viewCamera.nearClipPlane = 0.03f;
            viewCamera.farClipPlane = 12f;
            viewCamera.depth = cameraComponent.depth;
            viewCamera.allowHDR = cameraComponent.allowHDR;
            viewCamera.allowMSAA = cameraComponent.allowMSAA;
            AddUrpCameraData(viewCameraObject);
            ConfigureUrpOverlayCamera(cameraObject, viewCameraObject);

            // Miner's headlamp: a warm point light on the camera so caves and tunnels read in the dark.
            var lampObject = new GameObject("Headlamp");
            lampObject.transform.SetParent(cameraObject.transform, false);
            lampObject.transform.localPosition = new Vector3(0.16f, 0.12f, 0.05f);
            Light headlamp = lampObject.AddComponent<Light>();
            headlamp.type = LightType.Point;
            headlamp.color = new Color(1f, 0.86f, 0.68f);
            headlamp.intensity = 1.5f;
            headlamp.range = 9.5f;
            headlamp.shadows = LightShadows.None;
            // The headlamp lights the world, not the player's own body (ignore-raycast layer) or the view models (layer 31).
            headlamp.cullingMask = ~((1 << viewLayer) | (1 << viewModelLayer));
            AddUrpLightData(lampObject);

            // Visible miner body on the walker root: casts a real shadow on the ground; the camera sits inside the
            // head (back faces are culled), so the body never blocks the first-person view but shows when looking down.
            BuildPlayerBody(playerObject.transform, materials, viewLayer, out Transform bodyRoot, out Transform leftLeg, out Transform rightLeg, out Transform leftArm, out Transform rightArm);

            walker = playerObject.AddComponent<FirstPersonWalker>();
            walker.Configure(balance, cameraObject.transform);
            FirstPersonBody body = playerObject.AddComponent<FirstPersonBody>();
            body.Configure(walker, bodyRoot, leftLeg, rightLeg, leftArm, rightArm);

            // First-person tool view models on a shoulder pivot (all seven built; only the selected one is active).
            var pivot = new GameObject("ToolPivot");
            pivot.layer = viewModelLayer;
            pivot.transform.SetParent(cameraObject.transform, false);
            pivot.transform.localPosition = new Vector3(0.44f, -0.46f, 0.56f);
            pivot.transform.localRotation = Quaternion.Euler(-8f, -14f, 10f);
            toolModels = BuildViewToolModels(pivot.transform, materials, viewModelLayer);

            playerTools = playerObject.AddComponent<PlayerTools>();
            viewTools = playerObject.AddComponent<FirstPersonViewTools>();
            pickPivot = pivot.transform;
            return cameraComponent;
        }

        private static void Part(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Vector3 euler, Material material)
        {
            CreatePrimitive(parent, name, type, localPosition, localScale, Quaternion.Euler(euler), material, false);
        }

        // ------------------------------------------------------------------ Miner body

        private static void BuildPlayerBody(
            Transform playerRoot,
            Dictionary<string, Material> m,
            int layer,
            out Transform bodyRoot,
            out Transform leftLeg,
            out Transform rightLeg,
            out Transform leftArm,
            out Transform rightArm)
        {
            var root = new GameObject("PlayerBody");
            root.transform.SetParent(playerRoot, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            bodyRoot = root.transform;

            // Legs pivot at the hip so FirstPersonBody can swing them while walking.
            leftLeg = NewPivot(root.transform, "LeftLeg", new Vector3(-0.115f, 0.86f, 0f));
            Part(leftLeg, "Pants", PrimitiveType.Cube, new Vector3(0f, -0.42f, 0f), new Vector3(0.165f, 0.86f, 0.19f), Vector3.zero, m["Trousers"]);
            Part(leftLeg, "Boot", PrimitiveType.Cube, new Vector3(0f, -0.80f, 0.045f), new Vector3(0.175f, 0.13f, 0.28f), Vector3.zero, m["Boots"]);
            rightLeg = NewPivot(root.transform, "RightLeg", new Vector3(0.115f, 0.86f, 0f));
            Part(rightLeg, "Pants", PrimitiveType.Cube, new Vector3(0f, -0.42f, 0f), new Vector3(0.165f, 0.86f, 0.19f), Vector3.zero, m["Trousers"]);
            Part(rightLeg, "Boot", PrimitiveType.Cube, new Vector3(0f, -0.80f, 0.045f), new Vector3(0.175f, 0.13f, 0.28f), Vector3.zero, m["Boots"]);

            // Jacket, belt, reflective stripes and the prospector's backpack. The chest sits a little lower and
            // further back so looking down shows shoulders/chest at an angle instead of a flat sheet right under the eyes.
            Part(root.transform, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.09f, -0.03f), new Vector3(0.46f, 0.56f, 0.26f), Vector3.zero, m["Jacket"]);
            Part(root.transform, "Belt", PrimitiveType.Cube, new Vector3(0f, 0.83f, -0.03f), new Vector3(0.47f, 0.07f, 0.27f), Vector3.zero, m["Boots"]);
            Part(root.transform, "Collar", PrimitiveType.Cube, new Vector3(0f, 1.39f, -0.03f), new Vector3(0.36f, 0.06f, 0.28f), Vector3.zero, m["Boots"]);
            Part(root.transform, "Neck", PrimitiveType.Cube, new Vector3(0f, 1.44f, -0.02f), new Vector3(0.15f, 0.09f, 0.15f), Vector3.zero, m["Boots"]);
            Part(root.transform, "StripeHigh", PrimitiveType.Cube, new Vector3(0f, 1.23f, 0.105f), new Vector3(0.44f, 0.045f, 0.012f), Vector3.zero, m["Helmet"]);
            Part(root.transform, "StripeLow", PrimitiveType.Cube, new Vector3(0f, 1.07f, 0.105f), new Vector3(0.44f, 0.045f, 0.012f), Vector3.zero, m["Helmet"]);
            Part(root.transform, "Backpack", PrimitiveType.Cube, new Vector3(0f, 1.12f, -0.235f), new Vector3(0.33f, 0.38f, 0.15f), Vector3.zero, m["ColorTan"]);
            Part(root.transform, "BackpackRoll", PrimitiveType.Cylinder, new Vector3(0f, 1.34f, -0.235f), new Vector3(0.11f, 0.17f, 0.11f), new Vector3(0f, 0f, 90f), m["TentGreen"]);
            Part(root.transform, "StrapL", PrimitiveType.Cube, new Vector3(-0.12f, 1.12f, 0.107f), new Vector3(0.045f, 0.46f, 0.012f), Vector3.zero, m["Boots"]);
            Part(root.transform, "StrapR", PrimitiveType.Cube, new Vector3(0.12f, 1.12f, 0.107f), new Vector3(0.045f, 0.46f, 0.012f), Vector3.zero, m["Boots"]);

            // Arms pivot at the shoulders.
            leftArm = NewPivot(root.transform, "LeftArm", new Vector3(-0.30f, 1.33f, -0.02f));
            Part(leftArm, "Sleeve", PrimitiveType.Cube, new Vector3(0f, -0.26f, 0.01f), new Vector3(0.13f, 0.54f, 0.15f), Vector3.zero, m["Jacket"]);
            Part(leftArm, "Cuff", PrimitiveType.Cube, new Vector3(0f, -0.52f, 0.02f), new Vector3(0.135f, 0.06f, 0.155f), Vector3.zero, m["Helmet"]);
            Part(leftArm, "Glove", PrimitiveType.Cube, new Vector3(0f, -0.60f, 0.025f), new Vector3(0.10f, 0.12f, 0.11f), Vector3.zero, m["Glove"]);
            rightArm = NewPivot(root.transform, "RightArm", new Vector3(0.30f, 1.33f, -0.02f));
            Part(rightArm, "Sleeve", PrimitiveType.Cube, new Vector3(0f, -0.26f, 0.01f), new Vector3(0.13f, 0.54f, 0.15f), Vector3.zero, m["Jacket"]);
            Part(rightArm, "Cuff", PrimitiveType.Cube, new Vector3(0f, -0.52f, 0.02f), new Vector3(0.135f, 0.06f, 0.155f), Vector3.zero, m["Helmet"]);
            Part(rightArm, "Glove", PrimitiveType.Cube, new Vector3(0f, -0.60f, 0.025f), new Vector3(0.10f, 0.12f, 0.11f), Vector3.zero, m["Glove"]);

            // Head sits around the camera; the helmet is just above the eyes so the brim stays out of the forward view.
            Part(root.transform, "Head", PrimitiveType.Cube, new Vector3(0f, 1.58f, 0.01f), new Vector3(0.235f, 0.25f, 0.235f), Vector3.zero, m["Hand"]);
            // The helmet stays behind the camera plane so its underside never shows as a dark slab at the top of the view.
            Part(root.transform, "Helmet", PrimitiveType.Cube, new Vector3(0f, 1.79f, -0.04f), new Vector3(0.30f, 0.10f, 0.23f), Vector3.zero, m["Helmet"]);
            Part(root.transform, "HelmetBand", PrimitiveType.Cube, new Vector3(0f, 1.735f, -0.04f), new Vector3(0.295f, 0.03f, 0.22f), Vector3.zero, m["Boots"]);

            SetLayerRecursive(root, layer);
            Material shadowOnly = m["ShadowBody"];
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                // The player never sees their own body: every part renders only into the shadow map.
                renderer.sharedMaterial = shadowOnly;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = false;
            }
        }

        private static Transform NewPivot(Transform parent, string name, Vector3 localPosition)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPosition;
            pivot.transform.localRotation = Quaternion.identity;
            return pivot.transform;
        }

        // ------------------------------------------------------------------ First-person tool view models

        private static GameObject[] BuildViewToolModels(Transform pivot, Dictionary<string, Material> m, int layer)
        {
            var models = new GameObject[ToolCatalog.ToolCount];
            models[(int)ToolId.Hands] = BuildHandsViewModel(pivot, m, layer);
            models[(int)ToolId.Pick] = BuildPickViewModel(pivot, m, layer);
            models[(int)ToolId.Jackhammer] = BuildJackhammerViewModel(pivot, m, layer);
            models[(int)ToolId.Dynamite] = BuildDynamiteViewModel(pivot, m, layer);
            models[(int)ToolId.Drill] = BuildDrillViewModel(pivot, m, layer);
            models[(int)ToolId.Cutter] = BuildCutterViewModel(pivot, m, layer);
            return models;
        }

        private static GameObject NewModelRoot(Transform pivot, string name, Vector3 localPosition, Vector3 euler)
        {
            var root = new GameObject(name);
            root.transform.SetParent(pivot, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.Euler(euler);
            return root;
        }

        private static GameObject FinishModel(GameObject root, int layer)
        {
            SetLayerRecursive(root, layer);
            // First-person tools/hands must never cast shadows: a view-model millimetres from the camera used to
            // project a giant blurry hand shadow on the ground (feedback 20.12.2026, especially visible in Hands mode).
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            root.SetActive(false);
            return root;
        }

        private static GameObject BuildHandsViewModel(Transform pivot, Dictionary<string, Material> m, int layer)
        {
            GameObject root = NewModelRoot(pivot, "Hands", new Vector3(0.02f, -0.02f, -0.04f), Vector3.zero);
            root.transform.localScale = Vector3.one * 0.82f;
            // Right hand.
            Part(root.transform, "SleeveR", PrimitiveType.Cube, new Vector3(0.02f, -0.16f, 0.03f), new Vector3(0.11f, 0.36f, 0.12f), new Vector3(-54f, 8f, 0f), m["Jacket"]);
            Part(root.transform, "CuffR", PrimitiveType.Cube, new Vector3(0.015f, -0.02f, 0.15f), new Vector3(0.105f, 0.07f, 0.125f), new Vector3(-54f, 8f, 0f), m["Helmet"]);
            Part(root.transform, "HandR", PrimitiveType.Cube, new Vector3(0.01f, 0.035f, 0.225f), new Vector3(0.095f, 0.105f, 0.12f), new Vector3(-20f, 8f, 0f), m["Hand"]);
            Part(root.transform, "ThumbR", PrimitiveType.Cube, new Vector3(-0.04f, 0.05f, 0.21f), new Vector3(0.04f, 0.06f, 0.06f), new Vector3(-20f, 8f, 22f), m["Hand"]);
            // Left hand (the pivot belongs to the right hand, so the left one is shifted across in camera space).
            Part(root.transform, "SleeveL", PrimitiveType.Cube, new Vector3(-0.88f, -0.18f, 0.0f), new Vector3(0.11f, 0.36f, 0.12f), new Vector3(-54f, -8f, 0f), m["Jacket"]);
            Part(root.transform, "CuffL", PrimitiveType.Cube, new Vector3(-0.875f, -0.04f, 0.12f), new Vector3(0.105f, 0.07f, 0.125f), new Vector3(-54f, -8f, 0f), m["Helmet"]);
            Part(root.transform, "HandL", PrimitiveType.Cube, new Vector3(-0.87f, 0.015f, 0.195f), new Vector3(0.095f, 0.105f, 0.12f), new Vector3(-20f, -8f, 0f), m["Hand"]);
            Part(root.transform, "ThumbL", PrimitiveType.Cube, new Vector3(-0.825f, 0.03f, 0.18f), new Vector3(0.04f, 0.06f, 0.06f), new Vector3(-20f, -8f, -22f), m["Hand"]);
            return FinishModel(root, layer);
        }

        private static GameObject BuildPickViewModel(Transform pivot, Dictionary<string, Material> m, int layer)
        {
            // Quaternius «Pickaxe Wood» (CC0, poly.pizza): wooden handle + curved double-horn head, original atlas.
            // Held straight ahead with the pick tip pointing forward into the target (feedback 17.12.2026: «кирка
            // должна смотреть остриём вперёд, на 90 градусов повернуть»): the shaft lies in the camera's forward/up
            // plane and the head is rolled 90° about it, so the horns lie in that same vertical plane (one horn
            // toward the player, one forward) and the flat of the head faces sideways like a real over-the-shoulder pick.
            // The pose is computed in camera space and converted into the shoulder pivot's local space.
            GameObject root = NewModelRoot(pivot, "Pick", Vector3.zero, Vector3.zero);
            Vector3 shaft = new Vector3(0f, 0.62f, 0.785f).normalized;            // handle axis: butt -> head, straight ahead
            Vector3 horns = new Vector3(0f, 0.785f, -0.62f);                      // rolled 90°: horns point back/forward, tip forward
            horns = (horns - (Vector3.Dot(horns, shaft) * shaft)).normalized;
            Vector3 headNormal = Vector3.Cross(shaft, horns);                     // flat of the head faces sideways
            Quaternion cameraRotation = Quaternion.LookRotation(headNormal, shaft);
            Vector3 buttInCamera = new Vector3(0.28f, -0.47f, 0.40f);
            Quaternion pivotRotation = pivot.localRotation;
            Vector3 pivotPosition = pivot.localPosition;
            root.transform.localPosition = Quaternion.Inverse(pivotRotation) * (buttInCamera - pivotPosition);
            root.transform.localRotation = Quaternion.Inverse(pivotRotation) * cameraRotation;
            var palette = new Dictionary<string, Material> { { "Atlas", m["PickaxeWoodMat"] } };
            InstantiateLocalModel(root.transform, QuaterniusModelFolder + "PickaxeWood.obj", "PickaxeWood_Visual", 0.66f, palette, m["PickaxeWoodMat"], layer);
            return FinishModel(root, layer);
        }

        private static GameObject BuildJackhammerViewModel(Transform pivot, Dictionary<string, Material> m, int layer)
        {
            GameObject root = NewModelRoot(pivot, "Jackhammer", new Vector3(-0.11f, -0.05f, 0.07f), new Vector3(-6f, -12f, 0f));
            root.transform.localScale = Vector3.one * 0.56f;
            Part(root.transform, "Motor", PrimitiveType.Cube, new Vector3(0f, 0.24f, 0.05f), new Vector3(0.21f, 0.36f, 0.21f), new Vector3(6f, 0f, 0f), m["ColorYellow"]);
            Part(root.transform, "LabelPlate", PrimitiveType.Cube, new Vector3(0f, 0.27f, 0.158f), new Vector3(0.11f, 0.12f, 0.02f), new Vector3(6f, 0f, 0f), m["IronDark"]);
            Part(root.transform, "TopCap", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0.07f), new Vector3(0.17f, 0.09f, 0.17f), new Vector3(6f, 0f, 0f), m["IronDark"]);
            Part(root.transform, "HandleBar", PrimitiveType.Cube, new Vector3(0f, 0.54f, 0.07f), new Vector3(0.38f, 0.05f, 0.05f), Vector3.zero, m["IronDark"]);
            Part(root.transform, "HandlePostL", PrimitiveType.Cube, new Vector3(-0.16f, 0.47f, 0.07f), new Vector3(0.05f, 0.16f, 0.05f), Vector3.zero, m["IronDark"]);
            Part(root.transform, "HandlePostR", PrimitiveType.Cube, new Vector3(0.16f, 0.47f, 0.07f), new Vector3(0.05f, 0.16f, 0.05f), Vector3.zero, m["IronDark"]);
            Part(root.transform, "GripL", PrimitiveType.Cylinder, new Vector3(-0.16f, 0.54f, 0.07f), new Vector3(0.09f, 0.06f, 0.09f), new Vector3(0f, 0f, 90f), m["Boots"]);
            Part(root.transform, "GripR", PrimitiveType.Cylinder, new Vector3(0.16f, 0.54f, 0.07f), new Vector3(0.09f, 0.06f, 0.09f), new Vector3(0f, 0f, 90f), m["Boots"]);
            Part(root.transform, "Shroud", PrimitiveType.Cube, new Vector3(0f, 0.065f, 0.04f), new Vector3(0.17f, 0.13f, 0.17f), new Vector3(6f, 0f, 0f), m["IronDark"]);
            Part(root.transform, "Chisel", PrimitiveType.Cube, new Vector3(0f, -0.19f, 0.005f), new Vector3(0.075f, 0.44f, 0.075f), new Vector3(6f, 0f, 0f), m["Steel"]);
            Part(root.transform, "ChiselTip", PrimitiveType.Cube, new Vector3(0f, -0.43f, -0.025f), new Vector3(0.052f, 0.10f, 0.052f), new Vector3(6f, 0f, 0f), m["IronDark"]);
            Part(root.transform, "Hose", PrimitiveType.Cube, new Vector3(0.125f, 0.18f, 0.02f), new Vector3(0.045f, 0.30f, 0.045f), new Vector3(6f, 0f, 9f), m["AccentRed"]);
            return FinishModel(root, layer);
        }

        private static GameObject BuildDynamiteViewModel(Transform pivot, Dictionary<string, Material> m, int layer)
        {
            GameObject root = NewModelRoot(pivot, "Dynamite", new Vector3(-0.07f, 0.0f, 0.03f), new Vector3(0f, -10f, -18f));
            root.transform.localScale = Vector3.one * 0.72f;
            float[] xs = { -0.072f, 0f, 0.072f };
            float[] zs = { -0.042f, 0.042f };
            int stick = 0;
            for (int zi = 0; zi < zs.Length; zi++)
            {
                for (int xi = 0; xi < xs.Length; xi++)
                {
                    Part(root.transform, "Stick" + stick, PrimitiveType.Cube, new Vector3(xs[xi], 0f, zs[zi]), new Vector3(0.062f, 0.26f, 0.062f), Vector3.zero, m["AccentRed"]);
                    stick++;
                }
            }

            Part(root.transform, "StrapLow", PrimitiveType.Cube, new Vector3(0f, -0.06f, 0f), new Vector3(0.27f, 0.045f, 0.17f), Vector3.zero, m["WoodDark"]);
            Part(root.transform, "StrapHigh", PrimitiveType.Cube, new Vector3(0f, 0.07f, 0f), new Vector3(0.27f, 0.045f, 0.17f), Vector3.zero, m["WoodDark"]);
            Part(root.transform, "Fuse", PrimitiveType.Cube, new Vector3(0.03f, 0.165f, 0f), new Vector3(0.022f, 0.11f, 0.022f), new Vector3(0f, 0f, -24f), m["WoodDark"]);
            Part(root.transform, "FuseSpark", PrimitiveType.Sphere, new Vector3(0.055f, 0.215f, 0f), new Vector3(0.055f, 0.055f, 0.055f), Vector3.zero, m["EmissionSpark"]);
            return FinishModel(root, layer);
        }

        private static GameObject BuildDrillViewModel(Transform pivot, Dictionary<string, Material> m, int layer)
        {
            GameObject root = NewModelRoot(pivot, "Drill", new Vector3(-0.08f, -0.03f, 0.03f), new Vector3(0f, -10f, 0f));
            root.transform.localScale = Vector3.one * 0.66f;
            Part(root.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0.02f), new Vector3(0.15f, 0.21f, 0.36f), new Vector3(4f, 0f, 0f), m["ColorYellow"]);
            Part(root.transform, "TopCover", PrimitiveType.Cube, new Vector3(0f, 0.325f, 0.02f), new Vector3(0.11f, 0.04f, 0.27f), new Vector3(4f, 0f, 0f), m["IronDark"]);
            Part(root.transform, "RearHandle", PrimitiveType.Cube, new Vector3(0f, 0.07f, -0.13f), new Vector3(0.075f, 0.17f, 0.09f), new Vector3(-16f, 0f, 0f), m["Boots"]);
            Part(root.transform, "SideHandle", PrimitiveType.Cube, new Vector3(0.105f, 0.20f, 0f), new Vector3(0.05f, 0.06f, 0.15f), Vector3.zero, m["Boots"]);
            Part(root.transform, "RearGlow", PrimitiveType.Cube, new Vector3(0f, 0.22f, -0.165f), new Vector3(0.10f, 0.06f, 0.02f), Vector3.zero, m["EmissionCyan"]);
            Part(root.transform, "Chuck", PrimitiveType.Cylinder, new Vector3(0f, 0.235f, 0.24f), new Vector3(0.105f, 0.045f, 0.105f), new Vector3(90f, 0f, 0f), m["IronDark"]);
            Part(root.transform, "BitShaft", PrimitiveType.Cylinder, new Vector3(0f, 0.235f, 0.385f), new Vector3(0.046f, 0.15f, 0.046f), new Vector3(90f, 0f, 0f), m["Steel"]);
            Part(root.transform, "BitTip", PrimitiveType.Cylinder, new Vector3(0f, 0.235f, 0.545f), new Vector3(0.024f, 0.05f, 0.024f), new Vector3(90f, 0f, 0f), m["EmissionCyan"]);
            Part(root.transform, "FluteA", PrimitiveType.Cube, new Vector3(0.022f, 0.262f, 0.40f), new Vector3(0.018f, 0.018f, 0.19f), new Vector3(0f, 0f, 26f), m["IronDark"]);
            Part(root.transform, "FluteB", PrimitiveType.Cube, new Vector3(-0.022f, 0.208f, 0.40f), new Vector3(0.018f, 0.018f, 0.19f), new Vector3(0f, 0f, 26f), m["IronDark"]);
            return FinishModel(root, layer);
        }

        private static GameObject BuildCutterViewModel(Transform pivot, Dictionary<string, Material> m, int layer)
        {
            GameObject root = NewModelRoot(pivot, "Cutter", new Vector3(-0.07f, -0.03f, 0.03f), new Vector3(0f, -8f, 0f));
            root.transform.localScale = Vector3.one * 0.74f;
            Part(root.transform, "Grip", PrimitiveType.Cube, new Vector3(0f, 0.01f, -0.03f), new Vector3(0.055f, 0.17f, 0.075f), new Vector3(-14f, 0f, 0f), m["Boots"]);
            Part(root.transform, "EmitterBody", PrimitiveType.Cube, new Vector3(0f, 0.16f, 0.06f), new Vector3(0.105f, 0.105f, 0.36f), new Vector3(4f, 0f, 0f), m["IronDark"]);
            Part(root.transform, "TopCell", PrimitiveType.Cube, new Vector3(0f, 0.225f, 0.05f), new Vector3(0.04f, 0.03f, 0.24f), new Vector3(4f, 0f, 0f), m["EmissionCyan"]);
            Part(root.transform, "CoolantTank", PrimitiveType.Cylinder, new Vector3(0.08f, 0.17f, 0.02f), new Vector3(0.075f, 0.11f, 0.075f), new Vector3(90f, 0f, 0f), m["Helmet"]);
            Part(root.transform, "Nozzle", PrimitiveType.Cylinder, new Vector3(0f, 0.155f, 0.28f), new Vector3(0.075f, 0.055f, 0.075f), new Vector3(90f, 0f, 0f), m["Steel"]);
            Part(root.transform, "NozzleGlow", PrimitiveType.Sphere, new Vector3(0f, 0.155f, 0.34f), new Vector3(0.06f, 0.06f, 0.06f), Vector3.zero, m["EmissionSpark"]);
            Part(root.transform, "PlasmaBeam", PrimitiveType.Cube, new Vector3(0f, 0.155f, 0.43f), new Vector3(0.016f, 0.016f, 0.17f), Vector3.zero, m["EmissionCyan"]);
            Part(root.transform, "Guard", PrimitiveType.Cube, new Vector3(0f, 0.155f, 0.225f), new Vector3(0.035f, 0.11f, 0.06f), Vector3.zero, m["Helmet"]);
            return FinishModel(root, layer);
        }

        private static void DestroyColliders(GameObject go)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }
        }

        // ------------------------------------------------------------------ FX / audio

        private static StageFx BuildFx(Transform parent, Dictionary<string, Material> materials)
        {
            var fxObject = new GameObject("StageFx");
            fxObject.transform.SetParent(parent, false);

            ParticleSystem dig = CreateParticleSystem(fxObject.transform, "DigBurst", new Vector3(0f, 0.6f, 0f), materials["ParticleDirt"], false, false);
            dig.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var digMain = dig.main;
            digMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            digMain.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.6f);
            digMain.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
            digMain.gravityModifier = 1.1f;
            digMain.maxParticles = 60;
            var digEmission = dig.emission;
            digEmission.rateOverTime = 0f;
            digEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
            var digShape = dig.shape;
            digShape.shapeType = ParticleSystemShapeType.Cone;
            digShape.angle = 36f;
            digShape.radius = 0.08f;

            ParticleSystem gold = CreateParticleSystem(fxObject.transform, "GoldBurst", new Vector3(0f, 1f, 0f), materials["ParticleSpark"], false, false);
            var goldMain = gold.main;
            goldMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            goldMain.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            goldMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            goldMain.startColor = new Color(1f, 0.84f, 0.42f, 1f);
            goldMain.gravityModifier = 0.2f;
            goldMain.maxParticles = 60;
            var goldEmission = gold.emission;
            goldEmission.rateOverTime = 0f;
            goldEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
            var goldShape = gold.shape;
            goldShape.shapeType = ParticleSystemShapeType.Sphere;
            goldShape.radius = 0.3f;

            ParticleSystem big = CreateParticleSystem(fxObject.transform, "BigBurst", new Vector3(0f, 1f, 0f), materials["ParticleSmoke"], false, false);
            var bigMain = big.main;
            bigMain.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            bigMain.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            bigMain.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            bigMain.startColor = new Color(0.85f, 0.8f, 0.72f, 0.85f);
            bigMain.gravityModifier = -0.05f;
            bigMain.maxParticles = 50;
            var bigEmission = big.emission;
            bigEmission.rateOverTime = 0f;
            bigEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
            var bigShape = big.shape;
            bigShape.shapeType = ParticleSystemShapeType.Sphere;
            bigShape.radius = 0.5f;

            // Campfire flame.
            Vector3 campfire = WorldPos(-6.4f, -8.5f);
            ParticleSystem fire = CreateParticleSystem(fxObject.transform, "CampfireFlame", new Vector3(campfire.x, 0.3f, campfire.z), materials["ParticleFlame"], true, true);
            fire.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var fireMain = fire.main;
            fireMain.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            fireMain.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            fireMain.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            fireMain.startColor = new Color(1f, 0.58f, 0.2f, 0.9f);
            fireMain.gravityModifier = -0.05f;
            fireMain.maxParticles = 30;
            var fireShape = fire.shape;
            fireShape.shapeType = ParticleSystemShapeType.Cone;
            fireShape.angle = 10f;
            fireShape.radius = 0.1f;

            // Floating dust motes in the sunlight around the mountain.
            ParticleSystem motes = CreateParticleSystem(fxObject.transform, "DustMotes", new Vector3(0f, 9f, 4f), materials["ParticleStar"], true, true);
            var moteMain = motes.main;
            moteMain.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            moteMain.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            moteMain.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            moteMain.startColor = new Color(1f, 0.94f, 0.8f, 0.4f);
            moteMain.gravityModifier = 0f;
            moteMain.maxParticles = 40;
            var moteEmission = motes.emission;
            moteEmission.rateOverTime = 4f;
            var moteShape = motes.shape;
            moteShape.shapeType = ParticleSystemShapeType.Box;
            moteShape.scale = new Vector3(34f, 8f, 34f);

            StageFx fx = fxObject.AddComponent<StageFx>();
            fx.Configure(dig, gold, big);
            return fx;
        }

        private static StageAudio BuildAudio(GameSession session, FirstPersonWalker walker)
        {
            var audioObject = new GameObject("StageAudio");
            AudioSource ambience = AddSource(audioObject, "ForestAmbience", ForestClipPath, true, true, 0.22f);
            AudioSource music = AddSource(audioObject, "Music", MusicClipPath, true, true, 0.12f);
            AudioSource sfx = AddSource(audioObject, "Sfx", null, false, false, 1f);
            sfx.priority = 32;

            const string impact = "Assets/ThirdParty/KenneyAudio/Impact/";
            const string rpg = "Assets/ThirdParty/KenneyAudio/RPG/";
            const string ui = "Assets/ThirdParty/KenneyAudio/Interface/";
            AudioClip[] digClips = LoadClips(impact + "impactMining_000.ogg", impact + "impactMining_001.ogg", impact + "impactMining_002.ogg", impact + "impactMining_003.ogg", impact + "impactSoft_heavy_000.ogg");
            AudioClip[] coinClips = LoadClips(rpg + "handleCoins.ogg", rpg + "handleCoins2.ogg", rpg + "metalClick.ogg");
            AudioClip[] stepClips = LoadClips(impact + "footstep_grass_000.ogg", impact + "footstep_grass_001.ogg", impact + "footstep_grass_002.ogg", impact + "footstep_grass_003.ogg");
            AudioClip[] uiClips = LoadClips(ui + "click_001.ogg", ui + "select_001.ogg", ui + "tick_001.ogg");
            AudioClip[] boomClips = LoadClips(impact + "impactWood_medium_000.ogg", impact + "impactTin_medium_000.ogg", impact + "impactSoft_medium_000.ogg");

            AudioClip[] crushClips = LoadClips(impact + "impactSoft_heavy_000.ogg", impact + "impactWood_medium_000.ogg");
            AudioClip[] truckClips = LoadClips(impact + "impactWood_medium_000.ogg", impact + "footstep_wood_000.ogg");
            AudioClip rainClip = LoadClipOrWarn(RainClipPath);
            AudioClip hailClip = LoadClipOrWarn(HailClipPath);
            AudioClip birdsClip = LoadClipOrWarn(BirdsClipPath);
            AudioClip windClip = LoadClipOrWarn(WindClipPath);
            AudioClip blizzardClip = LoadClipOrWarn(BlizzardClipPath);
            AudioClip[] thunderClips = LoadClips(
                ThunderClipFolder + "thunder_1.ogg",
                ThunderClipFolder + "thunder_2.ogg",
                ThunderClipFolder + "thunder_3.ogg");

            StageAudio stageAudio = audioObject.AddComponent<StageAudio>();
            stageAudio.Configure(session, walker, ambience, music, sfx, digClips, coinClips, stepClips, uiClips, boomClips);
            stageAudio.ConfigureExtraClips(crushClips, truckClips);
            stageAudio.ConfigureWeatherClips(rainClip, hailClip, birdsClip, windClip, thunderClips, blizzardClip);
            return stageAudio;
        }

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

        private static AudioClip LoadClipOrWarn(string path)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] Audio clip missing: " + path);
            }

            return clip;
        }

        private static AudioClip[] LoadClips(params string[] paths)
        {
            var clips = new List<AudioClip>();
            for (int i = 0; i < paths.Length; i++)
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
                if (clip != null) clips.Add(clip);
            }

            return clips.ToArray();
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
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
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

            var serialized = new SerializedObject(balance);
            bool dirty = false;
            dirty |= SyncIntArray(serialized, "_xpThresholds", XpThresholds);
            dirty |= SyncIntArray(serialized, "_upgradeBasePrices", UpgradeBasePrices);
            SerializedProperty growth = serialized.FindProperty("_upgradePriceGrowth");
            if (growth != null && Mathf.Abs(growth.floatValue - UpgradePriceGrowth) > 0.0001f)
            {
                growth.floatValue = UpgradePriceGrowth;
                dirty = true;
            }

            SerializedProperty maxLevel = serialized.FindProperty("_upgradeMaxLevel");
            if (maxLevel != null && maxLevel.intValue != UpgradeMaxLevel)
            {
                maxLevel.intValue = UpgradeMaxLevel;
                dirty = true;
            }

            if (dirty)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(balance);
            return balance;
        }

        /// <summary>
        /// v2.31: Borderlands-style black ink outline. Creates the outline material and registers the URP
        /// FullScreenPassRendererFeature (depth + normals edge detection) on the PC renderer. Textures/materials of the
        /// world are not changed — only an ink outline is drawn over silhouettes and creases.
        /// </summary>
        private static void EnsureBorderlandsOutline()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(OutlineShaderPath);
            if (shader == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] Outline shader is missing at " + OutlineShaderPath);
                return;
            }

            EnsureFolder("Assets/_Project/Materials");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "BorderlandsOutline" };
                AssetDatabase.CreateAsset(material, OutlineMaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            // v2.32: crisp pixel-exact ink — pure black (the pass runs before tonemapping), 2 px contour at 1080p,
            // silhouette contour drawn inside the nearer surface, normal creases fade out with distance so grass
            // and foliage stay clean, SMAA after the pass removes stair-stepping without temporal smearing.
            material.SetColor("_OutlineColor", new Color(0f, 0f, 0f, 1f));
            material.SetFloat("_Thickness", 2f);
            material.SetFloat("_DepthThreshold", 0.045f);
            material.SetFloat("_NormalThreshold", 0.62f);
            material.SetFloat("_NormalFadeStart", 6f);
            material.SetFloat("_NormalFadeEnd", 20f);
            material.SetFloat("_FadeStart", 42f);
            material.SetFloat("_FadeEnd", 90f);
            material.SetFloat("_Strength", 1f);
            EditorUtility.SetDirty(material);

            ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PCRendererPath);
            if (rendererData == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] PC_Renderer is missing at " + PCRendererPath);
                return;
            }

            FullScreenPassRendererFeature feature = null;
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                if (rendererData.rendererFeatures[i] is FullScreenPassRendererFeature existing && existing.name == "BorderlandsOutline")
                {
                    feature = existing;
                    break;
                }
            }

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "BorderlandsOutline";
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                var so = new SerializedObject(rendererData);
                SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                if (map != null && map.isArray)
                {
                    map.arraySize = rendererData.rendererFeatures.Count;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
            feature.passMaterial = material;
            feature.passIndex = 0;
            feature.bindDepthStencilAttachment = false;
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rendererData);
            rendererData.SetDirty();
            AssetDatabase.SaveAssets();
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
                if (theme == null) continue;
                if (path.EndsWith("UnityDefaultRuntimeTheme.tss", StringComparison.OrdinalIgnoreCase)) return theme;
                if (fallback == null) fallback = theme;
            }

            return fallback;
        }

        private static bool SyncIntArray(SerializedObject serialized, string propertyName, int[] values)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null || !property.isArray) return false;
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

            if (!changed) return false;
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

            // Low-poly flat palette: clean, calm colours without photo textures.
            materials["GroundGrass"] = CreateLitFlat("GroundGrass", "#7C9A55", 0f, 0.06f);
            materials["Asphalt"] = CreateLitFlat("Asphalt", "#3C4044", 0f, 0.24f);
            materials["RoadPaint"] = CreateLitFlat("RoadPaint", "#E9E2CD", 0f, 0.12f);
            materials["PathDirt"] = CreateLitFlat("PathDirt", "#A38E68", 0f, 0.06f);
            materials["FarHill"] = CreateLitFlat("FarHill", "#7E8E80", 0f, 0.04f);

            // Procedural far-scenery palette (BackdropView): hills, forest, snow-capped mountains, waterfall, lake, clouds.
            materials["BackdropGrass"] = CreateLitFlat("BackdropGrass", "#7FA35E", 0f, 0.04f);
            materials["BackdropGrassDark"] = CreateLitFlat("BackdropGrassDark", "#5C8752", 0f, 0.04f);
            materials["BackdropRock"] = CreateLitFlat("BackdropRock", "#8B949E", 0f, 0.05f);
            materials["BackdropRockDark"] = CreateLitFlat("BackdropRockDark", "#6D7887", 0f, 0.05f);
            materials["BackdropSnow"] = CreateLitFlat("BackdropSnow", "#F1F5F8", 0f, 0.1f, 1f, new Color(0.10f, 0.12f, 0.15f));
            // Transparent white overlay laid on the mountain's outer surface triangles while it snows (alpha driven by
            // WeatherView.SnowCover; cave interiors/tunnels get no overlay geometry at all).
            materials["MountainSnow"] = CreateLitFlat("MountainSnow", "#F2F5F8", 0f, 0.12f, 0.01f);
            materials["BackdropTrunk"] = CreateLitFlat("BackdropTrunk", "#6E4B36", 0f, 0.04f);
            materials["BackdropFoliageDark"] = CreateLitFlat("BackdropFoliageDark", "#3F6D4A", 0f, 0.04f);
            materials["BackdropFoliageLight"] = CreateLitFlat("BackdropFoliageLight", "#5E9150", 0f, 0.04f);
            materials["BackdropFoliageFall"] = CreateLitFlat("BackdropFoliageFall", "#D29A43", 0f, 0.04f);
            materials["BackdropWater"] = CreateLitFlat("BackdropWater", "#4FAAD8", 0.15f, 0.85f, 1f, new Color(0.10f, 0.36f, 0.5f));
            materials["BackdropWaterfall"] = CreateLitFlat("BackdropWaterfall", "#D4EDF7", 0.2f, 0.8f, 1f, new Color(0.24f, 0.44f, 0.54f));
            materials["BackdropFoam"] = CreateLitFlat("BackdropFoam", "#FFFFFF", 0.1f, 0.5f, 1f, new Color(0.5f, 0.56f, 0.6f));
            materials["BackdropCloud"] = CreateLitFlat("BackdropCloud", "#F8FAFC", 0.05f, 0.1f, 1f, new Color(0.55f, 0.58f, 0.62f));
            materials["BackdropShore"] = CreateLitFlat("BackdropShore", "#C9B585", 0f, 0.04f);

            // Mountain strata (submesh materials 1..9): flat low-poly colours, ore and the Heart glow softly.
            materials["RockSoil"] = CreateLitFlat("RockSoil", "#70543A", 0f, 0.06f);
            materials["RockSandstone"] = CreateLitFlat("RockSandstone", "#C6A35E", 0f, 0.08f);
            materials["RockClay"] = CreateLitFlat("RockClay", "#9C5D47", 0f, 0.1f);
            materials["RockShale"] = CreateLitFlat("RockShale", "#58636E", 0f, 0.12f);
            materials["RockGranite"] = CreateLitFlat("RockGranite", "#9DA0A3", 0f, 0.14f);
            materials["RockBasalt"] = CreateLitFlat("RockBasalt", "#40454A", 0f, 0.12f);
            materials["RockGoldVein"] = CreateLitFlat("RockGoldVein", "#D8A43C", 0.25f, 0.38f, 1f, new Color(0.22f, 0.15f, 0.03f));
            materials["RockCrystal"] = CreateLitFlat("RockCrystal", "#5FD2E6", 0.1f, 0.5f, 1f, new Color(0.12f, 0.42f, 0.52f));
            materials["RockHeartGold"] = CreateLitFlat("RockHeartGold", "#FFD24A", 0.35f, 0.6f, 1f, new Color(0.55f, 0.38f, 0.08f));
            // Turf skin for the upward faces of the mountain's topsoil shell (MountainView submesh 10): lush low-poly green.
            materials["RockGrass"] = CreateLitFlat("RockGrass", "#5D9050", 0f, 0.07f);

            // Two-sided rock: even if the camera ever gets close to or clips a wall (tight tunnel, low ceiling),
            // the rock back faces are still drawn and the mountain never becomes see-through.
            string[] twoSidedRock = { "RockSoil", "RockSandstone", "RockClay", "RockShale", "RockGranite", "RockBasalt", "RockGoldVein", "RockCrystal", "RockHeartGold", "RockGrass" };
            for (int i = 0; i < twoSidedRock.Length; i++)
            {
                Material rockMaterial = materials[twoSidedRock[i]];
                rockMaterial.SetFloat("_Cull", 0f);
                EditorUtility.SetDirty(rockMaterial);
            }

            materials["ShadowBody"] = CreateShadowOnlyMaterial("ShadowBody");

            // Palette for models / props.
            materials["Gold"] = CreateLitFlat("Gold", "#F5B93A", 0.55f, 0.7f, 1f, new Color(0.32f, 0.2f, 0.04f));
            materials["Highlight"] = CreateLitFlat("Highlight", "#FFE169", 0.1f, 0.35f, 1f, new Color(0.9f, 0.62f, 0.15f));
            materials["Wood"] = CreateLitFlat("Wood", "#8A5A36", 0f, 0.12f);
            materials["WoodDark"] = CreateLitFlat("WoodDark", "#6B4528", 0f, 0.1f);
            materials["WoodInner"] = CreateLitFlat("WoodInner", "#D2A36C", 0f, 0.08f);
            materials["Bark"] = CreateLitFlat("Bark", "#7A5A3C", 0f, 0.08f);
            materials["Birch"] = CreateLitFlat("Birch", "#D8CDB8", 0f, 0.08f);
            materials["BarkDark"] = CreateLitFlat("BarkDark", "#57402E", 0f, 0.08f);
            materials["LeafGreen"] = CreateLitFlat("LeafGreen", "#5E8C4A", 0f, 0.08f);
            materials["LeafDark"] = CreateLitFlat("LeafDark", "#3F6B4F", 0f, 0.08f);
            materials["LeafFall"] = CreateLitFlat("LeafFall", "#D79B3C", 0f, 0.08f);
            materials["LeafLight"] = CreateLitFlat("LeafLight", "#7FAE5A", 0f, 0.08f);
            materials["LeafGold"] = CreateLitFlat("LeafGold", "#E8B54B", 0f, 0.08f);
            // Playable meadow palette (MeadowView): grass colour patches + blades.
            materials["MeadowGrass"] = CreateLitFlat("MeadowGrass", "#7C9A55", 0f, 0.05f);
            materials["MeadowGrassLight"] = CreateLitFlat("MeadowGrassLight", "#8EAE62", 0f, 0.05f);
            materials["MeadowGrassDark"] = CreateLitFlat("MeadowGrassDark", "#6B8E4D", 0f, 0.05f);
            materials["MeadowGrassDry"] = CreateLitFlat("MeadowGrassDry", "#A2AA6B", 0f, 0.05f);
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
            materials["AccentRed"] = CreateLitFlat("AccentRed", "#C0392B", 0f, 0.25f);
            materials["TentGreen"] = CreateLitFlat("TentGreen", "#7C8B57", 0f, 0.06f);
            materials["TentLight"] = CreateLitFlat("TentLight", "#A8B274", 0f, 0.06f);
            // v2.27: unique stylist palette for the flamboyant NPC at the style pavilion (no third-party textures).
            materials["StyleCoat"] = CreateLitFlat("StyleCoat", "#1E8C86", 0f, 0.16f);
            materials["StyleCoatTrim"] = CreateLitFlat("StyleCoatTrim", "#F0C75E", 0.15f, 0.3f);
            materials["StyleVest"] = CreateLitFlat("StyleVest", "#F3E7C9", 0f, 0.12f);
            materials["StyleTrousers"] = CreateLitFlat("StyleTrousers", "#3B2B4F", 0f, 0.1f);
            materials["StyleBeret"] = CreateLitFlat("StyleBeret", "#A23F7A", 0f, 0.12f);
            materials["StyleSkin"] = CreateLitFlat("StyleSkin", "#B6744C", 0f, 0.14f);
            materials["StyleHair"] = CreateLitFlat("StyleHair", "#1B1522", 0f, 0.08f);
            materials["StyleTape"] = CreateLitFlat("StyleTape", "#FFE36A", 0f, 0.25f);
            // The hero of the story is a Black African miner (feedback 16.12.2026): dark skin on the first-person hands,
            // the shadow body's head and the villagers.
            materials["Hand"] = CreateLitFlat("Hand", "#6B4630", 0f, 0.14f);
            materials["SkinDark"] = CreateLitFlat("SkinDark", "#6B4630", 0f, 0.14f);
            materials["VillageWall"] = CreateLitFlat("VillageWall", "#D8C39A", 0f, 0.06f);
            materials["Thatch"] = CreateLitFlat("Thatch", "#C9A24B", 0f, 0.06f);
            materials["ThatchDark"] = CreateLitFlat("ThatchDark", "#A37F36", 0f, 0.06f);
            materials["Water"] = CreateLitFlat("Water", "#4FB6D9", 0.1f, 0.75f, 1f, new Color(0.08f, 0.3f, 0.42f));
            materials["EyeWhite"] = CreateLitFlat("EyeWhite", "#F4EFE6", 0f, 0.25f);
            materials["BarePole"] = CreateLitFlat("BarePole", "#1E1712", 0f, 0.08f);
            materials["GodRobe"] = CreateLitFlat("GodRobe", "#F7EED6", 0f, 0.3f, 1f, new Color(0.35f, 0.3f, 0.2f));
            materials["GodGold"] = CreateLitFlat("GodGold", "#FFE08A", 0.2f, 0.6f, 1f, new Color(0.95f, 0.68f, 0.2f));

            // Miner body and tool view models.
            materials["Jacket"] = CreateLitFlat("Jacket", "#2C4E60", 0f, 0.05f);
            materials["Trousers"] = CreateLitFlat("Trousers", "#4A4034", 0f, 0.08f);
            materials["Boots"] = CreateLitFlat("Boots", "#2C231C", 0f, 0.15f);
            materials["Glove"] = CreateLitFlat("Glove", "#7A5A3A", 0f, 0.1f);
            materials["Helmet"] = CreateLitFlat("Helmet", "#F2B632", 0.1f, 0.45f);
            materials["Steel"] = CreateLitFlat("Steel", "#9BA2A8", 0.45f, 0.38f);
            materials["EmissionCyan"] = CreateLitFlat("EmissionCyan", "#5BE8FF", 0f, 0.4f, 1f, new Color(0.22f, 0.85f, 1.05f));
            materials["EmissionOrange"] = CreateLitFlat("EmissionOrange", "#FF9A3C", 0f, 0.4f, 1f, new Color(1.4f, 0.6f, 0.15f));
            materials["EmissionSpark"] = CreateLitFlat("EmissionSpark", "#FFE169", 0f, 0.4f, 1f, new Color(1.6f, 1.2f, 0.4f));
            // Hand-picked CC0 model (Quaternius «Pickaxe Wood», CC0): keeps its original low-poly atlas texture.
            materials["PickaxeWoodMat"] = CreateModelTextureMaterial("PickaxeWoodMat", QuaterniusModelFolder + "PickaxeWood_tex0.png");
            // Kenney Car Kit / Factory Kit models (CC0, kenney.nl, glTF mirror shorepine/kenney): original colormap atlases.
            materials["KenneyCarMat"] = CreateModelTextureMaterial("KenneyCarMat", KenneyVehiclesFolder + "truck-flat_tex0.png");
            materials["KenneyFactoryMat"] = CreateModelTextureMaterial("KenneyFactoryMat", KenneyVehiclesFolder + "hopper-high-square_tex0.png");

            materials["ParticleDirt"] = CreateParticleMaterial("ParticleDirt", ParticleTexFolder + "dirt_01.png");
            materials["ParticleSpark"] = CreateParticleMaterial("ParticleSpark", ParticleTexFolder + "spark_01.png");
            materials["ParticleStar"] = CreateParticleMaterial("ParticleStar", ParticleTexFolder + "star_01.png");
            materials["ParticleSmoke"] = CreateParticleMaterial("ParticleSmoke", ParticleTexFolder + "smoke_01.png");
            materials["ParticleFlame"] = CreateParticleMaterial("ParticleFlame", ParticleTexFolder + "flame_01.png");
            materials["WeatherParticle"] = CreateParticleMaterial("WeatherParticle", ParticleTexFolder + "star_01.png");

            AssetDatabase.SaveAssets();
            return materials;
        }

        /// <summary>
        /// Flat-colour outdoor palette that gradually turns snow-white while it snows (WeatherView.SnowCover).
        /// Deliberately excludes player/viewmodel materials (Wood, Steel, Hand ...), glowing ore/crystal/heart,
        /// water, sky and UI so only the world surface whitens.
        /// </summary>
        private static Material[] SnowMaterials(Dictionary<string, Material> materials)
        {
            string[] names =
            {
                "GroundGrass", "FarHill", "PathDirt", "Asphalt",
                "BackdropGrass", "BackdropGrassDark", "BackdropRock", "BackdropRockDark",
                "BackdropFoliageDark", "BackdropFoliageLight", "BackdropFoliageFall", "BackdropTrunk", "BackdropShore",
                "MeadowGrass", "MeadowGrassLight", "MeadowGrassDark", "MeadowGrassDry", "Grass",
                "LeafGreen", "LeafDark", "LeafFall", "LeafLight", "LeafGold", "Bark", "Birch", "BarkDark",
                "Stone", "StoneDark", "Dirt", "TentGreen", "TentLight", "Thatch", "ThatchDark"
            };
            var list = new List<Material>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                if (materials.TryGetValue(names[i], out Material material) && material != null)
                {
                    list.Add(material);
                }
            }

            return list.ToArray();
        }

        /// <summary>Material order expected by BackdropView (MatGrass .. MatShore).</summary>
        private static Material[] BackdropMaterials(Dictionary<string, Material> materials)
        {
            return new[]
            {
                materials["BackdropGrass"], materials["BackdropGrassDark"], materials["BackdropRock"], materials["BackdropRockDark"],
                materials["BackdropSnow"], materials["BackdropTrunk"], materials["BackdropFoliageDark"], materials["BackdropFoliageLight"],
                materials["BackdropFoliageFall"], materials["BackdropWater"], materials["BackdropWaterfall"], materials["BackdropFoam"],
                materials["BackdropCloud"], materials["BackdropShore"], materials["Asphalt"], materials["RoadPaint"],
                materials["ColorYellow"], materials["EyeWhite"], materials["ColorPurple"], materials["ColorRed"]
            };
        }

        private static Dictionary<string, Material> BuildPalette(Dictionary<string, Material> materials)
        {
            return new Dictionary<string, Material>
            {
                { "wood", materials["Wood"] }, { "Wood", materials["Wood"] }, { "woodDark", materials["WoodDark"] }, { "woodInner", materials["WoodInner"] },
                { "woodBark", materials["Bark"] }, { "woodBirch", materials["Birch"] }, { "woodBarkDark", materials["BarkDark"] },
                { "leafsGreen", materials["LeafGreen"] }, { "leafsDark", materials["LeafDark"] }, { "leafsFall", materials["LeafFall"] },
                { "grass", materials["Grass"] }, { "dirt", materials["Dirt"] }, { "stone", materials["Stone"] },
                { "colorYellow", materials["ColorYellow"] }, { "colorPurple", materials["ColorPurple"] },
                { "colorRed", materials["ColorRed"] }, { "colorRedDark", materials["ColorRedDark"] }, { "colorTan", materials["ColorTan"] },
                { "_defaultMat", materials["DefaultMat"] },
                { "DarkWood", materials["Wood"] }, { "Red", materials["AccentRed"] }, { "Grey", materials["Iron"] },
                { "Black", materials["IronDark"] }, { "Metal", materials["IronDark"] }, { "Stone_Dark", materials["StoneDark"] },
                { "Stone_Light", materials["Stone"] }, { "WoodSide", materials["WoodInner"] }, { "Atlas", materials["Gold"] },
                { "Green", materials["TentGreen"] }, { "LightGreen", materials["TentLight"] }
            };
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
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateModelTextureMaterial(string name, string texturePath)
        {
            Material material = GetOrCreateMaterial(name, LitShaderName);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] Model texture missing: " + texturePath);
            }
            else
            {
                if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer && (importer.filterMode != FilterMode.Bilinear || importer.wrapMode != TextureWrapMode.Clamp))
                {
                    importer.filterMode = FilterMode.Bilinear;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.SaveAndReimport();
                    texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                }
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_Color", Color.white);
            material.SetFloat("_Metallic", 0.05f);
            material.SetFloat("_Smoothness", 0.15f);
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.DisableKeyword("_NORMALMAP");
            material.DisableKeyword("_EMISSION");
            material.enableInstancing = true;
            ApplySurface(material, false);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Instantiates a downloaded low-poly model under a view-model holder in the holder's local space:
        /// bottom-centre at the holder origin, scaled to the target height, colliders removed, no shadow casting.
        /// </summary>
        private static GameObject InstantiateLocalModel(Transform holder, string assetPath, string name, float targetHeight, Dictionary<string, Material> palette, Material fallback, int layer)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning("[Act01SceneBuilder] Model missing: " + assetPath);
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
            instance.name = name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            Bounds bounds = ComputeLocalBounds(instance.transform);
            float scale = targetHeight > 1e-4f && bounds.size.y > 1e-4f ? targetHeight / bounds.size.y : 1f;
            instance.transform.localScale = new Vector3(scale, scale, scale);
            instance.transform.localPosition = new Vector3(
                -(bounds.min.x + bounds.max.x) * 0.5f * scale,
                -bounds.min.y * scale,
                -(bounds.min.z + bounds.max.z) * 0.5f * scale);
            ApplyPalette(instance, palette, fallback, false, true);
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            SetLayerRecursive(instance, layer);
            return instance;
        }

        private static Bounds ComputeLocalBounds(Transform root)
        {
            bool has = false;
            var result = new Bounds();
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null) continue;
                Bounds mb = mesh.bounds;
                Vector3 center = mb.center;
                Vector3 ext = mb.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = center + new Vector3((i & 1) == 0 ? -ext.x : ext.x, (i & 2) == 0 ? -ext.y : ext.y, (i & 4) == 0 ? -ext.z : ext.z);
                    Vector3 local = root.InverseTransformPoint(filter.transform.TransformPoint(corner));
                    if (!has)
                    {
                        result = new Bounds(local, Vector3.zero);
                        has = true;
                    }
                    else
                    {
                        result.Encapsulate(local);
                    }
                }
            }

            return result;
        }

        /// <summary>Shadow-caster-only material for the player's body: invisible to the camera, casts a real shadow.</summary>
        private static Material CreateShadowOnlyMaterial(string name)
        {
            Shader shader = Shader.Find("GoldTon/ShadowOnly") ?? Shader.Find(UnlitShaderName);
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

            material.SetColor("_BaseColor", new Color(0.36f, 0.36f, 0.36f, 1f));
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateParticleMaterial(string name, string texturePath)
        {
            Shader shader = Shader.Find(ParticleShaderName) ?? Shader.Find(UnlitShaderName);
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

        private static Material GetOrCreateMaterial(string name, string shaderName)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Shader shader = Shader.Find(shaderName) ?? Shader.Find("Sprites/Default");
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
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(leaf)) return;
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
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

        // ------------------------------------------------------------------ URP helpers (reflection)

        private static void AddUrpCameraData(GameObject cameraObject, bool morphologicAntialiasing = false)
        {
            UniversalAdditionalCameraData data = cameraObject.GetComponent<UniversalAdditionalCameraData>();
            if (data == null)
            {
                data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            }

            if (morphologicAntialiasing)
            {
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }

            EditorUtility.SetDirty(data);
        }

        /// <summary>
        /// URP camera stacking: the main camera is Base, the viewmodel camera is an Overlay with clearDepth = true, so
        /// it renders after the world (clearing depth only) and the tool/hands are never clipped by walls.
        /// A second Base camera cannot be used: URP does not support Clear Flags = Depth on Base cameras (it becomes
        /// SolidColor and wipes the world), hence the Overlay stack via reflection (the Editor assembly avoids a hard URP ref).
        /// </summary>
        private static void ConfigureUrpOverlayCamera(GameObject mainCameraObject, GameObject overlayCameraObject)
        {
            Type camDataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (camDataType == null)
            {
                return;
            }

            Component mainData = mainCameraObject.GetComponent(camDataType) ?? mainCameraObject.AddComponent(camDataType);
            Component overlayData = overlayCameraObject.GetComponent(camDataType) ?? overlayCameraObject.AddComponent(camDataType);
            PropertyInfo renderTypeProp = camDataType.GetProperty("renderType");
            if (renderTypeProp != null && renderTypeProp.CanWrite)
            {
                renderTypeProp.SetValue(mainData, Enum.ToObject(renderTypeProp.PropertyType, 0));   // Base
                renderTypeProp.SetValue(overlayData, Enum.ToObject(renderTypeProp.PropertyType, 1)); // Overlay
            }

            PropertyInfo clearDepthProp = camDataType.GetProperty("clearDepth");
            if (clearDepthProp != null && clearDepthProp.CanWrite)
            {
                clearDepthProp.SetValue(overlayData, true);
            }

            PropertyInfo postProp = camDataType.GetProperty("renderPostProcessing");
            if (postProp != null && postProp.CanWrite)
            {
                postProp.SetValue(overlayData, false);
            }

            PropertyInfo stackProp = camDataType.GetProperty("cameraStack");
            if (stackProp != null && stackProp.CanRead)
            {
                if (stackProp.GetValue(mainData) is System.Collections.IList stack)
                {
                    stack.Clear();
                    stack.Add(overlayCameraObject.GetComponent<Camera>());
                }
            }

            EditorUtility.SetDirty(mainData);
            EditorUtility.SetDirty(overlayData);
        }

        private static void EnablePostProcessing(GameObject cameraObject)
        {
            Type camType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (camType == null) return;
            Component data = cameraObject.GetComponent(camType) ?? cameraObject.AddComponent(camType);
            PropertyInfo property = camType.GetProperty("renderPostProcessing");
            if (property != null && property.CanWrite) property.SetValue(data, true);
            else camType.GetField("m_RenderPostProcessing", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(data, true);
            EditorUtility.SetDirty(data);
        }

        private static void BuildPostProcessing(Transform parent)
        {
            Type profileType = Type.GetType("UnityEngine.Rendering.VolumeProfile, Unity.RenderPipelines.Core.Runtime");
            Type volumeType = Type.GetType("UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime");
            if (profileType == null || volumeType == null) return;

            const string profilePath = "Assets/_Project/Settings/StagePostProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath(profilePath, profileType) as ScriptableObject;
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance(profileType);
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            try
            {
                MethodInfo add = profileType.GetMethod("Add", new[] { typeof(Type), typeof(bool) }) ?? profileType.GetMethod("Add", new[] { typeof(Type) });
                ScriptableObject bloom = EnsureVolumeOverride(profile, add, "Bloom");
                SetVolumeParameter(bloom, "intensity", 0.3f);
                SetVolumeParameter(bloom, "threshold", 1.12f);
                SetVolumeParameter(bloom, "scatter", 0.55f);
                ScriptableObject vignette = EnsureVolumeOverride(profile, add, "Vignette");
                SetVolumeParameter(vignette, "intensity", 0.2f);
                SetVolumeParameter(vignette, "smoothness", 0.38f);
                EditorUtility.SetDirty(profile);
            }
            catch (Exception exception)
            {
                Exception inner = exception;
                while (inner.InnerException != null) inner = inner.InnerException;
                Debug.LogWarning("[Act01SceneBuilder] Post-processing setup skipped: " + exception.Message + " -> " + inner.Message + " @ " + inner.StackTrace);
            }

            var volumeObject = new GameObject("PostVolume");
            volumeObject.transform.SetParent(parent, false);
            Component volume = volumeObject.AddComponent(volumeType);
            volumeType.GetProperty("isGlobal")?.SetValue(volume, true);
            PropertyInfo sharedProfile = volumeType.GetProperty("sharedProfile");
            if (sharedProfile != null && sharedProfile.CanWrite) sharedProfile.SetValue(volume, profile);
            else (volumeType.GetField("m_SharedProfile", BindingFlags.Instance | BindingFlags.NonPublic) ?? volumeType.GetField("sharedProfile"))?.SetValue(volume, profile);
        }

        private static ScriptableObject EnsureVolumeOverride(ScriptableObject profile, MethodInfo add, string shortTypeName)
        {
            if (profile == null) return null;
            object componentsValue = profile.GetType().GetProperty("components")?.GetValue(profile)
                ?? profile.GetType().GetField("components", BindingFlags.Public | BindingFlags.Instance)?.GetValue(profile);
            if (componentsValue is System.Collections.IEnumerable existing)
            {
                foreach (object item in existing)
                {
                    if (item is ScriptableObject component && component.GetType().Name == shortTypeName)
                    {
                        return component;
                    }
                }
            }

            string fullName = "UnityEngine.Rendering.Universal." + shortTypeName + ", Unity.RenderPipelines.Universal.Runtime";
            return AddVolumeOverride(profile, add, fullName);
        }

        private static ScriptableObject AddVolumeOverride(ScriptableObject profile, MethodInfo add, string componentTypeName)
        {
            if (add == null) return null;
            Type componentType = Type.GetType(componentTypeName);
            if (componentType == null) return null;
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
            if (component == null) return;
            FieldInfo field = component.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
            object parameter = field?.GetValue(component);
            if (parameter == null) return;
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
                return;
            }

            FieldInfo valueField = parameter.GetType().GetField("m_Value", BindingFlags.Instance | BindingFlags.NonPublic) ?? parameter.GetType().GetField("value", BindingFlags.Instance | BindingFlags.Public);
            if (valueField != null) valueField.SetValue(parameter, value);
        }

        private static void SetVolumeEnumParameter(ScriptableObject component, string fieldName, string enumNamePart)
        {
            if (component == null) return;
            FieldInfo field = component.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
            object parameter = field?.GetValue(component);
            if (parameter == null) return;
            PropertyInfo valueProperty = parameter.GetType().GetProperty("value");
            FieldInfo valueField = valueProperty == null ? parameter.GetType().GetField("m_Value", BindingFlags.Instance | BindingFlags.NonPublic) : null;
            Type enumType = valueProperty != null ? valueProperty.PropertyType : valueField?.FieldType;
            if (enumType == null || !enumType.IsEnum) return;
            string match = null;
            foreach (string name in Enum.GetNames(enumType))
            {
                if (name.IndexOf(enumNamePart, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    match = name;
                    break;
                }
            }

            if (match == null) return;
            object enumValue = Enum.Parse(enumType, match);
            MethodInfo overrideMethod = parameter.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(method => method.Name == "Override" && method.GetParameters().Length == 1);
            if (overrideMethod != null && overrideMethod.GetParameters()[0].ParameterType.IsAssignableFrom(enumType))
            {
                overrideMethod.Invoke(parameter, new[] { enumValue });
                return;
            }

            if (valueProperty != null && valueProperty.CanWrite) valueProperty.SetValue(parameter, enumValue);
            else valueField?.SetValue(parameter, enumValue);
        }

        private static void AddUrpLightData(GameObject lightObject)
        {
            Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalLightData, Unity.RenderPipelines.Universal.Runtime");
            if (type != null && lightObject.GetComponent(type) == null) lightObject.AddComponent(type);
        }

        // ------------------------------------------------------------------ Model / primitive helpers

        private static GameObject LoadAsset(string assetPath)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null) Debug.LogWarning("[Act01SceneBuilder] Model missing: " + assetPath);
            return asset;
        }

        private static string CleanMaterialName(string name)
        {
            string cleaned = name.Replace(" (Instance)", string.Empty).Trim();
            int space = cleaned.IndexOf(' ');
            if (space > 0) cleaned = cleaned.Substring(0, space);
            return cleaned;
        }

        private static void ApplyPalette(GameObject instance, Dictionary<string, Material> palette, Material fallback, bool castShadows, bool receiveShadows)
        {
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] source = renderer.sharedMaterials;
                var resolved = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    Material material = fallback;
                    if (source[i] != null)
                    {
                        string key = CleanMaterialName(source[i].name);
                        if (palette != null && palette.TryGetValue(key, out Material mapped)) material = mapped;
                    }

                    resolved[i] = material;
                }

                renderer.sharedMaterials = resolved;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = receiveShadows;
            }
        }

        private static Bounds ComputeBounds(GameObject instance)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(instance.transform.position, Vector3.zero);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static GameObject PlaceModel(Transform parent, string assetPath, string name, Vector3 position, float targetHeight, float yawDegrees, Dictionary<string, Material> palette, Material fallback, bool castShadows = true, bool addBoxCollider = false)
        {
            GameObject prefab = LoadAsset(assetPath);
            if (prefab == null) return null;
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

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }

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
                if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            }

            return go;
        }

        /// <summary>v2.30: grounded roadside lantern post with a framed lamp housing attached to the top.</summary>
        private static void BuildRoadLantern(Transform parent, string name, Vector3 basePosition, Dictionary<string, Material> materials)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = basePosition;
            CreateBox(root, "Footing", new Vector3(0f, 0.05f, 0f), new Vector3(0.36f, 0.22f, 0.36f), materials["StoneDark"], false);
            CreateBox(root, "Post", new Vector3(0f, 0.95f, 0f), new Vector3(0.15f, 1.64f, 0.15f), materials["WoodDark"], false);
            CreateBox(root, "Collar", new Vector3(0f, 1.77f, 0f), new Vector3(0.26f, 0.08f, 0.26f), materials["IronDark"], false);
            CreateBox(root, "CageBottom", new Vector3(0f, 1.82f, 0f), new Vector3(0.28f, 0.05f, 0.28f), materials["IronDark"], false);
            CreateBox(root, "Lamp", new Vector3(0f, 1.97f, 0f), new Vector3(0.2f, 0.28f, 0.2f), materials["EmissionSpark"], false);
            CreateBox(root, "PostTopRail", new Vector3(0f, 2.125f, 0f), new Vector3(0.32f, 0.06f, 0.32f), materials["WoodDark"], false);
            CreateBox(root, "RoofCap", new Vector3(0f, 2.185f, 0f), new Vector3(0.24f, 0.07f, 0.24f), materials["IronDark"], false);
        }

        /// <summary>
        /// v2.30: visible wooden perimeter fence with two rails and posts around the playable meadow (x ±48, z -38..76),
        /// built as one combined mesh per material. The south side keeps a wide gateway for the yard loop road.
        /// </summary>
        private static void BuildPerimeterFence(Transform parent, Dictionary<string, Material> materials)
        {
            const float minX = -48.35f, maxX = 48.35f, minZ = -38.35f, maxZ = 76.35f;
            const float roadGapHalf = 12.6f;
            var railVerts = new List<Vector3>();
            var railTris = new List<int>();
            var postVerts = new List<Vector3>();
            var postTris = new List<int>();

            void AddFenceRun(Vector2 a, Vector2 b, bool skipFirstPost = false)
            {
                Vector2 delta = b - a;
                float length = delta.magnitude;
                if (length < 0.05f) return;
                Vector2 dir = delta / length;
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                int segments = Mathf.Max(1, Mathf.RoundToInt(length / 3.0f));
                for (int i = skipFirstPost ? 1 : 0; i <= segments; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)segments);
                    AddFenceBox(postVerts, postTris, new Vector3(p.x, 0.66f, p.y), new Vector3(0.17f, 1.32f, 0.17f), yaw);
                    AddFenceBox(postVerts, postTris, new Vector3(p.x, 1.35f, p.y), new Vector3(0.23f, 0.07f, 0.23f), yaw);
                }

                Vector2 mid = (a + b) * 0.5f;
                AddFenceBox(railVerts, railTris, new Vector3(mid.x, 0.5f, mid.y), new Vector3(0.1f, 0.13f, length - 0.14f), yaw);
                AddFenceBox(railVerts, railTris, new Vector3(mid.x, 0.96f, mid.y), new Vector3(0.1f, 0.13f, length - 0.14f), yaw);
            }

            // West, east and north sides; south side split around the road gateway.
            AddFenceRun(new Vector2(minX, minZ), new Vector2(minX, maxZ));
            AddFenceRun(new Vector2(maxX, minZ), new Vector2(maxX, maxZ));
            AddFenceRun(new Vector2(minX, maxZ), new Vector2(maxX, maxZ));
            AddFenceRun(new Vector2(minX, minZ), new Vector2(-roadGapHalf, minZ), true);
            AddFenceRun(new Vector2(roadGapHalf, minZ), new Vector2(maxX, minZ));

            // Taller gate pillars framing the road opening.
            for (int side = -1; side <= 1; side += 2)
            {
                float gx = side * roadGapHalf;
                AddFenceBox(postVerts, postTris, new Vector3(gx, 0.95f, minZ), new Vector3(0.34f, 1.9f, 0.34f), 0f);
                AddFenceBox(postVerts, postTris, new Vector3(gx, 1.94f, minZ), new Vector3(0.46f, 0.1f, 0.46f), 0f);
                AddFenceBox(postVerts, postTris, new Vector3(gx, 2.04f, minZ), new Vector3(0.26f, 0.1f, 0.26f), 0f);
            }

            var fence = new GameObject("PerimeterFence");
            fence.transform.SetParent(parent, false);
            Mesh railMesh = BuildBoxMesh("FenceRails", railVerts, railTris);
            Mesh postMesh = BuildBoxMesh("FencePosts", postVerts, postTris);
            // One mesh with two submeshes (rails + posts/caps) keeps the whole perimeter to a single renderer.
            var combined = new Mesh { name = "PerimeterFence" };
            var vertices = new List<Vector3>(railVerts.Count + postVerts.Count);
            vertices.AddRange(railVerts);
            int postOffset = vertices.Count;
            vertices.AddRange(postVerts);
            var railIndices = new int[railTris.Count];
            for (int i = 0; i < railIndices.Length; i++) railIndices[i] = railTris[i];
            var postIndices = new int[postTris.Count];
            for (int i = 0; i < postIndices.Length; i++) postIndices[i] = postTris[i] + postOffset;
            combined.SetVertices(vertices);
            combined.subMeshCount = 2;
            combined.SetTriangles(railIndices, 0);
            combined.SetTriangles(postIndices, 1);
            combined.RecalculateNormals();
            combined.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(railMesh);
            UnityEngine.Object.DestroyImmediate(postMesh);
            fence.AddComponent<MeshFilter>().sharedMesh = combined;
            MeshRenderer fenceRenderer = fence.AddComponent<MeshRenderer>();
            fenceRenderer.sharedMaterials = new[] { materials["Wood"], materials["WoodDark"] };
            fenceRenderer.shadowCastingMode = ShadowCastingMode.On;
            fenceRenderer.receiveShadows = true;
        }

        private static Mesh BuildBoxMesh(string name, List<Vector3> verts, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddFenceBox(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 size, float yawDegrees)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 h = size * 0.5f;
            int b = verts.Count;
            verts.Add(center + rot * new Vector3(-h.x, -h.y, -h.z));
            verts.Add(center + rot * new Vector3(h.x, -h.y, -h.z));
            verts.Add(center + rot * new Vector3(h.x, h.y, -h.z));
            verts.Add(center + rot * new Vector3(-h.x, h.y, -h.z));
            verts.Add(center + rot * new Vector3(-h.x, -h.y, h.z));
            verts.Add(center + rot * new Vector3(h.x, -h.y, h.z));
            verts.Add(center + rot * new Vector3(h.x, h.y, h.z));
            verts.Add(center + rot * new Vector3(-h.x, h.y, h.z));
            // Back, front, left, right, top, bottom.
            int[] faces =
            {
                0, 3, 2, 0, 2, 1,
                4, 5, 6, 4, 6, 7,
                0, 4, 7, 0, 7, 3,
                1, 2, 6, 1, 6, 5,
                3, 7, 6, 3, 6, 2,
                0, 1, 5, 0, 5, 4
            };
            for (int i = 0; i < faces.Length; i++) tris.Add(b + faces[i]);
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
