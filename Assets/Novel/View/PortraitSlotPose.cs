#nullable enable
using System;
using UnityEngine;

namespace Novel.View
{
    /// <summary>立ち絵 slot の矩形 (アンカーとオフセット)。レイアウト切替で slot を滑らせるときの始点と終点</summary>
    public readonly struct PortraitSlotPose : IEquatable<PortraitSlotPose>
    {
        public Vector2 AnchorMin { get; }
        public Vector2 AnchorMax { get; }
        public Vector2 OffsetMin { get; }
        public Vector2 OffsetMax { get; }

        public PortraitSlotPose(Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            AnchorMin = anchorMin;
            AnchorMax = anchorMax;
            OffsetMin = offsetMin;
            OffsetMax = offsetMax;
        }

        public static PortraitSlotPose Of(RectTransform rectTransform) =>
            new(rectTransform.anchorMin, rectTransform.anchorMax, rectTransform.offsetMin, rectTransform.offsetMax);

        // アンカーごと補間するので、大きさの違う slot の間でも位置と拡縮が連続する
        public static PortraitSlotPose Lerp(PortraitSlotPose from, PortraitSlotPose to, float t) => new(
            Vector2.LerpUnclamped(from.AnchorMin, to.AnchorMin, t), Vector2.LerpUnclamped(from.AnchorMax, to.AnchorMax, t),
            Vector2.LerpUnclamped(from.OffsetMin, to.OffsetMin, t), Vector2.LerpUnclamped(from.OffsetMax, to.OffsetMax, t));

        public void ApplyTo(RectTransform rectTransform)
        {
            rectTransform.anchorMin = AnchorMin;
            rectTransform.anchorMax = AnchorMax;
            rectTransform.offsetMin = OffsetMin;
            rectTransform.offsetMax = OffsetMax;
        }

        public bool Equals(PortraitSlotPose other) =>
            AnchorMin == other.AnchorMin && AnchorMax == other.AnchorMax && OffsetMin == other.OffsetMin && OffsetMax == other.OffsetMax;

        public override bool Equals(object? obj) => obj is PortraitSlotPose other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(AnchorMin, AnchorMax, OffsetMin, OffsetMax);
    }
}
