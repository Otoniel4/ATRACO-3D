using Alarma.Core.Sensing;
using NUnit.Framework;
using UnityEngine;

namespace Alarma.Core.Tests
{
    // La granada de humo tapa la vista de quien mira a través de la nube, y solo de ellos.
    public sealed class SmokeScreensTests
    {
        [TearDown] public void TearDown() => SmokeScreens.Clear();

        [Test]
        public void ACloudBlocksOnlyTheLinesThatCrossIt()
        {
            SmokeScreens.Add(new Vector3(0f, 1f, 5f), 2f, 10f);
            Assert.IsTrue(SmokeScreens.Blocks(new Vector3(0f, 1f, 0f), new Vector3(0f, 1f, 10f)), "La mirada cruza la nube.");
            Assert.IsFalse(SmokeScreens.Blocks(new Vector3(6f, 1f, 0f), new Vector3(6f, 1f, 10f)), "Pasa a 6 m de la nube.");
            Assert.IsTrue(SmokeScreens.Blocks(new Vector3(0f, 1f, 5f), new Vector3(20f, 1f, 5f)), "Quien está dentro tampoco ve.");
        }
    }
}
