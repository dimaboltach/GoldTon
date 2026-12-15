using System;
using System.Collections.Generic;
using GoldTon;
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
    /// Editor builder for the stage 1 grey prototype scene "Act01_Verkhovye".
    /// Rebuilds the scene, materials, BalanceConfig and PanelSettings assets from code.
    /// </summary>
    public static class Stage1SceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Act01_Verkhovye.unity";
        public const string BalanceAssetPath = "Assets/_Project/Settings/BalanceConfig.asset";
        public const string MaterialFolder = "Assets/_Project/Materials/Stage1";
        public const string PanelSettingsAssetPath = "Assets/_Project/UI/PanelSettings.asset";
        public const string HudUxmlPath = "Assets/_Project/UI/Hud.uxml";
        public const string HudUssPath = "Assets/_Project/UI/Hud.uss";

        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string UnlitShaderName = "Universal Render Pipeline/Unlit";

        private const float RiverCenterX = 3f;
        private const float RiverCenterZ = 7f;
        private const float RiverSizeX = 30f;
        private const float RiverSizeZ = 9f;
        private const float ShoreTopY = 0f;
        private const float RiverBedTopY = -0.30f;
        private const float WaterSurfaceY = -0.08f;
        private const float NorthBankTopY = 1.0f;
        private const float CellSize = 0.75f;

        private const int DepositSeedSand = 101;
        private const int DepositSeedGravel = 202;

        private sealed class SluiceMaterialPair
        {
            public Renderer Renderer;
            public Material Material;
        }

        [MenuItem("GoldTon/Stage 1/Rebuild Act01 Scene")]
        public static void Build()
        {
            try
            {
                BuildInternal();
                Debug.Log("[Stage1SceneBuilder] Act01_Verkhovye rebuilt successfully.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[Stage1SceneBuilder] Failed: " + exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void BuildInternal()
        {
            AssetDatabase.Refresh();

            BalanceConfig balance = EnsureBalanceConfig();
            Dictionary<string, Material> materials = EnsureMaterials();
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
            ConfigureRenderSettings();
            BuildLighting(materials);
            Transform environment = new GameObject("Environment").transform;
            BuildTerrain(environment, materials);
            BuildCamp(environment, materials);
            BuildTreesAndRocks(environment, materials);

            WaterZone waterZone = BuildWaterZone();

            DepositView[] deposits =
            {
                BuildDeposit(environment, "Deposit_Sand", new Vector3(2.8f, 0f, 1.0f), DepositSeedSand, balance.DepositColumns, balance.DepositRows, materials["DepositSand"]),
                BuildDeposit(environment, "Deposit_Gravel", new Vector3(9.15f, 0f, 1.0f), DepositSeedGravel, balance.DepositColumns, balance.DepositRows, materials["DepositGravel"])
            };

            SluiceAnchorView[] anchors =
            {
                BuildPad(environment, "SluicePad_1", new Vector3(-1.2f, 0f, -0.6f), materials),
                BuildPad(environment, "SluicePad_2", new Vector3(5.8f, 0f, -0.6f), materials),
                BuildPad(environment, "SluicePad_3", new Vector3(12.2f, 0f, -0.6f), materials)
            };

            SluiceView sluiceView = BuildSluice(materials);

            NuggetView[] nuggets =
            {
                BuildNugget(environment, "Nugget_1", new Vector3(-5.6f, 0.11f, 1.9f), 25L, materials["Gold"]),
                BuildNugget(environment, "Nugget_2", new Vector3(-2.8f, -0.14f, 3.4f), 30L, materials["Gold"]),
                BuildNugget(environment, "Nugget_3", new Vector3(0.2f, 0.12f, 2.1f), 35L, materials["Gold"]),
                BuildNugget(environment, "Nugget_4", new Vector3(4.0f, -0.14f, 4.4f), 40L, materials["Gold"]),
                BuildNugget(environment, "Nugget_5", new Vector3(6.15f, 0.13f, 1.7f), 45L, materials["Gold"]),
                BuildNugget(environment, "Nugget_6", new Vector3(12.0f, -0.14f, 3.8f), 50L, materials["Gold"])
            };

            FirstPersonWalker walker;
            PlayerTools playerTools;
            Camera playerCamera = BuildPlayer(balance, waterZone, out walker, out playerTools);

            GameObject sessionObject = new GameObject("GameSession");
            GameSession session = sessionObject.AddComponent<GameSession>();
            session.Configure(balance, walker, playerTools, playerCamera, deposits, nuggets, anchors, sluiceView, waterZone);

            GameObject hudObject = new GameObject("HUD");
            UIDocument document = hudObject.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = hudUxml;
            HudView hudView = hudObject.AddComponent<HudView>();
            hudView.Configure(session, hudUss);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException("Failed to save scene at " + ScenePath);
            }

            EnsureSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ConfigureRenderSettings()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.72f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.49f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.27f, 0.22f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.6f;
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
            else
            {
                Debug.LogWarning("[Stage1SceneBuilder] UnityDefaultRuntimeTheme.tss was not found; HUD may use the default panel theme.");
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

        private static Dictionary<string, Material> EnsureMaterials()
        {
            EnsureFolder("Assets/_Project/Materials");
            EnsureFolder(MaterialFolder);

            var materials = new Dictionary<string, Material>();
            materials["Earth"] = CreateLitMaterial("Earth", "#6A6152", 0f, 0.08f);
            materials["RiverBed"] = CreateLitMaterial("RiverBed", "#8A7A5C", 0f, 0.1f);
            materials["NorthBank"] = CreateLitMaterial("NorthBank", "#5F694E", 0f, 0.08f);
            materials["Water"] = CreateLitMaterial("Water", "#3F7E96", 0f, 0.86f, 0.55f);
            materials["DepositSand"] = CreateLitMaterial("DepositSand", "#B09B72", 0f, 0.12f);
            materials["DepositGravel"] = CreateLitMaterial("DepositGravel", "#7C8287", 0f, 0.16f);
            materials["Gold"] = CreateLitMaterial("Gold", "#E7B83C", 0.65f, 0.62f);
            materials["Wood"] = CreateLitMaterial("Wood", "#7B5B3B", 0f, 0.14f);
            materials["WoodDark"] = CreateLitMaterial("WoodDark", "#5A412B", 0f, 0.12f);
            materials["Stone"] = CreateLitMaterial("Stone", "#8B8B86", 0f, 0.12f);
            materials["Foliage"] = CreateLitMaterial("Foliage", "#4D6B3E", 0f, 0.08f);
            materials["Canvas"] = CreateLitMaterial("Canvas", "#C2B08C", 0f, 0.06f);
            materials["PadPlate"] = CreateLitMaterial("PadPlate", "#6F6A5B", 0f, 0.12f);
            materials["Ember"] = CreateLitMaterial("Ember", "#E08A3C", 0f, 0.2f);
            materials["PadHighlight"] = CreateUnlitMaterial("PadHighlight", "#58A6E8", 0.55f);
            materials["GhostFree"] = CreateUnlitMaterial("GhostFree", "#49A7FF", 0.62f);
            materials["GhostBlocked"] = CreateUnlitMaterial("GhostBlocked", "#E2574C", 0.62f);
            materials["RemovalHighlight"] = CreateUnlitMaterial("RemovalHighlight", "#E2574C", 0.88f);

            AssetDatabase.SaveAssets();
            return materials;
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
            ApplySurface(material, alpha < 1f);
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
                Debug.LogWarning("[Stage1SceneBuilder] Shader not found: " + shaderName + ", using fallback for " + name);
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

        // ------------------------------------------------------------------ World

        private static void AddUrpCameraData(GameObject cameraObject)
        {
            Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (type != null && cameraObject.GetComponent(type) == null)
            {
                cameraObject.AddComponent(type);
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

        private static void BuildLighting(Dictionary<string, Material> materials)
        {
            var lightObject = new GameObject("Sun");
            lightObject.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.72f;
            AddUrpLightData(lightObject);
        }

        private static void BuildTerrain(Transform parent, Dictionary<string, Material> materials)
        {
            // South bank: top at y = 0, z from -6 to 2.5.
            CreateBox(parent, "SouthBank", new Vector3(3f, -0.25f, -1.75f), new Vector3(RiverSizeX, 0.5f, 8.5f), materials["Earth"], true);

            // River bed: top at y = -0.30, z from 2.5 to 11.5.
            CreateBox(parent, "RiverBed", new Vector3(RiverCenterX, -0.65f, RiverCenterZ), new Vector3(RiverSizeX, 0.7f, RiverSizeZ), materials["RiverBed"], true);

            // North bank wall: top at y = 1.0, z from 11.5 to 13.0.
            CreateBox(parent, "NorthBank", new Vector3(RiverCenterX, 0.35f, 12.25f), new Vector3(RiverSizeX, 1.3f, 1.5f), materials["NorthBank"], true);

            // Water surface visual (no collider).
            CreateBox(parent, "WaterSurface", new Vector3(RiverCenterX, WaterSurfaceY, RiverCenterZ), new Vector3(RiverSizeX - 0.04f, 0.02f, RiverSizeZ - 0.04f), materials["Water"], false);

            // Invisible boundaries around the playable rectangle.
            CreateInvisibleWall(parent, "Boundary_West", new Vector3(-12.5f, 1.5f, 3f), new Vector3(1f, 4f, 20f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_East", new Vector3(18.5f, 1.5f, 3f), new Vector3(1f, 4f, 20f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_South", new Vector3(3f, 1.5f, -6.5f), new Vector3(34f, 4f, 1f), Quaternion.identity);
            CreateInvisibleWall(parent, "Boundary_North", new Vector3(3f, 2.6f, 13.5f), new Vector3(34f, 4f, 1f), Quaternion.identity);
        }

        private static WaterZone BuildWaterZone()
        {
            var zoneObject = new GameObject("WaterZone");
            WaterZone zone = zoneObject.AddComponent<WaterZone>();
            zone.Configure(RiverCenterX, RiverCenterZ, RiverSizeX, RiverSizeZ);
            return zone;
        }

        private static void BuildCamp(Transform parent, Dictionary<string, Material> materials)
        {
            var camp = new GameObject("Camp").transform;
            camp.SetParent(parent, false);
            camp.localPosition = new Vector3(-9.6f, 0f, -3.4f);
            camp.localRotation = Quaternion.Euler(0f, 18f, 0f);

            // Tent: two canvas slabs forming an A-frame.
            CreateBox(camp, "TentLeft", new Vector3(-0.42f, 0.62f, 0f), new Vector3(0.08f, 1.5f, 2.2f), materials["Canvas"], true, Quaternion.Euler(0f, 0f, -33f));
            CreateBox(camp, "TentRight", new Vector3(0.42f, 0.62f, 0f), new Vector3(0.08f, 1.5f, 2.2f), materials["Canvas"], true, Quaternion.Euler(0f, 0f, 33f));
            CreateBox(camp, "TentRidge", new Vector3(0f, 1.26f, 0f), new Vector3(0.08f, 0.08f, 2.4f), materials["Wood"], false);

            // Crates.
            CreateBox(camp, "Crate_1", new Vector3(1.5f, 0.26f, -0.7f), new Vector3(0.52f, 0.52f, 0.52f), materials["Wood"], true, Quaternion.Euler(0f, 12f, 0f));
            CreateBox(camp, "Crate_2", new Vector3(1.1f, 0.2f, -1.3f), new Vector3(0.4f, 0.4f, 0.4f), materials["WoodDark"], true, Quaternion.Euler(0f, -20f, 0f));

            // Log bench.
            CreatePrimitive(parent: camp, name: "LogBench", primitiveType: PrimitiveType.Cylinder, localPosition: new Vector3(1.6f, 0.09f, 1.1f), localScale: new Vector3(0.18f, 0.9f, 0.18f), localRotation: Quaternion.Euler(0f, 0f, 90f), material: materials["Wood"], keepCollider: true);

            // Campfire: ring of small stones and an ember.
            Vector3 fireCenter = new Vector3(-0.2f, 0f, 1.3f);
            for (int i = 0; i < 5; i++)
            {
                float angle = (i * 72f) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * 0.42f, 0.07f, Mathf.Sin(angle) * 0.42f);
                CreatePrimitive(camp, "FireStone_" + (i + 1), PrimitiveType.Sphere, fireCenter + offset, new Vector3(0.16f, 0.12f, 0.16f), Quaternion.identity, materials["Stone"], false);
            }

            CreateBox(camp, "FireEmber", fireCenter + new Vector3(0f, 0.02f, 0f), new Vector3(0.3f, 0.06f, 0.3f), materials["Ember"], false, Quaternion.Euler(0f, 30f, 0f));
        }

        private static void BuildTreesAndRocks(Transform parent, Dictionary<string, Material> materials)
        {
            var decor = new GameObject("Decor").transform;
            decor.SetParent(parent, false);

            // South bank trees.
            BuildTree(decor, "Tree_S1", new Vector3(-11.2f, 0f, -4.9f), 1f, materials);
            BuildTree(decor, "Tree_S2", new Vector3(-4.6f, 0f, -5.1f), 1.15f, materials);
            BuildTree(decor, "Tree_S3", new Vector3(15.9f, 0f, -4.8f), 1.05f, materials);
            BuildTree(decor, "Tree_S4", new Vector3(16.3f, 0f, 0.6f), 0.95f, materials);

            // North bank trees stand on top of the bank wall.
            BuildTree(decor, "Tree_N1", new Vector3(-9.5f, NorthBankTopY, 12.2f), 1.1f, materials);
            BuildTree(decor, "Tree_N2", new Vector3(-2.5f, NorthBankTopY, 12.3f), 1.25f, materials);
            BuildTree(decor, "Tree_N3", new Vector3(5.2f, NorthBankTopY, 12.2f), 1.05f, materials);
            BuildTree(decor, "Tree_N4", new Vector3(12.4f, NorthBankTopY, 12.3f), 1.15f, materials);

            // Rocks along the shore.
            CreatePrimitive(decor, "Rock_1", PrimitiveType.Sphere, new Vector3(-10.6f, 0.12f, 1.5f), new Vector3(0.85f, 0.5f, 0.7f), Quaternion.Euler(0f, 25f, 0f), materials["Stone"], true);
            CreatePrimitive(decor, "Rock_2", PrimitiveType.Sphere, new Vector3(-3.5f, 0.1f, 1.0f), new Vector3(0.6f, 0.36f, 0.5f), Quaternion.Euler(0f, -15f, 0f), materials["Stone"], true);
            CreatePrimitive(decor, "Rock_3", PrimitiveType.Sphere, new Vector3(14.1f, 0.11f, 1.7f), new Vector3(0.75f, 0.42f, 0.62f), Quaternion.Euler(0f, 40f, 0f), materials["Stone"], true);
            CreatePrimitive(decor, "Rock_4", PrimitiveType.Sphere, new Vector3(-4.4f, 0.09f, -2.6f), new Vector3(0.55f, 0.32f, 0.5f), Quaternion.Euler(0f, 70f, 0f), materials["Stone"], true);
        }

        private static void BuildTree(Transform parent, string name, Vector3 basePosition, float scale, Dictionary<string, Material> materials)
        {
            var tree = new GameObject(name).transform;
            tree.SetParent(parent, false);
            tree.localPosition = basePosition;
            CreatePrimitive(tree, "Trunk", PrimitiveType.Cylinder, new Vector3(0f, 0.85f * scale, 0f), new Vector3(0.24f * scale, 0.85f * scale, 0.24f * scale), Quaternion.identity, materials["Wood"], true);
            CreatePrimitive(tree, "Crown", PrimitiveType.Sphere, new Vector3(0f, 2.35f * scale, 0f), new Vector3(1.75f * scale, 1.5f * scale, 1.75f * scale), Quaternion.identity, materials["Foliage"], false);
        }

        private static DepositView BuildDeposit(Transform parent, string name, Vector3 worldPosition, int seed, int columns, int rows, Material cellMaterial)
        {
            var depositObject = new GameObject(name);
            depositObject.transform.SetParent(parent, false);
            depositObject.transform.position = worldPosition;

            BoxCollider boxCollider = depositObject.AddComponent<BoxCollider>();
            const float colliderHeight = 0.36f;
            boxCollider.center = new Vector3(0f, colliderHeight * 0.5f, 0f);
            boxCollider.size = new Vector3(columns * CellSize, colliderHeight, rows * CellSize);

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
                    GameObject cell = CreateBox(depositObject.transform, "Cell_" + row + "_" + column, localPosition, new Vector3(CellSize - 0.07f, height, CellSize - 0.07f), cellMaterial, false);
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

            // Installed trough root.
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

        private static NuggetView BuildNugget(Transform parent, string name, Vector3 worldPosition, long goldDg, Material material)
        {
            float scale = 0.2f + (goldDg * 0.0014f);
            GameObject nuggetObject = CreatePrimitive(parent, name, PrimitiveType.Sphere, worldPosition, new Vector3(scale, scale * 0.72f, scale), Quaternion.Euler(0f, goldDg * 1.7f, 0f), material, true);
            NuggetView view = nuggetObject.AddComponent<NuggetView>();
            view.Configure(goldDg);
            return view;
        }

        private static Camera BuildPlayer(BalanceConfig balance, WaterZone waterZone, out FirstPersonWalker walker, out PlayerTools playerTools)
        {
            var playerObject = new GameObject("Player");
            // Ignore Raycast layer: interaction rays must never hit the player's own CharacterController.
            playerObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            playerObject.transform.position = new Vector3(-7f, 0.02f, -1f);
            playerObject.transform.rotation = Quaternion.Euler(0f, 51f, 0f);

            playerObject.AddComponent<CharacterController>();

            var cameraObject = new GameObject("PlayerCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(playerObject.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, balance.EyeHeight, 0f);
            Camera cameraComponent = cameraObject.AddComponent<Camera>();
            cameraComponent.clearFlags = CameraClearFlags.SolidColor;
            cameraComponent.backgroundColor = new Color(0.615f, 0.698f, 0.749f, 1f);
            cameraComponent.fieldOfView = balance.FieldOfView;
            cameraComponent.nearClipPlane = 0.05f;
            cameraComponent.farClipPlane = 120f;
            cameraObject.AddComponent<AudioListener>();
            AddUrpCameraData(cameraObject);

            walker = playerObject.AddComponent<FirstPersonWalker>();
            walker.Configure(balance, cameraObject.transform, waterZone);
            playerTools = playerObject.AddComponent<PlayerTools>();

            return cameraComponent;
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
