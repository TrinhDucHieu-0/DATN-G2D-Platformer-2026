using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds a compact Boss Arena using Map 2 (Ancient Titan Remains) scenery:
/// - Playable bounds: 17.0m wide (-8.5..8.5) x 7.76m tall (-0.96..6.80), smaller than half of MagnusArena (38m x 12.96m).
/// - Closed sandstone walls/ceiling, 2 reachable one-way ledges (zero ladders), grounded Map 2 Titan ruins props & parallax backdrop.
/// - Includes EntryPortal_ArrivalOnly, Player spawn, BossSpawnPoint, ExitPortalSpawnPoint, and GolemArenaManager (auto-tracks any IBossController).
/// </summary>
[InitializeOnLoad]
public static class Map2BossArenaBuilderEditor
{
    private const string ArenaScenePath = "Assets/Scenes/Map2BossArena.unity";

    static Map2BossArenaBuilderEditor()
    {
        EditorApplication.delayCall += EnsureArenaExistsOnEditorLoad;
    }

    private static void EnsureArenaExistsOnEditorLoad()
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (SceneManager.GetActiveScene().isDirty)
            return;

        if (!File.Exists(ArenaScenePath))
        {
            BuildMap2BossArena(allowSavePrompt: false);
        }
    }

    [MenuItem("Tools/Map 2/Build Map 2 Boss Arena (Compact)")]
    public static void BuildMap2BossArenaFromMenu()
    {
        BuildMap2BossArena(allowSavePrompt: true);
    }

    public static void BuildMap2BossArena(bool allowSavePrompt = false)
    {
        if (allowSavePrompt && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene previousActive = SceneManager.GetActiveScene();
        string previousPath = previousActive.IsValid() ? previousActive.path : string.Empty;

        Map2BuilderEditor.EnsureFolder("Assets", "Scenes");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Compact Arena bounds (< half of MagnusArena's 38m width x 12.96m height)
        const float minX = -8.5f;
        const float maxX = 8.5f;

        // Main Camera & CameraFollow
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 4.6f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.32f, 0.22f, 1f);
        camObj.transform.position = new Vector3(0f, 1.8f, -10f);
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UniversalAdditionalCameraData>();

        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        SerializedObject followSO = new SerializedObject(follow);
        followSO.FindProperty("offset").vector3Value = new Vector3(0f, 1.9f, -10f);
        followSO.FindProperty("useBounds").boolValue = true;
        followSO.FindProperty("minX").floatValue = minX;
        followSO.FindProperty("maxX").floatValue = maxX;
        followSO.FindProperty("minY").floatValue = -2.24f;
        followSO.FindProperty("maxY").floatValue = 7.2f;
        followSO.ApplyModifiedPropertiesWithoutUndo();

        // Warm Desert Sunlight across ALL sorting layers
        GameObject lightObj = new GameObject("Global Light 2D");
        Light2D light2D = lightObj.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Global;
        light2D.intensity = 1.05f;
        light2D.color = new Color(1f, 0.95f, 0.87f, 1f);
        Map2BuilderEditor.ApplyAllSortingLayersToLight(light2D);

        // Map 2 Backdrop (Ancient Titan Remains desert sky & giant buried sword/bones silhouettes)
        BuildArenaBackdrop();

        // Closed Arena Geometry (Map 2 sandstone floor, stone walls, ceiling, 2 one-way platforms)
        GameObject geometryRoot = new GameObject("ArenaGeometry");
        Map2BuilderEditor.CreateGroundSlab(geometryRoot.transform, "ArenaFloor", -10.0f, 10.0f, floorTopY: -0.96f, depthTiles: 2);
        Map2BuilderEditor.CreateSolidBlock(geometryRoot.transform, "LeftArenaWall", minX - 0.64f, 2.88f, width: 1.28f, height: 10.24f);
        Map2BuilderEditor.CreateSolidBlock(geometryRoot.transform, "RightArenaWall", maxX + 0.64f, 2.88f, width: 1.28f, height: 10.24f);
        Map2BuilderEditor.CreateSolidBlock(geometryRoot.transform, "ArenaCeiling", 0f, 7.44f, width: 20.0f, height: 1.28f);

        // Two tactical one-way sandstone platforms (1.81m above floor — comfortable jump, zero ladders)
        Map2BuilderEditor.CreateOneWayPlatform(geometryRoot.transform, "LeftRuinsLedge", -4.2f, 0.85f, tileCount: 3);
        Map2BuilderEditor.CreateOneWayPlatform(geometryRoot.transform, "RightRuinsLedge", 4.2f, 0.85f, tileCount: 3);

        // Grounded Map 2 Titan Ruins Props (strictly grounded on -0.96 floor, zero floating beams)
        GameObject propsRoot = new GameObject("ArenaProps");
        Map2BuilderEditor.PlaceProp(propsRoot.transform, "LeftTitanSword", Map2BuilderEditor.SwordPath, new Vector3(-5.2f, 0.15f, 0f), sortingOrder: -1);
        Map2BuilderEditor.PlaceProp(propsRoot.transform, "RightTitanSkull", Map2BuilderEditor.SkullPath, new Vector3(5.4f, -0.15f, 0f), sortingOrder: -1, scale: 0.55f);
        Map2BuilderEditor.PlaceProp(propsRoot.transform, "ArenaBannerL", Map2BuilderEditor.BannerPath, new Vector3(-7.2f, -0.38f, 0f), sortingOrder: 2);
        Map2BuilderEditor.PlaceProp(propsRoot.transform, "ArenaBannerR", Map2BuilderEditor.BannerPath, new Vector3(7.2f, -0.38f, 0f), sortingOrder: 2);
        Map2BuilderEditor.PlaceProp(propsRoot.transform, "ArenaBone", Map2BuilderEditor.BonePath, new Vector3(-2.0f, -0.62f, 0f), sortingOrder: 1);
        Map2BuilderEditor.PlaceProp(propsRoot.transform, "ArenaRock", Map2BuilderEditor.Rock02Path, new Vector3(2.2f, -0.62f, 0f), sortingOrder: 1);
        Map2BuilderEditor.PlaceProp(propsRoot.transform, "ArenaSpear", Map2BuilderEditor.SpearPath, new Vector3(6.4f, -0.35f, 0f), sortingOrder: 2);

        // HUD & CoinManager
        GameObject hudObj = new GameObject("PuzzleHudDisplay");
        hudObj.AddComponent<PuzzleHudDisplay>();
        GameObject coinObj = new GameObject("CoinManager");
        coinObj.AddComponent<CoinManager>();

        // Entry Portal (visuals hidden automatically on arrival by GolemArenaManager)
        GameObject gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Map2BuilderEditor.GatePrefabPath);
        GameObject entryGate = null;
        if (gatePrefab != null)
        {
            entryGate = (GameObject)PrefabUtility.InstantiatePrefab(gatePrefab);
            entryGate.name = "EntryPortal_ArrivalOnly";
            entryGate.transform.position = new Vector3(-6.8f, 0.02f, 0f);

            PortalExit exitComp = entryGate.GetComponent<PortalExit>();
            if (exitComp != null)
                Object.DestroyImmediate(exitComp);

            Collider2D gateCol = entryGate.GetComponent<Collider2D>();
            if (gateCol != null)
                Object.DestroyImmediate(gateCol);
        }

        // Player Spawn
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Map2BuilderEditor.PlayerPrefabPath);
        if (playerPrefab != null)
        {
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.name = "Player";
            player.transform.position = new Vector3(-5.0f, -0.25f, 0f);
        }

        // Boss Spawn Marker (place any IBossController boss here — GolemArenaManager auto-detects it)
        GameObject bossSpawnMarker = new GameObject("BossSpawnPoint");
        bossSpawnMarker.transform.position = new Vector3(4.2f, -0.96f, 0f);

        // Exit Portal Spawn Marker (spawns Gate ONLY after the Boss is defeated)
        GameObject exitMarker = new GameObject("ExitPortalSpawnPoint");
        exitMarker.transform.position = new Vector3(6.6f, 0.02f, 0f);

        GameObject arenaManagerObj = new GameObject("BossArenaManager");
        GolemArenaManager manager = arenaManagerObj.AddComponent<GolemArenaManager>();
        SerializedObject mgrSO = new SerializedObject(manager);
        mgrSO.FindProperty("entryPortalObject").objectReferenceValue = entryGate;
        mgrSO.FindProperty("hideEntryPortalVisualOnEnter").boolValue = true;
        mgrSO.FindProperty("exitPortalPrefab").objectReferenceValue = gatePrefab;
        mgrSO.FindProperty("exitPortalSpawnPoint").objectReferenceValue = exitMarker.transform;
        mgrSO.FindProperty("nextSceneName").stringValue = "MagnusArena";
        mgrSO.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ArenaScenePath);
        Map2BuilderEditor.RegisterSceneInBuildSettings(ArenaScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!allowSavePrompt && !string.IsNullOrEmpty(previousPath) && previousPath != ArenaScenePath && File.Exists(previousPath))
            EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);

        Debug.Log($"[Map2BossArenaBuilderEditor] Built compact Map 2 Boss Arena ({ArenaScenePath}): 17.0m x 7.76m!");
    }

    private static void BuildArenaBackdrop()
    {
        GameObject bgRoot = new GameObject("ArenaBackdrop");
        bgRoot.transform.position = new Vector3(0f, 2.2f, 10f);

        Sprite skySp = Map2BuilderEditor.LoadFirstSprite(Map2BuilderEditor.Map2Bg0Path);
        Sprite ruinsSp = Map2BuilderEditor.LoadFirstSprite(Map2BuilderEditor.Map2Bg1Path);

        CreateBackdropLayer(bgRoot.transform, "BG_Sky", skySp, yOffset: 0.4f, sortingOrder: -20, scale: new Vector3(2.0f, 1.85f, 1f));
        CreateBackdropLayer(bgRoot.transform, "BG_TitanRuins", ruinsSp, yOffset: -1.4f, sortingOrder: -15, scale: new Vector3(1.85f, 1.75f, 1f));
    }

    private static void CreateBackdropLayer(Transform parent, string name, Sprite sprite, float yOffset, int sortingOrder, Vector3 scale)
    {
        if (sprite == null)
            return;

        float tileStep = sprite.bounds.size.x * scale.x;
        for (int i = -1; i <= 1; i++)
        {
            GameObject tile = new GameObject($"{name}_{i}");
            tile.transform.SetParent(parent, false);
            tile.transform.localPosition = new Vector3(i * tileStep, yOffset, 0f);
            tile.transform.localScale = scale;

            SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
        }
    }
}
