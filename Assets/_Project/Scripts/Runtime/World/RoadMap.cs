using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// The country road that continues south past the hillock behind the yard (feedback 17.12.2026: «машина уезжает
    /// за холм — хочется продолжения дороги, а не просто деревьев»). The road leaves the end of the yard dirt road
    /// behind the hillock, swings west around the lake and winds away between the hills toward the southern mountains.
    /// Shared by BackdropView (terrain corridor, road ribbon, roadside posts, tree exclusion) and YardView (finale
    /// convoy drives down this road into the distance).
    /// </summary>
    public static class RoadMap
    {
        public const int SamplesPerSegment = 8;

        // Control points in world XZ: start just past the end of YardRoad (z = -54.5) behind the hillock.
        private static readonly Vector2[] Control =
        {
            new Vector2(0.2f, -53.2f),
            new Vector2(0.5f, -60.0f),
            new Vector2(-1.6f, -67.8f),
            new Vector2(-5.8f, -76.0f),
            new Vector2(-11.2f, -84.6f),
            new Vector2(-16.4f, -93.8f),
            new Vector2(-19.6f, -104.0f),
            new Vector2(-18.2f, -115.2f),
            new Vector2(-11.6f, -125.8f),
            new Vector2(-0.8f, -134.8f),
            new Vector2(11.8f, -141.6f),
            new Vector2(25.5f, -147.6f)
        };

        private static Vector2[] _samples;
        private static float[] _heights;

        public static Vector2[] Samples
        {
            get
            {
                if (_samples == null)
                {
                    _samples = BuildSamples();
                }

                return _samples;
            }
        }

        public static int SampleCount => Samples.Length;

        public static Vector2[] BuildSamples()
        {
            int segments = Control.Length - 1;
            var result = new Vector2[(segments * SamplesPerSegment) + 1];
            int index = 0;
            for (int s = 0; s < segments; s++)
            {
                Vector2 p0 = Control[Mathf.Max(0, s - 1)];
                Vector2 p1 = Control[s];
                Vector2 p2 = Control[s + 1];
                Vector2 p3 = Control[Mathf.Min(Control.Length - 1, s + 2)];
                for (int k = 0; k < SamplesPerSegment; k++)
                {
                    result[index++] = CatmullRom(p0, p1, p2, p3, k / (float)SamplesPerSegment);
                }
            }

            result[index] = Control[Control.Length - 1];
            return result;
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + ((-p0 + p2) * t) + ((2f * p0 - 5f * p1 + 4f * p2 - p3) * t2) + ((-p0 + 3f * p1 - 3f * p2 + p3) * t3));
        }

        /// <summary>Road surface heights along the samples (computed by BackdropView from its terrain; 0 before that).</summary>
        public static void SetHeights(float[] heights)
        {
            _heights = heights;
        }

        public static float HeightAt(int index)
        {
            if (_heights != null && index >= 0 && index < _heights.Length)
            {
                return _heights[index];
            }

            return 0f;
        }

        /// <summary>Distance from a world XZ point to the nearest road sample.</summary>
        public static float Distance(float x, float z)
        {
            Vector2[] samples = Samples;
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 0; i < samples.Length; i++)
            {
                float d = (samples[i].x - p.x) * (samples[i].x - p.x) + (samples[i].y - p.y) * (samples[i].y - p.y);
                if (d < best) best = d;
            }

            return Mathf.Sqrt(best);
        }

        /// <summary>Nearest road sample to a world XZ point.</summary>
        public static int Nearest(float x, float z, out float distance)
        {
            Vector2[] samples = Samples;
            int bestIndex = 0;
            float best = float.MaxValue;
            for (int i = 0; i < samples.Length; i++)
            {
                float d = (samples[i].x - x) * (samples[i].x - x) + (samples[i].y - z) * (samples[i].y - z);
                if (d < best)
                {
                    best = d;
                    bestIndex = i;
                }
            }

            distance = Mathf.Sqrt(best);
            return bestIndex;
        }

        /// <summary>Road half-width: broad at the junction with the yard road, narrowing to a country lane.</summary>
        public static float HalfWidthAt(float s01)
        {
            return Mathf.Lerp(9.0f, 4.2f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s01 / 0.16f)));
        }

        /// <summary>Half-width for sample index i.</summary>
        public static float HalfWidthAtSample(int index)
        {
            int count = Mathf.Max(2, SampleCount);
            return HalfWidthAt(index / (float)(count - 1));
        }

        /// <summary>
        /// Builds a world-space path for the finale convoy: yard departure points followed by the continuation road
        /// (with its surface heights) up to sample <paramref name="lastSample"/>.
        /// </summary>
        public static Vector3[] BuildConvoyPath(Vector3[] prefix, int lastSample)
        {
            Vector2[] samples = Samples;
            int end = Mathf.Clamp(lastSample < 0 ? samples.Length - 1 : lastSample, 2, samples.Length - 1);
            const int firstRoadSample = 4;
            int roadCount = Mathf.Max(0, end - firstRoadSample + 1);
            var path = new Vector3[prefix.Length + roadCount];
            for (int i = 0; i < prefix.Length; i++)
            {
                path[i] = prefix[i];
            }

            for (int i = 0; i < roadCount; i++)
            {
                int sample = firstRoadSample + i;
                Vector2 p = samples[sample];
                path[prefix.Length + i] = new Vector3(p.x, HeightAt(sample) + 0.03f, p.y);
            }

            return path;
        }
    }
}
