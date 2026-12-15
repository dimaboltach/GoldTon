using System;
using System.Collections.Generic;

namespace GoldTon.UI
{
    public enum HudHintKind
    {
        None,
        Simple,
        Sluice,
        Warning
    }

    public readonly struct HudHintSegment
    {
        private HudHintSegment(string key, string prefix, string text, string separator)
        {
            Key = key;
            Prefix = prefix;
            Text = text;
            SeparatorText = separator;
        }

        public string Key { get; }

        public string Prefix { get; }

        public string Text { get; }

        public string SeparatorText { get; }

        public bool IsSeparator => !string.IsNullOrEmpty(SeparatorText);

        public static HudHintSegment KeyText(string key, string text)
        {
            return new HudHintSegment(key, null, text, null);
        }

        public static HudHintSegment PrefixedKeyText(string prefix, string key, string text)
        {
            return new HudHintSegment(key, prefix, text, null);
        }

        public static HudHintSegment PlainText(string text)
        {
            return new HudHintSegment(null, null, text, null);
        }

        public static HudHintSegment Separator(string text)
        {
            return new HudHintSegment(null, null, null, text);
        }
    }

    public sealed class HudHintRow
    {
        public HudHintRow(params HudHintSegment[] segments)
        {
            Segments = segments ?? Array.Empty<HudHintSegment>();
        }

        public IReadOnlyList<HudHintSegment> Segments { get; }
    }

    /// <summary>
    /// Presentation snapshot of the near-crosshair HUD state. Produced by gameplay code and
    /// pushed to the view only when it changes.
    /// </summary>
    public sealed class HudState
    {
        public static readonly HudState Idle = new HudState();

        private readonly HudHintRow[] _hintRows;

        public HudState(
            bool isHandCursorVisible = false,
            bool isRingVisible = false,
            float ringProgress = 0f,
            bool isWashLabelVisible = false,
            HudHintKind hintKind = HudHintKind.None,
            string hintTitleMain = null,
            string hintTitleRest = null,
            string hintStatus = null,
            float hintProgress = -1f,
            HudHintRow[] hintRows = null)
        {
            IsHandCursorVisible = isHandCursorVisible;
            IsRingVisible = isRingVisible;
            RingProgress = ringProgress;
            IsWashLabelVisible = isWashLabelVisible;
            HintKind = hintKind;
            HintTitleMain = hintTitleMain;
            HintTitleRest = hintTitleRest;
            HintStatus = hintStatus;
            HintProgress = hintProgress;
            _hintRows = hintRows ?? Array.Empty<HudHintRow>();
        }

        public bool IsHandCursorVisible { get; }

        public bool IsRingVisible { get; }

        public float RingProgress { get; }

        public bool IsWashLabelVisible { get; }

        public HudHintKind HintKind { get; }

        public bool HasHint => HintKind != HudHintKind.None;

        public bool IsWarning => HintKind == HudHintKind.Warning;

        public string HintTitleMain { get; }

        public string HintTitleRest { get; }

        public bool HasHintTitle => !string.IsNullOrEmpty(HintTitleMain);

        public string HintStatus { get; }

        public bool HasHintStatus => !string.IsNullOrEmpty(HintStatus);

        public float HintProgress { get; }

        public bool HasHintProgress => HintProgress >= 0f;

        public IReadOnlyList<HudHintRow> HintRows => _hintRows;

        public bool HasHintRows => _hintRows.Length > 0;

        public static bool HasSamePresentation(HudState left, HudState right, float ringTolerance = 0.002f)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left == null || right == null)
            {
                return false;
            }

            if (left.IsHandCursorVisible != right.IsHandCursorVisible
                || left.IsRingVisible != right.IsRingVisible
                || Math.Abs(left.RingProgress - right.RingProgress) > ringTolerance
                || left.IsWashLabelVisible != right.IsWashLabelVisible
                || left.HintKind != right.HintKind
                || left.HintTitleMain != right.HintTitleMain
                || left.HintTitleRest != right.HintTitleRest
                || left.HintStatus != right.HintStatus
                || Math.Abs(left.HintProgress - right.HintProgress) > 0.001f
                || left._hintRows.Length != right._hintRows.Length)
            {
                return false;
            }

            for (int rowIndex = 0; rowIndex < left._hintRows.Length; rowIndex++)
            {
                IReadOnlyList<HudHintSegment> leftSegments = left._hintRows[rowIndex].Segments;
                IReadOnlyList<HudHintSegment> rightSegments = right._hintRows[rowIndex].Segments;
                if (leftSegments.Count != rightSegments.Count)
                {
                    return false;
                }

                for (int segmentIndex = 0; segmentIndex < leftSegments.Count; segmentIndex++)
                {
                    HudHintSegment a = leftSegments[segmentIndex];
                    HudHintSegment b = rightSegments[segmentIndex];
                    if (a.Key != b.Key || a.Prefix != b.Prefix || a.Text != b.Text || a.SeparatorText != b.SeparatorText)
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
