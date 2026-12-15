using System;
using Unity.Profiling;
using UnityEngine;

namespace GoldTon
{
    /// <summary>
    /// Development helper for the style pilot: logs average FPS and render counters (draw calls, set-pass calls,
    /// batches, triangles) a few seconds after launch when the player is started with the -perfProbe argument.
    /// Does nothing in normal runs.
    /// </summary>
    public sealed class PilotPerfProbe : MonoBehaviour
    {
        [SerializeField] private float _warmupSeconds = 4f;
        [SerializeField] private float _sampleSeconds = 4f;

        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _setPassCalls;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _triangles;
        private bool _active;
        private bool _finished;
        private float _startTime;
        private float _elapsed;
        private int _frames;

        private void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-perfProbe") < 0)
            {
                enabled = false;
                return;
            }

            _active = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPassCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _startTime = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            if (!_active || _finished)
            {
                return;
            }

            float sinceStart = Time.realtimeSinceStartup - _startTime;
            if (sinceStart < _warmupSeconds)
            {
                return;
            }

            _elapsed += Time.unscaledDeltaTime;
            _frames++;
            if (_elapsed < _sampleSeconds)
            {
                return;
            }

            _finished = true;
            float fps = _frames / _elapsed;
            Debug.Log($"[PerfProbe] fps={fps:0.0} drawCalls={_drawCalls.LastValue} setPass={_setPassCalls.LastValue} batches={_batches.LastValue} triangles={_triangles.LastValue} screen={Screen.width}x{Screen.height}");
            DisposeRecorders();
        }

        private void OnDestroy()
        {
            DisposeRecorders();
        }

        private void DisposeRecorders()
        {
            if (!_active)
            {
                return;
            }

            _drawCalls.Dispose();
            _setPassCalls.Dispose();
            _batches.Dispose();
            _triangles.Dispose();
            _active = false;
        }
    }
}
