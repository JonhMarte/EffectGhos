using NUnit.Framework;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.Tests
{
    public class AfterimageSpeedMeterTests
    {
        private const float Eps = 1e-3f;

        private static AfterimageSpeedMeter Raw()
        {
            return new AfterimageSpeedMeter { SmoothingTime = 0f, MaxPlausibleSpeed = 100f };
        }

        [Test]
        public void FirstSample_OnlySetsReference()
        {
            AfterimageSpeedMeter m = Raw();
            Assert.IsFalse(m.AddPosition(Vector3.zero, 0.1f));
            Assert.AreEqual(0f, m.Speed);
        }

        [Test]
        public void ConstantMotion_GivesDistanceOverTime()
        {
            AfterimageSpeedMeter m = Raw();
            m.AddPosition(Vector3.zero, 0.1f);
            Assert.IsTrue(m.AddPosition(new Vector3(1f, 0f, 0f), 0.1f));
            Assert.AreEqual(10f, m.Speed, Eps);
        }

        [Test]
        public void ZeroDeltaTime_IsIgnored_AndMotionIsMeasuredLater()
        {
            AfterimageSpeedMeter m = Raw();
            m.AddPosition(Vector3.zero, 0.1f);
            Assert.IsFalse(m.AddPosition(new Vector3(0.5f, 0f, 0f), 0f));
            Assert.IsFalse(m.AddPosition(new Vector3(0.5f, 0f, 0f), -1f));
            Assert.IsFalse(m.AddPosition(new Vector3(0.5f, 0f, 0f), float.NaN));
            Assert.AreEqual(0f, m.Speed);

            Assert.IsTrue(m.AddPosition(new Vector3(1f, 0f, 0f), 0.1f));
            Assert.AreEqual(10f, m.Speed, Eps, "reference kept across ignored frames");
        }

        [Test]
        public void InvalidPosition_IsIgnored()
        {
            AfterimageSpeedMeter m = Raw();
            m.AddPosition(Vector3.zero, 0.1f);
            Assert.IsFalse(m.AddPosition(new Vector3(float.NaN, 0f, 0f), 0.1f));
            Assert.IsTrue(m.AddPosition(new Vector3(1f, 0f, 0f), 0.1f));
            Assert.AreEqual(10f, m.Speed, Eps);
        }

        [Test]
        public void Teleport_IsRejected_AndBecomesNewReference()
        {
            AfterimageSpeedMeter m = Raw();
            m.AddPosition(Vector3.zero, 0.1f);
            m.AddPosition(new Vector3(0.5f, 0f, 0f), 0.1f); // 5 m/s

            Assert.IsFalse(m.AddPosition(new Vector3(500f, 0f, 0f), 0.1f));
            Assert.AreEqual(1, m.RejectedSamples);
            Assert.AreEqual(5f, m.Speed, Eps, "speed unchanged by the teleport");

            Assert.IsTrue(m.AddPosition(new Vector3(500.5f, 0f, 0f), 0.1f));
            Assert.AreEqual(5f, m.Speed, Eps, "measuring continues from the new place");
        }

        [Test]
        public void MaxPlausibleSpeedZero_DisablesTeleportCheck()
        {
            AfterimageSpeedMeter m = Raw();
            m.MaxPlausibleSpeed = 0f;
            m.AddPosition(Vector3.zero, 0.1f);
            Assert.IsTrue(m.AddPosition(new Vector3(500f, 0f, 0f), 0.1f));
            Assert.AreEqual(5000f, m.Speed, 0.1f);
        }

        [Test]
        public void SetReference_AvoidsSpike()
        {
            AfterimageSpeedMeter m = Raw();
            m.AddPosition(Vector3.zero, 0.1f);
            m.SetReference(new Vector3(50f, 0f, 0f));
            m.AddPosition(new Vector3(50f, 0f, 0f), 0.1f);
            Assert.AreEqual(0f, m.Speed, Eps);
        }

        [Test]
        public void IgnoreVertical_DropsY()
        {
            AfterimageSpeedMeter m = Raw();
            m.IgnoreVertical = true;
            m.AddPosition(Vector3.zero, 0.1f);
            m.AddPosition(new Vector3(0f, 3f, 0.4f), 0.1f);
            Assert.AreEqual(4f, m.Speed, Eps);
        }

        [Test]
        public void Smoothing_ReachesAbout63PercentAfterOneTimeConstant_AndConverges()
        {
            var m = new AfterimageSpeedMeter { SmoothingTime = 0.1f };
            m.AddSpeed(10f, 0.1f);
            Assert.AreEqual(10f * (1f - Mathf.Exp(-1f)), m.Speed, Eps);

            for (int i = 0; i < 100; i++)
            {
                m.AddSpeed(10f, 0.016f);
            }

            Assert.AreEqual(10f, m.Speed, 0.01f);
        }

        [Test]
        public void Smoothing_IsFrameRateIndependent()
        {
            var fast = new AfterimageSpeedMeter { SmoothingTime = 0.1f };
            var slow = new AfterimageSpeedMeter { SmoothingTime = 0.1f };
            for (int i = 0; i < 12; i++)
            {
                fast.AddSpeed(10f, 1f / 120f);
            }

            for (int i = 0; i < 3; i++)
            {
                slow.AddSpeed(10f, 1f / 30f);
            }

            Assert.AreEqual(slow.Speed, fast.Speed, 0.01f);
        }

        [Test]
        public void ExternalSpeed_UsesAbsoluteValue_AndIgnoresNaN()
        {
            AfterimageSpeedMeter m = Raw();
            m.AddSpeed(-7f, 0.1f);
            Assert.AreEqual(7f, m.Speed);
            Assert.IsFalse(m.AddSpeed(float.NaN, 0.1f));
            Assert.IsFalse(m.AddSpeed(float.PositiveInfinity, 0.1f));
            Assert.AreEqual(7f, m.Speed);
        }

        [Test]
        public void Reset_ClearsEverything()
        {
            AfterimageSpeedMeter m = Raw();
            m.AddPosition(Vector3.zero, 0.1f);
            m.AddPosition(Vector3.one * 1000f, 0.1f);
            m.AddSpeed(3f, 0.1f);
            m.Reset();
            Assert.AreEqual(0f, m.Speed);
            Assert.AreEqual(0, m.RejectedSamples);
            Assert.IsFalse(m.AddPosition(Vector3.one, 0.1f), "reference forgotten");
        }
    }

    public class AfterimageSpeedGateTests
    {
        private static AfterimageSpeedGate Gate(float start = 6f, float stop = 4f, float minActive = 0.2f)
        {
            return new AfterimageSpeedGate { StartSpeed = start, StopSpeed = stop, MinActiveTime = minActive };
        }

        [Test]
        public void TurnsOnAtStartSpeed()
        {
            AfterimageSpeedGate g = Gate();
            Assert.IsFalse(g.Update(5.9f, 0f));
            Assert.IsFalse(g.IsActive);
            Assert.IsTrue(g.Update(6f, 0.1f));
            Assert.IsTrue(g.IsActive);
        }

        [Test]
        public void StaysOnBetweenStopAndStart()
        {
            AfterimageSpeedGate g = Gate();
            g.Update(7f, 0f);
            Assert.IsFalse(g.Update(5f, 1f));
            Assert.IsTrue(g.IsActive);
        }

        [Test]
        public void TurnsOffBelowStop_OnlyAfterMinActiveTime()
        {
            AfterimageSpeedGate g = Gate(minActive: 0.2f);
            g.Update(7f, 0f);
            Assert.IsFalse(g.Update(1f, 0.1f), "too early");
            Assert.IsTrue(g.IsActive);
            Assert.IsTrue(g.Update(1f, 0.25f));
            Assert.IsFalse(g.IsActive);
        }

        [Test]
        public void OscillationAroundThreshold_DoesNotFlicker()
        {
            AfterimageSpeedGate g = Gate(minActive: 0f);
            int changes = 0;
            for (int i = 0; i < 100; i++)
            {
                float speed = i % 2 == 0 ? 6.1f : 5.9f;
                if (g.Update(speed, i * 0.016f))
                {
                    changes++;
                }
            }

            Assert.AreEqual(1, changes, "turns on once and stays on");
        }

        [Test]
        public void StopAboveStart_IsClampedToStart()
        {
            AfterimageSpeedGate g = Gate(start: 5f, stop: 9f, minActive: 0f);
            Assert.AreEqual(5f, g.StopSpeed);
            g.Update(5f, 0f);
            Assert.IsTrue(g.Update(4.9f, 0.1f));
        }

        [Test]
        public void NegativeAndNaNSettings_AreSanitized()
        {
            var g = new AfterimageSpeedGate { StartSpeed = -3f, StopSpeed = float.NaN };
            Assert.AreEqual(0f, g.StartSpeed);
            Assert.AreEqual(0f, g.StopSpeed);
            Assert.IsFalse(g.Update(float.NaN, 0f));
        }

        [Test]
        public void Reset_TurnsOff()
        {
            AfterimageSpeedGate g = Gate();
            g.Update(10f, 0f);
            g.Reset();
            Assert.IsFalse(g.IsActive);
        }
    }
}
