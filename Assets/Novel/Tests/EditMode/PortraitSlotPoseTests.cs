using Novel.View;
using NUnit.Framework;
using UnityEngine;

namespace Novel.Tests
{
    public sealed class PortraitSlotPoseTests
    {
        [Test]
        public void Lerpは始点と終点のアンカーとオフセットを補間する()
        {
            var from = new PortraitSlotPose(new Vector2(0.2f, 0f), new Vector2(0.8f, 1f), Vector2.zero, Vector2.zero);
            var to = new PortraitSlotPose(new Vector2(0.5f, 0f), new Vector2(0.9f, 1f), new Vector2(10f, 0f), new Vector2(-10f, 0f));

            var middle = PortraitSlotPose.Lerp(from, to, 0.5f);

            Assert.AreEqual(new Vector2(0.35f, 0f), middle.AnchorMin);
            Assert.AreEqual(new Vector2(0.85f, 1f), middle.AnchorMax);
            Assert.AreEqual(new Vector2(5f, 0f), middle.OffsetMin);
            Assert.AreEqual(new Vector2(-5f, 0f), middle.OffsetMax);
            Assert.AreEqual(to, PortraitSlotPose.Lerp(from, to, 1f));
        }

        [Test]
        public void ApplyToとOfで矩形を往復できる()
        {
            var go = new GameObject("slot", typeof(RectTransform));
            try
            {
                var rect = (RectTransform)go.transform;
                var pose = new PortraitSlotPose(new Vector2(0.1f, 0.2f), new Vector2(0.6f, 0.9f), new Vector2(3f, 4f), new Vector2(-5f, -6f));

                pose.ApplyTo(rect);

                Assert.AreEqual(pose, PortraitSlotPose.Of(rect));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
