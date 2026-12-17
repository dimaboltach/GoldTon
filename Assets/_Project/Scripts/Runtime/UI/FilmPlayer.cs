using System;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace GoldTon.UI
{
    /// <summary>
    /// Plays the rendered films (StreamingAssets/Films/IntroFilm.mp4 and FinaleFilm.mp4) on a dedicated near-plane
    /// camera, hiding the gameplay camera while the film runs. In batch mode (automated tests) or when the file is
    /// missing, TryPlay returns false and GameSession falls back to the live in-engine cinematic camera.
    /// </summary>
    public sealed class FilmPlayer : MonoBehaviour
    {
        private VideoPlayer _video;
        private Camera _filmCamera;
        private Camera _gameplayCamera;
        private RenderTexture _renderTexture;
        private bool _subscribed;
        private const int FilmWidth = 1280;
        private const int FilmHeight = 720;

        public bool IsPlaying { get; private set; }

        public Camera FilmCamera => _filmCamera;

        public event Action Finished;

        public static string FilmPath(string fileName)
        {
            return Path.Combine(Path.Combine(Application.streamingAssetsPath, "Films"), fileName);
        }

        public bool HasFilm(string fileName)
        {
            try
            {
                return File.Exists(FilmPath(fileName));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void EnsurePlayer()
        {
            if (_video != null)
            {
                return;
            }

            var cameraObject = new GameObject("FilmCamera");
            cameraObject.transform.SetParent(transform, false);
            _filmCamera = cameraObject.AddComponent<Camera>();
            _filmCamera.depth = 100f;
            _filmCamera.cullingMask = 0;
            _filmCamera.clearFlags = CameraClearFlags.SolidColor;
            _filmCamera.backgroundColor = Color.black;
            _filmCamera.nearClipPlane = 0.01f;
            _filmCamera.farClipPlane = 10f;
            _filmCamera.enabled = false;
            _renderTexture = new RenderTexture(FilmWidth, FilmHeight, 0, RenderTextureFormat.ARGB32)
            {
                name = "FilmVideoTarget",
                useMipMap = false
            };
            _renderTexture.Create();
            _video = cameraObject.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.isLooping = false;
            _video.source = VideoSource.Url;
            // URP does not reliably show VideoRenderMode.CameraNearPlane, so the video renders into a RenderTexture
            // that OnGUI draws full-screen on top of the black film camera (see OnGUI below).
            _video.renderMode = VideoRenderMode.RenderTexture;
            _video.targetTexture = _renderTexture;
            _video.aspectRatio = VideoAspectRatio.Stretch;
            _video.audioOutputMode = VideoAudioOutputMode.None;
            _video.skipOnDrop = true;
            _video.waitForFirstFrame = true;
        }

        private void Subscribe()
        {
            if (_subscribed || _video == null)
            {
                return;
            }

            _video.loopPointReached += OnLoopPointReached;
            _video.errorReceived += OnErrorReceived;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || _video == null)
            {
                return;
            }

            _video.loopPointReached -= OnLoopPointReached;
            _video.errorReceived -= OnErrorReceived;
            _subscribed = false;
        }

        /// <summary>Starts playing a film file on the near-plane film camera. Returns false when unavailable.</summary>
        public bool TryPlay(string fileName, Camera gameplayCamera)
        {
            if (Application.isBatchMode || !HasFilm(fileName))
            {
                return false;
            }

            EnsurePlayer();
            Subscribe();
            _gameplayCamera = gameplayCamera;
            string path = FilmPath(fileName);
            _video.url = path;
            _video.source = VideoSource.Url;
            _video.targetTexture = _renderTexture;
            if (gameplayCamera != null)
            {
                gameplayCamera.enabled = false;
            }

            _filmCamera.enabled = true;
            _video.Play();
            IsPlaying = true;
            return true;
        }

        /// <summary>Stops the film and gives the camera back to the player.</summary>
        public void Stop()
        {
            if (_video != null)
            {
                _video.Stop();
            }

            IsPlaying = false;
            if (_filmCamera != null)
            {
                _filmCamera.enabled = false;
            }

            if (_gameplayCamera != null)
            {
                _gameplayCamera.enabled = true;
            }
        }

        private void OnLoopPointReached(VideoPlayer source)
        {
            FinishFromVideo();
        }

        private void OnErrorReceived(VideoPlayer source, string message)
        {
            Debug.LogWarning("[FilmPlayer] Video error: " + message);
            FinishFromVideo();
        }

        private void FinishFromVideo()
        {
            if (!IsPlaying)
            {
                return;
            }

            IsPlaying = false;
            if (_filmCamera != null)
            {
                _filmCamera.enabled = false;
            }

            if (_gameplayCamera != null)
            {
                _gameplayCamera.enabled = true;
            }

            Finished?.Invoke();
        }

        private void OnGUI()
        {
            if (!IsPlaying || _renderTexture == null)
            {
                return;
            }

            // Film frames go through the video RenderTexture (opaque), covering the cleared black film camera view.
            GUI.depth = 0;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _renderTexture, ScaleMode.StretchToFill, false);
            if (_skipStyle == null)
            {
                _skipStyle = new GUIStyle { alignment = TextAnchor.MiddleRight, fontSize = Mathf.Max(16, Screen.height / 80) };
                _skipStyle.normal.textColor = new Color(0.95f, 0.85f, 0.65f, 0.85f);
            }

            GUI.Label(new Rect(Screen.width - 330f, Screen.height - 58f, 300f, 34f), "ESC — пропустить", _skipStyle);
        }

        private GUIStyle _skipStyle;

        private void OnDestroy()
        {
            Unsubscribe();
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
            }
        }
    }
}
