using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MarkdownUGUI.Packaging
{
    /// <summary>
    /// Exports the MarkdownUGUI library folder (Assets/MarkdownUGUI) as a .unitypackage in Build/.
    /// Run from the menu "MarkdownUGUI/Export UnityPackage" or in batch mode:
    /// Unity.exe -batchmode -nographics -projectPath . -executeMethod MarkdownUGUI.Packaging.PackageExporter.ExportFromCommandLine -quit
    /// </summary>
    public static class PackageExporter
    {
        public const string PackageRoot = "Assets/MarkdownUGUI";
        public const string OutputDirectory = "Build";

        [Serializable]
        private sealed class PackageInfo
        {
            public string version;
        }

        public static string ReadVersion()
        {
            var packageJsonPath = Path.Combine(Application.dataPath, "MarkdownUGUI", "package.json");
            try
            {
                if (File.Exists(packageJsonPath))
                {
                    var info = JsonUtility.FromJson<PackageInfo>(File.ReadAllText(packageJsonPath));
                    if (info != null && !string.IsNullOrEmpty(info.version))
                    {
                        return info.version;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MarkdownUGUI: failed to read package version: " + ex.Message);
            }
            return "0.0.0";
        }

        [MenuItem("MarkdownUGUI/Export UnityPackage")]
        public static void ExportFromMenu()
        {
            ExportUnityPackage();
        }

        public static void ExportFromCommandLine()
        {
            ExportUnityPackage();
        }

        public static void ExportUnityPackage()
        {
            var version = ReadVersion();
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var directory = Path.Combine(projectRoot, OutputDirectory);
            Directory.CreateDirectory(directory);
            var fileName = "MarkdownUGUI-" + version + ".unitypackage";
            var relativePath = OutputDirectory + "/" + fileName;
            var fullPath = Path.Combine(directory, fileName);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }

            AssetDatabase.ExportPackage(PackageRoot, relativePath, ExportPackageOptions.Recurse);
            AssetDatabase.Refresh();
            if (File.Exists(fullPath))
            {
                Debug.Log("MarkdownUGUI unitypackage exported: " + fullPath + " (" + new FileInfo(fullPath).Length + " bytes)");
            }
            else
            {
                throw new Exception("MarkdownUGUI unitypackage export failed: " + fullPath);
            }
        }
    }
}
