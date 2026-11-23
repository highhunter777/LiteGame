using LiteGame.Battle.World.View.Presentation.Reconcile;
using LiteSim.Determinism;
using System;
using LiteSim;
using LiteGame.Battle.World.View;
using Xunit;

namespace LiteSim.Tests
{
    /// <summary>
    /// 表现变换纯函数验收（《联机战斗演示专项设计》§2.4 C3 / 《M11实施指导》"插值/衰减抽成纯函数 （ViewTransformMath。））。
    /// </summary>
    public sealed class ViewTransformMathTests
    {
        private static SimVector3 V(float x, float y, float z) => new SimVector3(x, y, z);

        // ---- Lerp ----

        [Fact]
        public void Lerp_越界alpha被夹取_不外推()
        {
            var a = V(0f, 0f, 0f);
            var b = V(1f, 0f, 0f);

            Assert.Equal(a, ViewTransformMath.Lerp(a, b, -5f), new SimVector3Comparer());
            Assert.Equal(b, ViewTransformMath.Lerp(a, b, 7f), new SimVector3Comparer());
        }

        // ---- YawLerp / WrapPi ----

        [Fact]
        public void YawLerp_跨正负派走最短弧_不绕远路()
        {
            // 从 170° 到 -170°：最短弧是跨 π（+20°），不是反向绕 340°
            float from = (float)(Math.PI * 170.0 / 180.0);
            float to = (float)(-Math.PI * 170.0 / 180.0);

            float mid = ViewTransformMath.YawLerp(from, to, 0.5f);
            // 中点应落在 ±180° 附近（|mid| ≈ π），而非 0°（绕远路的中点）
            Assert.True(Math.Abs(mid) > 3.0f, $"跨 π 插值中点应贴近 ±π，实得 {mid}");
        }

        // ---- Decay ----

        [Fact]
        public void Decay_帧率无关_两步小帧约等于一步大帧()
        {
            var from = V(0f, 0f, 0f);
            var to = V(10f, 0f, 0f);

            var oneBig = ViewTransformMath.Decay(from, to, 5f, 0.1f);

            var step = ViewTransformMath.Decay(from, to, 5f, 0.05f);
            var twoSmall = ViewTransformMath.Decay(step, to, 5f, 0.05f);

            // 指数衰减的合成性：两次半程 = 一次全程（1-e^-0.25 ≈ 0.2212 两次合成 vs 1-e^-0.5）
            Assert.Equal(oneBig.X, twoSmall.X, 3);
        }

        // ---- ShouldSnap ----

        [Fact]
        public void ShouldSnap_三维距离_含Y轴()
        {
            var from = V(0f, 0f, 0f);
            Assert.True(ViewTransformMath.ShouldSnap(from, V(0f, 5f, 0f), 1f), "Y 轴偏差同样触发硬切（复活/传送）");
        }

        /// <summary>SimVector3 未实现 IEquatable——逐分量比较器（xunit 默认按字段反射亦可，此处显式以便诊断）。</summary>
        private sealed class SimVector3Comparer : System.Collections.Generic.IEqualityComparer<SimVector3>
        {
            public bool Equals(SimVector3 a, SimVector3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;
            public int GetHashCode(SimVector3 v) => v.X.GetHashCode() ^ (v.Y.GetHashCode() << 2) ^ (v.Z.GetHashCode() >> 2);
        }
    }
}
