using UnityEngine;
using UnityEngine.UIElements;

namespace GoldTon.UI
{
    /// <summary>
    /// Native UI Toolkit progress ring drawn with Painter2D around the crosshair.
    /// </summary>
    public sealed class ProgressRingElement : VisualElement
    {
        private const float RingRadius = 28f;
        private const float RingWidth = 5f;

        private float _progress;

        public ProgressRingElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        public float Progress
        {
            get => _progress;
            set
            {
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Abs(_progress - clamped) < 0.0005f)
                {
                    return;
                }

                _progress = clamped;
                MarkDirtyRepaint();
            }
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            float width = contentRect.width;
            float height = contentRect.height;
            if (width <= 0f || height <= 0f)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            var center = new Vector2(width * 0.5f, height * 0.5f);
            painter.lineWidth = RingWidth;
            painter.lineCap = LineCap.Round;

            painter.strokeColor = new Color(0.953f, 0.914f, 0.827f, 0.28f);
            painter.BeginPath();
            painter.Arc(center, RingRadius, 0f, 360f);
            painter.Stroke();

            if (_progress <= 0f)
            {
                return;
            }

            painter.strokeColor = new Color(0.953f, 0.831f, 0.549f, 1f);
            painter.BeginPath();
            painter.Arc(center, RingRadius, -90f, -90f + (360f * _progress));
            painter.Stroke();
        }
    }
}
