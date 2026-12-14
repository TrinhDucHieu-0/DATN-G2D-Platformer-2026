using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click & auto-initialize Editor builder for Map 2 (Ancient Titan Remains):
/// - Uses Assets/Tile/Map2/PNG tiles & background + reuses neutral architectural/crate/pillar props from Map 1.
/// - Zero ladders (uses reachable one-way platform hops & a crouch-tunnel section matching PlayerKnightController).
/// - Same segment-based random generation & mechanics as Map 1: SegmentGenerator, PitHazardRespawn, TrapDamage,
///   Enemies, Coins, Heal items, 1 PuzzleGate leading to random mini-games, and exit Gate to MagnusArena.
/// </summary>
[InitializeOnLoad]
public static class Map2BuilderEditor
{
    private const string Map2ScenePath = "Assets/Scenes/Map2.unity";
    private const string SegmentsFolder = "Assets/Prefabs/Segments_Map2";

    // Map 2 Tile Paths (Ancient Titan Remains)
    internal const string Map2Bg0Path = "Assets/Tile/Map2/PNG/Background/Ancient_Titan_Remains_2D_Platformer_Tileset_Background - Layer 00.png";
    internal const string Map2Bg1Path = "Assets/Tile/Map2/PNG/Background/Ancient_Titan_Remains_2D_Platformer_Tileset_Background - Layer 01.png";
    internal const string GroundMidPath = "Assets/Tile/Map2/PNG/Platfromer/Ancient_Titan_Remains_2D_Platformer_Tileset_Platformer - Ground 02.png";
    internal const string GroundSubFillPath = "Assets/Tile/Map2/PNG/Platfromer/Ancient_Titan_Remains_2D_Platformer_Tileset_Platformer - Ground 06.png";
    internal const string PlatLeftPath = "Assets/Tile/Map2/PNG/Platfromer/Ancient_Titan_Remains_2D_Platformer_Tileset_Platformer - Ground 10.png";
    internal const string PlatMidPath = "Assets/Tile/Map2/PNG/Platfromer/Ancient_Titan_Remains_2D_Platformer_Tileset_Platformer - Ground 11.png";
    internal const string PlatRightPath = "Assets/Tile/Map2/PNG/Platfromer/Ancient_Titan_Remains_2D_Platformer_Tileset_Platformer - Ground 12.png";
    internal const string BridgePath = "Assets/Tile/Map2/PNG/Platfromer/Ancient_Titan_Remains_2D_Platformer_Tileset_Platformer - Bridge Part 01.png";
    internal const string SpikePilePath = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Pile of spike.png";
    internal const string SpikeSinglePath = "Assets/Tile/Map2/PNG/Platfromer/Ancient_Titan_Remains_2D_Platformer_Tileset_Platformer - Spike.png";

    internal const string BannerPath = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Banner.png";
    internal const string SignpostPath = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Signpost 01.png";
    internal const string StoneSlabPath = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Stone slab 01.png";
    internal const string BonePath = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Bone.png";
    internal const string SkullPath = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Skull.png";
    internal const string SwordPath = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Sword.png";
    internal const string SpearPath = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Spear.png";
    internal const string Rock02Path = "Assets/Tile/Map2/PNG/Environment/Ancient_Titan_Remains_2D_Platformer_Tileset_Environment - Rock 02.png";

    // Reused Neutral Props from Map 1 (tinted warm desert sandstone to blend cleanly)
    internal const string Map1CratePath = "Assets/Tile/Map1/Environment/Cartoon_Medieval_Field_Work_Level_Set_Environment - Wooden Crate.png";
    internal const string Map1BarrelPath = "Assets/Tile/Map1/Environment/Cartoon_Medieval_Field_Work_Level_Set_Environment - Wooden Barrel.png";

    // Reused Gameplay Prefabs
    internal const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    internal const string GatePrefabPath = "Assets/Prefabs/Gate.prefab";
    private const string PuzzleGatePrefabPath = "Assets/Prefabs/PuzzleGate.prefab";
    private const string CoinPrefabPath = "Assets/Prefabs/Items/Coin.prefab";
    private const string HealPrefabPath = "Assets/Prefabs/Items/Heal.prefab";
    private const string EnemyFlyPrefabPath = "Assets/Prefabs/Enemies/Enemy_fly.prefab";
    private const string EnemyBatPrefabPath = "Assets/Prefabs/Enemies/Enemy_Bat.prefab";
    private const string MushroomPrefabPath = "Assets/Prefabs/Enemies/Mushroom-enemy.prefab";

    private const int GroundLayer = 3; // "Grounded"
    private static readonly Color Map1SandTint = new Color(0.92f, 0.76f, 0.58f, 1f);

    static Map2BuilderEditor()
    {
        EditorApplication.delayCall += EnsureMap2ExistsOnEditorLoad;
    }

    private static void EnsureMap2ExistsOnEditorLoad()
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (SceneManager.GetActiveScene().isDirty)
            return;

        bool needsBuild = !File.Exists(Map2ScenePath);
        if (!needsBuild)
        {
            GameObject startPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SegmentsFolder}/Map2_Segment_Start.prefab");
            if (startPrefab != null && startPrefab.transform.Find("ReusedMap1Pillar") != null)
                needsBuild = true;
        }

        if (needsBuild)
        {
            BuildMap2All(allowSavePrompt: false);
        }
    }

    [MenuItem("Tools/Map 2/Build Map 2 (Ancient Titan Remains) & Segments")]
    public static void BuildMap2FromMenu()
    {
        BuildMap2All(allowSavePrompt: true);
    }

    public static void BuildMap2All(bool allowSavePrompt = false)
    {
        if (allowSavePrompt && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene previousActive = SceneManager.GetActiveScene();
        string previousPath = previousActive.IsValid() ? previousActive.path : string.Empty;

        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets/Prefabs", "Segments_Map2");
        EnsureFolder("Assets", "Scenes");

        BuildSegmentStart();
        BuildSegment01PitAndFly();
        BuildSegment02SpikesAndCrouch();
        BuildSegment03ValleyAndPuzzleGate();
        BuildSegment04BrokenBridges();
        BuildSegment05TempleApproach();
        BuildSegmentEnd();

        // Flush prefab assets & .meta GUIDs before creating the scene and assigning references
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        BuildMap2Scene();
        RegisterSceneInBuildSettings(Map2ScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!allowSavePrompt && !string.IsNullOrEmpty(previousPath) && previousPath != Map2ScenePath && File.Exists(previousPath))
            EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);

        Debug.Log($"[Map2BuilderEditor] Built Map 2 scene ({Map2ScenePath}) and 7 Map 2 segments successfully!");
    }

    // =========================================================================
    // SEGMENT BUILDERS (All connect seamlessly at y = 0, floor top = -0.96)
    // =========================================================================

    private static MapSegment BuildSegmentStart()
    {
        GameObject root = CreateSegmentRoot("Map2_Segment_Start", width: 24f);
        CreateGroundSlab(root.transform, "StartFloor", 0f, 24f, floorTopY: -0.96f, depthTiles: 2);

        GameObject spawnObj = new GameObject("PlayerSpawn");
        spawnObj.transform.SetParent(root.transform, false);
        spawnObj.transform.localPosition = new Vector3(3.5f, 0.1f, 0f);
        root.GetComponent<MapSegment>().playerSpawnPoint = spawnObj.transform;

        // Low warm-up one-way sandstone ledge
        CreateOneWayPlatform(root.transform, "WarmupLedge", 14.5f, 0.72f, tileCount: 4);

        // Props (Map 2 + reused Map 1 neutral stone/crates)
        PlaceProp(root.transform, "StartSignpost", SignpostPath, new Vector3(6.2f, -0.40f, 0f), 4);
        PlaceProp(root.transform, "StartBanner", BannerPath, new Vector3(1.8f, -0.38f, 0f), 4);
        PlaceProp(root.transform, "StartSlab", StoneSlabPath, new Vector3(10.2f, -0.48f, 0f), 3);
        PlaceProp(root.transform, "StartBone", BonePath, new Vector3(19.5f, -0.62f, 0f), 3);
        PlaceProp(root.transform, "ReusedMap1Crate", Map1CratePath, new Vector3(8.5f, -0.60f, 0f), 3, Map1SandTint);

        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(13.2f, 1.35f, 0f), "Coin_1");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(14.5f, 1.35f, 0f), "Coin_2");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(15.8f, 1.35f, 0f), "Coin_3");

        return SaveSegmentPrefab(root, $"{SegmentsFolder}/Map2_Segment_Start.prefab");
    }

    private static MapSegment BuildSegment01PitAndFly()
    {
        GameObject root = CreateSegmentRoot("Map2_Segment_01", width: 30f);

        // Left & right solid ground flanking an 8m Titan chasm (x = 9.5..17.5)
        CreateGroundSlab(root.transform, "LeftGround", 0f, 9.5f, -0.96f, 2);
        CreateGroundSlab(root.transform, "RightGround", 17.5f, 30f, -0.96f, 2);

        // Two reachable floating one-way islands (no ladder needed: step 1.4m & 1.2m)
        CreateOneWayPlatform(root.transform, "ChasmIsland_1", 11.4f, 0.45f, tileCount: 3);
        CreateOneWayPlatform(root.transform, "ChasmIsland_2", 15.4f, 1.65f, tileCount: 3);

        // Pit Hazard Respawn (-20% MaxHP -> safe ledge, positioned low near bottom of chasm walls)
        CreatePitHazard(root.transform, "ChasmPitHazard", 13.5f, -5.15f, 9.5f, 2.8f, new Vector2(7.5f, 0.2f), new Vector2(19.5f, 0.2f));

        // Props + Enemies + Coins
        PlaceProp(root.transform, "TitanSword", SwordPath, new Vector3(5.2f, 0.15f, 0f), 2);
        PlaceProp(root.transform, "Rock02", Rock02Path, new Vector3(26.2f, -0.62f, 0f), 3);

        InstantiatePrefabChild(root.transform, EnemyFlyPrefabPath, new Vector3(13.6f, 2.6f, 0f), "Enemy_fly_1");
        InstantiatePrefabChild(root.transform, MushroomPrefabPath, new Vector3(24.0f, -0.45f, 0f), "Mushroom_1");

        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(11.4f, 1.05f, 0f), "Coin_1");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(15.4f, 2.25f, 0f), "Coin_2");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(21.0f, -0.45f, 0f), "Coin_3");

        return SaveSegmentPrefab(root, $"{SegmentsFolder}/Map2_Segment_01.prefab");
    }

    private static MapSegment BuildSegment02SpikesAndCrouch()
    {
        GameObject root = CreateSegmentRoot("Map2_Segment_02", width: 30f);
        CreateGroundSlab(root.transform, "ContinuousFloor", 0f, 30f, -0.96f, 2);

        // Spike trap stretch x = 9.5..13.5 with overhead one-way bypass platforms
        CreateSpikeTrap(root.transform, "SpikeField_1", 11.5f, -0.62f, 3.6f, usePileSprite: true);
        CreateOneWayPlatform(root.transform, "SpikeBypass_Low", 8.8f, 0.85f, tileCount: 3);
        CreateOneWayPlatform(root.transform, "SpikeBypass_High", 13.0f, 2.20f, tileCount: 4);

        // Low Sandstone Archway requiring Crouch (bottom at y = 0.25 -> 1.21m gap above -0.96 floor)
        CreateSolidBlock(root.transform, "CrouchArchCeiling", 22.0f, 0.90f, width: 4.8f, height: 1.30f);
        CreateOneWayPlatform(root.transform, "UpperArchRoute", 22.0f, 2.65f, tileCount: 4);

        // Props + Rewards + Enemies
        PlaceProp(root.transform, "SpearDecor", SpearPath, new Vector3(4.0f, -0.35f, 0f), 3);
        PlaceProp(root.transform, "SkullDecor", SkullPath, new Vector3(17.2f, -0.15f, 0f), 2, new Color(0.95f, 0.88f, 0.78f, 1f), 0.55f);
        PlaceProp(root.transform, "ReusedCrate", Map1CratePath, new Vector3(27.2f, -0.60f, 0f), 3, Map1SandTint);

        InstantiatePrefabChild(root.transform, MushroomPrefabPath, new Vector3(5.8f, -0.45f, 0f), "Mushroom_1");
        InstantiatePrefabChild(root.transform, EnemyBatPrefabPath, new Vector3(22.0f, 4.1f, 0f), "Enemy_Bat_1");

        // Rewards tucked inside the Crouch tunnel!
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(20.8f, -0.52f, 0f), "CrouchCoin_1");
        InstantiatePrefabChild(root.transform, HealPrefabPath, new Vector3(22.0f, -0.52f, 0f), "CrouchHeal");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(23.2f, -0.52f, 0f), "CrouchCoin_2");

        return SaveSegmentPrefab(root, $"{SegmentsFolder}/Map2_Segment_02.prefab");
    }

    private static MapSegment BuildSegment03ValleyAndPuzzleGate()
    {
        GameObject root = CreateSegmentRoot("Map2_Segment_03", width: 32f);
        CreateGroundSlab(root.transform, "ValleyFloor", 0f, 32f, -0.96f, 2);

        // Multi-tiered one-way stone steps leading cleanly up to the Mini-game Puzzle Portal (no ladders!)
        CreateOneWayPlatform(root.transform, "LeftStep_T1", 9.0f, 0.85f, tileCount: 4);
        CreateOneWayPlatform(root.transform, "RightStep_T1", 23.0f, 0.85f, tileCount: 4);
        CreateOneWayPlatform(root.transform, "PuzzleShrineDeck", 16.0f, 2.45f, tileCount: 6);

        // Mini-game Puzzle Gate on the central shrine platform (same mechanic as Map 1!)
        InstantiatePrefabChild(root.transform, PuzzleGatePrefabPath, new Vector3(16.0f, 3.45f, 0f), "PuzzleGate");

        // Props (Map 2 + Map 1 reused ground props)
        PlaceProp(root.transform, "ShrineBannerL", BannerPath, new Vector3(13.2f, 3.05f, 0f), 4);
        PlaceProp(root.transform, "ShrineBannerR", BannerPath, new Vector3(18.8f, 3.05f, 0f), 4);
        PlaceProp(root.transform, "ReusedBarrel", Map1BarrelPath, new Vector3(26.8f, -0.58f, 0f), 3, Map1SandTint);

        InstantiatePrefabChild(root.transform, MushroomPrefabPath, new Vector3(7.0f, -0.45f, 0f), "Mushroom_1");
        InstantiatePrefabChild(root.transform, EnemyFlyPrefabPath, new Vector3(16.0f, 5.2f, 0f), "Enemy_fly_1");
        InstantiatePrefabChild(root.transform, EnemyBatPrefabPath, new Vector3(25.0f, 2.6f, 0f), "Enemy_Bat_1");

        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(9.0f, 1.45f, 0f), "Coin_L");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(23.0f, 1.45f, 0f), "Coin_R");

        return SaveSegmentPrefab(root, $"{SegmentsFolder}/Map2_Segment_03.prefab");
    }

    private static MapSegment BuildSegment04BrokenBridges()
    {
        GameObject root = CreateSegmentRoot("Map2_Segment_04", width: 30f);

        CreateGroundSlab(root.transform, "WestBank", 0f, 8.0f, -0.96f, 2);
        CreateGroundSlab(root.transform, "CenterPillarIsland", 13.0f, 18.0f, -0.96f, 2);
        CreateGroundSlab(root.transform, "EastBank", 23.0f, 30f, -0.96f, 2);

        // Wooden/Stone Bridge spans across both gaps
        CreateBridgePlatform(root.transform, "WestBridge", 10.5f, 0.20f, tileCount: 5);
        CreateBridgePlatform(root.transform, "EastBridge", 20.5f, 0.55f, tileCount: 5);
        CreateOneWayPlatform(root.transform, "HighOverlook", 15.5f, 2.15f, tileCount: 4);

        CreatePitHazard(root.transform, "WestPit", 10.5f, -5.15f, 5.2f, 2.8f, new Vector2(6.5f, 0.2f), new Vector2(14.5f, 0.2f));
        CreatePitHazard(root.transform, "EastPit", 20.5f, -5.15f, 5.2f, 2.8f, new Vector2(16.5f, 0.2f), new Vector2(24.5f, 0.2f));

        PlaceProp(root.transform, "BattleBone", BonePath, new Vector3(4.5f, -0.60f, 0f), 3);
        PlaceProp(root.transform, "BattleSpear", SpearPath, new Vector3(26.5f, -0.35f, 0f), 3);

        InstantiatePrefabChild(root.transform, EnemyFlyPrefabPath, new Vector3(10.5f, 2.4f, 0f), "Enemy_fly_1");
        InstantiatePrefabChild(root.transform, EnemyBatPrefabPath, new Vector3(20.5f, 2.8f, 0f), "Enemy_Bat_1");

        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(14.5f, 2.75f, 0f), "Coin_1");
        InstantiatePrefabChild(root.transform, HealPrefabPath, new Vector3(15.5f, 2.75f, 0f), "BridgeHeal");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(16.5f, 2.75f, 0f), "Coin_2");

        return SaveSegmentPrefab(root, $"{SegmentsFolder}/Map2_Segment_04.prefab");
    }

    private static MapSegment BuildSegment05TempleApproach()
    {
        GameObject root = CreateSegmentRoot("Map2_Segment_05", width: 28f);
        CreateGroundSlab(root.transform, "TempleFloor", 0f, 28f, -0.96f, 2);

        CreateSpikeTrap(root.transform, "TempleSpikes", 14.0f, -0.68f, 2.8f, usePileSprite: false);
        CreateOneWayPlatform(root.transform, "TempleLedge_L", 10.0f, 0.90f, tileCount: 4);
        CreateOneWayPlatform(root.transform, "TempleLedge_M", 14.5f, 2.35f, tileCount: 4);
        CreateOneWayPlatform(root.transform, "TempleLedge_R", 19.2f, 0.90f, tileCount: 4);

        PlaceProp(root.transform, "TempleSlab", StoneSlabPath, new Vector3(6.5f, -0.48f, 0f), 3);

        InstantiatePrefabChild(root.transform, MushroomPrefabPath, new Vector3(7.5f, -0.45f, 0f), "Mushroom_1");
        InstantiatePrefabChild(root.transform, MushroomPrefabPath, new Vector3(20.5f, -0.45f, 0f), "Mushroom_2");
        InstantiatePrefabChild(root.transform, EnemyBatPrefabPath, new Vector3(14.5f, 4.1f, 0f), "Enemy_Bat_1");

        InstantiatePrefabChild(root.transform, HealPrefabPath, new Vector3(14.5f, 2.95f, 0f), "SanctuaryHeal");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(10.0f, 1.50f, 0f), "Coin_1");
        InstantiatePrefabChild(root.transform, CoinPrefabPath, new Vector3(19.2f, 1.50f, 0f), "Coin_2");

        return SaveSegmentPrefab(root, $"{SegmentsFolder}/Map2_Segment_05.prefab");
    }

    private static MapSegment BuildSegmentEnd()
    {
        GameObject root = CreateSegmentRoot("Map2_Segment_End", width: 22f);
        CreateGroundSlab(root.transform, "EndFloor", 0f, 22f, -0.96f, 2);

        PlaceProp(root.transform, "EndSign", SignpostPath, new Vector3(9.5f, -0.40f, 0f), 3);
        PlaceProp(root.transform, "EndBannerL", BannerPath, new Vector3(14.5f, -0.38f, 0f), 4);

        GameObject gateObj = InstantiatePrefabChild(root.transform, GatePrefabPath, new Vector3(17.2f, 0.02f, 0f), "BossArenaGate");
        if (gateObj != null)
        {
            PortalExit exitComp = gateObj.GetComponent<PortalExit>();
            if (exitComp != null)
                exitComp.SetNextScene("MagnusArena");
        }

        return SaveSegmentPrefab(root, $"{SegmentsFolder}/Map2_Segment_End.prefab");
    }

    // =========================================================================
    // SCENE BUILDER
    // =========================================================================

    private static void BuildMap2Scene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        MapSegment startSeg = LoadSegmentAsset($"{SegmentsFolder}/Map2_Segment_Start.prefab");
        MapSegment endSeg = LoadSegmentAsset($"{SegmentsFolder}/Map2_Segment_End.prefab");
        MapSegment[] normalSegs = new[]
        {
            LoadSegmentAsset($"{SegmentsFolder}/Map2_Segment_01.prefab"),
            LoadSegmentAsset($"{SegmentsFolder}/Map2_Segment_02.prefab"),
            LoadSegmentAsset($"{SegmentsFolder}/Map2_Segment_03.prefab"),
            LoadSegmentAsset($"{SegmentsFolder}/Map2_Segment_04.prefab"),
            LoadSegmentAsset($"{SegmentsFolder}/Map2_Segment_05.prefab")
        };

        // Camera & CameraFollow
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.32f, 0.22f, 1f);
        camObj.transform.position = new Vector3(-12f, 1.5f, -10f);
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UniversalAdditionalCameraData>();

        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        SerializedObject followSO = new SerializedObject(follow);
        followSO.FindProperty("offset").vector3Value = new Vector3(0f, 1.8f, -10f);
        followSO.FindProperty("useBounds").boolValue = true;
        followSO.ApplyModifiedPropertiesWithoutUndo();

        // Global Light 2D across ALL sorting layers
        GameObject lightObj = new GameObject("Global Light 2D");
        Light2D light2D = lightObj.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Global;
        light2D.intensity = 1.05f;
        light2D.color = new Color(1f, 0.95f, 0.87f, 1f);
        ApplyAllSortingLayersToLight(light2D);

        // Parallax Background (Map 2 Ancient Titan Remains sky + giant buried sword/bones)
        BuildParallaxBackground(camObj.transform);

        // CoinManager & HUD
        GameObject coinObj = new GameObject("CoinManager");
        coinObj.AddComponent<CoinManager>();
        GameObject hudObj = new GameObject("PuzzleHudDisplay");
        hudObj.AddComponent<PuzzleHudDisplay>();

        // SegmentGenerator (same dynamic shuffling & camera clamping system as Map 1)
        GameObject genObj = new GameObject("SegmentGenerator");
        SegmentGenerator gen = genObj.AddComponent<SegmentGenerator>();
        SerializedObject genSO = new SerializedObject(gen);
        genSO.FindProperty("startSegment").objectReferenceValue = startSeg;
        genSO.FindProperty("endSegment").objectReferenceValue = endSeg;

        SerializedProperty normalsProp = genSO.FindProperty("normalSegments");
        normalsProp.arraySize = normalSegs.Length;
        for (int i = 0; i < normalSegs.Length; i++)
            normalsProp.GetArrayElementAtIndex(i).objectReferenceValue = normalSegs[i];

        genSO.FindProperty("startPosition").vector3Value = new Vector3(-18f, -0.96f, 0f);
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            genSO.FindProperty("player").objectReferenceValue = playerPrefab.transform;
            genSO.FindProperty("playerRb").objectReferenceValue = playerPrefab.GetComponent<Rigidbody2D>();
        }
        genSO.FindProperty("cameraFollow").objectReferenceValue = follow;
        genSO.FindProperty("allowRegenerateWithR").boolValue = false;
        genSO.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, Map2ScenePath);
    }

    private static void BuildParallaxBackground(Transform cameraTransform)
    {
        GameObject bgRoot = new GameObject("Background");
        Sprite skySp = LoadFirstSprite(Map2Bg0Path);
        Sprite ruinsSp = LoadFirstSprite(Map2Bg1Path);

        CreateParallaxStrip(bgRoot.transform, "BG_Sky", skySp, cameraTransform, parallaxFactor: 0.92f, yPos: 2.2f, sortingOrder: -20, scale: new Vector3(2.2f, 2.0f, 1f));
        CreateParallaxStrip(bgRoot.transform, "BG_TitanRuins", ruinsSp, cameraTransform, parallaxFactor: 0.78f, yPos: 0.4f, sortingOrder: -15, scale: new Vector3(2.0f, 1.85f, 1f));
    }

    private static void CreateParallaxStrip(Transform parent, string name, Sprite sprite, Transform camTransform, float parallaxFactor, float yPos, int sortingOrder, Vector3 scale)
    {
        if (sprite == null)
            return;

        GameObject layerObj = new GameObject(name);
        layerObj.transform.SetParent(parent, false);
        layerObj.transform.position = new Vector3(0f, yPos, 10f);

        ParallaxLayer pl = layerObj.AddComponent<ParallaxLayer>();
        SerializedObject plSO = new SerializedObject(pl);
        plSO.FindProperty("cameraTransform").objectReferenceValue = camTransform;
        plSO.FindProperty("parallaxFactor").floatValue = parallaxFactor;
        plSO.ApplyModifiedPropertiesWithoutUndo();

        float tileStep = sprite.bounds.size.x * scale.x;
        for (int i = -1; i <= 4; i++)
        {
            GameObject tile = new GameObject($"{name}_{i}");
            tile.transform.SetParent(layerObj.transform, false);
            tile.transform.localPosition = new Vector3(i * tileStep, 0f, 0f);
            tile.transform.localScale = scale;

            SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
        }
    }

    // =========================================================================
    // TILE & PROP HELPERS
    // =========================================================================

    private static GameObject CreateSegmentRoot(string name, float width)
    {
        GameObject root = new GameObject(name);
        MapSegment seg = root.AddComponent<MapSegment>();

        GameObject entry = new GameObject("EntryPoint");
        entry.transform.SetParent(root.transform, false);
        entry.transform.localPosition = new Vector3(0f, 0f, 0f);

        GameObject exit = new GameObject("ExitPoint");
        exit.transform.SetParent(root.transform, false);
        exit.transform.localPosition = new Vector3(width, 0f, 0f);

        seg.entryPoint = entry.transform;
        seg.exitPoint = exit.transform;
        return root;
    }

    internal static void CreateGroundSlab(Transform parent, string name, float startX, float endX, float floorTopY, int depthTiles)
    {
        float width = Mathf.Max(1.28f, endX - startX);
        float centerX = (startX + endX) * 0.5f;
        float height = depthTiles * 1.28f;

        GameObject obj = new GameObject(name);
        obj.layer = GroundLayer;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(centerX, floorTopY - height * 0.5f, 0f);

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = new Vector2(width, height);

        Sprite topTile = LoadFirstSprite(GroundMidPath);
        Sprite fillTile = LoadFirstSprite(GroundSubFillPath) ?? topTile;

        int cols = Mathf.Max(1, Mathf.CeilToInt(width / 1.28f));
        float tileW = width / cols;
        float scaleX = tileW / 1.28f;

        for (int row = 0; row < depthTiles; row++)
        {
            Sprite chosen = row == 0 ? topTile : fillTile;
            float localY = height * 0.5f - 0.64f - row * 1.28f;
            for (int c = 0; c < cols; c++)
            {
                float localX = -width * 0.5f + tileW * (c + 0.5f);
                CreateTileVisual(obj.transform, $"Tile_{row}_{c}", chosen, new Vector3(localX, localY, 0f), new Vector3(scaleX, 1f, 1f), sortingOrder: 1);
            }
        }
    }

    internal static void CreateOneWayPlatform(Transform parent, string name, float centerX, float topY, int tileCount)
    {
        tileCount = Mathf.Max(2, tileCount);
        float width = tileCount * 1.28f;

        GameObject obj = new GameObject(name);
        obj.layer = GroundLayer;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(centerX, topY - 0.58f, 0f);

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = new Vector2(width, 1.16f);
        col.usedByEffector = true;

        PlatformEffector2D effector = obj.AddComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.useOneWayGrouping = true;
        effector.surfaceArc = 170f;

        Sprite leftSp = LoadFirstSprite(PlatLeftPath);
        Sprite midSp = LoadFirstSprite(PlatMidPath);
        Sprite rightSp = LoadFirstSprite(PlatRightPath);

        for (int i = 0; i < tileCount; i++)
        {
            Sprite sp = i == 0 ? leftSp : (i == tileCount - 1 ? rightSp : midSp);
            float lx = -width * 0.5f + 0.64f + i * 1.28f;
            CreateTileVisual(obj.transform, $"PlatTile_{i}", sp, new Vector3(lx, 0f, 0f), Vector3.one, sortingOrder: 2);
        }
    }

    private static void CreateBridgePlatform(Transform parent, string name, float centerX, float topY, int tileCount)
    {
        tileCount = Mathf.Max(2, tileCount);
        const float partWidth = 0.64f;
        float width = tileCount * partWidth;

        GameObject obj = new GameObject(name);
        obj.layer = GroundLayer;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(centerX, topY - 0.13f, 0f);

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = new Vector2(width, 0.26f);
        col.usedByEffector = true;

        PlatformEffector2D effector = obj.AddComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.useOneWayGrouping = true;
        effector.surfaceArc = 170f;

        Sprite bridgeSp = LoadFirstSprite(BridgePath);
        for (int i = 0; i < tileCount; i++)
        {
            float lx = -width * 0.5f + partWidth * (i + 0.5f);
            CreateTileVisual(obj.transform, $"BridgePart_{i}", bridgeSp, new Vector3(lx, 0f, 0f), Vector3.one, sortingOrder: 2);
        }
    }

    internal static void CreateSolidBlock(Transform parent, string name, float centerX, float centerY, float width, float height)
    {
        GameObject obj = new GameObject(name);
        obj.layer = GroundLayer;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(centerX, centerY, 0f);

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = new Vector2(width, height);

        Sprite sp = LoadFirstSprite(GroundSubFillPath) ?? LoadFirstSprite(GroundMidPath);
        int cols = Mathf.Max(1, Mathf.CeilToInt(width / 1.28f));
        int rows = Mathf.Max(1, Mathf.CeilToInt(height / 1.28f));
        float tileW = width / cols;
        float tileH = height / rows;
        for (int r = 0; r < rows; r++)
        {
            float ly = -height * 0.5f + tileH * (r + 0.5f);
            for (int c = 0; c < cols; c++)
            {
                float lx = -width * 0.5f + tileW * (c + 0.5f);
                CreateTileVisual(obj.transform, $"BlockTile_{r}_{c}", sp, new Vector3(lx, ly, 0f), new Vector3(tileW / 1.28f, tileH / 1.28f, 1f), sortingOrder: 2);
            }
        }
    }

    private static void CreateSpikeTrap(Transform parent, string name, float centerX, float centerY, float width, bool usePileSprite)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(centerX, centerY, 0f);

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(width, 0.55f);

        TrapDamage trap = obj.AddComponent<TrapDamage>();
        SerializedObject trapSO = new SerializedObject(trap);
        trapSO.FindProperty("damage").intValue = 15;
        trapSO.FindProperty("damageCooldown").floatValue = 1f;
        trapSO.FindProperty("bounceUpVelocity").floatValue = 4.8f;
        trapSO.ApplyModifiedPropertiesWithoutUndo();

        Sprite sp = LoadFirstSprite(usePileSprite ? SpikePilePath : SpikeSinglePath);
        float step = usePileSprite ? 2.1f : 0.48f;
        int count = Mathf.Max(1, Mathf.RoundToInt(width / step));
        for (int i = 0; i < count; i++)
        {
            float lx = -width * 0.5f + (i + 0.5f) * (width / count);
            CreateTileVisual(obj.transform, $"SpikeVis_{i}", sp, new Vector3(lx, 0f, 0f), Vector3.one, sortingOrder: 4);
        }
    }

    private static void CreatePitHazard(Transform parent, string name, float x, float y, float width, float height, Vector2 leftSafeLocal, Vector2 rightSafeLocal)
    {
        GameObject leftAnchor = new GameObject($"{name}_SafeLeft");
        leftAnchor.transform.SetParent(parent, false);
        leftAnchor.transform.localPosition = leftSafeLocal;

        GameObject rightAnchor = new GameObject($"{name}_SafeRight");
        rightAnchor.transform.SetParent(parent, false);
        rightAnchor.transform.localPosition = rightSafeLocal;

        GameObject pitObj = new GameObject(name);
        pitObj.transform.SetParent(parent, false);
        pitObj.transform.localPosition = new Vector3(x, y, 0f);

        BoxCollider2D col = pitObj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(width, height);

        PitHazardRespawn hazard = pitObj.AddComponent<PitHazardRespawn>();
        hazard.SetSafeRespawnPoints(new[] { leftAnchor.transform, rightAnchor.transform });
    }

    internal static void PlaceProp(Transform parent, string name, string spritePath, Vector3 localPos, int sortingOrder, Color? tint = null, float scale = 1f)
    {
        Sprite sp = LoadFirstSprite(spritePath);
        if (sp == null)
            return;

        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = new Vector3(scale, scale, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingOrder = sortingOrder;
        if (tint.HasValue)
            sr.color = tint.Value;
    }

    internal static void CreateTileVisual(Transform parent, string name, Sprite sprite, Vector3 localPos, Vector3 localScale, int sortingOrder)
    {
        if (sprite == null)
            return;

        GameObject vis = new GameObject(name);
        vis.transform.SetParent(parent, false);
        vis.transform.localPosition = localPos;
        vis.transform.localScale = localScale;

        SpriteRenderer sr = vis.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
    }

    private static GameObject InstantiatePrefabChild(Transform parent, string prefabPath, Vector3 localPos, string instanceName)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            return null;

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = instanceName;
        inst.transform.SetParent(parent, false);
        inst.transform.localPosition = localPos;
        return inst;
    }

    private static MapSegment SaveSegmentPrefab(GameObject root, string prefabPath)
    {
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved != null ? saved.GetComponent<MapSegment>() : null;
    }

    private static MapSegment LoadSegmentAsset(string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        return prefab != null ? prefab.GetComponent<MapSegment>() : null;
    }

    internal static Sprite LoadFirstSprite(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null)
            return direct;

        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is Sprite sp)
                return sp;
        }
        return null;
    }

    internal static void ApplyAllSortingLayersToLight(Light2D light)
    {
        SortingLayer[] allLayers = SortingLayer.layers;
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

    internal static void RegisterSceneInBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                scenes[i].enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    internal static void EnsureFolder(string parent, string folderName)
    {
        string combined = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(combined))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
