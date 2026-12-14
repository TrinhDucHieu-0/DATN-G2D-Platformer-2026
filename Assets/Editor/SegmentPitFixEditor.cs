using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatically ensures Map 1 (Segment_01, Segment_06, Segment_07) and Map 2 (Map2_Segment_01, Map2_Segment_04)
/// have properly aligned PitHazardRespawn triggers positioned low near the bottom of each pit/chasm.
/// </summary>
[InitializeOnLoad]
public static class SegmentPitFixEditor
{
    private const string Seg01Path = "Assets/Prefabs/Segments/Segment_01.prefab";
    private const string Seg06Path = "Assets/Prefabs/Segments/Segment_06.prefab";
    private const string Seg07Path = "Assets/Prefabs/Segments/Segment_07.prefab";
    private const string Map2Seg01Path = "Assets/Prefabs/Segments_Map2/Map2_Segment_01.prefab";
    private const string Map2Seg04Path = "Assets/Prefabs/Segments_Map2/Map2_Segment_04.prefab";
    private const int SetupVersion = 2;

    private static string GetVersionKey() => $"SegmentPitFixEditor_Ver_{Application.dataPath.GetHashCode()}";

    static SegmentPitFixEditor()
    {
        EditorApplication.delayCall += EnsureSegmentPitsOnLoad;
    }

    private static void EnsureSegmentPitsOnLoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorPrefs.GetInt(GetVersionKey(), 0) >= SetupVersion)
            return;

        FixAllSegmentPits();
    }

    [MenuItem("Tools/Setup/Fix Pit Hazards In All Segments (Map 1 & Map 2)")]
    public static void FixAllSegmentPits()
    {
        bool changed = false;

        // Map 1: place hazards low below the deepest solid floor/island collider using actual collider bounds + InverseTransformPoint
        changed |= ApplyMap1PitFromWorldLayout(
            Seg01Path,
            pitOffsetBelowLowestSolidY: 2.60f,
            pitSizePaddingX: 1.8f,
            pitHeight: 3.2f,
            worldSafeOffsets: new[]
            {
                new Vector3(12.7f, -0.78f, 0f),
                new Vector3(18.27f, -1.70f, 0f),
                new Vector3(24.85f, -1.70f, 0f),
                new Vector3(30.1f, -0.78f, 0f)
            }
        );

        changed |= ApplyMap1PitFromWorldLayout(
            Seg06Path,
            pitOffsetBelowLowestSolidY: 2.60f,
            pitSizePaddingX: 1.8f,
            pitHeight: 3.2f,
            worldSafeOffsets: new[]
            {
                new Vector3(112.9f, -0.75f, 0f),
                new Vector3(124.8f, -3.40f, 0f),
                new Vector3(131.5f, -11.45f, 0f)
            }
        );

        changed |= ApplyMap1PitFromWorldLayout(
            Seg07Path,
            pitOffsetBelowLowestSolidY: 2.60f,
            pitSizePaddingX: 2.2f,
            pitHeight: 3.2f,
            worldSafeOffsets: new[]
            {
                new Vector3(148.2f, -0.70f, 0f),
                new Vector3(160.0f, 2.20f, 0f),
                new Vector3(171.8f, -0.70f, 0f)
            }
        );

        // Map 2: lower ChasmPitHazard, WestPit, EastPit down to the bottom of the chasm walls (-3.52 -> trigger top -3.75)
        changed |= LowerExistingPitTrigger(Map2Seg01Path, "ChasmPitHazard", -5.15f, 2.8f);
        changed |= LowerExistingPitTrigger(Map2Seg04Path, "WestPit", -5.15f, 2.8f);
        changed |= LowerExistingPitTrigger(Map2Seg04Path, "EastPit", -5.15f, 2.8f);

        if (changed)
            AssetDatabase.SaveAssets();

        EditorPrefs.SetInt(GetVersionKey(), SetupVersion);
        Debug.Log("[SegmentPitFixEditor] Verified & lowered PitHazardRespawn on Map 1 (Seg 01/06/07) and Map 2 (Seg 01/04).");
    }

    private static bool ApplyMap1PitFromWorldLayout(
        string prefabPath,
        float pitOffsetBelowLowestSolidY,
        float pitSizePaddingX,
        float pitHeight,
        Vector3[] worldSafeOffsets)
    {
        if (!File.Exists(prefabPath))
            return false;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            ComputeSolidColliderBounds(root, out float minX, out float maxX, out float minY);
            float centerX = (minX + maxX) * 0.5f;
            float width = Mathf.Max(8f, (maxX - minX) + pitSizePaddingX);
            Vector3 pitWorldPos = new Vector3(centerX, minY - pitOffsetBelowLowestSolidY, 0f);

            Transform pitZone = root.transform.Find("PitHazardZone");
            if (pitZone == null)
            {
                GameObject zoneObj = new GameObject("PitHazardZone");
                zoneObj.transform.SetParent(root.transform, false);
                pitZone = zoneObj.transform;
            }

            pitZone.gameObject.layer = 0;
            pitZone.localPosition = root.transform.InverseTransformPoint(pitWorldPos);

            BoxCollider2D pitCol = pitZone.GetComponent<BoxCollider2D>();
            if (pitCol == null)
                pitCol = pitZone.gameObject.AddComponent<BoxCollider2D>();
            pitCol.isTrigger = true;
            pitCol.size = new Vector2(width, pitHeight);
            pitCol.offset = Vector2.zero;

            Transform[] safeTransforms = new Transform[worldSafeOffsets.Length];
            for (int i = 0; i < worldSafeOffsets.Length; i++)
            {
                string anchorName = $"PitSafePoint_{i}";
                Transform anchor = root.transform.Find(anchorName);
                if (anchor == null)
                {
                    GameObject anchorObj = new GameObject(anchorName);
                    anchorObj.transform.SetParent(root.transform, false);
                    anchor = anchorObj.transform;
                }
                anchor.localPosition = root.transform.InverseTransformPoint(worldSafeOffsets[i]);
                safeTransforms[i] = anchor;
            }

            PitHazardRespawn pitRespawn = pitZone.GetComponent<PitHazardRespawn>();
            if (pitRespawn == null)
                pitRespawn = pitZone.gameObject.AddComponent<PitHazardRespawn>();

            SerializedObject so = new SerializedObject(pitRespawn);
            so.FindProperty("maxHealthDamagePercent").floatValue = 0.20f;
            so.FindProperty("triggerCooldown").floatValue = 0.65f;
            so.FindProperty("postRespawnInvulnerability").floatValue = 0.85f;
            so.FindProperty("respawnHeightOffset").floatValue = 0.9f;

            SerializedProperty pointsProp = so.FindProperty("safeRespawnPoints");
            pointsProp.arraySize = safeTransforms.Length;
            for (int i = 0; i < safeTransforms.Length; i++)
                pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = safeTransforms[i];

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(root);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool LowerExistingPitTrigger(string prefabPath, string childName, float localY, float height)
    {
        if (!File.Exists(prefabPath))
            return false;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Transform pitTr = root.transform.Find(childName);
            if (pitTr == null)
                return false;

            Vector3 lp = pitTr.localPosition;
            pitTr.localPosition = new Vector3(lp.x, localY, lp.z);

            BoxCollider2D col = pitTr.GetComponent<BoxCollider2D>();
            if (col == null)
                col = pitTr.gameObject.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(col.size.x, height);
            col.offset = Vector2.zero;

            EditorUtility.SetDirty(root);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ComputeSolidColliderBounds(GameObject root, out float minX, out float maxX, out float minY)
    {
        minX = float.MaxValue;
        maxX = float.MinValue;
        minY = float.MaxValue;

        BoxCollider2D[] cols = root.GetComponentsInChildren<BoxCollider2D>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            BoxCollider2D col = cols[i];
            if (col == null || col.isTrigger)
                continue;

            Vector2 half = col.size * 0.5f;
            Vector3 p1 = col.transform.TransformPoint(new Vector3(col.offset.x - half.x, col.offset.y - half.y, 0f));
            Vector3 p2 = col.transform.TransformPoint(new Vector3(col.offset.x + half.x, col.offset.y + half.y, 0f));

            minX = Mathf.Min(minX, Mathf.Min(p1.x, p2.x));
            maxX = Mathf.Max(maxX, Mathf.Max(p1.x, p2.x));
            minY = Mathf.Min(minY, Mathf.Min(p1.y, p2.y));
        }

        if (minX == float.MaxValue)
        {
            minX = 0f;
            maxX = 20f;
            minY = -2f;
        }
    }
}
