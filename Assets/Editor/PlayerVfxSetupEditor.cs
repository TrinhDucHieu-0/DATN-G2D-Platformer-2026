using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Editor helper to bind sliced VFX sprite sheets onto Player.prefab and ensure Light2D covers Player sorting layers.
/// </summary>
public static class PlayerVfxSetupEditor
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";

    [MenuItem("Tools/Player/Bind Charged Ranged Skill VFX & Fix Lighting")]
    public static void BindPlayerVfxAndFixLighting()
    {
        BindVfxToPlayerPrefab();
        FixLightsInOpenScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PlayerVfxSetupEditor] Bound VFX sprite sheets to Player.prefab and checked Light2D sorting layers!");
    }

    private static void BindVfxToPlayerPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        if (root == null)
        {
            Debug.LogError("Could not load Player.prefab at " + PlayerPrefabPath);
            return;
        }

        PlayerChargedRangedSkill skill = root.GetComponent<PlayerChargedRangedSkill>();
        if (skill == null)
            skill = root.AddComponent<PlayerChargedRangedSkill>();

        SerializedObject so = new SerializedObject(skill);
        AssignSpriteArray(so, "chargeStage1Frames", "Assets/Tile/vfx/effects/arcane/arcane-cast/lit/grid/sprite-sheet.png");
        AssignSpriteArray(so, "chargeStage2Frames", "Assets/Tile/vfx/effects/holy/holy-cast/lit/grid/sprite-sheet.png");
        AssignSpriteArray(so, "maxReadyBurstFrames", "Assets/Tile/vfx/effects/melee/quickdraw-slash/lit/grid/sprite-sheet.png");
        AssignSpriteArray(so, "weakProjectileFrames", "Assets/Tile/vfx/effects/projectiles/water-bolt-flight/lit/grid/sprite-sheet.png");
        AssignSpriteArray(so, "strongProjectileFrames", "Assets/Tile/vfx/effects/projectiles/holy-lance-flight/lit/grid/sprite-sheet.png");
        AssignSpriteArray(so, "ultimateProjectileFrames", "Assets/Tile/vfx/effects/projectiles/fireball-flight/lit/grid/sprite-sheet.png");
        AssignSpriteArray(so, "impactFrames", "Assets/Tile/vfx/effects/projectiles/holy-lance-impact/lit/grid/sprite-sheet.png");
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void FixLightsInOpenScene()
    {
        Light2D[] lights = UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None);
        SortingLayer[] allLayers = SortingLayer.layers;

        foreach (Light2D light in lights)
        {
            SerializedObject so = new SerializedObject(light);
            SerializedProperty prop = so.FindProperty("m_ApplyToSortingLayers");
            if (prop != null)
            {
                prop.arraySize = allLayers.Length;
                for (int i = 0; i < allLayers.Length; i++)
                    prop.GetArrayElementAtIndex(i).intValue = allLayers[i].id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static void AssignSpriteArray(SerializedObject so, string propertyName, string assetPath)
    {
        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        List<Sprite> sprites = new List<Sprite>();
        foreach (UnityEngine.Object obj in all)
        {
            if (obj is Sprite sp)
                sprites.Add(sp);
        }

        sprites.Sort((a, b) => ExtractIndex(a.name).CompareTo(ExtractIndex(b.name)));

        SerializedProperty prop = so.FindProperty(propertyName);
        if (prop == null)
            return;

        prop.arraySize = sprites.Count;
        for (int i = 0; i < sprites.Count; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }

    private static int ExtractIndex(string spriteName)
    {
        int underscore = spriteName.LastIndexOf('_');
        if (underscore >= 0 && int.TryParse(spriteName.Substring(underscore + 1), out int idx))
            return idx;
        return 0;
    }
}
