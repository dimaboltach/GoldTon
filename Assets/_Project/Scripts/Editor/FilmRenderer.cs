using System;
using System.IO;
using GoldTon.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GoldTon.Editor
{
    /// <summary>
    /// Offline renderer for the two «Сердце горы» films (feedback 17.12.2026: real films, not a single live take).
    /// Opens the built scene, shows the village film set (dry and happy with water + God) and renders multi-shot
    /// PNG sequences from several camera angles into Artifacts/films/frames. A companion Python step (see
    /// Artifacts/films/README or the build notes) overlays captions/letterbox and encodes IntroFilm.mp4 / FinaleFilm.mp4
    /// with ffmpeg into Assets/StreamingAssets/Films, where FilmPlayer plays them in game.
    /// Batch: unity.exe run G:\GoldTon -- -executeMethod GoldTon.Editor.FilmRenderer.RenderFrames
    /// </summary>
    public static class FilmRenderer
    {
        private const string ScenePath = "Assets/_Project/Scenes/Act01_Verkhovye.unity";
        private const int Width = 1280;
        private const int Height = 720;
        private const int Fps = 30;

        private static Transform _village;
        private static Transform _water;
        private static Transform _god;
        private static Transform[] _villagers = Array.Empty<Transform>();
        private static Vector3[] _villagerBasePositions = Array.Empty<Vector3>();
        private static Vector3 _waterFullPosition;
        private static Vector3 _waterFullScale;
        private static Vector3 _godBasePosition;

        [MenuItem("GoldTon/Render Films (PNG frames)")]
        public static void RenderFrames()
        {
            try
            {
                RenderFramesInternal();
                Debug.Log("[FilmRenderer] Film frames rendered.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[FilmRenderer] Failed: " + exception);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void RenderFramesInternal()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            VillageView view = UnityEngine.Object.FindAnyObjectByType<VillageView>();
            if (view == null)
            {
                throw new InvalidOperationException("VillageView not found in the scene.");
            }

            _village = view.transform;
            Transform stage = FindDeep(_village, "Stage");
            if (stage == null)
            {
                throw new InvalidOperationException("Village/Stage not found.");
            }

            stage.gameObject.SetActive(true);
            _water = FindDeep(stage, "Water");
            _god = FindDeep(stage, "God");
            var villagers = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < 8; i++)
            {
                Transform villager = FindDeep(stage, "Villager_" + i);
                if (villager != null)
                {
                    villagers.Add(villager);
                }
            }

            _villagers = villagers.ToArray();
            _villagerBasePositions = new Vector3[_villagers.Length];
            for (int i = 0; i < _villagers.Length; i++)
            {
                _villagerBasePositions[i] = _villagers[i].localPosition;
            }

            if (_water == null || _god == null)
            {
                throw new InvalidOperationException("Water or God not found in the village stage.");
            }

            _waterFullPosition = _water.localPosition;
            _waterFullScale = _water.localScale;
            _godBasePosition = _god.localPosition;

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string framesDir = Path.Combine(Path.Combine(Path.Combine(projectRoot, "Artifacts"), "films"), "frames");
            Directory.CreateDirectory(framesDir);

            var cameraObject = new GameObject("FilmRenderCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = new Color(0.615f, 0.698f, 0.749f, 1f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 320f;
            camera.allowHDR = false;
            camera.allowMSAA = true;

            RenderTexture rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                useMipMap = false,
                name = "FilmRenderTarget"
            };
            rt.Create();
            camera.targetTexture = rt;
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            RenderIntro(camera, rt, texture, framesDir);
            RenderFinale(camera, rt, texture, framesDir);

            camera.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(cameraObject);
        }

        // ------------------------------------------------------------------ Intro film (8.5 s)

        private static void RenderIntro(Camera camera, RenderTexture rt, Texture2D texture, string framesDir)
        {
            const float duration = 8.5f;
            int total = Mathf.RoundToInt(duration * Fps);
            SetWater(0f);
            SetGod(false, 0f, 0f);
            for (int frame = 0; frame < total; frame++)
            {
                float t = frame / (float)Fps;
                float u;
                Vector3 from;
                Vector3 to;
                Vector3 lookFrom;
                Vector3 lookTo;
                float fov;
                if (t < 3.0f)
                {
                    // Shot 1: wide establishing shot of the dry village, slow push-in down the path.
                    u = Smooth(t / 3.0f);
                    from = new Vector3(1.0f, 3.0f, 15.8f);
                    to = new Vector3(0.4f, 2.7f, 12.4f);
                    lookFrom = new Vector3(0f, 1.7f, -0.8f);
                    lookTo = new Vector3(0f, 2.0f, -1.2f);
                    fov = 44f;
                    SetWater(0f);
                    SetGod(false, 0f, 0f);
                }
                else if (t < 5.5f)
                {
                    // Shot 2: eye-level close shot of the dry well and the waiting villagers.
                    u = Smooth((t - 3.0f) / 2.5f);
                    from = new Vector3(0.9f, 1.78f, 8.6f);
                    to = new Vector3(0.5f, 1.70f, 7.0f);
                    lookFrom = new Vector3(0.35f, 1.50f, 1.4f);
                    lookTo = new Vector3(0.15f, 1.45f, 0.9f);
                    fov = 38f;
                }
                else
                {
                    // Shot 3: close-up of a villager's face (eyes, brows, mouth) — the people are real characters.
                    u = Smooth((t - 5.5f) / 3.0f);
                    Vector3 villager = new Vector3(2.5f, 0f, -2.4f);
                    Vector3 dir = new Vector3(-2.5f, 0f, 2.4f).normalized;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    Vector3 eye = villager + (dir * 0.24f) + new Vector3(0f, 1.67f, 0f);
                    from = eye + (dir * 1.28f) + (side * 0.10f);
                    to = eye + (dir * 1.02f) + (side * 0.05f);
                    lookFrom = eye + new Vector3(0f, 0.04f, 0f);
                    lookTo = eye + new Vector3(0f, 0.04f, 0f);
                    fov = 30f;
                }

                AnimateVillagers(t, false);
                PlaceCamera(camera, from, to, lookFrom, lookTo, u, fov);
                Capture(camera, rt, texture, Path.Combine(framesDir, $"intro_{frame:00000}.png"));
            }
        }

        // ------------------------------------------------------------------ Finale film (10.5 s)

        private static void RenderFinale(Camera camera, RenderTexture rt, Texture2D texture, string framesDir)
        {
            const float duration = 10.5f;
            int total = Mathf.RoundToInt(duration * Fps);
            for (int frame = 0; frame < total; frame++)
            {
                float t = frame / (float)Fps;
                float u;
                Vector3 from;
                Vector3 to;
                Vector3 lookFrom;
                Vector3 lookTo;
                float fov;
                if (t < 3.2f)
                {
                    // Shot 1: the three trucks have left; cut to the village — the well starts to fill.
                    u = Smooth(t / 3.2f);
                    from = new Vector3(0.8f, 4.4f, 18.0f);
                    to = new Vector3(0.4f, 4.0f, 15.6f);
                    lookFrom = new Vector3(0f, 5.6f, -3.0f);
                    lookTo = new Vector3(0f, 5.8f, -3.0f);
                    fov = 62f;
                    float level = Mathf.Clamp01(t / 2.6f);
                    SetWater(level);
                    SetGod(false, 0f, 0f);
                    AnimateVillagers(t, level > 0.35f);
                }
                else if (t < 6.2f)
                {
                    // Shot 2: medium shot of the full well and the joyful, hopping villagers.
                    u = Smooth((t - 3.2f) / 3.0f);
                    from = new Vector3(0.9f, 2.15f, 9.8f);
                    to = new Vector3(0.5f, 2.0f, 8.0f);
                    lookFrom = new Vector3(0.2f, 1.50f, 0.3f);
                    lookTo = new Vector3(0.1f, 1.45f, 0.1f);
                    fov = 42f;
                    SetWater(1f);
                    SetGod(false, 0f, 0f);
                    AnimateVillagers(t, true);
                }
                else
                {
                    // Shot 3: hero shot of the restored village with water and God above the roofs.
                    u = Smooth((t - 6.2f) / 4.3f);
                    from = new Vector3(0.5f, 4.2f, 17.0f);
                    to = new Vector3(0.3f, 3.8f, 15.0f);
                    lookFrom = new Vector3(0f, 6.6f, -3.4f);
                    lookTo = new Vector3(0f, 6.9f, -3.3f);
                    fov = 66f;
                    SetWater(1f);
                    SetGod(true, t, 0.45f);
                    AnimateVillagers(t, true);
                }

                PlaceCamera(camera, from, to, lookFrom, lookTo, u, fov);
                Capture(camera, rt, texture, Path.Combine(framesDir, $"finale_{frame:00000}.png"));
            }
        }

        // ------------------------------------------------------------------ Helpers

        private static void PlaceCamera(Camera camera, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float u, float fov)
        {
            Vector3 worldPosition = _village.TransformPoint(Vector3.Lerp(from, to, u));
            Vector3 worldLook = _village.TransformPoint(Vector3.Lerp(lookFrom, lookTo, u));
            camera.transform.position = worldPosition;
            camera.transform.rotation = Quaternion.LookRotation(worldLook - worldPosition, Vector3.up);
            camera.fieldOfView = fov;
        }

        private static void Capture(Camera camera, RenderTexture rt, Texture2D texture, string path)
        {
            camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            texture.Apply(false);
            RenderTexture.active = null;
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }

        private static void SetWater(float level)
        {
            if (_water == null)
            {
                return;
            }

            bool visible = level > 0.02f;
            _water.gameObject.SetActive(visible);
            if (!visible)
            {
                return;
            }

            _water.localPosition = _waterFullPosition + new Vector3(0f, -(1f - level), 0f);
            _water.localScale = new Vector3(_waterFullScale.x, _waterFullScale.y, _waterFullScale.z * Mathf.Lerp(0.55f, 1f, level));
        }

        private static void SetGod(bool visible, float time, float amplitude)
        {
            if (_god == null)
            {
                return;
            }

            if (_god.gameObject.activeSelf != visible)
            {
                _god.gameObject.SetActive(visible);
            }

            if (visible)
            {
                float bob = Mathf.Sin(time * 1.1f) * amplitude;
                _god.localPosition = _godBasePosition + new Vector3(0f, bob, 00f);
                _god.localRotation = Quaternion.Euler(0f, time * 6f, 0f);
            }
        }

        private static void AnimateVillagers(float time, bool happy)
        {
            for (int i = 0; i < _villagers.Length; i++)
            {
                Transform villager = _villagers[i];
                if (villager == null)
                {
                    continue;
                }

                float phase = i * 1.7f;
                float hop = happy ? Mathf.Abs(Mathf.Sin((time * 4.2f) + phase)) * 0.16f : 0f;
                float sway = Mathf.Sin((time * (happy ? 2.2f : 0.9f)) + phase) * (happy ? 0.07f : 0.025f);
                Vector3 basePos = _villagerBasePositions[i];
                villager.localPosition = new Vector3(basePos.x, basePos.y + hop, basePos.z);
                villager.localRotation = Quaternion.Euler(0f, sway * 90f, 0f);
            }
        }

        private static float Smooth(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - (2f * u));
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
