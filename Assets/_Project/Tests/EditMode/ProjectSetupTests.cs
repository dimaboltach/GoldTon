using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GoldTon.Tests.EditMode
{
    /// <summary>
    /// Guards the project bootstrap: scene in build settings and exactly four game assemblies.
    /// </summary>
    public sealed class ProjectSetupTests
    {
        private const string Act01ScenePath = "Assets/_Project/Scenes/Act01_Verkhovye.unity";

        private static readonly string[] ExpectedAssemblies =
        {
            "Game.Runtime",
            "Game.Editor",
            "Game.Tests.EditMode",
            "Game.Tests.PlayMode"
        };

        [Test]
        public void BuildSettings_ContainsEnabledAct01Scene()
        {
            var scene = EditorBuildSettings.scenes.FirstOrDefault(s => s.path == Act01ScenePath);

            Assert.That(scene, Is.Not.Null, "Act01_Verkhovye must be listed in EditorBuildSettings.");
            Assert.That(scene.enabled, Is.True);
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(Act01ScenePath), Is.Not.Null);
        }

        [Test]
        public void ProjectAssemblies_AreExactlyFour()
        {
            var paths = AssetDatabase.FindAssets("t:AssemblyDefinitionAsset", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath);

            var names = paths
                .Select(p => System.IO.Path.GetFileNameWithoutExtension(p))
                .OrderBy(n => n)
                .ToArray();

            Assert.That(names, Is.EqualTo(ExpectedAssemblies.OrderBy(n => n).ToArray()));
        }

        [Test]
        public void ScriptsOutsideGameAssemblies_AreAbsent()
        {
            var scripts = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".cs"))
                .ToArray();

            var expectedRoots = new[]
            {
                "Assets/_Project/Scripts/Runtime/",
                "Assets/_Project/Scripts/Editor/",
                "Assets/_Project/Tests/EditMode/",
                "Assets/_Project/Tests/PlayMode/"
            };

            var stray = new List<string>(scripts.Where(p => !expectedRoots.Any(r => p.StartsWith(r))));
            Assert.That(stray, Is.Empty, "Scripts outside the four game assemblies would create Assembly-CSharp.");
        }
    }
}
