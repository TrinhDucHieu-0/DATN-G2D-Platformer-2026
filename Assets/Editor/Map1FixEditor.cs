using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor utility to audit and fix Map1 and Segment prefabs (Ground layers, PlayerSpawnPoint, Light2D, CoinManager, Player).
/// </summary>
public static class Map1FixEditor
{
    private const int GroundLayer = 3; // "Grounded"

    [MenuItem("Tools/Puzzle/Audit & Fix Segment Layers + Map1")]
    public static void FixAll()
    {
        FixSegmentPrefabs();
        FixMap1Scene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Map1FixEditor] Audited and fixed Segment prefabs and Map1.unity!");
    }

    private static void FixSegmentPrefabs()
    {
        string[] segmentGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Segments" });
        foreach (string guid in segmentGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            bool modified = false;

            // Fix Segment_Start playerSpawnPoint if pointing outside prefab
            MapSegment seg = root.GetComponent<MapSegment>();
            if (seg != null && path.EndsWith("Segment_Start.prefab"))
            {
                Transform childSpawn = root.transform.Find("PlayerSpawn");
                if (childSpawn != null && seg.playerSpawnPoint != childSpawn)
                {
                    seg.playerSpawnPoint = childSpawn;
                    modified = true;
                }
            }

            // Ensure all non-trigger Collider2D surfaces in segments are on Grounded layer (3)
            Collider2D[] colliders = root.GetComponentsInChildren<Collider2D>(true);
            foreach (Collider2D col in colliders)
            {
                if (!col.isTrigger && col.gameObject.layer != GroundLayer)
                {
                    col.gameObject.layer = GroundLayer;
                    modified = true;
                }
            }

            if (modified)
                PrefabUtility.SaveAsPrefabAsset(root, path);

            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FixMap1Scene()
    {
        const string map1Path = "Assets/Scenes/Map1.unity";
        if (!System.IO.File.Exists(map1Path))
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.OpenScene(map1Path, OpenSceneMode.Single);

        if (Camera.main != null)
            Camera.main.clearFlags = CameraClearFlags.SolidColor;

        if (Object.FindFirstObjectByType<Light2D>() == null)
        {
            GameObject lightObj = new GameObject("Global Light 2D");
            Light2D light = lightObj.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1.0f;
            light.color = Color.white;
        }

        if (Object.FindFirstObjectByType<CoinManager>() == null)
        {
            GameObject coinMgr = new GameObject("CoinManager");
            coinMgr.AddComponent<CoinManager>();
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null)
        {
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
            if (playerPrefab != null)
            {
                playerObj = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                playerObj.transform.position = new Vector3(-8.64f, 0.41f, 0f);
            }
        }

        SegmentGenerator gen = Object.FindFirstObjectByType<SegmentGenerator>();
        if (gen != null && playerObj != null)
        {
            SerializedObject so = new SerializedObject(gen);
            so.FindProperty("player").objectReferenceValue = playerObj.transform;
            so.FindProperty("playerRb").objectReferenceValue = playerObj.GetComponent<Rigidbody2D>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.SaveScene(scene, map1Path);
    }
}
