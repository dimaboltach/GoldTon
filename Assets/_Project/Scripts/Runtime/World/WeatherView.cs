using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoldTon.World
{
    public enum WeatherKind
    {
        Clear = 0,
        Cloudy = 1,
        Rain = 2,
        Storm = 3,
        Snow = 4,
        Hail = 5
    }

    /// <summary>
    /// Living sky (feedback 17.12.2026: «смена дня и ночи + погодные условия: дождь, снег, град, тучи, буря»):
    ///  - a full day/night cycle (one in-game day = 8 real minutes): the sun rises in the east, crosses the southern
    ///    sky and sets in the west; warm dawn/dusk light, a dark blue night with moonlight and headlamp-friendly ambience;
    ///  - six weather states that blend smoothly into each other (Ясно, Облачно, Дождь, Гроза, Снег, Град): cloud
    ///    cover darkens sky/ambient, thickens and greys the fog, tints the backdrop clouds, and drives camera-following
    ///    precipitation particle systems (rain streaks, snow flakes, hail pellets); a thunderstorm adds lightning flashes;
    ///  - `T` cycles the weather manually (PlayerTools calls CycleWeather), otherwise it changes on its own every
    ///    1–2 minutes. QA launch args: `-qaTime <hours>` (0–24) and `-qaWeather <clear|cloudy|rain|storm|snow|hail>`.
    /// </summary>
    public sealed class WeatherView : MonoBehaviour
    {
        // Feedback 17.12.2026: the old 8-minute day ran too fast — now a full day is 24 real minutes (1 game hour = 60 s).
        public const float DayLengthSeconds = 1440f;
        private static readonly string[] WeatherNames = { "Ясно", "Облачно", "Дождь", "Гроза", "Снег", "Град" };

        [SerializeField] private Light _sun;
        [SerializeField] private BackdropView _backdrop;
        [SerializeField] private Material _particleMaterial;
        [SerializeField] private Material[] _snowMaterials = Array.Empty<Material>();
        [SerializeField] private Material _mountainSnowMaterial;

        // Snow cover: while it snows the exposed world palette gradually whitens (full white after ~12 s of snowfall)
        // and melts back after the snow stops. The materials are flat-colour URP/Lit assets wired by the scene builder;
        // their original _BaseColor values are cached in Awake and lerped toward snow white, then restored.
        public const float SnowFillSeconds = 12f;
        public const float SnowMeltSeconds = 24f;
        private static readonly Color SnowTint = new Color(0.93f, 0.95f, 0.98f, 1f);
        private Color[] _snowOriginalColors = Array.Empty<Color>();
        private Color _mountainSnowOriginalColor = Color.white;
        private float _snowCover;
        private float _appliedSnowCover = -1f;
        private bool _weatherSyncedFromHost;
        private bool _sheltered;

        /// <summary>True while the player camera is under a mountain collider (inside a cave): precipitation is suppressed.</summary>
        public bool IsSheltered => _sheltered;
        public bool IsRainParticlesActive => _rainPs != null && _rainPs.gameObject.activeSelf;
        public bool IsSnowParticlesActive => _snowPs != null && _snowPs.gameObject.activeSelf;
        public bool IsHailParticlesActive => _hailPs != null && _hailPs.gameObject.activeSelf;

        /// <summary>True on a connected co-op client: weather, time of day and snow cover follow the host's snapshots.</summary>
        public bool NetworkFollowHost { get; private set; }

        private GameSession _session;
        private Camera _camera;
        private System.Random _rng = new System.Random(9137);
        private Transform _precipRoot;
        private ParticleSystem _rainPs;
        private ParticleSystem _snowPs;
        private ParticleSystem _hailPs;

        private float _timeHours = 10f;
        private WeatherKind _weather = WeatherKind.Clear;
        private float _cloud;
        private float _rain;
        private float _snow;
        private float _hail;
        private float _storm;
        private float _autoTimer = 170f;
        private bool _manualWeather;
        private float _lightningTimer = 4f;
        private float _flash;

        public float TimeHours => _timeHours;

        public bool IsNight => _timeHours < 5.9f || _timeHours > 18.4f;

        public WeatherKind Weather => _weather;

        public string WeatherLabel => WeatherNames[(int)_weather];

        public float Cloudiness => _cloud;

        public float Precipitation => Mathf.Max(_rain, Mathf.Max(_snow, _hail));

        /// <summary>Smoothed weather intensities for audio (rain loop volume / pitch).</summary>
        public float RainIntensity => Mathf.Clamp01(_rain + (_storm * 0.85f));

        public float SnowIntensity => Mathf.Clamp01(_snow);

        public float HailIntensity => Mathf.Clamp01(_hail);

        public float StormIntensity => Mathf.Clamp01(_storm);

        /// <summary>0..1 accumulated snow on the world surfaces (grows while it snows, melts afterwards).</summary>
        public float SnowCover => _snowCover;

        /// <summary>Incremented on every thunderstorm lightning flash; StageAudio plays a thunder clip when it changes.</summary>
        public int LightningCount { get; private set; }

        /// <summary>Clock shown in the HUD: whole hours only (the chip ticks once per game hour, not every minute).</summary>
        public string TimeLabel
        {
            get
            {
                int hh = Mathf.FloorToInt(Mathf.Repeat(_timeHours, 24f));
                return hh.ToString("00") + ":00";
            }
        }

        public void Configure(Light sun, BackdropView backdrop, Material particleMaterial, Material[] snowMaterials = null, Material mountainSnowMaterial = null)
        {
            _sun = sun;
            _backdrop = backdrop;
            _particleMaterial = particleMaterial;
            _snowMaterials = snowMaterials ?? Array.Empty<Material>();
            _mountainSnowMaterial = mountainSnowMaterial;
        }

        private void Awake()
        {
            _session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            _camera = _session != null ? _session.PlayerCamera : null;
            if (_camera == null) _camera = Camera.main;
            ApplyQaArgs();
            SetupParticles();
            SnapWeather();
            CacheSnowColors();
            _appliedSnowCover = -1f;
            ApplySnowVisuals();
            UpdateLighting(0f);
            UpdateParticles(0f);
        }

        private void OnDestroy()
        {
            // Shared material assets are edited in place while it snows; restore their authoring colours when the
            // scene unloads so editor PlayMode tests and a second scene load start from clean values.
            RestoreMaterials(_snowMaterials, _snowOriginalColors);
            if (_mountainSnowMaterial != null)
            {
                _mountainSnowMaterial.SetColor("_BaseColor", _mountainSnowOriginalColor);
                _mountainSnowMaterial.SetColor("_Color", _mountainSnowOriginalColor);
            }
        }

        private static void RestoreMaterials(Material[] materials, Color[] originals)
        {
            if (materials == null || originals == null || originals.Length != materials.Length)
            {
                return;
            }

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null)
                {
                    continue;
                }

                material.SetColor("_BaseColor", originals[i]);
                material.SetColor("_Color", originals[i]);
            }
        }

        private void CacheSnowColors()
        {
            _snowMaterials = _snowMaterials ?? Array.Empty<Material>();
            _snowOriginalColors = CacheColors(_snowMaterials);
            if (_mountainSnowMaterial != null)
            {
                _mountainSnowOriginalColor = _mountainSnowMaterial.HasProperty("_BaseColor")
                    ? _mountainSnowMaterial.GetColor("_BaseColor")
                    : _mountainSnowMaterial.color;
            }
        }

        private static Color[] CacheColors(Material[] materials)
        {
            var colors = new Color[materials.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null)
                {
                    continue;
                }

                colors[i] = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                    : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            }

            return colors;
        }

        private void UpdateSnowCover(float dt)
        {
            if (_session == null)
            {
                _session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            }

            if (_snow > 0.2f)
            {
                _snowCover = Mathf.MoveTowards(_snowCover, 1f, dt * Mathf.Max(0.25f, _snow) / SnowFillSeconds);
            }
            else
            {
                // Rain, storm and hail wash the snow away faster than plain thawing.
                float meltSeconds = (_rain + _storm + _hail) > 0.25f ? SnowMeltSeconds * 0.45f : SnowMeltSeconds;
                _snowCover = Mathf.MoveTowards(_snowCover, 0f, dt / meltSeconds);
            }

            if (Mathf.Abs(_snowCover - _appliedSnowCover) > 0.0004f)
            {
                ApplySnowVisuals();
            }
        }

        private void ApplySnowVisuals()
        {
            _appliedSnowCover = _snowCover;
            float blend = Smooth01(_snowCover) * 36f / 40f; // 0.90: close to snow white while keeping a hint of the hue
            ApplySnowToMaterials(_snowMaterials, _snowOriginalColors, blend);
            // The mountain itself is covered by its outer-surface snow overlay mesh (MountainView/Snow): only faces open
            // to the sky whiten, so cave interiors and tunnel walls stay snow-free even when viewed from outside.
            if (_mountainSnowMaterial != null)
            {
                Color snow = new Color(SnowTint.r, SnowTint.g, SnowTint.b, Smooth01(_snowCover) * 0.94f);
                _mountainSnowMaterial.SetColor("_BaseColor", snow);
                _mountainSnowMaterial.SetColor("_Color", snow);
            }
        }

        private static void ApplySnowToMaterials(Material[] materials, Color[] originals, float blend)
        {
            if (materials == null || originals == null || originals.Length != materials.Length)
            {
                return;
            }

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null)
                {
                    continue;
                }

                Color original = originals[i];
                Color color = Color.Lerp(original, new Color(SnowTint.r, SnowTint.g, SnowTint.b, original.a), blend);
                material.SetColor("_BaseColor", color);
                material.SetColor("_Color", color);
            }
        }

        /// <summary>Directly selects the weather (tests / QA); by default it sticks like a manual T choice.</summary>
        public void SetWeather(WeatherKind kind, bool manual = true)
        {
            _weather = kind;
            _manualWeather = manual;
            _autoTimer = 600f;
            _lightningTimer = 2.2f;
        }

        private void ApplyQaArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-qaTime" && i + 1 < args.Length && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float hour))
                {
                    _timeHours = Mathf.Repeat(hour, 24f);
                }

                if (args[i] == "-qaWeather" && i + 1 < args.Length)
                {
                    string value = args[i + 1].Trim().ToLowerInvariant();
                    if (value == "clear") _weather = WeatherKind.Clear;
                    else if (value == "cloudy") _weather = WeatherKind.Cloudy;
                    else if (value == "rain") _weather = WeatherKind.Rain;
                    else if (value == "storm") _weather = WeatherKind.Storm;
                    else if (value == "snow") _weather = WeatherKind.Snow;
                    else if (value == "hail") _weather = WeatherKind.Hail;
                    _manualWeather = true;
                    _autoTimer = 600f;
                }
            }
        }

        // ------------------------------------------------------------------ Public control

        /// <summary>Enables/disables host-weather following on a co-op client (called by GameSession on network changes).</summary>
        public void SetNetworkFollower(bool follow)
        {
            if (follow == NetworkFollowHost)
            {
                return;
            }

            NetworkFollowHost = follow;
            if (follow)
            {
                _weatherSyncedFromHost = false;
            }
            else
            {
                _autoTimer = 180f;
                _manualWeather = false;
            }
        }

        /// <summary>
        /// Co-op client: applies the host's authoritative weather kind, time of day and snow cover. The first snapshot
        /// after joining snaps the values immediately (no stale local weather), later ones just follow the host.
        /// </summary>
        public void ApplyNetworkWeather(WeatherKind kind, float timeHours, float snowCover)
        {
            if (!NetworkFollowHost)
            {
                return;
            }

            _weather = kind;
            _timeHours = Mathf.Repeat(timeHours, 24f);
            _snowCover = Mathf.Clamp01(snowCover);
            _manualWeather = true;
            _autoTimer = 600f;
            _lightningTimer = Mathf.Min(_lightningTimer, 2.2f);
            if (!_weatherSyncedFromHost)
            {
                _weatherSyncedFromHost = true;
                SnapWeather();
                _appliedSnowCover = -1f;
                ApplySnowVisuals();
                UpdateLighting(0f);
                UpdateParticles(0f);
            }
        }

        /// <summary>Cycles to the next weather kind (Ясно → Облачно → Дождь → Гроза → Снег → Град).</summary>
        public void CycleWeather()
        {
            if (NetworkFollowHost)
            {
                // Co-op client: only the host changes the global weather; T sends a request instead.
                return;
            }

            _weather = (WeatherKind)(((int)_weather + 1) % WeatherNames.Length);
            _manualWeather = true;
            _autoTimer = 180f;
            _lightningTimer = 2.2f;
        }

        private static void Targets(WeatherKind kind, out float cloud, out float rain, out float snow, out float hail, out float storm)
        {
            cloud = 0.04f;
            rain = 0f;
            snow = 0f;
            hail = 0f;
            storm = 0f;
            switch (kind)
            {
                case WeatherKind.Cloudy: cloud = 0.74f; break;
                case WeatherKind.Rain: cloud = 0.90f; rain = 1f; break;
                case WeatherKind.Storm: cloud = 1f; rain = 1f; storm = 1f; break;
                case WeatherKind.Snow: cloud = 0.84f; snow = 1f; break;
                case WeatherKind.Hail: cloud = 0.88f; hail = 1f; break;
            }
        }

        private void SnapWeather()
        {
            Targets(_weather, out _cloud, out _rain, out _snow, out _hail, out _storm);
        }

        private void ChooseNextWeather()
        {
            // Rarer bad weather (feedback 17.12.2026: «чтобы погодные условия были пореже»): mostly clear or cloudy,
            // rain / storm / snow / hail are occasional events.
            WeatherKind previous = _weather;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                double roll = _rng.NextDouble();
                WeatherKind next = roll < 0.46 ? WeatherKind.Clear
                    : roll < 0.76 ? WeatherKind.Cloudy
                    : roll < 0.89 ? WeatherKind.Rain
                    : roll < 0.94 ? WeatherKind.Storm
                    : roll < 0.98 ? WeatherKind.Snow
                    : WeatherKind.Hail;
                if (next != previous)
                {
                    _weather = next;
                    return;
                }
            }

            _weather = WeatherKind.Clear;
        }

        // ------------------------------------------------------------------ Particles

        private void SetupParticles()
        {
            if (_particleMaterial == null)
            {
                return;
            }

            var rootGo = new GameObject("WeatherParticles");
            _precipRoot = rootGo.transform;
            // Rain: bright long blue-white streaks. Hail: short icy pellets. Snow: soft slow white flakes.
            _rainPs = CreateSystem("WeatherRain", _precipRoot, ParticleSystemRenderMode.Stretch, 0.10f, 0.16f, 21f, 28f, 0.56f, 0.66f, 0f,
                new Color(0.78f, 0.87f, 1f, 0.85f), 1500, 28f, 16f, 0f, 0f);
            _hailPs = CreateSystem("WeatherHail", _precipRoot, ParticleSystemRenderMode.Stretch, 0.15f, 0.24f, 20f, 27f, 0.50f, 0.60f, 1.2f,
                new Color(0.93f, 0.97f, 1f, 1f), 520, 30f, 2.2f, 0f, 0f);
            _snowPs = CreateSystem("WeatherSnow", _precipRoot, ParticleSystemRenderMode.Billboard, 0.16f, 0.32f, 1.5f, 2.7f, 5.2f, 6.4f, 0.02f,
                new Color(1f, 1f, 1f, 1f), 900, 30f, 1f, 0f, 0.85f);
        }

        private ParticleSystem CreateSystem(
            string name, Transform parent, ParticleSystemRenderMode mode,
            float sizeMin, float sizeMax, float speedMin, float speedMax, float lifeMin, float lifeMax, float gravity,
            Color color, int maxParticles, float boxSize, float lengthScale, float velocityScale, float horizDrift)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            // A thin horizontal sheet (local XY) emitting along local Z rotated to point straight down.
            shape.scale = new Vector3(boxSize, boxSize, 0.02f);
            shape.position = Vector3.zero;
            shape.rotation = new Vector3(90f, 0f, 0f);

            if (horizDrift > 0f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-horizDrift, horizDrift);
                vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.z = new ParticleSystem.MinMaxCurve(-horizDrift, horizDrift);
            }

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _particleMaterial;
            renderer.renderMode = mode;
            renderer.lengthScale = lengthScale;
            renderer.velocityScale = velocityScale;
            renderer.cameraVelocityScale = 0f;
            go.SetActive(false);
            return ps;
        }

        private void UpdateParticles(float dt)
        {
            if (_precipRoot == null)
            {
                return;
            }

            if (_camera == null)
            {
                _camera = _session != null ? _session.PlayerCamera : null;
                if (_camera == null) _camera = Camera.main;
            }

            if (_camera != null)
            {
                _precipRoot.position = _camera.transform.position + (Vector3.up * 11.5f);
            }

            // Rain / snow / hail must never fall through the mountain into caves: while the camera is under a mountain
            // collider, precipitation emission is fully suppressed (the particle objects are deactivated, so drops do
            // not appear inside the rock or fall through the cave ceiling).
            _sheltered = IsShelteredByMountain();
            float exposure = _sheltered ? 0f : 1f;
            SetEmission(_rainPs, ((_rain * 620f) + (_storm * 700f)) * exposure);
            SetEmission(_snowPs, _snow * 240f * exposure);
            SetEmission(_hailPs, _hail * 420f * exposure);
        }

        private bool IsShelteredByMountain()
        {
            if (_camera == null)
            {
                _camera = _session != null ? _session.PlayerCamera : null;
                if (_camera == null) _camera = Camera.main;
            }

            if (_camera == null)
            {
                return false;
            }

            Vector3 origin = _camera.transform.position + (Vector3.up * 0.12f);
            if (!Physics.Raycast(origin, Vector3.up, out RaycastHit hit, 64f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            return hit.collider != null && hit.collider.GetComponentInParent<MountainView>() != null;
        }

        private static void SetEmission(ParticleSystem ps, float rate)
        {
            if (ps == null)
            {
                return;
            }

            bool on = rate > 0.5f;
            if (ps.gameObject.activeSelf != on)
            {
                ps.gameObject.SetActive(on);
            }

            if (on)
            {
                var emission = ps.emission;
                emission.rateOverTime = rate;
            }
        }

        // ------------------------------------------------------------------ Frame update

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_session == null)
            {
                _session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            }

            _timeHours = Mathf.Repeat(_timeHours + (dt * (24f / DayLengthSeconds)), 24f);

            // Auto weather is rare now: one front lasts 3-7 real minutes; a manual choice (T / QA flag) sticks for 3 min.
            _autoTimer -= dt;
            if (_autoTimer <= 0f)
            {
                if (_manualWeather)
                {
                    _manualWeather = false;
                    _autoTimer = 120f + ((float)_rng.NextDouble() * 180f);
                }
                else
                {
                    ChooseNextWeather();
                    _autoTimer = 180f + ((float)_rng.NextDouble() * 240f);
                }
            }

            Targets(_weather, out float cloud, out float rain, out float snow, out float hail, out float storm);
            float rate = dt * 0.34f;
            _cloud = Mathf.MoveTowards(_cloud, cloud, rate);
            _rain = Mathf.MoveTowards(_rain, rain, rate);
            _snow = Mathf.MoveTowards(_snow, snow, rate);
            _hail = Mathf.MoveTowards(_hail, hail, rate);
            _storm = Mathf.MoveTowards(_storm, storm, rate);

            UpdateSnowCover(dt);
            UpdateLighting(dt);
            UpdateParticles(dt);
        }

        private static float Smooth01(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        private void UpdateLighting(float dt)
        {
            float hour = _timeHours;
            float sunSin = Mathf.Sin((hour - 6f) / 12f * Mathf.PI); // 0 at 06:00, 1 at 12:00, 0 at 18:00
            float day = Smooth01(Mathf.InverseLerp(-0.08f, 0.24f, sunSin));
            float dusk = Mathf.Clamp01(1f - (Mathf.Abs(sunSin) / 0.30f)) * Mathf.Clamp01((sunSin + 0.22f) / 0.22f);
            float night = 1f - day;
            float overcast = Mathf.Clamp01(_cloud);

            float ha = (hour - 12f) / 12f * Mathf.PI;
            Vector3 toSun = new Vector3(-Mathf.Sin(ha), Mathf.Cos(ha) * 0.86f, (-0.42f * Mathf.Cos(ha)) - 0.10f).normalized;
            Vector3 toMoon = new Vector3(-toSun.x, -toSun.y, -toSun.z);

            // Thunderstorm lightning: occasional double flicker flash that brightens sky, fog and ambient for ~0.3 s.
            float flash = 0f;
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt);
                float k = Mathf.Clamp01(_flash / 0.30f);
                flash = Mathf.Sin(k * Mathf.PI) * (0.62f + (0.38f * Mathf.Abs(Mathf.Sin(_flash * 62f))));
            }

            if (_storm > 0.5f && dt > 0f)
            {
                _lightningTimer -= dt;
                if (_lightningTimer <= 0f)
                {
                    _flash = 0.30f;
                    LightningCount++;
                    _lightningTimer = 2.6f + ((float)_rng.NextDouble() * 4.2f);
                }
            }
            else
            {
                _lightningTimer = Mathf.Min(_lightningTimer, 2.2f);
            }

            // Sun by day, moon by night (same directional light).
            if (_sun != null)
            {
                bool useSun = sunSin > -0.02f;
                Vector3 toLight = useSun ? toSun : toMoon;
                if (toLight.sqrMagnitude < 1e-4f) toLight = Vector3.up;
                _sun.transform.rotation = Quaternion.LookRotation(-toLight.normalized, Vector3.up);
                Color sunset = new Color(1f, 0.56f, 0.31f);
                Color noon = new Color(1f, 0.93f, 0.82f);
                Color dayColor = Color.Lerp(sunset, noon, Mathf.Clamp01(sunSin / 0.34f));
                Color moonColor = new Color(0.56f, 0.68f, 0.96f);
                _sun.color = Color.Lerp(moonColor, dayColor, day);
                float dayIntensity = 1.5f * day * (1f - (0.82f * overcast));
                float moonIntensity = 0.34f * (1f - (0.55f * overcast));
                _sun.intensity = Mathf.Lerp(moonIntensity, dayIntensity, day) + (flash * 1.6f);
            }

            // Ambient trilight: bright day → warm dusk → deep blue night; clouds dim it; lightning flashes white-blue.
            float cloudDim = 1f - (0.45f * overcast);
            Color ambSky = Color.Lerp(new Color(0.16f, 0.224f, 0.36f), new Color(0.64f, 0.73f, 0.86f) * cloudDim, day);
            ambSky = Color.Lerp(ambSky, new Color(0.72f, 0.47f, 0.37f) * cloudDim, dusk * 0.45f);
            Color ambEq = Color.Lerp(new Color(0.10f, 0.11f, 0.17f), new Color(0.58f, 0.55f, 0.48f) * cloudDim, day);
            ambEq = Color.Lerp(ambEq, new Color(0.62f, 0.42f, 0.33f) * cloudDim, dusk * 0.40f);
            Color ambGr = Color.Lerp(new Color(0.05f, 0.055f, 0.08f), new Color(0.35f, 0.30f, 0.24f) * cloudDim, day);
            Color flashTint = new Color(0.62f, 0.70f, 0.86f) * flash;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Color skyColor = ambSky + flashTint;
            Color equatorColor = ambEq + (flashTint * 0.8f);
            Color groundColor = ambGr + (flashTint * 0.5f);
            skyColor.a = 1f;
            equatorColor.a = 1f;
            groundColor.a = 1f;
            RenderSettings.ambientSkyColor = skyColor;
            RenderSettings.ambientEquatorColor = equatorColor;
            RenderSettings.ambientGroundColor = groundColor;

            // Procedural skybox tint / exposure / atmosphere.
            Material sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_Exposure"))
            {
                Color nightTint = new Color(0.10f, 0.14f, 0.30f);
                Color dayTint = new Color(0.50f, 0.58f, 0.72f);
                Color duskTint = new Color(0.80f, 0.47f, 0.36f);
                Color grayTint = new Color(0.42f, 0.45f, 0.49f);
                Color tint = Color.Lerp(Color.Lerp(nightTint, dayTint, day), duskTint, dusk * 0.65f);
                Color gray = grayTint * (0.30f + (0.70f * day));
                gray.a = 1f;
                tint = Color.Lerp(tint, gray, overcast * 0.72f);
                tint.a = 1f;
                sky.SetColor("_SkyTint", tint);

                Color groundDay = new Color(0.50f, 0.50f, 0.44f);
                Color groundDusk = new Color(0.50f, 0.36f, 0.28f);
                Color groundTint = Color.Lerp(new Color(0.06f, 0.07f, 0.10f), Color.Lerp(groundDay, groundDusk, dusk), day);
                groundTint = Color.Lerp(groundTint, groundTint * 0.6f, overcast * 0.6f);
                groundTint.a = 1f;
                sky.SetColor("_GroundColor", groundTint);

                float exposure = Mathf.Lerp(0.30f, 1.14f, day) * Mathf.Lerp(1f, 0.55f, overcast) * Mathf.Lerp(1f, 0.82f, dusk * 0.4f);
                sky.SetFloat("_Exposure", exposure + (flash * 1.1f));
                sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(0.70f, 1f, day) + (overcast * 0.55f) + (dusk * 0.30f));
            }

            // Fog: color and density follow the time of day and the weather.
            Color fogDay = new Color(0.78f, 0.82f, 0.80f);
            Color fogNight = new Color(0.07f, 0.10f, 0.18f);
            Color fogDusk = new Color(0.74f, 0.54f, 0.44f);
            Color fogGray = new Color(0.56f, 0.60f, 0.63f);
            Color fog = Color.Lerp(Color.Lerp(fogNight, fogDay, day), fogDusk, dusk * 0.55f);
            Color fogGrayScaled = fogGray * (0.30f + (0.70f * day));
            fogGrayScaled.a = 1f;
            fog = Color.Lerp(fog, fogGrayScaled, Mathf.Clamp01((overcast * 0.72f) + (_snow * 0.2f)));
            fog += new Color(0.55f, 0.62f, 0.78f) * flash;
            fog.a = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            float density = Mathf.Clamp01((overcast * 0.55f) + (_rain * 0.22f) + (_snow * 0.42f) + (_hail * 0.30f) + (_storm * 0.12f));
            RenderSettings.fogStartDistance = Mathf.Lerp(88f, 24f, density);
            RenderSettings.fogEndDistance = Mathf.Lerp(340f, 140f, density) * Mathf.Lerp(1f, 0.80f, night);

            if (_backdrop != null)
            {
                Color cloudColor = Color.Lerp(new Color(0.98f, 0.99f, 1f), new Color(0.46f, 0.50f, 0.56f), overcast);
                cloudColor *= Mathf.Lerp(0.42f, 1f, day);
                cloudColor += new Color(0.5f, 0.55f, 0.7f) * flash;
                cloudColor.a = 1f;
                _backdrop.SetCloudTint(cloudColor);
            }
        }
    }
}
