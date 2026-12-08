using Alarma.UI.MainMenu;
using NUnit.Framework;
using UnityEngine;

namespace Alarma.UI.Tests
{
    public sealed class MainMenuTests
    {
        [Test]
        public void JoinCodeIsCleanedAndChecked()
        {
            Assert.IsTrue(JoinCode.TryNormalize("  ab3k9z ", out var code));
            Assert.AreEqual("AB3K9Z", code);
            Assert.IsFalse(JoinCode.TryNormalize("AB3K9", out _));
            Assert.IsFalse(JoinCode.TryNormalize("AB-K9Z", out _));
            Assert.IsFalse(JoinCode.TryNormalize(null, out _));
        }

        [Test]
        public void TimelineCyclesShotsWithFades()
        {
            var start = FlyoverTimeline.Sample(0f, 3, 10f, 1f);
            Assert.AreEqual(0, start.Shot);
            Assert.AreEqual(1f, start.Black, 1e-4f);
            var middle = FlyoverTimeline.Sample(15f, 3, 10f, 1f);
            Assert.AreEqual(1, middle.Shot);
            Assert.AreEqual(.5f, middle.Progress, 1e-4f);
            Assert.AreEqual(0f, middle.Black, 1e-4f);
            Assert.AreEqual(0, FlyoverTimeline.Sample(31f, 3, 10f, 1f).Shot);
            Assert.AreEqual(.5f, FlyoverTimeline.Sample(9.5f, 3, 10f, 1f).Black, 1e-4f);
        }

        [Test]
        public void OrbitLooksAtTheCenter()
        {
            var shot = new FlyoverShot { Center = new Vector3(10f, 0f, 20f), Radius = 30f, Height = 15f, StartAngle = 0f, Sweep = 90f };
            var pose = shot.Pose(0f);
            Assert.That(Vector3.Distance(new Vector3(10f, 15f, 50f), pose.position), Is.LessThan(1e-3f));
            Vector3 toCenter = (shot.Center + Vector3.up * FlyoverShot.LookHeight - pose.position).normalized;
            Assert.That(Vector3.Dot(toCenter, pose.rotation * Vector3.forward), Is.GreaterThan(.999f));
            Assert.That(Vector3.Distance(new Vector3(40f, 15f, 20f), shot.Pose(1f).position), Is.LessThan(1e-3f));
        }
    }
}
