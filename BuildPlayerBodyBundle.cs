// Put this in your Unity project under Assets/Editor/
// Menu: Tools > Build Player Body Bundle
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class BuildPlayerBodyBundle
{
    // Must match PlayerBodySwapConfig.BundleFileName
    private const string BundleName = "custom_playerbody";

    [MenuItem("Tools/Build Player Body Bundle")]
    public static void Build()
    {
        var sel = Selection.activeObject;
        string assetPath = sel != null ? AssetDatabase.GetAssetPath(sel) : null;
        if (string.IsNullOrEmpty(assetPath) || !assetPath.EndsWith(".prefab"))
        {
            EditorUtility.DisplayDialog("Select a prefab",
                "Select your body prefab in the Project window first.\nIt must be named CustomPlayerBody.", "OK");
            return;
        }

        var importer = AssetImporter.GetAtPath(assetPath);
        if (importer == null)
        {
            EditorUtility.DisplayDialog("Unable to build bundle",
                "Unity could not import the selected prefab.", "OK");
            return;
        }

        importer.assetBundleName = BundleName;

        var projectDirectory = Directory.GetParent(Application.dataPath);
        if (projectDirectory == null)
        {
            EditorUtility.DisplayDialog("Unable to build bundle",
                "Could not determine the Unity project directory.", "OK");
            return;
        }

        string outDir = Path.Combine(projectDirectory.FullName, "BundleOutput");
        Directory.CreateDirectory(outDir);

        var manifest = BuildPipeline.BuildAssetBundles(outDir,
            BuildAssetBundleOptions.None, BuildTarget.StandaloneWindows64);
        if (manifest == null)
        {
            EditorUtility.DisplayDialog("Bundle build failed",
                "Unity did not produce an AssetBundle manifest. Check the Console for build errors.", "OK");
            return;
        }

        Debug.Log("Bundle built in: " + outDir + "  (copy '" + BundleName + "' next to your mod DLL)");
        EditorUtility.RevealInFinder(Path.Combine(outDir, BundleName));
    }
}
#endif
