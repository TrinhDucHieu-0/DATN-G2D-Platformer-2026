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

        SyncWanderingSwordsmanNpcIntoHubScene();
    }
    private const string ScenePath = "Assets/Scenes/SkillTreeHub.unity";
    private const string SpriteFolder = "Assets/Sprites/SkillTree";
    private const string TreeArtPath = "Assets/Sprites/SkillTree/SkillTreeArt.png";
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
    private const string GroundSpritePath = "Assets/Tile/map nhan gioi/Platformer/Cartoon_Medieval_Field_Work_Level_Set_Platformer - Ground 02.png";
    private const string PillarSpritePath = "Assets/Tile/map nhan gioi/Building/Cartoon_Medieval_Field_Work_Level_Set_Building - Pillar 01.png";
    private const string BgLayer0Path = "Assets/Tile/map nhan gioi/Background/Cartoon_Medieval_Field_Work_Level_Set_Background - Layer 00.png";
    private const string BgLayer1Path = "Assets/Tile/map nhan gioi/Background/Cartoon_Medieval_Field_Work_Level_Set_Background - Layer 01.png";
    private const string BgLayer2Path = "Assets/Tile/map nhan gioi/Background/Layer_2.png";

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
        Sprite nodeFrameSprite = GenerateNodeFrameSprite();
        Sprite nodeFillSprite = GenerateNodeFillSprite();
        Sprite portalVortexSprite = GeneratePortalVortexSprite();
        GameObject npcPrefab = BuildWanderingSwordsmanNpcAssetsAndPrefab();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        const float minX = -17.5f;
        const float maxX = 17.5f;

        // Camera & CameraFollow
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6.2f;
        cam.backgroundColor = new Color(0.04f, 0.07f, 0.12f, 1f);
        camObj.transform.position = new Vector3(0f, 2.6f, -10f);
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UniversalAdditionalCameraData>();

        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        SerializedObject followSO = new SerializedObject(follow);
        followSO.FindProperty("offset").vector3Value = new Vector3(0f, 2.2f, -10f);
        followSO.FindProperty("useBounds").boolValue = true;
        followSO.FindProperty("minX").floatValue = minX;
        followSO.FindProperty("maxX").floatValue = maxX;
        followSO.FindProperty("minY").floatValue = -2.2f;
        followSO.FindProperty("maxY").floatValue = 10.6f;
        followSO.ApplyModifiedPropertiesWithoutUndo();

        // Global Light 2D across all sorting layers
        GameObject lightObj = new GameObject("Global Light 2D");
        Light2D light2D = lightObj.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Global;
        light2D.intensity = 1.1f;
        light2D.color = new Color(0.88f, 0.96f, 1f, 1f);
        ApplyAllSortingLayersToLight(light2D);

        // EventSystem for UI buttons (SkillTree Overlay & NPC Dialogue)
        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();

        // Backdrop
        CreateBackdrop(new Color(0.10f, 0.19f, 0.28f, 1f));

        // Ground, Walls & Ceiling (Floor top = -0.96)
        CreateGroundBlock("HubFloor", new Vector3(0f, -1.6f, 0f), new Vector2(39f, 1.28f), new Color(0.56f, 0.68f, 0.74f, 1f));
        CreateGroundBlock("LeftHubWall", new Vector3(minX - 0.6f, 5.2f, 0f), new Vector2(1.2f, 14.5f), new Color(0.36f, 0.44f, 0.54f, 1f), usePillarSprite: true);
        CreateGroundBlock("RightHubWall", new Vector3(maxX + 0.6f, 5.2f, 0f), new Vector2(1.2f, 14.5f), new Color(0.36f, 0.44f, 0.54f, 1f), usePillarSprite: true);
        CreateGroundBlock("HubCeiling", new Vector3(0f, 11.4f, 0f), new Vector2(39f, 1.2f), new Color(0.36f, 0.44f, 0.54f, 1f));

        // Central Skill Tree Artwork (roots grounded cleanly at y = -0.96)
        GameObject treeRoot = new GameObject("SkillTree");
        treeRoot.transform.position = new Vector3(0f, -0.96f, 0f);
        SpriteRenderer treeSr = treeRoot.AddComponent<SpriteRenderer>();
        treeSr.sprite = treeSprite;
        treeSr.sortingOrder = 0;

        // Warm-cyan sacred heart Point Light2D & floating spirit fireflies
        CreateAccentLight(treeRoot.transform, "TreeHeartLight", new Vector3(0f, 2.95f, 0f), new Color(0.32f, 0.96f, 0.84f, 1f), 1.35f, 9.5f);
        CreateTreeFireflyParticles(treeRoot.transform);

        // One-way branch platforms aligned cleanly to the 3 tiers on Left & Right + center trunk hops
        Color branchPlatColor = new Color(0.46f, 0.25f, 0.22f, 0.92f);
        CreateGroundBlock("Branch_Left_T1", new Vector3(-3.95f, 0.72f, 0f), new Vector2(4.9f, 0.30f), branchPlatColor, usePillarSprite: true, oneWay: true);
        CreateGroundBlock("Branch_Left_T2", new Vector3(-4.40f, 2.92f, 0f), new Vector2(6.4f, 0.30f), branchPlatColor, usePillarSprite: true, oneWay: true);
        CreateGroundBlock("Branch_Left_T3", new Vector3(-4.35f, 5.06f, 0f), new Vector2(4.8f, 0.30f), branchPlatColor, usePillarSprite: true, oneWay: true);

        CreateGroundBlock("Branch_Right_T1", new Vector3(4.60f, 0.70f, 0f), new Vector2(6.2f, 0.30f), branchPlatColor, usePillarSprite: true, oneWay: true);
        CreateGroundBlock("Branch_Right_T2", new Vector3(4.45f, 2.90f, 0f), new Vector2(6.4f, 0.30f), branchPlatColor, usePillarSprite: true, oneWay: true);
        CreateGroundBlock("Branch_Right_T3", new Vector3(4.35f, 5.04f, 0f), new Vector2(4.8f, 0.30f), branchPlatColor, usePillarSprite: true, oneWay: true);

        CreateGroundBlock("TrunkBridge_Mid", new Vector3(0f, 1.85f, 0f), new Vector2(2.4f, 0.28f), branchPlatColor, usePillarSprite: true, oneWay: true);
        CreateGroundBlock("TrunkBridge_High", new Vector3(0f, 4.02f, 0f), new Vector2(2.4f, 0.28f), branchPlatColor, usePillarSprite: true, oneWay: true);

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

        // Tree Legend Labels
        CreateWorldBanner(treeRoot.transform, "TreeTitle", "CÂY KỸ NĂNG CỔ THỤ\n(Trái: Sức Mạnh | Phải: Sinh Tồn | Nhấn [TAB] mở nhanh)", new Vector3(0f, 7.25f, 0f), new Color(0.75f, 0.98f, 0.85f), 26);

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
        const int w = 896;
        const int h = 448;
        const float ppu = 50f; // 17.92w x 8.96h world units

        float[] buf = new float[w * h * 4];
        Func<Vector2, Vector2> toPx = world => new Vector2(world.x * ppu + w * 0.5f, world.y * ppu);

        // Soft behind-crown aura
        DrawSoftGlow(buf, w, h, w * 0.5f, 4.15f * ppu, 4.6f * ppu, 0.12f, 0.62f, 0.68f, 0.28f, additive: true);

        float floorOffset = 0.96f;

        // Deep back canopy clusters
        DrawLushCanopy(buf, w, h, toPx(new Vector2(0f, 6.45f + floorOffset)), 3.55f * ppu, 1.70f * ppu, 1, isBackLayer: true);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(-4.4f, 5.75f + floorOffset)), 2.70f * ppu, 1.30f * ppu, 2, isBackLayer: true);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(4.4f, 5.75f + floorOffset)), 2.70f * ppu, 1.30f * ppu, 3, isBackLayer: true);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(-4.8f, 3.55f + floorOffset)), 2.85f * ppu, 1.12f * ppu, 4, isBackLayer: true);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(4.8f, 3.55f + floorOffset)), 2.85f * ppu, 1.12f * ppu, 5, isBackLayer: true);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(-4.1f, 1.35f + floorOffset)), 2.25f * ppu, 0.90f * ppu, 6, isBackLayer: true);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(4.6f, 1.35f + floorOffset)), 2.45f * ppu, 0.94f * ppu, 7, isBackLayer: true);

        // Gnarled roots gripping the ground cleanly (clamped at y >= 0)
        DrawOrganicBark(buf, w, h, toPx(new Vector2(-0.38f, 1.15f)), toPx(new Vector2(-1.60f, 0.26f)), toPx(new Vector2(-3.40f, 0.02f)), 18f, 3.5f, withVein: true, seed: 11);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(0.38f, 1.15f)), toPx(new Vector2(1.60f, 0.26f)), toPx(new Vector2(3.40f, 0.02f)), 18f, 3.5f, withVein: true, seed: 12);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(-0.20f, 0.72f)), toPx(new Vector2(-1.20f, 0.08f)), toPx(new Vector2(-2.25f, 0.02f)), 13f, 2.5f, withVein: false, seed: 13);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(0.20f, 0.72f)), toPx(new Vector2(1.20f, 0.08f)), toPx(new Vector2(2.25f, 0.02f)), 13f, 2.5f, withVein: false, seed: 14);

        // Tapered main trunk splitting smoothly into upper crown
        DrawOrganicBark(buf, w, h, toPx(new Vector2(0f, 0.0f)), toPx(new Vector2(-0.18f, 3.35f)), toPx(new Vector2(0f, 6.75f)), 32f, 9f, withVein: true, seed: 1);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(-0.05f, 5.75f)), toPx(new Vector2(-0.95f, 6.75f)), toPx(new Vector2(-2.15f, 7.35f)), 9f, 3f, withVein: true, seed: 2);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(0.05f, 5.75f)), toPx(new Vector2(0.95f, 6.75f)), toPx(new Vector2(2.15f, 7.35f)), 9f, 3f, withVein: true, seed: 3);

        // 6 Curved Branches reaching out cleanly to node tiers + subtle twigs
        DrawOrganicBark(buf, w, h, toPx(new Vector2(-0.35f, 0.95f + floorOffset)), toPx(new Vector2(-2.7f, 0.62f + floorOffset)), toPx(new Vector2(-5.7f, 1.02f + floorOffset)), 12f, 4f, withVein: true, seed: 21);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(-0.30f, 2.75f + floorOffset)), toPx(new Vector2(-3.4f, 3.32f + floorOffset)), toPx(new Vector2(-7.1f, 3.12f + floorOffset)), 12f, 4f, withVein: true, seed: 22);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(-0.22f, 4.55f + floorOffset)), toPx(new Vector2(-2.7f, 5.72f + floorOffset)), toPx(new Vector2(-6.0f, 5.48f + floorOffset)), 11f, 3.5f, withVein: true, seed: 23);

        DrawOrganicBark(buf, w, h, toPx(new Vector2(0.35f, 0.90f + floorOffset)), toPx(new Vector2(3.5f, 0.58f + floorOffset)), toPx(new Vector2(7.1f, 1.08f + floorOffset)), 12f, 4f, withVein: true, seed: 24);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(0.30f, 2.70f + floorOffset)), toPx(new Vector2(3.4f, 3.28f + floorOffset)), toPx(new Vector2(7.1f, 3.08f + floorOffset)), 12f, 4f, withVein: true, seed: 25);
        DrawOrganicBark(buf, w, h, toPx(new Vector2(0.22f, 4.50f + floorOffset)), toPx(new Vector2(2.8f, 5.68f + floorOffset)), toPx(new Vector2(6.0f, 5.48f + floorOffset)), 11f, 3.5f, withVein: true, seed: 26);

        // Front luminous foliage canopy & starlight blossoms
        DrawLushCanopy(buf, w, h, toPx(new Vector2(0f, 6.60f + floorOffset)), 2.95f * ppu, 1.32f * ppu, 8, isBackLayer: false);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(-4.4f, 5.95f + floorOffset)), 2.30f * ppu, 1.02f * ppu, 9, isBackLayer: false);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(4.4f, 5.95f + floorOffset)), 2.30f * ppu, 1.02f * ppu, 10, isBackLayer: false);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(-4.9f, 3.70f + floorOffset)), 2.40f * ppu, 0.85f * ppu, 11, isBackLayer: false);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(4.9f, 3.70f + floorOffset)), 2.40f * ppu, 0.85f * ppu, 12, isBackLayer: false);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(-4.1f, 1.50f + floorOffset)), 1.85f * ppu, 0.68f * ppu, 13, isBackLayer: false);
        DrawLushCanopy(buf, w, h, toPx(new Vector2(4.6f, 1.50f + floorOffset)), 2.05f * ppu, 0.72f * ppu, 14, isBackLayer: false);

        // Trunk core heart glow
        DrawSoftGlow(buf, w, h, w * 0.5f, (2.05f + floorOffset) * ppu, 0.85f * ppu, 0.40f, 1.0f, 0.88f, 0.72f, additive: true);

        SaveBufferToPng(buf, w, h, TreeArtPath);
        AssetDatabase.ImportAsset(TreeArtPath, ImportAssetOptions.ForceUpdate);
        return ConfigureSpriteImporter(TreeArtPath, ppu, new Vector2(0.5f, 0.0f));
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

    private static void DrawOrganicBark(float[] buf, int w, int h, Vector2 p0, Vector2 p1, Vector2 p2, float r0, float r1, bool withVein, int seed)
    {
        const int steps = 320;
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

            float rad = Mathf.Lerp(r0, r1, t) * (1f + 0.07f * Mathf.Sin(t * 17f + seed));
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - rad - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + rad + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - rad - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + rad + 2));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > rad + 1.2f)
                        continue;

                    float edgeAlpha = SmoothStep(rad + 1.0f, rad - 1.0f, dist);
                    float cross = Mathf.Clamp01((dx * nx + dy * ny) / Mathf.Max(1f, rad) * 0.5f + 0.5f);
                    float furrow = Fbm(x * 0.07f + seed * 1.9f, y * 0.11f) * 0.7f + Fbm(t * 14f, cross * 7f) * 0.3f;
                    float shade = Mathf.Sin(cross * Mathf.PI);
                    float topRim = SmoothStep(0.62f, 0.92f, cross) * 0.24f;

                    float br = Mathf.Clamp01(0.11f + shade * 0.23f + furrow * 0.15f + topRim * 0.75f);
                    float bg = Mathf.Clamp01(0.06f + shade * 0.10f + furrow * 0.07f + topRim * 0.65f);
                    float bb = Mathf.Clamp01(0.09f + shade * 0.11f + furrow * 0.06f + topRim * 0.85f);
                    BlendPixel(buf, w, h, x, y, br, bg, bb, edgeAlpha);
                }
            }

            if (withVein && s % 2 == 0)
            {
                float wobble = Mathf.Sin(t * 16f + seed) * (rad * 0.16f);
                float vx = cx + nx * wobble;
                float vy = Mathf.Max(2f, cy + ny * wobble);
                float vr = Mathf.Max(1.6f, rad * 0.16f);
                DrawSoftGlow(buf, w, h, vx, vy, vr * 2.1f, 0.18f, 0.88f, 0.78f, 0.11f, additive: true);
                DrawSoftGlow(buf, w, h, vx, vy, vr * 0.75f, 0.65f, 1.0f, 0.94f, 0.28f, additive: true);
            }
        }
    }

    private static void DrawLushCanopy(float[] buf, int w, int h, Vector2 center, float rx, float ry, int seed, bool isBackLayer)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(center.x - rx * 1.35f));
        int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(center.x + rx * 1.35f));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(center.y - ry * 1.35f));
        int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(center.y + ry * 1.35f));

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x - center.x) / rx;
                float dy = (y - center.y) / ry;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Fbm(x * 0.045f + seed * 3.1f, y * 0.055f + seed * 1.7f);
                float detail = Fbm(x * 0.11f + seed, y * 0.11f + seed * 2.3f);

                float edgeShape = d + (n - 0.5f) * 0.55f + (detail - 0.5f) * 0.20f;
                float mask = SmoothStep(1.06f, 0.62f, edgeShape);
                if (mask <= 0.01f)
                    continue;

                float topLit = Mathf.Clamp01(0.50f + dy * 0.45f + (detail - 0.45f) * 0.55f);
                float r, g, b;
                if (isBackLayer)
                {
                    r = Mathf.Lerp(0.03f, 0.09f, topLit);
                    g = Mathf.Lerp(0.14f, 0.36f, topLit);
                    b = Mathf.Lerp(0.22f, 0.42f, topLit);
                }
                else
                {
                    r = Mathf.Lerp(0.05f, 0.22f, topLit);
                    g = Mathf.Lerp(0.26f, 0.72f, topLit);
                    b = Mathf.Lerp(0.32f, 0.68f, topLit);

                    float blossom = SmoothStep(0.68f, 0.85f, detail * 0.65f + topLit * 0.35f);
                    r = Mathf.Lerp(r, 0.78f, blossom * 0.65f);
                    g = Mathf.Lerp(g, 1.00f, blossom * 0.65f);
                    b = Mathf.Lerp(b, 0.88f, blossom * 0.65f);
                }
                BlendPixel(buf, w, h, x, y, r, g, b, mask * (isBackLayer ? 0.88f : 0.82f));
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

    private static void CreateBackdrop(Color tint)
    {
        GameObject bgRoot = new GameObject("HubBackdrop");
        bgRoot.transform.position = new Vector3(0f, 3.6f, 10f);

        string[] paths = { BgLayer0Path, BgLayer1Path, BgLayer2Path };
        for (int i = 0; i < paths.Length; i++)
        {
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            if (sp == null)
                continue;

            GameObject layer = new GameObject($"BG_Layer_{i}");
            layer.transform.SetParent(bgRoot.transform, false);
            layer.transform.localScale = new Vector3(5.8f, 5.2f, 1f);

            SpriteRenderer sr = layer.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = -20 + i * 2;
            sr.color = Color.Lerp(Color.white, tint, 0.55f);
        }
    }

    private static void CreateGroundBlock(string name, Vector3 position, Vector2 size, Color tint, bool usePillarSprite = false, bool oneWay = false)
    {
        GameObject obj = new GameObject(name);
        obj.layer = GroundLayer;
        obj.transform.position = position;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(usePillarSprite ? PillarSpritePath : GroundSpritePath);
        if (sprite != null)
        {
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
        }
        sr.color = tint;
        sr.sortingOrder = 2;

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = size;

        if (oneWay)
        {
            col.usedByEffector = true;
            PlatformEffector2D effector = obj.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.useOneWayGrouping = true;
            effector.surfaceArc = 170f;
        }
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
