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

        [Test]
        public void BorderlandsOutline_MaterialAndRendererFeature_AreConfigured()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/BorderlandsOutline.mat");
            Assert.That(material, Is.Not.Null, "The Borderlands outline material exists.");
            Assert.That(material.shader, Is.Not.Null);
            Assert.That(material.shader.name, Is.EqualTo("GoldTon/BorderlandsOutline"));
            Assert.That(material.GetColor("_OutlineColor").maxColorComponent, Is.LessThan(0.1f), "The outline ink is black.");
            Assert.That(material.GetFloat("_Strength"), Is.GreaterThan(0.5f));

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Settings/PC_Renderer.asset");
            UnityEngine.Object feature = assets.FirstOrDefault(a => a != null && a.name == "BorderlandsOutline");
            Assert.That(feature, Is.Not.Null, "PC_Renderer carries the BorderlandsOutline full-screen feature (v2.31).");
            var so = new SerializedObject(feature);
            Assert.That(so.FindProperty("m_Active").boolValue, Is.True);
            Assert.That(so.FindProperty("passMaterial").objectReferenceValue, Is.EqualTo(material));
            Assert.That(so.FindProperty("requirements").intValue & 3, Is.EqualTo(3), "The outline pass requests depth + normals.");
            Assert.That(so.FindProperty("fetchColorBuffer").boolValue, Is.True);
        }
    }
}
