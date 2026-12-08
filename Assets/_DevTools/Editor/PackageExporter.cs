using System.IO;
using UnityEditor;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.DevTools
{
    /// <summary>
    /// Development-only: exports Assets/CaracolasGames/AfterimageFX as a .unitypackage to test the import in a
    /// clean project. This is NOT the Asset Store upload: that is done with the official Asset Store
    /// Publishing Tools by the publisher.
    /// </summary>
    public static class PackageExporter
    {
        public const string PackageRoot = "Assets/CaracolasGames/AfterimageFX";
        public const string OutputPath = "Builds/AfterimageFX_1.0.0_test.unitypackage";

        [MenuItem("Tools/Afterimage FX Dev/Export Test .unitypackage")]
        public static void Export()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            // No IncludeDependencies: the package must not drag project settings or other folders with it.
            AssetDatabase.ExportPackage(PackageRoot, OutputPath, ExportPackageOptions.Recurse);
            Debug.Log($"[Afterimage FX Dev] Exported {PackageRoot} -> {Path.GetFullPath(OutputPath)}");
        }
    }
}
