using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatically wires FreeKnight's sliced _Idle frames onto Player.prefab
/// so the "Hiệp sĩ bạc" Character Stats panel can always animate the upper-body Idle portrait.
/// </summary>
[InitializeOnLoad]
public static class PlayerPortraitSetupEditor
{
    private const string IdleSheetPath = "Assets/Tile/character/FreeKnight/Colour2/Outline/120x80_PNGSheets/_Idle.png";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    private const int SetupVersion = 1;

    private static string GetVersionKey() => $"PlayerPortraitSetup_Ver_{Application.dataPath.GetHashCode()}";

    static PlayerPortraitSetupEditor()
    {
        EditorApplication.delayCall += EnsureSetupOnce;
    }

    private static void EnsureSetupOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetInt(GetVersionKey(), 0) >= SetupVersion)
            return;

        SetupPlayerPortraitFrames();
    }

    [MenuItem("Tools/Player/Setup Idle Portrait Frames on Player Prefab")]
    public static void SetupPlayerPortraitFrames()
    {
        if (!File.Exists(IdleSheetPath) || !File.Exists(PlayerPrefabPath))
            return;

        Sprite[] idleSprites = AssetDatabase.LoadAllAssetsAtPath(IdleSheetPath)
            .OfType<Sprite>()
            .OrderBy(s => ExtractTrailNumber(s.name))
            .ThenBy(s => s.name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (idleSprites.Length == 0)
            return;

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            PlayerKnightController ctrl = prefabRoot.GetComponent<PlayerKnightController>();
            if (ctrl != null)
            {
                SerializedObject so = new SerializedObject(ctrl);
                SerializedProperty prop = so.FindProperty("idlePortraitFrames");
                if (prop != null)
                {
                    prop.arraySize = idleSprites.Length;
                    for (int i = 0; i < idleSprites.Length; i++)
                        prop.GetArrayElementAtIndex(i).objectReferenceValue = idleSprites[i];
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(ctrl);
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, PlayerPrefabPath);
                }
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        EditorPrefs.SetInt(GetVersionKey(), SetupVersion);
        Debug.Log($"[PlayerPortraitSetupEditor] Wired {idleSprites.Length} Idle portrait frames to {PlayerPrefabPath}.");
    }

    private static int ExtractTrailNumber(string name)
    {
        if (string.IsNullOrEmpty(name))
            return 0;

        int idx = name.LastIndexOf('_');
        if (idx >= 0 && idx + 1 < name.Length && int.TryParse(name.Substring(idx + 1), out int n))
            return n;

        return 0;
    }
}
