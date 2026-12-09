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
        so.FindProperty("minRangedChargeTime").floatValue = 0.7f;
        so.FindProperty("maxChargeTime").floatValue = 3.0f;
        so.FindProperty("postFireCooldown").floatValue = 0.65f;
        so.FindProperty("weakDamage").intValue = 26;
        so.FindProperty("midDamage").intValue = 58;
        so.FindProperty("ultimateDamage").intValue = 95;
        so.FindProperty("minArcScale").floatValue = 0.85f;
        so.FindProperty("maxArcScale").floatValue = 2.75f;
        so.FindProperty("minRange").floatValue = 4.5f;
        so.FindProperty("maxRange").floatValue = 24.0f;
        so.FindProperty("useWhiteCrescentArcVfx").boolValue = true;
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
}
