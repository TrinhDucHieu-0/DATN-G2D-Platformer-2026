using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor utility to generate PuzzleGate prefabs, persistent puzzle sprites,
/// the 3 Puzzle Map scenes, place a PuzzleGate in maptest, and register all scenes in Build Settings.
/// </summary>
public static class PuzzleBuilderEditor
{
    private const string GatePrefabPath = "Assets/Prefabs/Gate.prefab";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    private const string PuzzleGatePrefabPath = "Assets/Prefabs/PuzzleGate.prefab";
    private const string PuzzleReturnGatePrefabPath = "Assets/Prefabs/PuzzleReturnGate.prefab";

    private const string GroundSpritePath = "Assets/Tile/map nhan gioi/Platformer/Cartoon_Medieval_Field_Work_Level_Set_Platformer - Ground 02.png";
    private const string PillarSpritePath = "Assets/Tile/map nhan gioi/Building/Cartoon_Medieval_Field_Work_Level_Set_Building - Pillar 01.png";
    private const string BgLayer0Path = "Assets/Tile/map nhan gioi/Background/Cartoon_Medieval_Field_Work_Level_Set_Background - Layer 00.png";
    private const string BgLayer1Path = "Assets/Tile/map nhan gioi/Background/Cartoon_Medieval_Field_Work_Level_Set_Background - Layer 01.png";
    private const string BgLayer2Path = "Assets/Tile/map nhan gioi/Background/Layer_2.png";

    private const string PuzzleSquareSpritePath = "Assets/Sprites/Puzzle/PuzzleSquare.png";
    private const string FishingScenePath = "Assets/Scenes/Puzzles/Puzzle_Fishing.unity";
    private const string PianoScenePath = "Assets/Scenes/Puzzles/Puzzle_Piano.unity";
    private const string MusicScenePath = "Assets/Scenes/Puzzles/Puzzle_Music.unity";
    private const string MapTestScenePath = "Assets/Scenes/maptest.unity";
    private const string Map1ScenePath = "Assets/Scenes/Map1.unity";

    private const int GroundLayer = 3; // "Grounded" in TagManager

    [MenuItem("Tools/Puzzle/Build All Puzzle Maps & Portals")]
    public static void BuildAllPuzzleContent()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EnsureFolder("Assets/Scenes", "Puzzles");
        EnsureFolder("Assets", "Sprites");
        EnsureFolder("Assets/Sprites", "Puzzle");

        Sprite squareSprite = EnsurePersistentSquareSprite();

        GameObject puzzleGatePrefab = BuildPortalPrefab(
            PuzzleGatePrefabPath,
            "PuzzleGate",
            isReturnPortal: false
        );

        GameObject returnGatePrefab = BuildPortalPrefab(
            PuzzleReturnGatePrefabPath,
            "PuzzleReturnGate",
            isReturnPortal: true
        );

        BuildFishingScene(returnGatePrefab, squareSprite);
        BuildPianoScene(returnGatePrefab, squareSprite);
        BuildMusicScene(returnGatePrefab, squareSprite);

        PlacePuzzleGateInMapTest(puzzleGatePrefab);
        UpdateBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PuzzleBuilderEditor] Built all puzzle maps, portals, and Build Settings successfully!");
    }

    [MenuItem("Tools/Puzzle/Rebuild Piano Map Only (Neon Abyss)")]
    public static void RebuildPianoMapOnly()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EnsureFolder("Assets/Scenes", "Puzzles");
        EnsureFolder("Assets", "Sprites");
        EnsureFolder("Assets/Sprites", "Puzzle");

        Sprite squareSprite = EnsurePersistentSquareSprite();
        GameObject returnGatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PuzzleReturnGatePrefabPath);
        if (returnGatePrefab == null)
            returnGatePrefab = BuildPortalPrefab(PuzzleReturnGatePrefabPath, "PuzzleReturnGate", isReturnPortal: true);

        BuildPianoScene(returnGatePrefab, squareSprite);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PuzzleBuilderEditor] Rebuilt Neon Abyss Piano map successfully!");
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string combined = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(combined))
            AssetDatabase.CreateFolder(parent, folderName);
    }

    private static Sprite EnsurePersistentSquareSprite()
    {
        if (!File.Exists(PuzzleSquareSpritePath))
        {
            Texture2D tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    bool border = x == 0 || x == 31 || y == 0 || y == 31;
                    pixels[y * 32 + x] = border ? new Color(0.88f, 0.88f, 0.92f, 1f) : Color.white;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();

            File.WriteAllBytes(PuzzleSquareSpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(PuzzleSquareSpritePath, ImportAssetOptions.ForceUpdate);
        }

        TextureImporter importer = AssetImporter.GetAtPath(PuzzleSquareSpritePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(PuzzleSquareSpritePath);
    }

    private static GameObject BuildPortalPrefab(string savePath, string name, bool isReturnPortal)
    {
        GameObject gateSource = AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath);
        GameObject instance = gateSource != null
            ? (GameObject)PrefabUtility.InstantiatePrefab(gateSource)
            : new GameObject(name);

        if (gateSource != null)
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        instance.name = name;
        instance.transform.position = Vector3.zero;
        instance.transform.localScale = new Vector3(0.8f, 0.8f, 1f);

        PortalExit oldExit = instance.GetComponent<PortalExit>();
        if (oldExit != null)
            Object.DestroyImmediate(oldExit);

        BoxCollider2D col = instance.GetComponent<BoxCollider2D>();
        if (col == null)
            col = instance.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        if (col.size == Vector2.zero)
            col.size = new Vector2(1.34f, 2.44f);

        if (isReturnPortal)
            instance.AddComponent<PuzzleReturnPortal>();
        else
            instance.AddComponent<PuzzlePortal>();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, savePath);
        Object.DestroyImmediate(instance);
        return saved;
    }

    private static Scene CreateBasePuzzleScene(
        string scenePath,
        Color bgTint,
        float minX,
        float maxX,
        GameObject returnGatePrefab,
        Vector3 returnGatePos,
        Vector3 playerSpawnPos,
        Sprite squareSprite,
        bool useNeonMirrorRoom = false)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.transform.position = new Vector3(playerSpawnPos.x, 1.5f, -10f);
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5.5f;
        cam.backgroundColor = useNeonMirrorRoom ? Color.black : bgTint;
        cam.clearFlags = CameraClearFlags.SolidColor;
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UniversalAdditionalCameraData>();

        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        SerializedObject followSO = new SerializedObject(follow);
        followSO.FindProperty("offset").vector3Value = new Vector3(0f, 1.8f, -10f);
        followSO.FindProperty("useBounds").boolValue = true;
        followSO.FindProperty("minX").floatValue = minX;
        followSO.FindProperty("maxX").floatValue = maxX;
        followSO.FindProperty("minY").floatValue = -4f;
        followSO.FindProperty("maxY").floatValue = 12f;
        followSO.ApplyModifiedPropertiesWithoutUndo();

        GameObject lightObj = new GameObject("Global Light 2D");
        Light2D light2D = lightObj.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Global;
        light2D.intensity = 1.0f;
        light2D.color = Color.white;

        if (!useNeonMirrorRoom)
            CreateBackdrop(bgTint, (minX + maxX) * 0.5f);

        // Floor center y = -1.6, height = 1.28 => top surface y = -0.96
        float floorWidth = (maxX - minX) + 6f;
        float floorCenterX = (minX + maxX) * 0.5f;
        CreateGroundBlock(
            "MainGround",
            new Vector3(floorCenterX, -1.6f, 0f),
            new Vector2(floorWidth, 1.28f),
            new Color(0.88f, 0.92f, 0.96f, 1f),
            squareSprite,
            usePillarSprite: false,
            hideVisual: useNeonMirrorRoom
        );

        CreateWall("LeftBoundary", new Vector3(minX - 0.5f, 4f, 0f), new Vector2(1f, 16f));
        CreateWall("RightBoundary", new Vector3(maxX + 0.5f, 4f, 0f), new Vector2(1f, 16f));

        if (useNeonMirrorRoom)
        {
            GameObject mirrorObj = new GameObject(nameof(NeonAbyssMirrorRoom));
            mirrorObj.AddComponent<NeonAbyssMirrorRoom>();
        }

        GameObject hudObj = new GameObject("PuzzleHudDisplay");
        hudObj.AddComponent<PuzzleHudDisplay>();

        if (returnGatePrefab != null)
        {
            GameObject gate = (GameObject)PrefabUtility.InstantiatePrefab(returnGatePrefab);
            gate.transform.position = returnGatePos;
        }

        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = playerSpawnPos;
        }

        EditorSceneManager.SaveScene(scene, scenePath);
        return scene;
    }

    private static void BuildFishingScene(GameObject returnGatePrefab, Sprite squareSprite)
    {
        CreateBasePuzzleScene(
            FishingScenePath,
            new Color(0.11f, 0.2f, 0.34f, 1f),
            minX: -14f,
            maxX: 16f,
            returnGatePrefab: returnGatePrefab,
            returnGatePos: new Vector3(-8.5f, 0.02f, 0f),
            playerSpawnPos: new Vector3(-4.5f, -0.1f, 0f),
            squareSprite: squareSprite
        );

        // Water pond visual
        GameObject waterObj = new GameObject("FishingPondWater");
        waterObj.transform.position = new Vector3(9.5f, -0.82f, 0f);
        waterObj.transform.localScale = new Vector3(11f, 0.65f, 1f);
        SpriteRenderer waterSr = waterObj.AddComponent<SpriteRenderer>();
        waterSr.sprite = squareSprite;
        waterSr.color = new Color(0.12f, 0.58f, 0.88f, 0.85f);
        waterSr.sortingOrder = 5;

        // Dock platform
        CreateGroundBlock("FishingDock", new Vector3(3.2f, -0.55f, 0f), new Vector2(4.2f, 0.45f), new Color(0.75f, 0.56f, 0.36f, 1f), squareSprite, usePillarSprite: true);

        // Fishing Spot Trigger
        GameObject spotObj = new GameObject("FishingSpot");
        spotObj.transform.position = new Vector3(4.5f, 0.25f, 0f);
        spotObj.transform.localScale = new Vector3(0.7f, 0.7f, 1f);

        BoxCollider2D spotCol = spotObj.AddComponent<BoxCollider2D>();
        spotCol.isTrigger = true;
        spotCol.size = new Vector2(3.4f, 3.0f);

        SpriteRenderer buoySr = spotObj.AddComponent<SpriteRenderer>();
        buoySr.sprite = squareSprite;
        buoySr.color = new Color(0.25f, 0.95f, 0.55f, 0.9f);
        buoySr.sortingOrder = 10;

        GameObject rewardPoint = new GameObject("RewardSpawnPoint");
        rewardPoint.transform.position = new Vector3(2.0f, 0.4f, 0f);

        FishingPuzzleController fishing = spotObj.AddComponent<FishingPuzzleController>();
        SerializedObject fishingSO = new SerializedObject(fishing);
        fishingSO.FindProperty("rewardSpawnPoint").objectReferenceValue = rewardPoint.transform;
        fishingSO.ApplyModifiedPropertiesWithoutUndo();

        CreateWorldSign("FishingSign", new Vector3(4.5f, 1.55f, 0f), "BẾN CÂU CÁ (PZ-01)\nNhấn [E] để câu", new Color(0.55f, 0.95f, 1f));

        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), FishingScenePath);
    }

    private static void BuildPianoScene(GameObject returnGatePrefab, Sprite squareSprite)
    {
        CreateBasePuzzleScene(
            PianoScenePath,
            Color.black,
            minX: -14f,
            maxX: 20f,
            returnGatePrefab: returnGatePrefab,
            returnGatePos: new Vector3(-9.5f, 0.02f, 0f),
            playerSpawnPos: new Vector3(-6.2f, -0.1f, 0f),
            squareSprite: squareSprite,
            useNeonMirrorRoom: true
        );

        GameObject controllerObj = new GameObject("PianoPuzzleController");
        PianoPuzzleController controller = controllerObj.AddComponent<PianoPuzzleController>();

        GameObject rewardPoint = new GameObject("RewardSpawnPoint");
        rewardPoint.transform.position = new Vector3(4.1f, 0.25f, 0f);

        GameObject stageRoot = new GameObject("NeonPianoStage");

        List<PianoKeyPlate> keys = new List<PianoKeyPlate>();
        float startX = -2.2f;
        float spacing = 2.1f;

        for (int i = 0; i < 7; i++)
        {
            float keyX = startX + i * spacing;

            // Flat floor key embedded on the ground (Trigger only, zero obstacle collision)
            GameObject keyObj = new GameObject($"PianoKey_{i}");
            keyObj.transform.SetParent(controllerObj.transform);
            keyObj.transform.position = new Vector3(keyX, -0.86f, 0f);
            keyObj.transform.localScale = new Vector3(1.65f, 0.22f, 1f);

            SpriteRenderer sr = keyObj.AddComponent<SpriteRenderer>();
            sr.sprite = squareSprite;
            sr.sortingOrder = 8;

            BoxCollider2D triggerCol = keyObj.AddComponent<BoxCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector2(0.95f, 5.5f);
            triggerCol.offset = new Vector2(0f, 2.2f);

            PianoKeyPlate plate = keyObj.AddComponent<PianoKeyPlate>();
            keys.Add(plate);

            // Decorative black sharp keys between white keys (skip between MI-FA and after SI)
            if (i != 2 && i < 6)
            {
                GameObject blackKey = new GameObject($"BlackKeyDecor_{i}");
                blackKey.transform.SetParent(stageRoot.transform, false);
                blackKey.transform.position = new Vector3(keyX + spacing * 0.5f, -0.78f, 0f);
                blackKey.transform.localScale = new Vector3(0.55f, 0.34f, 1f);
                SpriteRenderer bsr = blackKey.AddComponent<SpriteRenderer>();
                bsr.sprite = squareSprite;
                bsr.color = new Color(0.05f, 0.05f, 0.09f, 1f);
                bsr.sortingOrder = 9;
            }
        }

        SerializedObject controllerSO = new SerializedObject(controller);
        controllerSO.FindProperty("rewardSpawnPoint").objectReferenceValue = rewardPoint.transform;
        SerializedProperty arrayProp = controllerSO.FindProperty("keyPlates");
        arrayProp.arraySize = keys.Count;
        for (int i = 0; i < keys.Count; i++)
            arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = keys[i];
        controllerSO.ApplyModifiedPropertiesWithoutUndo();

        CreateWorldSign("PianoSign", new Vector3(4.1f, 3.2f, 0f), "NEON PIANO (PZ-02)\nChạy thẳng trên sàn tới phím phát cột sáng!", new Color(0.45f, 0.95f, 1f));

        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), PianoScenePath);
    }

    private static void BuildMusicScene(GameObject returnGatePrefab, Sprite squareSprite)
    {
        CreateBasePuzzleScene(
            MusicScenePath,
            Color.black,
            minX: -14f,
            maxX: 16f,
            returnGatePrefab: returnGatePrefab,
            returnGatePos: new Vector3(-8.5f, 0.02f, 0f),
            playerSpawnPos: new Vector3(-4.2f, -0.1f, 0f),
            squareSprite: squareSprite,
            useNeonMirrorRoom: true
        );

        // Sleek glowing neon floor pad in place of stone altar platform
        GameObject neonPad = new GameObject("NeonMusicAltarPad");
        neonPad.transform.position = new Vector3(3.0f, -0.92f, 0f);
        neonPad.transform.localScale = new Vector3(2.8f, 0.08f, 1f);
        SpriteRenderer padSr = neonPad.AddComponent<SpriteRenderer>();
        padSr.sprite = squareSprite;
        padSr.color = new Color(0.76f, 0.36f, 1f, 0.92f);
        padSr.sortingOrder = 6;

        GameObject shrineObj = new GameObject("MusicShrine");
        shrineObj.transform.position = new Vector3(3.0f, 0.15f, 0f);
        shrineObj.transform.localScale = new Vector3(0.9f, 1.25f, 1f);

        BoxCollider2D col = shrineObj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.8f, 2.2f);

        SpriteRenderer sr = shrineObj.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.color = new Color(0.85f, 0.45f, 1f, 0.92f);
        sr.sortingOrder = 10;

        GameObject rewardPoint = new GameObject("RewardSpawnPoint");
        rewardPoint.transform.position = new Vector3(0.6f, 0.35f, 0f);

        MusicRhythmPuzzleController music = shrineObj.AddComponent<MusicRhythmPuzzleController>();
        SerializedObject musicSO = new SerializedObject(music);
        musicSO.FindProperty("rewardSpawnPoint").objectReferenceValue = rewardPoint.transform;
        musicSO.ApplyModifiedPropertiesWithoutUndo();

        CreateWorldSign("MusicSign", new Vector3(3.0f, 1.75f, 0f), "ĐỀN ÂM NHẠC (PZ-03)\nNhấn [E] — Bấm phím ↑ ↓ ← →", new Color(0.92f, 0.72f, 1f));

        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), MusicScenePath);
    }

    private static void PlacePuzzleGateInMapTest(GameObject puzzleGatePrefab)
    {
        if (puzzleGatePrefab == null || !File.Exists(MapTestScenePath))
            return;

        Scene mapTest = EditorSceneManager.OpenScene(MapTestScenePath, OpenSceneMode.Single);

        GameObject existing = GameObject.Find("PuzzleGate");
        if (existing != null)
            Object.DestroyImmediate(existing);

        GameObject gate = (GameObject)PrefabUtility.InstantiatePrefab(puzzleGatePrefab);
        gate.name = "PuzzleGate";
        gate.transform.position = new Vector3(-3.5f, 0.6f, 0f);

        EditorSceneManager.SaveScene(mapTest, MapTestScenePath);
    }

    private static void UpdateBuildSettings()
    {
        string[] desiredScenes =
        {
            MapTestScenePath,
            Map1ScenePath,
            FishingScenePath,
            PianoScenePath,
            MusicScenePath
        };

        List<EditorBuildSettingsScene> buildScenes = new List<EditorBuildSettingsScene>();
        foreach (string path in desiredScenes)
        {
            if (File.Exists(path))
                buildScenes.Add(new EditorBuildSettingsScene(path, true));
        }

        EditorBuildSettings.scenes = buildScenes.ToArray();
    }

    private static void CreateBackdrop(Color tint, float centerX)
    {
        GameObject bgRoot = new GameObject("Background");
        bgRoot.transform.position = new Vector3(centerX, 2.5f, 0f);

        string[] layerPaths = { BgLayer0Path, BgLayer1Path, BgLayer2Path };
        for (int i = 0; i < layerPaths.Length; i++)
        {
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(layerPaths[i]);
            if (sp == null)
                continue;

            GameObject layer = new GameObject($"BG_Layer_{i}");
            layer.transform.SetParent(bgRoot.transform, false);
            layer.transform.localScale = new Vector3(3.6f, 3.6f, 1f);

            SpriteRenderer sr = layer.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = -20 + i * 2;
            sr.color = Color.Lerp(Color.white, tint, 0.35f);
        }
    }

    private static void CreateGroundBlock(string name, Vector3 position, Vector2 size, Color tint, Sprite fallbackSprite, bool usePillarSprite = false, bool hideVisual = false)
    {
        GameObject obj = new GameObject(name);
        obj.layer = GroundLayer;
        obj.transform.position = position;

        Sprite sprite = null;
        if (!hideVisual)
        {
            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(usePillarSprite ? PillarSpritePath : GroundSpritePath);
            if (sprite != null)
            {
                sr.sprite = sprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = size;
            }
            else
            {
                sr.sprite = fallbackSprite;
                obj.transform.localScale = new Vector3(size.x, size.y, 1f);
            }

            sr.color = tint;
            sr.sortingOrder = 2;
        }

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        if (hideVisual || sprite != null)
            col.size = size;
    }

    private static void CreateWall(string name, Vector3 position, Vector2 size)
    {
        GameObject wall = new GameObject(name);
        wall.layer = GroundLayer;
        wall.transform.position = position;
        BoxCollider2D col = wall.AddComponent<BoxCollider2D>();
        col.size = size;
    }

    private static void CreateWorldSign(string name, Vector3 position, string text, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.position = position;
        obj.transform.localScale = Vector3.one * 0.14f;

        TextMesh tm = obj.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 36;
        tm.characterSize = 0.85f;
        tm.alignment = TextAlignment.Center;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = color;

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null)
            mr.sortingOrder = 20;
    }
}
