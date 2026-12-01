#nullable enable
using LitMotion;
using UnityEngine;

namespace Novel.View
{
    /// <summary>立ち絵 slot の矩形を LitMotion で動かす拡張</summary>
    public static class PortraitSlotMotionExtensions
    {
        /// <summary>slot を from の矩形から to の矩形まで滑らせる。stage 切替で残るキャラや slot を移るキャラを、消さずに新しい位置へ動かすのに使う</summary>
        public static MotionHandle SlideSlot(this RectTransform rectTransform, PortraitSlotPose from, PortraitSlotPose to, float duration, Ease ease = Ease.OutCubic)
        {
            from.ApplyTo(rectTransform);
            return LMotion.Create(0f, 1f, duration)
                .WithEase(ease)
                .Bind(rectTransform, (t, target) => PortraitSlotPose.Lerp(from, to, t).ApplyTo(target))
                .AddTo(rectTransform.gameObject);
        }
    }
}
