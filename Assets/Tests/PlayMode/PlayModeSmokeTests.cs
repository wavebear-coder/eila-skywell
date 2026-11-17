using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    public class PlayModeSmokeTests
    {
        [UnityTest]
        public IEnumerator Frame_Advances()
        {
            int start = Time.frameCount;
            yield return null;
            Assert.Greater(Time.frameCount, start);
        }
    }
}
