using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click Editor builder for the Roguelite Skill Tree Sanctuary Hub (Assets/Scenes/SkillTreeHub.unity):
/// - Matches the user's sketch: Left Portal -> Center 6-Branch Skill Tree (15 green skill boxes) -> Right Guardian NPC.
/// - Generates persistent PNG sprites for the Skill Tree, green node frames, and Guardian NPC.
/// - Places reachable one-way branch platforms so Player can climb all 3 tiers smoothly or press TAB.
/// - Registers SkillTreeHub in EditorBuildSettings.
/// </summary>
[InitializeOnLoad]
public static class SkillTreeHubBuilderEditor
{
    static SkillTreeHubBuilderEditor()
    {
        EditorApplication.delayCall += EnsureHubExistsOnEditorLoad;
    }

    private static void EnsureHubExistsOnEditorLoad()
    {
        if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (!File.Exists(NpcPrefabPath))
        {
            BuildWanderingSwordsmanNpcAssetsAndPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        if (SceneManager.GetActiveScene().isDirty)
            return;

        if (!File.Exists(ScenePath))
        {
            BuildSkillTreeHubScene(allowSavePrompt: false);
            return;
        }

        string sceneText = File.ReadAllText(ScenePath);
        bool needsHubUpgrade = sceneText.Contains("LeftHubWall") ||
                               sceneText.Contains("HubCeiling") ||
                               sceneText.Contains("HubBackdrop") ||
                               sceneText.Contains("GuardianNPC") ||
                               !sceneText.Contains("NeonAbyssMirrorRoom") ||
                               !sceneText.Contains("HubBoundsLimiter") ||
                               !sceneText.Contains("FoliageWindSway");

        if (needsHubUpgrade)
        {
            BuildSkillTreeHubScene(allowSavePrompt: false);
            return;
        }

        SyncWanderingSwordsmanNpcIntoHubScene();
    }
    private const string ScenePath = "Assets/Scenes/SkillTreeHub.unity";
    private const string SpriteFolder = "Assets/Sprites/SkillTree";
    private const string TreeArtPath = "Assets/Sprites/SkillTree/SkillTreeArt.png";
    private const string CanopyCrownPath = "Assets/Sprites/SkillTree/CanopyCrown.png";
    private const string CanopyTuftPath = "Assets/Sprites/SkillTree/CanopyTuft.png";
    private const string NodeFramePath = "Assets/Sprites/SkillTree/SkillNodeFrame.png";
    private const string NodeFillPath = "Assets/Sprites/SkillTree/SkillNodeFill.png";
    private const string PortalVortexPath = "Assets/Sprites/SkillTree/SkillPortalVortex.png";

    private const string ZoroNpcSheetPath = "Assets/Tile/NPC/Zoro.png";
    private const string NpcAnimFolder = "Assets/Animation/NPC";
    private const string NpcIdleClipPath = "Assets/Animation/NPC/WanderingSwordsman_Idle.anim";
    private const string NpcControllerPath = "Assets/Animation/NPC/WanderingSwordsman.controller";
    private const string NpcPrefabPath = "Assets/Prefabs/NPC/WanderingSwordsmanNPC.prefab";

    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    private const string GatePrefabPath = "Assets/Prefabs/Gate.prefab";

    private const int GroundLayer = 3; // "Grounded"

    [MenuItem("Tools/Skill Tree/Build Wandering Swordsman NPC & Animations")]
    public static void BuildWanderingSwordsmanNpcMenu()
    {
        GameObject prefab = BuildWanderingSwordsmanNpcAssetsAndPrefab();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SyncWanderingSwordsmanNpcIntoHubScene();
        Debug.Log($"[SkillTreeHubBuilderEditor] Built Wandering Swordsman NPC & Idle animation ({prefab?.name}) and synced into {ScenePath}!");
    }

    [MenuItem("Tools/Skill Tree/Build Skill Tree Hub Map")]
    public static void BuildSkillTreeHubSceneMenu()
    {
        BuildSkillTreeHubScene(allowSavePrompt: true);
    }

    public static void BuildSkillTreeHubScene(bool allowSavePrompt = false)
    {
        if (allowSavePrompt && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene previousActiveScene = SceneManager.GetActiveScene();
        string previousScenePath = previousActiveScene.IsValid() ? previousActiveScene.path : string.Empty;

        EnsureFolder("Assets", "Scenes");
        EnsureFolder("Assets", "Sprites");
        EnsureFolder("Assets/Sprites", "SkillTree");

        Sprite treeSprite = GenerateTreeArtSprite();
        Sprite crownSprite = GenerateCrownCanopySprite();
        Sprite tuftSprite = GenerateBranchTuftSprite();
        Sprite nodeFrameSprite = GenerateNodeFrameSprite();
        Sprite nodeFillSprite = GenerateNodeFillSprite();
        Sprite portalVortexSprite = GeneratePortalVortexSprite();
        GameObject npcPrefab = BuildWanderingSwordsmanNpcAssetsAndPrefab();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        const float minCamX = -17.5f;
        const float maxCamX = 17.5f;

        // Camera & CameraFollow (Pitch-Black Neon Abyss style matching Puzzle maps)
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6.2f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camObj.transform.position = new Vector3(0f, 2.6f, -10f);
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UniversalAdditionalCameraData>();

        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        SerializedObject followSO = new SerializedObject(follow);
        followSO.FindProperty("offset").vector3Value = new Vector3(0f, 2.2f, -10f);
        followSO.FindProperty("useBounds").boolValue = true;
        followSO.FindProperty("minX").floatValue = minCamX;
        followSO.FindProperty("maxX").floatValue = maxCamX;
        followSO.FindProperty("minY").floatValue = -2.4f;
        followSO.FindProperty("maxY").floatValue = 12.2f;
        followSO.ApplyModifiedPropertiesWithoutUndo();

        // Global Light 2D across all sorting layers
        GameObject lightObj = new GameObject("Global Light 2D");
        Light2D light2D = lightObj.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Global;
        light2D.intensity = 1.08f;
        light2D.color = new Color(0.92f, 0.96f, 1f, 1f);
        ApplyAllSortingLayersToLight(light2D);

        // EventSystem for UI buttons (SkillTree Overlay & NPC Dialogue)
        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();

        // Pitch-Black Neon Abyss Mirror Floor (replaces stone backdrop, walls & ceiling)
        GameObject mirrorObj = new GameObject("NeonAbyssMirrorRoom");
        NeonAbyssMirrorRoom mirrorRoom = mirrorObj.AddComponent<NeonAbyssMirrorRoom>();
        SerializedObject mirrorSO = new SerializedObject(mirrorRoom);
        mirrorSO.FindProperty("floorY").floatValue = -0.96f;
        mirrorSO.FindProperty("roomCenterX").floatValue = 0f;
        mirrorSO.FindProperty("floorSpanWidth").floatValue = 140f;
        mirrorSO.FindProperty("reflectionAlpha").floatValue = 0.44f;
        mirrorSO.FindProperty("reflectionTint").floatValue = 0.88f;
        mirrorSO.FindProperty("maxReflectionHeight").floatValue = 10.5f;
        mirrorSO.FindProperty("fadeDepth").floatValue = 5.8f;
        mirrorSO.FindProperty("horizonColor").colorValue = new Color(0.28f, 0.72f, 0.98f, 0.34f);
        mirrorSO.ApplyModifiedPropertiesWithoutUndo();

        // Invisible Ground Collider (top at y = -0.96) + Player Bounds Limiter (replaces Left/Right walls & Ceiling)
        GameObject floorObj = new GameObject("HubFloor");
        floorObj.layer = GroundLayer;
        floorObj.transform.position = new Vector3(0f, -1.6f, 0f);
        BoxCollider2D floorCol = floorObj.AddComponent<BoxCollider2D>();
        floorCol.size = new Vector2(46f, 1.28f);

        GameObject boundsObj = new GameObject("HubBoundsLimiter");
        HubBoundsLimiter boundsLimiter = boundsObj.AddComponent<HubBoundsLimiter>();
        boundsLimiter.Configure(minX: -15.8f, maxX: 15.8f, minY: -1.2f, maxY: 9.4f);

        // Central Realistic Skill Tree (roots grounded cleanly at y = -0.96)
        GameObject treeRoot = new GameObject("SkillTree");
        treeRoot.transform.position = new Vector3(0f, -0.96f, 0f);
        SpriteRenderer treeSr = treeRoot.AddComponent<SpriteRenderer>();
        treeSr.sprite = treeSprite;
        treeSr.sortingOrder = 0;

        // Swaying Top & Branch Foliage Canopy Clusters (automatically reflected in mirror floor!)
        CreateSwayingCanopy(treeRoot.transform, "CanopyCrown_Center", crownSprite, new Vector3(0f, 7.10f, 0f), new Vector3(1.12f, 1.05f, 1f), sortingOrder: 3, swayAngle: 2.1f, swaySpeed: 1.15f, shiftX: 0.045f, phase: 0.0f);
        CreateSwayingCanopy(treeRoot.transform, "CanopyCrown_Left", crownSprite, new Vector3(-3.8f, 6.25f, 0f), new Vector3(0.84f, 0.82f, 1f), sortingOrder: 2, swayAngle: 2.8f, swaySpeed: 1.32f, shiftX: 0.06f, phase: 1.1f);
        CreateSwayingCanopy(treeRoot.transform, "CanopyCrown_Right", crownSprite, new Vector3(3.8f, 6.25f, 0f), new Vector3(0.84f, 0.82f, 1f), sortingOrder: 2, swayAngle: 2.8f, swaySpeed: 1.28f, shiftX: 0.06f, phase: 2.3f);

        CreateSwayingCanopy(treeRoot.transform, "CanopyTuft_LeftHigh", tuftSprite, new Vector3(-6.0f, 6.05f, 0f), new Vector3(1.0f, 1.0f, 1f), sortingOrder: 3, swayAngle: 3.3f, swaySpeed: 1.48f, shiftX: 0.075f, phase: 0.6f);
        CreateSwayingCanopy(treeRoot.transform, "CanopyTuft_RightHigh", tuftSprite, new Vector3(6.0f, 6.05f, 0f), new Vector3(-1.0f, 1.0f, 1f), sortingOrder: 3, swayAngle: 3.3f, swaySpeed: 1.44f, shiftX: 0.075f, phase: 1.9f);
        CreateSwayingCanopy(treeRoot.transform, "CanopyTuft_LeftMid", tuftSprite, new Vector3(-6.9f, 4.35f, 0f), new Vector3(0.92f, 0.92f, 1f), sortingOrder: 3, swayAngle: 3.0f, swaySpeed: 1.55f, shiftX: 0.065f, phase: 2.8f);
        CreateSwayingCanopy(treeRoot.transform, "CanopyTuft_RightMid", tuftSprite, new Vector3(6.9f, 4.35f, 0f), new Vector3(-0.92f, 0.92f, 1f), sortingOrder: 3, swayAngle: 3.0f, swaySpeed: 1.50f, shiftX: 0.065f, phase: 3.7f);
        CreateSwayingCanopy(treeRoot.transform, "CanopyTuft_LeftLow", tuftSprite, new Vector3(-5.6f, 2.35f, 0f), new Vector3(0.82f, 0.82f, 1f), sortingOrder: 3, swayAngle: 2.6f, swaySpeed: 1.62f, shiftX: 0.05f, phase: 4.4f);
        CreateSwayingCanopy(treeRoot.transform, "CanopyTuft_RightLow", tuftSprite, new Vector3(6.4f, 2.35f, 0f), new Vector3(-0.82f, 0.82f, 1f), sortingOrder: 3, swayAngle: 2.6f, swaySpeed: 1.58f, shiftX: 0.05f, phase: 5.1f);

        // Subtle sacred heart Point Light2D & floating spirit motes
        CreateAccentLight(treeRoot.transform, "TreeHeartLight", new Vector3(0f, 3.1f, 0f), new Color(0.36f, 0.96f, 0.72f, 1f), 1.15f, 9.5f);
        CreateTreeFireflyParticles(treeRoot.transform);

        // Invisible One-Way Branch Platforms aligned onto the realistic wooden branches
        CreateInvisibleOneWayBranch("Branch_Left_T1", new Vector3(-3.95f, 0.72f, 0f), new Vector2(4.9f, 0.28f));
        CreateInvisibleOneWayBranch("Branch_Left_T2", new Vector3(-4.40f, 2.92f, 0f), new Vector2(6.4f, 0.28f));
        CreateInvisibleOneWayBranch("Branch_Left_T3", new Vector3(-4.35f, 5.06f, 0f), new Vector2(4.8f, 0.28f));

        CreateInvisibleOneWayBranch("Branch_Right_T1", new Vector3(4.60f, 0.70f, 0f), new Vector2(6.2f, 0.28f));
        CreateInvisibleOneWayBranch("Branch_Right_T2", new Vector3(4.45f, 2.90f, 0f), new Vector2(6.4f, 0.28f));
        CreateInvisibleOneWayBranch("Branch_Right_T3", new Vector3(4.35f, 5.04f, 0f), new Vector2(4.8f, 0.28f));

        CreateInvisibleOneWayBranch("TrunkBridge_Mid", new Vector3(0f, 1.85f, 0f), new Vector2(2.4f, 0.26f));
        CreateInvisibleOneWayBranch("TrunkBridge_High", new Vector3(0f, 4.02f, 0f), new Vector2(2.4f, 0.26f));

        // Instantiate all 15 green skill node interactables on the tree branches
        IReadOnlyList<SkillTreeManager.SkillNodeDef> defs = SkillTreeManager.NodeDefinitions;
        for (int i = 0; i < defs.Count; i++)
        {
            SkillTreeManager.SkillNodeDef def = defs[i];
            GameObject nodeObj = new GameObject($"SkillNode_{def.id}");
            nodeObj.transform.SetParent(treeRoot.transform, false);
            nodeObj.transform.position = new Vector3(def.treeWorldPos.x, def.treeWorldPos.y, 0f);

            SpriteRenderer frameSr = nodeObj.AddComponent<SpriteRenderer>();
            frameSr.sprite = nodeFrameSprite;
            frameSr.color = new Color(0.22f, 0.90f, 0.42f, 1f);
            frameSr.sortingOrder = 6;

            GameObject fillObj = new GameObject("InnerFill");
            fillObj.transform.SetParent(nodeObj.transform, false);
            fillObj.transform.localScale = new Vector3(0.76f, 0.76f, 1f);
            SpriteRenderer fillSr = fillObj.AddComponent<SpriteRenderer>();
            fillSr.sprite = nodeFillSprite;
            fillSr.color = new Color(0.06f, 0.14f, 0.10f, 0.55f);
            fillSr.sortingOrder = 5;

            nodeObj.AddComponent<BoxCollider2D>();
            SkillTreeNodeInteractable nodeComp = nodeObj.AddComponent<SkillTreeNodeInteractable>();
            nodeComp.SetNodeId(def.id);
        }

        // Tree Legend Labels (above the swaying crown)
        CreateWorldBanner(treeRoot.transform, "TreeTitle", "CÂY KỸ NĂNG CỔ THỤ\n(Trái: Sức Mạnh | Phải: Sinh Tồn | Nhấn [TAB] mở nhanh)", new Vector3(0f, 10.35f, 0f), new Color(0.75f, 0.98f, 0.85f), 26);

        // Left: Blue Teleport Portal -> maptest
        GameObject gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath);
        if (gatePrefab != null)
        {
            GameObject portal = (GameObject)PrefabUtility.InstantiatePrefab(gatePrefab);
            portal.name = "SkillTreeExitPortal";
            portal.transform.position = new Vector3(-12.8f, 0.02f, 0f);

            SpriteRenderer portalSr = portal.GetComponentInChildren<SpriteRenderer>();
            if (portalSr != null)
                portalSr.color = new Color(0.45f, 0.88f, 1f, 1f);

            if (portalVortexSprite != null)
            {
                GameObject vortexObj = new GameObject("PortalVortexGlow");
                vortexObj.transform.SetParent(portal.transform, false);
                vortexObj.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                SpriteRenderer vsr = vortexObj.AddComponent<SpriteRenderer>();
                vsr.sprite = portalVortexSprite;
                vsr.sortingOrder = 7;
            }

            CreateAccentLight(portal.transform, "PortalLight", Vector3.zero, new Color(0.28f, 0.80f, 1f, 1f), 1.25f, 5.5f);

            PortalExit portalExit = portal.GetComponent<PortalExit>();
            if (portalExit != null)
                portalExit.SetNextScene(SkillTreeManager.DefaultRunSceneName);

            CreateWorldBanner(portal.transform, "PortalLabel", "CỔNG DỊCH CHUYỂN\n→ Bắt đầu Màn Chơi", new Vector3(0f, 2.05f, 0f), new Color(0.55f, 0.92f, 1f), 26);
        }

        // Right: Wandering Swordsman NPC (x = +12.5, grounded at y = -0.96)
        if (npcPrefab != null)
        {
            GameObject npcObj = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab);
            npcObj.name = "WanderingSwordsmanNPC";
            npcObj.transform.position = new Vector3(12.5f, -0.96f, 0f);
        }

        // HUD & CoinManager
        GameObject hudObj = new GameObject("PuzzleHudDisplay");
        hudObj.AddComponent<PuzzleHudDisplay>();
        GameObject coinObj = new GameObject("CoinManager");
        coinObj.AddComponent<CoinManager>();

        // Player Spawn between Left Portal and Tree Base
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(-8.8f, -0.20f, 0f);
        }

        EditorSceneManager.SaveScene(scene, ScenePath);
        RegisterSceneInBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (!allowSavePrompt && !string.IsNullOrEmpty(previousScenePath) && previousScenePath != ScenePath && File.Exists(previousScenePath))
        {
            EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }

        Debug.Log($"[SkillTreeHubBuilderEditor] Built {ScenePath} and registered in Build Settings!");
    }

    // =========================================================================
    // PROCEDURAL ART GENERATION (Saved as persistent PNG sprites)
    // =========================================================================

    private static Sprite GenerateTreeArtSprite()
    {
        const int w = 960;
        const int h = 480;
        const float ppu = 52f; // 18.46w x 9.23h world units

        float[] buf = new float[w * h * 4];
        Func<Vector2, Vector2> toPx = world => new Vector2(world.x * ppu + w * 0.5f, world.y * ppu);

        float floorOffset = 0.96f;

        // Gnarled oak roots firmly anchored on the floor plane (y >= 0)
        DrawNaturalBark(buf, w, h, toPx(new Vector2(-0.35f, 1.30f)), toPx(new Vector2(-1.55f, 0.28f)), toPx(new Vector2(-3.55f, 0.02f)), 22f, 4f, seed: 11, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(0.35f, 1.30f)), toPx(new Vector2(1.55f, 0.28f)), toPx(new Vector2(3.55f, 0.02f)), 22f, 4f, seed: 12, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(-0.18f, 0.85f)), toPx(new Vector2(-1.10f, 0.12f)), toPx(new Vector2(-2.25f, 0.02f)), 15f, 3f, seed: 13, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(0.18f, 0.85f)), toPx(new Vector2(1.10f, 0.12f)), toPx(new Vector2(2.25f, 0.02f)), 15f, 3f, seed: 14, mossTop: true);

        // Ancient trunk splitting organically into upper crown boughs
        DrawNaturalBark(buf, w, h, toPx(new Vector2(0f, 0f)), toPx(new Vector2(-0.22f, 3.30f)), toPx(new Vector2(0.05f, 6.45f)), 34f, 12f, seed: 1, mossTop: false);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(-0.08f, 5.65f)), toPx(new Vector2(-1.20f, 6.95f)), toPx(new Vector2(-2.85f, 7.65f)), 12f, 3.8f, seed: 2, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(0.08f, 5.65f)), toPx(new Vector2(1.20f, 6.95f)), toPx(new Vector2(2.85f, 7.65f)), 12f, 3.8f, seed: 3, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(0.02f, 6.10f)), toPx(new Vector2(0.15f, 7.20f)), toPx(new Vector2(-0.20f, 8.20f)), 8.5f, 2.8f, seed: 4, mossTop: true);

        // 6 Curved Main Branches + natural sub-twigs aligned cleanly to gameplay tiers
        DrawNaturalBark(buf, w, h, toPx(new Vector2(-0.38f, 0.94f + floorOffset)), toPx(new Vector2(-2.7f, 0.59f + floorOffset)), toPx(new Vector2(-5.8f, 1.09f + floorOffset)), 13f, 4.2f, seed: 21, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(-3.6f, 0.74f + floorOffset)), toPx(new Vector2(-4.7f, 1.24f + floorOffset)), toPx(new Vector2(-5.5f, 1.64f + floorOffset)), 5f, 2f, seed: 31, mossTop: true);

        DrawNaturalBark(buf, w, h, toPx(new Vector2(-0.32f, 2.79f + floorOffset)), toPx(new Vector2(-3.4f, 3.29f + floorOffset)), toPx(new Vector2(-7.1f, 3.09f + floorOffset)), 13f, 4.2f, seed: 22, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(-4.5f, 3.19f + floorOffset)), toPx(new Vector2(-5.8f, 3.74f + floorOffset)), toPx(new Vector2(-6.7f, 4.04f + floorOffset)), 5f, 2f, seed: 32, mossTop: true);

        DrawNaturalBark(buf, w, h, toPx(new Vector2(-0.22f, 4.54f + floorOffset)), toPx(new Vector2(-2.7f, 5.69f + floorOffset)), toPx(new Vector2(-6.0f, 5.44f + floorOffset)), 12f, 3.8f, seed: 23, mossTop: true);

        DrawNaturalBark(buf, w, h, toPx(new Vector2(0.38f, 0.89f + floorOffset)), toPx(new Vector2(3.5f, 0.56f + floorOffset)), toPx(new Vector2(7.1f, 1.12f + floorOffset)), 13f, 4.2f, seed: 24, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(4.4f, 0.79f + floorOffset)), toPx(new Vector2(5.6f, 1.29f + floorOffset)), toPx(new Vector2(6.4f, 1.69f + floorOffset)), 5f, 2f, seed: 34, mossTop: true);

        DrawNaturalBark(buf, w, h, toPx(new Vector2(0.32f, 2.74f + floorOffset)), toPx(new Vector2(3.4f, 3.24f + floorOffset)), toPx(new Vector2(7.1f, 3.04f + floorOffset)), 13f, 4.2f, seed: 25, mossTop: true);
        DrawNaturalBark(buf, w, h, toPx(new Vector2(4.6f, 3.14f + floorOffset)), toPx(new Vector2(5.8f, 3.69f + floorOffset)), toPx(new Vector2(6.7f, 3.99f + floorOffset)), 5f, 2f, seed: 35, mossTop: true);

        DrawNaturalBark(buf, w, h, toPx(new Vector2(0.22f, 4.49f + floorOffset)), toPx(new Vector2(2.8f, 5.64f + floorOffset)), toPx(new Vector2(6.0f, 5.44f + floorOffset)), 12f, 3.8f, seed: 26, mossTop: true);

        SaveBufferToPng(buf, w, h, TreeArtPath);
        AssetDatabase.ImportAsset(TreeArtPath, ImportAssetOptions.ForceUpdate);
        return ConfigureSpriteImporter(TreeArtPath, ppu, new Vector2(0.5f, 0.0f));
    }

    private static Sprite GenerateCrownCanopySprite()
    {
        const int w = 520;
        const int h = 250;
        const float ppu = 64f;
        float[] buf = new float[w * h * 4];

        DrawLeafCluster(buf, w, h, w * 0.50f, h * 0.56f, 175f, 82f, 260, seed: 101);
        DrawLeafCluster(buf, w, h, w * 0.28f, h * 0.44f, 115f, 58f, 150, seed: 102);
        DrawLeafCluster(buf, w, h, w * 0.72f, h * 0.44f, 115f, 58f, 150, seed: 103);

        SaveBufferToPng(buf, w, h, CanopyCrownPath);
        AssetDatabase.ImportAsset(CanopyCrownPath, ImportAssetOptions.ForceUpdate);
        return ConfigureSpriteImporter(CanopyCrownPath, ppu, new Vector2(0.5f, 0.28f));
    }

    private static Sprite GenerateBranchTuftSprite()
    {
        const int w = 280;
        const int h = 170;
        const float ppu = 64f;
        float[] buf = new float[w * h * 4];

        DrawLeafCluster(buf, w, h, w * 0.50f, h * 0.52f, 102f, 54f, 145, seed: 201);

        SaveBufferToPng(buf, w, h, CanopyTuftPath);
        AssetDatabase.ImportAsset(CanopyTuftPath, ImportAssetOptions.ForceUpdate);
        return ConfigureSpriteImporter(CanopyTuftPath, ppu, new Vector2(0.5f, 0.35f));
    }

    private static Sprite GenerateNodeFrameSprite()
    {
        const int n = 80;
        float[] buf = new float[n * n * 4];
        float c = (n - 1) * 0.5f;
        float half = 34f;

        DrawSoftGlow(buf, n, n, c, c, 39f, 0.18f, 0.95f, 0.62f, 0.35f, additive: true);

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float ax = Mathf.Abs(dx);
                float ay = Mathf.Abs(dy);
                if (ax + ay > half * 1.62f)
                    continue;

                float edgeDist = Mathf.Min(half - ax, half - ay);
                float chamfDist = half * 1.62f - (ax + ay);
                float d = Mathf.Min(edgeDist, chamfDist);
                if (d < 0f)
                    continue;

                if (d <= 2.5f)
                {
                    BlendPixel(buf, n, n, x, y, 0.95f, 0.86f, 0.45f, 0.98f);
                }
                else if (d <= 7.5f)
                {
                    float bevel = 0.72f + 0.28f * (dy / half);
                    BlendPixel(buf, n, n, x, y, 0.24f * bevel, 0.95f * bevel, 0.62f * bevel, 0.98f);
                }
                else if (d <= 9.0f)
                {
                    BlendPixel(buf, n, n, x, y, 0.88f, 1.0f, 0.86f, 0.92f);
                }
            }
        }

        SaveBufferToPng(buf, n, n, NodeFramePath);
        AssetDatabase.ImportAsset(NodeFramePath, ImportAssetOptions.ForceUpdate);
        return ConfigureSpriteImporter(NodeFramePath, 80f, new Vector2(0.5f, 0.5f));
    }

    private static Sprite GenerateNodeFillSprite()
    {
        const int n = 64;
        float[] buf = new float[n * n * 4];
        float c = (n - 1) * 0.5f;
        float half = 28f;

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float ax = Mathf.Abs(dx);
                float ay = Mathf.Abs(dy);
                if (ax + ay > half * 1.62f || ax > half || ay > half)
                    continue;

                float radial = Mathf.Sqrt(dx * dx + dy * dy) / half;
                float facet = Mathf.Clamp01(1.05f - radial * 0.48f);
                BlendPixel(buf, n, n, x, y, facet, facet, facet, 0.96f);
            }
        }

        SaveBufferToPng(buf, n, n, NodeFillPath);
        AssetDatabase.ImportAsset(NodeFillPath, ImportAssetOptions.ForceUpdate);
        return ConfigureSpriteImporter(NodeFillPath, 76f, new Vector2(0.5f, 0.5f));
    }

    public static GameObject BuildWanderingSwordsmanNpcAssetsAndPrefab()
    {
        EnsureFolder("Assets", "Animation");
        EnsureFolder("Assets/Animation", "NPC");
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets/Prefabs", "NPC");

        Sprite[] frames = ConfigureZoroNpcSprites();
        if (frames.Length == 0)
        {
            Debug.LogWarning("[SkillTreeHubBuilderEditor] Không tìm thấy sprite NPC trong " + ZoroNpcSheetPath);
            return null;
        }

        // Smooth ping-pong breathing cycle (0 -> 1 -> 2 -> 3 -> 2 -> 1) at 8 FPS so Idle loops crisply
        List<Sprite> pingPong = new List<Sprite>();
        for (int i = 0; i < frames.Length; i++)
            pingPong.Add(frames[i]);
        for (int i = frames.Length - 2; i >= 1; i--)
            pingPong.Add(frames[i]);

        AnimationClip idleClip = CreateOrUpdateSpriteClip(NpcIdleClipPath, pingPong.ToArray(), frameRate: 8f, loop: true);

        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(NpcControllerPath);
        if (ctrl == null)
        {
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(NpcControllerPath);
        }
        else if (ctrl.layers.Length > 0 && ctrl.layers[0].stateMachine != null)
        {
            AnimatorStateMachine oldSm = ctrl.layers[0].stateMachine;
            foreach (ChildAnimatorState child in oldSm.states)
                oldSm.RemoveState(child.state);
        }

        if (ctrl.layers.Length == 0)
            ctrl.AddLayer("Base Layer");

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle", new Vector3(260f, 80f, 0f));
        idleState.motion = idleClip;
        sm.defaultState = idleState;
        EditorUtility.SetDirty(ctrl);

        bool loadedExisting = File.Exists(NpcPrefabPath);
        GameObject root = loadedExisting
            ? PrefabUtility.LoadPrefabContents(NpcPrefabPath)
            : new GameObject("WanderingSwordsmanNPC");

        SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
        if (sr == null) sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.flipX = true; // Standing on right side looking left toward Player & Tree
        sr.sortingOrder = 8;

        Animator anim = root.GetComponent<Animator>();
        if (anim == null) anim = root.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;

        BoxCollider2D col = root.GetComponent<BoxCollider2D>();
        if (col == null) col = root.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.4f, 2.6f);
        col.offset = new Vector2(0f, 0.85f);

        if (root.GetComponent<SkillTreeNpc>() == null)
            root.AddComponent<SkillTreeNpc>();

        if (root.transform.Find("NpcAmbientLight") == null)
            CreateAccentLight(root.transform, "NpcAmbientLight", new Vector3(0f, 1.05f, 0f), new Color(0.48f, 1f, 0.82f, 1f), 0.78f, 4.2f);

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, NpcPrefabPath, out bool saveOk);
        if (!saveOk)
            Debug.LogError($"[SkillTreeHubBuilderEditor] Failed to save prefab at {NpcPrefabPath}");

        if (loadedExisting)
            PrefabUtility.UnloadPrefabContents(root);
        else
            UnityEngine.Object.DestroyImmediate(root);

        return savedPrefab;
    }

    private static void SyncWanderingSwordsmanNpcIntoHubScene()
    {
        if (!File.Exists(ScenePath))
            return;

        string prefabGuid = AssetDatabase.AssetPathToGUID(NpcPrefabPath);
        string sceneText = File.ReadAllText(ScenePath);
        bool needsSync = sceneText.Contains("GuardianNPC") ||
                         string.IsNullOrEmpty(prefabGuid) ||
                         !sceneText.Contains(prefabGuid);

        if (!needsSync)
            return;

        GameObject npcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefabPath);
        if (npcPrefab == null)
            npcPrefab = BuildWanderingSwordsmanNpcAssetsAndPrefab();

        if (npcPrefab == null)
            return;

        Scene previousActive = SceneManager.GetActiveScene();
        string previousPath = previousActive.IsValid() ? previousActive.path : string.Empty;
        bool openedTemp = previousPath != ScenePath;

        Scene hubScene = openedTemp
            ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
            : previousActive;

        bool modified = false;
        GameObject oldGuardian = GameObject.Find("GuardianNPC");
        if (oldGuardian != null)
        {
            UnityEngine.Object.DestroyImmediate(oldGuardian);
            modified = true;
        }

        // Remove any incomplete/empty WanderingSwordsmanNPC left without Animator or SkillTreeNpc
        GameObject existingSwordsman = null;
        foreach (GameObject rootGo in hubScene.GetRootGameObjects())
        {
            if (rootGo.name == "WanderingSwordsmanNPC")
            {
                bool isValid = rootGo.GetComponent<Animator>() != null &&
                               rootGo.GetComponent<SpriteRenderer>() != null &&
                               rootGo.GetComponent<SkillTreeNpc>() != null &&
                               PrefabUtility.GetCorrespondingObjectFromSource(rootGo) == npcPrefab;
                if (!isValid)
                {
                    UnityEngine.Object.DestroyImmediate(rootGo);
                    modified = true;
                }
                else
                {
                    existingSwordsman = rootGo;
                }
            }
        }

        if (existingSwordsman == null)
        {
            GameObject npcObj = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab, hubScene);
            npcObj.name = "WanderingSwordsmanNPC";
            npcObj.transform.position = new Vector3(12.5f, -0.96f, 0f);
            modified = true;
        }

        if (modified)
        {
            EditorSceneManager.MarkSceneDirty(hubScene);
            EditorSceneManager.SaveScene(hubScene, ScenePath);
            Debug.Log("[SkillTreeHubBuilderEditor] Updated SkillTreeHub.unity with animated WanderingSwordsmanNPC (Zoro)!");
        }

        if (openedTemp && !string.IsNullOrEmpty(previousPath) && File.Exists(previousPath))
            EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
    }

    private static Sprite[] ConfigureZoroNpcSprites()
    {
        TextureImporter importer = AssetImporter.GetAtPath(ZoroNpcSheetPath) as TextureImporter;
        if (importer == null)
            return Array.Empty<Sprite>();

        bool needsReimport = importer.textureType != TextureImporterType.Sprite ||
                             importer.spriteImportMode != SpriteImportMode.Multiple ||
                             importer.filterMode != FilterMode.Point ||
                             importer.textureCompression != TextureImporterCompression.Uncompressed ||
                             Mathf.Abs(importer.spritePixelsPerUnit - 54f) > 0.01f;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.spritePixelsPerUnit = 54f;

        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (dataProvider != null)
        {
            dataProvider.InitSpriteEditorDataProvider();
            SpriteRect[] rects = dataProvider.GetSpriteRects();
            bool pivotChanged = false;
            if (rects != null && rects.Length > 0)
            {
                for (int i = 0; i < rects.Length; i++)
                {
                    if (rects[i].alignment != SpriteAlignment.Custom ||
                        Vector2.Distance(rects[i].pivot, new Vector2(0.5f, 0f)) > 0.002f)
                    {
                        rects[i].alignment = SpriteAlignment.Custom;
                        rects[i].pivot = new Vector2(0.5f, 0f);
                        pivotChanged = true;
                    }
                }
                if (pivotChanged)
                {
                    dataProvider.SetSpriteRects(rects);
                    dataProvider.Apply();
                    needsReimport = true;
                }
            }
        }

        if (needsReimport)
            importer.SaveAndReimport();

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(ZoroNpcSheetPath);
        List<Sprite> sprites = new List<Sprite>();
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite sp)
                sprites.Add(sp);
        }
        sprites.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return sprites.ToArray();
    }

    private static AnimationClip CreateOrUpdateSpriteClip(string clipPath, Sprite[] sprites, float frameRate, bool loop)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        bool isNew = clip == null;
        if (isNew)
            clip = new AnimationClip();

        clip.frameRate = frameRate;

        EditorCurveBinding binding = new EditorCurveBinding
        {
            type = typeof(SpriteRenderer),
            path = string.Empty,
            propertyName = "m_Sprite"
        };

        if (sprites != null && sprites.Length > 0)
        {
            ObjectReferenceKeyframe[] keyframes = new ObjectReferenceKeyframe[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i / frameRate,
                    value = sprites[i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew)
            AssetDatabase.CreateAsset(clip, clipPath);
        else
            EditorUtility.SetDirty(clip);

        return clip;
    }

    private static Sprite GeneratePortalVortexSprite()
    {
        const int w = 128;
        const int h = 192;
        float[] buf = new float[w * h * 4];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float rx = 44f;
        float ry = 78f;

        DrawSoftGlow(buf, w, h, cx, cy, 86f, 0.18f, 0.70f, 1.0f, 0.50f, additive: true);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = (x - cx) / rx;
                float dy = (y - cy) / ry;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 1.22f)
                    continue;

                float ang = Mathf.Atan2(dy, dx);
                float swirl = 0.5f + 0.5f * Mathf.Sin(r * 10f - ang * 3f);
                float ring = SmoothStep(1.12f, 0.86f, r) * SmoothStep(0.35f, 0.88f, r);
                float core = SmoothStep(0.80f, 0.0f, r) * (0.45f + 0.55f * swirl);
                float a = Mathf.Clamp01(ring * 0.92f + core * 0.72f);
                BlendPixel(buf, w, h, x, y, Mathf.Lerp(0.22f, 0.85f, core), Mathf.Lerp(0.75f, 0.98f, core), 1.0f, a, additive: true);
            }
        }

        SaveBufferToPng(buf, w, h, PortalVortexPath);
        AssetDatabase.ImportAsset(PortalVortexPath, ImportAssetOptions.ForceUpdate);
        return ConfigureSpriteImporter(PortalVortexPath, 68f, new Vector2(0.5f, 0.5f));
    }

    private static void DrawNaturalBark(float[] buf, int w, int h, Vector2 p0, Vector2 p1, Vector2 p2, float r0, float r1, int seed, bool mossTop)
    {
        const int steps = 380;
        for (int s = 0; s <= steps; s++)
        {
            float t = s / (float)steps;
            float omt = 1f - t;
            float cx = omt * omt * p0.x + 2f * omt * t * p1.x + t * t * p2.x;
            float cy = omt * omt * p0.y + 2f * omt * t * p1.y + t * t * p2.y;
            float tx = 2f * omt * (p1.x - p0.x) + 2f * t * (p2.x - p1.x);
            float ty = 2f * omt * (p1.y - p0.y) + 2f * t * (p2.y - p1.y);
            float len = Mathf.Max(0.001f, Mathf.Sqrt(tx * tx + ty * ty));
            float nx = -ty / len;
            float ny = tx / len;
            if (ny < 0f)
            {
                nx = -nx;
                ny = -ny;
            }

            float knot = 1f + 0.10f * Mathf.Sin(t * 19f + seed * 1.7f) + 0.05f * Mathf.Cos(t * 37f + seed);
            float rad = Mathf.Lerp(r0, r1, t) * knot;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - rad - 3));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + rad + 3));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - rad - 3));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + rad + 3));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float edgeRough = (Noise2(x * 0.25f + seed, y * 0.25f) - 0.5f) * 2.0f;
                    if (dist > rad + 1.2f + edgeRough)
                        continue;

                    float edgeAlpha = SmoothStep(rad + 1.0f + edgeRough, rad - 1.0f + edgeRough, dist);
                    float across = Mathf.Clamp01((dx * nx + dy * ny) / Mathf.Max(1f, rad) * 0.5f + 0.5f);

                    // Deep vertical/axial oak wood bark cracks & ridges
                    float barkGrain = Fbm(t * 18f + across * 2.5f + seed, across * 9.5f);
                    float crack = SmoothStep(0.38f, 0.22f, barkGrain);
                    float ridge = SmoothStep(0.55f, 0.78f, barkGrain);

                    float lightSide = SmoothStep(0.15f, 0.88f, across) * 0.75f + 0.25f;
                    float br = Mathf.Clamp01(Mathf.Lerp(0.09f, 0.34f, lightSide) + ridge * 0.11f - crack * 0.08f);
                    float bg = Mathf.Clamp01(Mathf.Lerp(0.06f, 0.23f, lightSide) + ridge * 0.08f - crack * 0.05f);
                    float bb = Mathf.Clamp01(Mathf.Lerp(0.05f, 0.16f, lightSide) + ridge * 0.05f - crack * 0.04f);

                    if (mossTop && across > 0.65f)
                    {
                        float mossN = Fbm(x * 0.12f + seed * 3f, y * 0.12f);
                        float mossMask = SmoothStep(0.54f, 0.74f, mossN) * SmoothStep(0.65f, 0.88f, across);
                        br = Mathf.Lerp(br, 0.14f, mossMask * 0.75f);
                        bg = Mathf.Lerp(bg, 0.34f, mossMask * 0.75f);
                        bb = Mathf.Lerp(bb, 0.18f, mossMask * 0.75f);
                    }

                    BlendPixel(buf, w, h, x, y, br, bg, bb, edgeAlpha);
                }
            }
        }
    }

    private static void DrawLeafCluster(float[] buf, int w, int h, float cx, float cy, float rx, float ry, int count, int seed)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Hash2(i, seed * 11) * Mathf.PI * 2f;
            float rad = Mathf.Sqrt(Hash2(i + 7, seed * 19));
            float px = cx + Mathf.Cos(a) * rx * rad;
            float py = cy + Mathf.Sin(a) * ry * rad;
            float ny = (py - cy) / Mathf.Max(1f, ry);
            float shade = Mathf.Clamp01(0.35f + ny * 0.55f + (Hash2(i, seed * 3) - 0.5f) * 0.25f);
            float leafAng = a + (Hash2(i + 13, seed) - 0.5f) * 0.9f;
            float leafLen = Mathf.Lerp(8.5f, 14.5f, Hash2(i, seed * 23));
            float leafWid = leafLen * 0.46f;
            DrawLeaf(buf, w, h, px, py, leafAng, leafLen, leafWid, shade);
        }
    }

    private static void DrawLeaf(float[] buf, int w, int h, float lx, float ly, float angle, float len, float wid, float shade)
    {
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        int r = Mathf.CeilToInt(Mathf.Max(len, wid) + 2f);
        int x0 = Mathf.Max(0, Mathf.FloorToInt(lx) - r);
        int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(lx) + r);
        int y0 = Mathf.Max(0, Mathf.FloorToInt(ly) - r);
        int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(ly) + r);

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - lx;
                float dy = y - ly;
                float u = (dx * cos + dy * sin) / len;
                float v = (-dx * sin + dy * cos) / wid;
                float profile = Mathf.Max(0.01f, 1f - u * u);
                float d = Mathf.Abs(v) / profile;
                if (Mathf.Abs(u) > 1.05f || d > 1.15f)
                    continue;

                float alpha = SmoothStep(1.12f, 0.78f, d) * SmoothStep(1.04f, 0.84f, Mathf.Abs(u));
                if (alpha <= 0.01f)
                    continue;

                float vein = SmoothStep(0.18f, 0.0f, Mathf.Abs(v)) * 0.16f;
                float tipLit = Mathf.Clamp01(0.45f + u * 0.35f + shade * 0.45f);
                float cr = Mathf.Clamp01(Mathf.Lerp(0.05f, 0.24f, tipLit) + vein * 0.4f);
                float cg = Mathf.Clamp01(Mathf.Lerp(0.18f, 0.56f, tipLit) + vein * 0.7f);
                float cb = Mathf.Clamp01(Mathf.Lerp(0.11f, 0.28f, tipLit) + vein * 0.3f);
                BlendPixel(buf, w, h, x, y, cr, cg, cb, alpha * 0.96f);
            }
        }
    }

    private static void DrawSoftGlow(float[] buf, int w, int h, float cx, float cy, float radius, float r, float g, float b, float peakAlpha, bool additive)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius));
        int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius));
        int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) / radius;
                if (d >= 1f)
                    continue;

                float falloff = Mathf.Pow(1f - d, 2.3f) * peakAlpha;
                BlendPixel(buf, w, h, x, y, r, g, b, falloff, additive);
            }
        }
    }

    private static void BlendPixel(float[] buf, int w, int h, int x, int y, float r, float g, float b, float a, bool additive = false)
    {
        if (x < 0 || x >= w || y < 0 || y >= h || a <= 0.001f)
            return;

        int idx = (y * w + x) * 4;
        if (additive)
        {
            buf[idx] = Mathf.Min(1f, buf[idx] + r * a);
            buf[idx + 1] = Mathf.Min(1f, buf[idx + 1] + g * a);
            buf[idx + 2] = Mathf.Min(1f, buf[idx + 2] + b * a);
            buf[idx + 3] = Mathf.Min(1f, Mathf.Max(buf[idx + 3], a));
        }
        else
        {
            float dstA = buf[idx + 3];
            float outA = a + dstA * (1f - a);
            if (outA > 0.0001f)
            {
                buf[idx] = (r * a + buf[idx] * dstA * (1f - a)) / outA;
                buf[idx + 1] = (g * a + buf[idx + 1] * dstA * (1f - a)) / outA;
                buf[idx + 2] = (b * a + buf[idx + 2] * dstA * (1f - a)) / outA;
                buf[idx + 3] = outA;
            }
        }
    }

    private static void SaveBufferToPng(float[] buf, int w, int h, string path)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[w * h];
        for (int i = 0; i < w * h; i++)
        {
            int idx = i * 4;
            pixels[i] = new Color32(
                (byte)Mathf.RoundToInt(Mathf.Clamp01(buf[idx]) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(buf[idx + 1]) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(buf[idx + 2]) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(buf[idx + 3]) * 255f)
            );
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static float Hash2(int ix, int iy)
    {
        float n = Mathf.Sin(ix * 127.1f + iy * 311.7f) * 43758.5453f;
        return n - Mathf.Floor(n);
    }

    private static float Noise2(float x, float y)
    {
        int ix = Mathf.FloorToInt(x);
        int iy = Mathf.FloorToInt(y);
        float fx = x - ix;
        float fy = y - iy;
        float ux = fx * fx * (3f - 2f * fx);
        float uy = fy * fy * (3f - 2f * fy);
        return Mathf.Lerp(Mathf.Lerp(Hash2(ix, iy), Hash2(ix + 1, iy), ux), Mathf.Lerp(Hash2(ix, iy + 1), Hash2(ix + 1, iy + 1), ux), uy);
    }

    private static float Fbm(float x, float y)
    {
        return 0.55f * Noise2(x, y) + 0.30f * Noise2(x * 2.09f, y * 2.03f) + 0.15f * Noise2(x * 4.21f, y * 4.17f);
    }

    private static void CreateAccentLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float radius)
    {
        GameObject lightObj = new GameObject(name);
        lightObj.transform.SetParent(parent, false);
        lightObj.transform.localPosition = localPos;

        Light2D light = lightObj.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightOuterRadius = radius;
        light.pointLightInnerRadius = radius * 0.25f;
        ApplyAllSortingLayersToLight(light);
    }

    private static void CreateTreeFireflyParticles(Transform parent)
    {
        GameObject psObj = new GameObject("TreeSpiritFireflies");
        psObj.transform.SetParent(parent, false);
        psObj.transform.localPosition = new Vector3(0f, 3.6f, 0f);

        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 4.5f;
        main.startSpeed = 0.22f;
        main.startSize = 0.12f;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 1f, 0.85f, 0.85f), new Color(0.75f, 0.96f, 1f, 0.90f));
        main.maxParticles = 45;

        var emission = ps.emission;
        emission.rateOverTime = 9f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(14f, 6.8f, 0.1f);

        ParticleSystemRenderer pr = psObj.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.sortingOrder = 9;
            Material defaultMat = AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
            if (defaultMat != null)
                pr.sharedMaterial = defaultMat;
        }
    }

    private static Sprite ConfigureSpriteImporter(string path, float ppu, Vector2 pivot)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // =========================================================================
    // SCENE HELPERS
    // =========================================================================

    private static void CreateWorldBanner(Transform parent, string name, string text, Vector3 localPos, Color color, int fontSize)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = Vector3.one * 0.1f;

        TextMesh tm = obj.AddComponent<TextMesh>();
        tm.text = text;
        tm.anchor = TextAnchor.LowerCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontSize = fontSize;
        tm.characterSize = 0.85f;
        tm.color = color;
        tm.font = PuzzleUIFactory.GetDefaultFont();

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sortingOrder = 22;
            if (tm.font != null)
                mr.sharedMaterial = tm.font.material;
        }
    }

    private static void CreateSwayingCanopy(
        Transform parent,
        string name,
        Sprite sprite,
        Vector3 localPos,
        Vector3 localScale,
        int sortingOrder,
        float swayAngle,
        float swaySpeed,
        float shiftX,
        float phase)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = localScale;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;

        FoliageWindSway sway = obj.AddComponent<FoliageWindSway>();
        sway.Configure(swayAngle, swaySpeed, shiftX, phase);
    }

    private static void CreateInvisibleOneWayBranch(string name, Vector3 position, Vector2 size)
    {
        GameObject obj = new GameObject(name);
        obj.layer = GroundLayer;
        obj.transform.position = position;

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = size;
        col.usedByEffector = true;

        PlatformEffector2D effector = obj.AddComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.useOneWayGrouping = true;
        effector.surfaceArc = 170f;
    }

    private static void ApplyAllSortingLayersToLight(Light2D light)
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

    private static void RegisterSceneInBuildSettings(string scenePath)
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

    private static void EnsureFolder(string parent, string folderName)
    {
        string combined = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(combined))
            AssetDatabase.CreateFolder(parent, folderName);
    }
}
