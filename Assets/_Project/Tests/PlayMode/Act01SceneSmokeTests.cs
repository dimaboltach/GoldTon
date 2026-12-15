using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>
    /// Smoke check for the bootstrap scene: it loads and contains its camera and light.
    /// </summary>
    public sealed class Act01SceneSmokeTests
    {
        [UnityTest]
        public IEnumerator Act01Scene_Loads_WithCameraAndLight()
        {
            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Act01_Verkhovye"));
            Assert.That(Object.FindFirstObjectByType<Camera>(), Is.Not.Null, "Scene must contain a camera.");
            Assert.That(Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length, Is.GreaterThan(0),
                "Scene must contain a light.");
        }
    }
}
