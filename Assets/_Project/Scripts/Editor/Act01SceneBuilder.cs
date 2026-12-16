using System;
using System.Collections.Generic;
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
        public const string PanelSettingsAssetPath = "Assets/_Project/UI/PanelSettings.asset";
        public const string HudUxmlPath = "Assets/_Project/UI/Hud.uxml";
        public const string HudUssPath = "Assets/_Project/UI/Hud.uss";
        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string UnlitShaderName = "Universal Render Pipeline/Unlit";
        private const string ParticleShaderName = "Legacy Shaders/Particles/Alpha Blended";
        private const string KenneyModelFolder = "Assets/ThirdParty/KenneyNatureKit/Models/";
        private const string QuaterniusModelFolder = "Assets/ThirdParty/QuaterniusPolyPizza/Models/";
        private const string ParticleTexFolder = "Assets/ThirdParty/KenneyParticles/PNG/";
        private const string ForestClipPath = "Assets/ThirdParty/OGA/TinyWorlds/forest_ambience.mp3";
        private const string MusicClipPath = "Assets/ThirdParty/OGA/cynicmusic/town_theme_rpg.mp3";

        private static readonly int[] XpThresholds =
        {
            50, 150, 350, 700, 1100, 1700, 2600, 3900, 5800, 8500, 12400, 18000, 26000, 37500, 54000, 77000, 109000, 154000, 217000
        };

        private static readonly int[] UpgradeBasePrices = { 80, 90, 200, 320, 500, 900, 60, 120, 150, 180, 160 };

        private static readonly Vector3 SpawnPosition = new Vector3(-3f, 0.06f, -9.5f);
        private const float SpawnYaw = 8f;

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
            PlayerSettings.bundleVersion = "2.0.0";

            BalanceConfig balance = EnsureBalanceConfig();
            Dictionary<string, Material> materials = EnsureMaterials();
            Dictionary<string, Material> palette = BuildPalette(materials);
            PanelSettings panelSettings = EnsurePanelSettings();
            VisualTreeAsset hudUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HudUxmlPath);
            StyleSheet hudUss = AssetDatabase.LoadAssetAtPath<StyleSheet>(HudUssPath);
            if (hudUxml == null) throw new InvalidOperationException("Hud.uxml is missing at " + HudUxmlPath);
            if (hudUss == null) throw new InvalidOperationException("Hud.uss is missing at " + HudUssPath);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureRenderSettings(materials);
            Transform environment = new GameObject("Environment").transform;
            BuildPostProcessing(environment);
            BuildTerrain(environment, materials, palette);
            BuildCamp(environment, materials, palette);
            BuildDecor(environment, materials, palette);

            // The mountain: runtime-generated organic voxel meshes.
            var mountainObject = new GameObject("Mountain");
            MountainView mountain = mountainObject.AddComponent<MountainView>();
            Material[] rockPalette =
            {
                materials["RockSoil"], materials["RockSandstone"], materials["RockClay"], materials["RockShale"], materials["RockGranite"],
                materials["RockBasalt"], materials["RockGoldVein"], materials["RockCrystal"], materials["RockHeartGold"]
            };
            mountain.Configure(rockPalette, MountainGrid.DefaultSeed);

            // Pickups: 8 findings and 8 nuggets at authored positions (cave floors + slopes).
            var layoutGrid = new MountainGrid(MountainGrid.DefaultSeed);
            Vector3[] artifactPositions = MountainLayout.GetArtifactPositions(layoutGrid);
            var artifacts = new ArtifactView[artifactPositions.Length];
            for (int i = 0; i < artifactPositions.Length; i++)
            {
                artifacts[i] = BuildArtifact(environment, "Artifact_" + i, i, artifactPositions[i], materials);
            }

            var nuggets = new NuggetView[MountainLayout.NuggetCount];
            for (int i = 0; i < MountainLayout.NuggetCount; i++)
            {
                nuggets[i] = BuildNugget(environment, "Nugget_" + i, MountainLayout.NuggetPositions[i], MountainLayout.NuggetGoldDg[i], materials, palette);
            }

            var dynamicRoot = new GameObject("Dynamic").transform;
            dynamicRoot.SetParent(environment, false);
            GameObject dynamiteTemplate = BuildDynamiteTemplate(dynamicRoot, materials);

            // Player rig with the pickaxe view model.
            Camera playerCamera = BuildPlayer(balance, materials, palette, out FirstPersonWalker walker, out PlayerTools playerTools, out FirstPersonViewTools viewTools, out Transform pickPivot, out GameObject pickModel);

            // Stage FX.
            StageFx fx = BuildFx(environment, materials);

            // Session (composition root).
            var sessionObject = new GameObject("GameSession");
            GameSession session = sessionObject.AddComponent<GameSession>();
            session.Configure(balance, walker, playerTools, playerCamera, mountain, fx, nuggets, artifacts);
            session.ConfigureRespawn(SpawnPosition, SpawnYaw);
            session.ConfigureDynamite(dynamiteTemplate, dynamicRoot);
            sessionObject.AddComponent<PilotPerfProbe>();
            viewTools.Configure(session, pickPivot, pickModel);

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
            RenderSettings.fogStartDistance = 38f;
            RenderSettings.fogEndDistance = 130f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.55f;
            return light;
        }

        private static void BuildTerrain(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            // Flat meadow with collider top at y = 0.
            CreateBox(parent, "Ground", new Vector3(0f, -0.5f, 8f), new Vector3(160f, 1f, 160f), materials["GroundGrass"], true);
            // Trampled dirt patch around the camp and the first steps to the mountain.
            CreateBox(parent, "CampDirt", new Vector3(-5.5f, 0.004f, -9.4f), new Vector3(11f, 0.008f, 6.2f), materials["PathDirt"], false);

            // Distant silhouette hills (skyline only, no colliders).
            (float x, float z, float h, float yaw)[] hills =
            {
                (-62f, 74f, 30f, 20f), (58f, 82f, 34f, 140f), (86f, 4f, 26f, 260f), (-84f, -2f, 24f, 80f), (8f, 98f, 38f, 310f)
            };
            for (int i = 0; i < hills.Length; i++)
            {
                var hill = hills[i];
                PlaceModel(parent, KenneyModelFolder + "rock_largeA.fbx", "FarHill_" + i, new Vector3(hill.x, 0f, hill.z), hill.h, hill.yaw, palette, materials["FarHill"]);
            }

            // Invisible play-area boundary (x -24..24, z -19..33).
            CreateInvisibleWall(parent, "Boundary_West", new Vector3(-24f, 3f, 7f), new Vector3(1f, 8f, 54f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_East", new Vector3(24f, 3f, 7f), new Vector3(1f, 8f, 54f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_South", new Vector3(0f, 3f, -19f), new Vector3(50f, 8f, 1f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_North", new Vector3(0f, 3f, 33f), new Vector3(50f, 8f, 1f), Quaternion.identity);
        }

        private static void BuildCamp(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var camp = new GameObject("Camp").transform;
            camp.SetParent(parent, false);
            Material fallback = materials["DefaultMat"];
            PlaceModel(camp, QuaterniusModelFolder + "Tent.obj", "Tent", new Vector3(-8.4f, 0f, -10.6f), 1.9f, 30f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "Barrel.obj", "Barrel", new Vector3(-6.8f, 0f, -11.4f), 0.95f, 15f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "Crate.obj", "Crate", new Vector3(-6.0f, 0f, -10.9f), 0.62f, -20f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "TreeStumpMoss.obj", "Stump", new Vector3(-5.4f, 0f, -10.2f), 0.5f, 40f, palette, fallback, true, true);
            PlaceModel(camp, QuaterniusModelFolder + "Bonfire.obj", "Bonfire", new Vector3(-6.4f, 0f, -8.5f), 0.24f, 0f, palette, fallback, true, false);
            PlaceModel(camp, KenneyModelFolder + "log.fbx", "SitLog", new Vector3(-7.5f, 0f, -8.2f), 0.34f, 96f, palette, fallback, true, true);

            var fireLightObject = new GameObject("CampfireLight");
            fireLightObject.transform.SetParent(camp, false);
            fireLightObject.transform.position = new Vector3(-6.4f, 0.55f, -8.5f);
            Light fireLight = fireLightObject.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.62f, 0.3f);
            fireLight.intensity = 2.4f;
            fireLight.range = 8f;
            fireLight.shadows = LightShadows.None;
            AddUrpLightData(fireLightObject);
        }

        private static void BuildDecor(Transform parent, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var decor = new GameObject("Decor").transform;
            decor.SetParent(parent, false);
            Material fallback = materials["DefaultMat"];
            var rng = new System.Random(20261216);

            // A ring of trees around the mountain, keeping the camp and the southern approach clear.
            (float x, float z, string model, float h, float yaw)[] trees =
            {
                (-16.5f, -6.0f, "tree_tall", 7.0f, 20f), (-18.8f, 2.5f, "tree_oak", 6.2f, 110f), (-19.5f, 11.0f, "tree_default_fall", 5.8f, 200f),
                (-15.2f, 19.5f, "tree_oak_fall", 6.4f, 75f), (-8.0f, 23.5f, "tree_tall", 7.2f, 300f), (0.5f, 25.5f, "tree_detailed", 6.6f, 160f),
                (9.0f, 24.0f, "tree_default", 6.0f, 40f), (16.5f, 20.5f, "tree_oak", 6.8f, 250f), (19.6f, 12.0f, "tree_tall", 7.0f, 130f),
                (19.2f, 3.5f, "tree_default_fall", 5.6f, 10f), (17.2f, -5.5f, "tree_oak_fall", 6.4f, 88f), (12.5f, -12.5f, "tree_default", 6.0f, 210f),
                (5.0f, -14.8f, "tree_tall", 7.4f, 150f), (-1.8f, -14.2f, "tree_simple_fall", 5.0f, 44f), (-13.8f, -13.4f, "tree_oak", 6.2f, 280f)
            };
            for (int i = 0; i < trees.Length; i++)
            {
                var t = trees[i];
                var basePosition = new Vector3(t.x, 0f, t.z);
                PlaceModel(decor, KenneyModelFolder + t.model + ".fbx", "Tree_" + i, basePosition, t.h, t.yaw, palette, fallback);
                AddTrunkCollider(decor, "Tree_" + i, basePosition, t.h);
            }

            // Big boulders and logs at the foot of the mountain.
            (float x, float z, string model, float h, float yaw)[] rocks =
            {
                (-14.6f, 7.5f, "rock_largeC", 1.7f, 30f), (13.8f, 13.5f, "rock_largeE", 1.9f, 120f), (10.5f, -4.6f, "rock_largeA", 1.4f, 75f),
                (-9.2f, 0.4f, "rock_largeE", 1.35f, 200f), (-12.2f, 15.8f, "rock_largeA", 1.5f, 310f), (15.4f, 0.5f, "rock_largeC", 1.6f, 250f)
            };
            for (int i = 0; i < rocks.Length; i++)
            {
                var r = rocks[i];
                PlaceModel(decor, KenneyModelFolder + r.model + ".fbx", "Boulder_" + i, new Vector3(r.x, 0f, r.z), r.h, r.yaw, palette, fallback, true, true);
            }

            PlaceModel(decor, KenneyModelFolder + "log_large.fbx", "Log_A", new Vector3(11.6f, 0f, -7.2f), 0.5f, 24f, palette, fallback, true, true);
            PlaceModel(decor, KenneyModelFolder + "stump_old.fbx", "Stump_A", new Vector3(-11.8f, 0f, -4.0f), 0.7f, 60f, palette, fallback, true, true);

            // Grass, bushes, flowers and pebbles in a ring around the mountain (outside the playable foot, inside the boundary).
            string[] bushModels = { "plant_bush", "plant_bushDetailed", "plant_bushSmall" };
            string[] grassModels = { "grass", "grass_large", "grass_leafs" };
            string[] flowerModels = { "flower_yellowA", "flower_purpleA", "flower_redA" };
            string[] pebbleModels = { "rock_smallA", "rock_smallC", "rock_smallE", "rock_smallF", "stone_smallA" };
            PlaceRingScatter(decor, rng, "Bush", bushModels, 34, 12.2f, 22.5f, 0.5f, 0.95f, palette, fallback);
            PlaceRingScatter(decor, rng, "Grass", grassModels, 150, 11.8f, 23.2f, 0.22f, 0.38f, palette, fallback);
            PlaceRingScatter(decor, rng, "Flower", flowerModels, 40, 11.8f, 22.8f, 0.24f, 0.34f, palette, fallback);
            PlaceRingScatter(decor, rng, "Pebble", pebbleModels, 36, 11.8f, 22.2f, 0.18f, 0.36f, palette, fallback);

            // Small patch of ferns / grass near the camp edge.
            PlaceRingScatter(decor, rng, "CampGrass", grassModels, 26, 11.5f, 22.5f, 0.2f, 0.34f, palette, fallback);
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
                // Keep the camp, the spawn and the southern approach clear.
                if (x > -12.5f && x < 2.5f && z < -5.5f)
                {
                    continue;
                }

                if (Mathf.Abs(x) > 22.8f || z < -17.8f || z > 31.5f)
                {
                    continue;
                }

                // Leave a clear belt right at the mountain foot so the start is readable.
                float footDistance = Mathf.Sqrt((x * x) + ((z - 8f) * (z - 8f)));
                if (footDistance < 11.8f)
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

        private static ArtifactView BuildArtifact(Transform parent, string name, int index, Vector3 position, Dictionary<string, Material> materials)
        {
            var artifactObject = new GameObject(name);
            artifactObject.transform.SetParent(parent, false);
            artifactObject.transform.position = position;
            SphereCollider collider = artifactObject.AddComponent<SphereCollider>();
            collider.center = Vector3.zero;
            collider.radius = 0.34f;
            ArtifactView view = artifactObject.AddComponent<ArtifactView>();
            view.Configure(index, materials["Highlight"]);

            // A glowing golden miner's token: two crossed discs.
            GameObject discA = CreateBox(artifactObject.transform, "TokenA", new Vector3(0f, 0f, 0f), new Vector3(0.34f, 0.06f, 0.34f), materials["Gold"], false, Quaternion.Euler(24f, 0f, 18f));
            GameObject discB = CreateBox(artifactObject.transform, "TokenB", new Vector3(0f, 0.02f, 0f), new Vector3(0.3f, 0.05f, 0.3f), materials["Highlight"], false, Quaternion.Euler(-30f, 30f, -12f));
            SetLayerRecursive(discA, LayerMask.NameToLayer("Ignore Raycast"));
            SetLayerRecursive(discB, LayerMask.NameToLayer("Ignore Raycast"));
            return view;
        }

        private static NuggetView BuildNugget(Transform parent, string name, Vector3 worldPosition, long goldDg, Dictionary<string, Material> materials, Dictionary<string, Material> palette)
        {
            var nuggetObject = new GameObject(name);
            nuggetObject.transform.SetParent(parent, false);
            nuggetObject.transform.position = worldPosition;
            SphereCollider sphere = nuggetObject.AddComponent<SphereCollider>();
            sphere.center = Vector3.zero;
            sphere.radius = 0.26f;
            NuggetView view = nuggetObject.AddComponent<NuggetView>();
            view.Configure(goldDg);
            view.ConfigureHighlight(materials["Highlight"]);
            float targetHeight = Mathf.Min(0.42f, 0.16f + ((goldDg - 25L) * 0.0016f));
            PlaceModel(nuggetObject.transform, QuaterniusModelFolder + "GoldRocks.obj", "GoldRocks_Visual", new Vector3(worldPosition.x, worldPosition.y - 0.11f, worldPosition.z), targetHeight, goldDg * 2.3f, palette, materials["Stone"]);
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

        // ------------------------------------------------------------------ Player

        private static Camera BuildPlayer(
            BalanceConfig balance,
            Dictionary<string, Material> materials,
            Dictionary<string, Material> palette,
            out FirstPersonWalker walker,
            out PlayerTools playerTools,
            out FirstPersonViewTools viewTools,
            out Transform pickPivot,
            out GameObject pickModel)
        {
            var playerObject = new GameObject("Player");
            playerObject.layer = LayerMask.NameToLayer("Ignore Raycast");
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
            cameraComponent.farClipPlane = 220f;
            cameraObject.AddComponent<AudioListener>();
            AddUrpCameraData(cameraObject);
            EnablePostProcessing(cameraObject);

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
            AddUrpLightData(lampObject);

            // Pickaxe view model on a shoulder pivot (hidden for bare hands and dynamite, swung by FirstPersonViewTools).
            var pivot = new GameObject("PickPivot");
            int viewLayer = LayerMask.NameToLayer("Ignore Raycast");
            pivot.layer = viewLayer;
            pivot.transform.SetParent(cameraObject.transform, false);
            pivot.transform.localPosition = new Vector3(0.44f, -0.46f, 0.56f);
            pivot.transform.localRotation = Quaternion.Euler(-8f, -14f, 10f);
            var model = new GameObject("PickModel");
            model.layer = viewLayer;
            model.transform.SetParent(pivot.transform, false);
            // Handle along the local up-forward diagonal, forged iron head across the top.
            GameObject handle = CreateBox(model.transform, "Handle", new Vector3(0f, 0.16f, 0.06f), new Vector3(0.045f, 0.56f, 0.045f), materials["WoodDark"], false, Quaternion.Euler(24f, 0f, 0f));
            GameObject head = CreateBox(model.transform, "Head", new Vector3(0f, 0.45f, 0.17f), new Vector3(0.36f, 0.075f, 0.09f), materials["IronDark"], false, Quaternion.Euler(24f, 0f, 0f));
            GameObject headLeft = CreateBox(model.transform, "HeadLeft", new Vector3(-0.2f, 0.36f, 0.12f), new Vector3(0.16f, 0.06f, 0.075f), materials["IronDark"], false, Quaternion.Euler(24f, 0f, -28f));
            GameObject headRight = CreateBox(model.transform, "HeadRight", new Vector3(0.2f, 0.36f, 0.12f), new Vector3(0.16f, 0.06f, 0.075f), materials["IronDark"], false, Quaternion.Euler(24f, 0f, 28f));
            GameObject hand = CreateBox(model.transform, "Hand", new Vector3(0.01f, -0.08f, -0.02f), new Vector3(0.1f, 0.13f, 0.11f), materials["Hand"], false, Quaternion.Euler(24f, 0f, 8f));
            SetLayerRecursive(model, viewLayer);
            DestroyColliders(handle);
            DestroyColliders(head);
            DestroyColliders(headLeft);
            DestroyColliders(headRight);
            DestroyColliders(hand);

            walker = playerObject.AddComponent<FirstPersonWalker>();
            walker.Configure(balance, cameraObject.transform);
            playerTools = playerObject.AddComponent<PlayerTools>();
            viewTools = playerObject.AddComponent<FirstPersonViewTools>();
            pickPivot = pivot.transform;
            pickModel = model;
            return cameraComponent;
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
            ParticleSystem fire = CreateParticleSystem(fxObject.transform, "CampfireFlame", new Vector3(-6.4f, 0.22f, -8.5f), materials["ParticleFlame"], true, true);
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
            ParticleSystem motes = CreateParticleSystem(fxObject.transform, "DustMotes", new Vector3(0f, 4f, 6f), materials["ParticleStar"], true, true);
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

            StageAudio stageAudio = audioObject.AddComponent<StageAudio>();
            stageAudio.Configure(session, walker, ambience, music, sfx, digClips, coinClips, stepClips, uiClips, boomClips);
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

            materials["GroundGrass"] = CreateLitFlat("GroundGrass", "#7C9A55", 0f, 0.06f);
            materials["PathDirt"] = CreateLitFlat("PathDirt", "#A38E68", 0f, 0.06f);
            materials["FarHill"] = CreateLitFlat("FarHill", "#7E8E80", 0f, 0.04f);

            // Mountain strata (submesh materials 1..9).
            materials["RockSoil"] = CreateLitFlat("RockSoil", "#6D5037", 0f, 0.06f);
            materials["RockSandstone"] = CreateLitFlat("RockSandstone", "#C4A15C", 0f, 0.08f);
            materials["RockClay"] = CreateLitFlat("RockClay", "#9A5B46", 0f, 0.1f);
            materials["RockShale"] = CreateLitFlat("RockShale", "#56616C", 0f, 0.12f);
            materials["RockGranite"] = CreateLitFlat("RockGranite", "#9B9EA1", 0f, 0.14f);
            materials["RockBasalt"] = CreateLitFlat("RockBasalt", "#3F4449", 0f, 0.12f);
            materials["RockGoldVein"] = CreateLitFlat("RockGoldVein", "#D6A23A", 0.25f, 0.38f, 1f, new Color(0.22f, 0.15f, 0.03f));
            materials["RockCrystal"] = CreateLitFlat("RockCrystal", "#5FD2E6", 0.1f, 0.5f, 1f, new Color(0.12f, 0.42f, 0.52f));
            materials["RockHeartGold"] = CreateLitFlat("RockHeartGold", "#FFD24A", 0.35f, 0.6f, 1f, new Color(0.55f, 0.38f, 0.08f));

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
            materials["Hand"] = CreateLitFlat("Hand", "#DFB08F", 0f, 0.12f);

            materials["ParticleDirt"] = CreateParticleMaterial("ParticleDirt", ParticleTexFolder + "dirt_01.png");
            materials["ParticleSpark"] = CreateParticleMaterial("ParticleSpark", ParticleTexFolder + "spark_01.png");
            materials["ParticleStar"] = CreateParticleMaterial("ParticleStar", ParticleTexFolder + "star_01.png");
            materials["ParticleSmoke"] = CreateParticleMaterial("ParticleSmoke", ParticleTexFolder + "smoke_01.png");
            materials["ParticleFlame"] = CreateParticleMaterial("ParticleFlame", ParticleTexFolder + "flame_01.png");

            AssetDatabase.SaveAssets();
            return materials;
        }

        private static Dictionary<string, Material> BuildPalette(Dictionary<string, Material> materials)
        {
            return new Dictionary<string, Material>
            {
                { "wood", materials["Wood"] }, { "woodDark", materials["WoodDark"] }, { "woodInner", materials["WoodInner"] },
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

        private static void AddUrpCameraData(GameObject cameraObject)
        {
            Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (type != null && cameraObject.GetComponent(type) == null) cameraObject.AddComponent(type);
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
                SetVolumeParameter(bloom, "intensity", 0.35f);
                SetVolumeParameter(bloom, "threshold", 1.0f);
                SetVolumeParameter(bloom, "scatter", 0.55f);
                ScriptableObject vignette = AddVolumeOverride(profile, add, "UnityEngine.Rendering.Universal.Vignette, Unity.RenderPipelines.Universal.Runtime");
                SetVolumeParameter(vignette, "intensity", 0.2f);
                SetVolumeParameter(vignette, "smoothness", 0.38f);
                EditorUtility.SetDirty(profile);
            }

            var volumeObject = new GameObject("PostVolume");
            volumeObject.transform.SetParent(parent, false);
            Component volume = volumeObject.AddComponent(volumeType);
            volumeType.GetProperty("isGlobal")?.SetValue(volume, true);
            PropertyInfo sharedProfile = volumeType.GetProperty("sharedProfile");
            if (sharedProfile != null && sharedProfile.CanWrite) sharedProfile.SetValue(volume, profile);
            else (volumeType.GetField("m_SharedProfile", BindingFlags.Instance | BindingFlags.NonPublic) ?? volumeType.GetField("sharedProfile"))?.SetValue(volume, profile);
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
            if (valueProperty != null && valueProperty.CanWrite) valueProperty.SetValue(parameter, value);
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
