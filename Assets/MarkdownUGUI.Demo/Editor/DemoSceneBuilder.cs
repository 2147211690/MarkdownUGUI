using System.IO;
using MarkdownUGUI.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MarkdownUGUI.Demo.Editor
{
    /// <summary>Creates the demo scene with a single GameObject carrying MarkdownDemoBootstrap.</summary>
    public static class DemoSceneBuilder
    {
        private const string ScenePath = "Assets/MarkdownUGUI.Demo/Scenes/MarkdownDemo.unity";

        [MenuItem("MarkdownUGUI/Create Demo Scene")]
        public static void CreateDemoScene()
        {
            Directory.CreateDirectory("Assets/MarkdownUGUI.Demo/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("MarkdownDemo");
            go.AddComponent<MarkdownDemoBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("MarkdownUGUI demo scene saved: " + ScenePath);
        }
    }
}
