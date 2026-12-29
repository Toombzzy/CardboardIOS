using System.IO;
using System.Reflection;
using CardboardXR.Demos;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class DemoSceneTests
    {
        // An app whose scene has lost its script opens as nothing at all, as Crunchyroll once did.
        [Test]
        public void EveryAppsSceneHasItsScripts()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<DemoCatalog>("Assets/_Project/Demos/DemoCatalog.asset");
            foreach (var entry in catalog.Demos)
            {
                // One that isn't there yet is made by the build.
                if (!File.Exists(entry.ScenePath))
                    continue;
                var scene = File.ReadAllText(entry.ScenePath);
                Assert.IsFalse(scene.Contains("m_Script: {fileID: 0}"), $"{entry.Id} has a component without its script");
                var hasDemo = false;
                foreach (System.Text.RegularExpressions.Match match in
                         System.Text.RegularExpressions.Regex.Matches(scene, @"m_Script: \{fileID: 11500000, guid: ([0-9a-f]+)"))
                {
                    var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(match.Groups[1].Value));
                    Assert.IsNotNull(script, $"{entry.Id} has a script that isn't in the project");
                    hasDemo |= typeof(Demo).IsAssignableFrom(script.GetClass());
                }
                Assert.IsTrue(hasDemo, $"{entry.Id} has no Demo");
            }
        }

        // Unity keeps which script a component is under this name, and setting the field would set that.
        [Test]
        public void NoComponentHasAFieldOfUnitysOwn()
        {
            foreach (var type in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            {
                if (type.Namespace?.StartsWith("CardboardXR") == true)
                    Assert.IsNull(type.GetField("m_Script", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly), type.Name);
            }
        }
    }
}
