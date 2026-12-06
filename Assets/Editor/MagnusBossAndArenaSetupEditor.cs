using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click Editor builder for Boss Magnus:
/// - Imports & configures custom foot-aligned pivots across all 6 animation folders (Idle, Move, Attack1, Attack2, Ultimate, Die).
/// - Builds frame-exact AnimationClips with embedded AnimationEvents + hover/slam curves and Magnus.controller.
/// - Creates Magnus_Boss.prefab with bound VFX sheets and anti-push physics.
/// - Builds large arena scene Assets/Scenes/MagnusArena.unity (larger than GolemArena) and adds it to Build Settings.
/// </summary>
public static class MagnusBossAndArenaSetupEditor
{
    private const string MagnusRootFolder = "Assets/Tile/Boss/Boss/Boss Magnus";
    private const string AnimFolder = "Assets/Animation/BossMagnus";
    private const string MagnusPrefabPath = "Assets/Prefabs/Enemies/Magnus_Boss.prefab";
    private const string MagnusArenaScenePath = "Assets/Scenes/MagnusArena.unity";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    private const string GatePrefabPath = "Assets/Prefabs/Gate.prefab";

    private const string GroundSpritePath = "Assets/Tile/map nhan gioi/Platformer/Cartoon_Medieval_Field_Work_Level_Set_Platformer - Ground 02.png";
    private const string PillarSpritePath = "Assets/Tile/map nhan gioi/Building/Cartoon_Medieval_Field_Work_Level_Set_Building - Pillar 01.png";
    private const string BgLayer0Path = "Assets/Tile/map nhan gioi/Background/Cartoon_Medieval_Field_Work_Level_Set_Background - Layer 00.png";
    private const string BgLayer1Path = "Assets/Tile/map nhan gioi/Background/Cartoon_Medieval_Field_Work_Level_Set_Background - Layer 01.png";
    private const string BgLayer2Path = "Assets/Tile/map nhan gioi/Background/Layer_2.png";

    private const string VfxCastPath = "Assets/Tile/vfx/effects/fire/fire-cast/lit/grid/sprite-sheet.png";
    private const string VfxPillarPath = "Assets/Tile/vfx/effects/fire/fire-pillar/lit/grid/sprite-sheet.png";
    private const string VfxCirclePath = "Assets/Tile/vfx/effects/arcane/magic-circle/lit/grid/sprite-sheet.png";
    private const string VfxNovaPath = "Assets/Tile/vfx/effects/explosions/fire-nova/lit/grid/sprite-sheet.png";
    private const string VfxBeamPath = "Assets/Tile/vfx/effects/holy/divine-beam/lit/grid/sprite-sheet.png";

    private const int GroundLayer = 3; // "Grounded"
    private const int EnemyLayer = 7;  // "Enemy"

    [MenuItem("Tools/Setup/Build Boss Magnus, Animations, Prefab & Large Arena")]
    public static void BuildMagnusBossAndArena()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EnsureFolder("Assets", "Animation");
        EnsureFolder("Assets/Animation", "BossMagnus");
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets/Prefabs", "Enemies");
        EnsureFolder("Assets", "Scenes");

        GameObject magnusPrefab = BuildMagnusAssetsAndPrefab();
        BuildLargeMagnusArenaScene(magnusPrefab);
        RegisterSceneInBuildSettings(MagnusArenaScenePath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[MagnusBossAndArenaSetupEditor] Built Boss Magnus ({magnusPrefab?.name}) and Large Arena ({MagnusArenaScenePath}) successfully!");
    }

    public static GameObject BuildMagnusAssetsAndPrefab()
    {
        Sprite[] idleSprites = LoadFolderSpritesWithPivot($"{MagnusRootFolder}/Idle", new Vector2(0.470f, 0.052f));
        Sprite[] moveSprites = LoadFolderSpritesWithPivot($"{MagnusRootFolder}/Move", new Vector2(0.468f, 0.032f));
        Sprite[] atk1Sprites = LoadFolderSpritesWithPivot($"{MagnusRootFolder}/Attack1", new Vector2(0.505f, 0.035f));
        // Attack2 (50 uniform 438x490 PNGs @ 0.8x) & Ultimate (58 uniform 1097x514 PNGs @ 0.8x)
        Sprite[] atk2Sprites = LoadFolderSpritesWithPivot($"{MagnusRootFolder}/Attack2", new Vector2(0.519f, 0.078f), 80f);
        Sprite[] ultSprites = LoadFolderSpritesWithPivot($"{MagnusRootFolder}/Ultimate", new Vector2(0.500f, 0.068f), 80f);
        Sprite[] dieSprites = LoadFolderSpritesWithPivot($"{MagnusRootFolder}/Die", new Vector2(0.531f, 0.070f));

        AnimationClip idleClip = CreateSpriteClip($"{AnimFolder}/Idle.anim", idleSprites, 10f, loop: true);
        AnimationClip moveClip = CreateSpriteClip($"{AnimFolder}/Move.anim", moveSprites, 12f, loop: true);

        // Attack1: 22 frames @ 16 FPS = 1.375s; Double Cyclone hits at exact frames 12 (0.75s) & 17 (1.0625s)
        AnimationClip atk1Clip = CreateSpriteClip($"{AnimFolder}/Attack1.anim", atk1Sprites, 16f, loop: false);
        AnimationUtility.SetAnimationEvents(atk1Clip, new[]
        {
            new AnimationEvent { time = 12f / 16f, functionName = "OnAttack1Hit", intParameter = 1 },
            new AnimationEvent { time = 17f / 16f, functionName = "OnAttack1Hit", intParameter = 2 },
            new AnimationEvent { time = 21f / 16f, functionName = "OnBossAttackEnd" }
        });
        EditorUtility.SetDirty(atk1Clip);

        // Attack2: 50 frames @ 25 FPS = 2.00s; windup telegraph @ frame 24 (0.96s), fire slam @ frame 34 (1.36s), end @ frame 49
        AnimationClip atk2Clip = CreateSpriteClip($"{AnimFolder}/Attack2.anim", atk2Sprites, 25f, loop: false);
        AnimationUtility.SetAnimationEvents(atk2Clip, new[]
        {
            new AnimationEvent { time = 24f / 25f, functionName = "OnAttack2Windup" },
            new AnimationEvent { time = 34f / 25f, functionName = "OnAttack2Impact" },
            new AnimationEvent { time = 49f / 25f, functionName = "OnBossAttackEnd" }
        });
        EditorUtility.SetDirty(atk2Clip);

        // Ultimate: 58 frames @ 24 FPS = 2.417s; charge @ frame 10 (0.417s), twin void beams @ frame 33 (1.375s), descent end @ frame 57 (2.375s)
        AnimationClip ultClip = CreateSpriteClip($"{AnimFolder}/Ultimate.anim", ultSprites, 24f, loop: false);
        AnimationUtility.SetAnimationEvents(ultClip, new[]
        {
            new AnimationEvent { time = 10f / 24f, functionName = "OnUltimateCharge" },
            new AnimationEvent { time = 33f / 24f, functionName = "OnUltimateImpact" },
            new AnimationEvent { time = 57f / 24f, functionName = "OnBossAttackEnd" }
        });
        EditorUtility.SetDirty(ultClip);

        AnimationClip dieClip = CreateSpriteClip($"{AnimFolder}/Die.anim", dieSprites, 16f, loop: false);

        string ctrlPath = $"{AnimFolder}/Magnus.controller";
        AnimatorController ctrl = LoadOrResetControllerAtPath(ctrlPath);
        EnsureParameter(ctrl, "IsMoving", AnimatorControllerParameterType.Bool);
        EnsureParameter(ctrl, "Attack1", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "Attack2", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "Ultimate", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idleState = EnsureState(sm, "Idle", idleClip, new Vector3(240f, 40f, 0f));
        AnimatorState moveState = EnsureState(sm, "Move", moveClip, new Vector3(520f, 40f, 0f));
        AnimatorState atk1State = EnsureState(sm, "Attack1", atk1Clip, new Vector3(140f, 180f, 0f));
        AnimatorState atk2State = EnsureState(sm, "Attack2", atk2Clip, new Vector3(380f, 180f, 0f));
        AnimatorState ultState = EnsureState(sm, "Ultimate", ultClip, new Vector3(620f, 180f, 0f));
        AnimatorState dieState = EnsureState(sm, "Die", dieClip, new Vector3(380f, 310f, 0f));
        sm.defaultState = idleState;

        EnsureTransition(idleState, moveState, new[] { Cond(AnimatorConditionMode.If, 0f, "IsMoving") });
        EnsureTransition(moveState, idleState, new[] { Cond(AnimatorConditionMode.IfNot, 0f, "IsMoving") });

        EnsureAnyStateTransition(sm, atk1State, new[] { Cond(AnimatorConditionMode.If, 0f, "Attack1") });
        EnsureExitTransition(atk1State, idleState, 0.96f);

        EnsureAnyStateTransition(sm, atk2State, new[] { Cond(AnimatorConditionMode.If, 0f, "Attack2") });
        EnsureExitTransition(atk2State, idleState, 0.96f);

        EnsureAnyStateTransition(sm, ultState, new[] { Cond(AnimatorConditionMode.If, 0f, "Ultimate") });
        EnsureExitTransition(ultState, idleState, 0.96f);

        EnsureAnyStateTransition(sm, dieState, new[] { Cond(AnimatorConditionMode.If, 0f, "Die") });
        EditorUtility.SetDirty(ctrl);

        // Build Magnus_Boss prefab
        GameObject root = new GameObject("Magnus_Boss");
        root.layer = EnemyLayer;

        Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
        rb.mass = 250f;
        rb.gravityScale = 3f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        BoxCollider2D col = root.AddComponent<BoxCollider2D>();
        col.size = new Vector2(1.65f, 2.80f);
        col.offset = new Vector2(0f, 1.40f);

        EnemyHealth health = root.AddComponent<EnemyHealth>();
        health.Configure(600, 0.20f, 2.75f, newDestroyOnDie: false, newAllowHitStun: false);

        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = new Vector3(1.25f, 1.25f, 1f);

        SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = idleSprites.Length > 0 ? idleSprites[0] : null;
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 4;

        Animator anim = visual.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        visual.AddComponent<MagnusAnimationEvent>();

        MagnusBossAI bossAI = root.AddComponent<MagnusBossAI>();
        SerializedObject so = new SerializedObject(bossAI);
        so.FindProperty("animator").objectReferenceValue = anim;
        so.FindProperty("spriteRenderer").objectReferenceValue = sr;
        AssignVfxSprites(so, "attack2CastVfx", VfxCastPath);
        AssignVfxSprites(so, "attack2PillarVfx", VfxPillarPath);
        AssignVfxSprites(so, "ultimateCircleVfx", VfxCirclePath);
        AssignVfxSprites(so, "ultimateNovaVfx", VfxNovaPath);
        AssignVfxSprites(so, "ultimateBeamVfx", VfxBeamPath);
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, MagnusPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static void BuildLargeMagnusArenaScene(GameObject magnusPrefab)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        const float minX = -19f;
        const float maxX = 19f;

        // Wider Main Camera matching the larger arena (38 units wide x 13.16 tall)
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6.8f;
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.11f, 1f);
        camObj.transform.position = new Vector3(0f, 3.0f, -10f);
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UniversalAdditionalCameraData>();

        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        SerializedObject followSO = new SerializedObject(follow);
        followSO.FindProperty("offset").vector3Value = new Vector3(0f, 2.4f, -10f);
        followSO.FindProperty("useBounds").boolValue = true;
        followSO.FindProperty("minX").floatValue = minX;
        followSO.FindProperty("maxX").floatValue = maxX;
        followSO.FindProperty("minY").floatValue = -2.5f;
        followSO.FindProperty("maxY").floatValue = 12.2f;
        followSO.ApplyModifiedPropertiesWithoutUndo();

        // Global Light 2D covering ALL SortingLayers (Default + Player)
        GameObject lightObj = new GameObject("Global Light 2D");
        Light2D light2D = lightObj.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Global;
        light2D.intensity = 1.08f;
        light2D.color = new Color(0.90f, 0.94f, 1f, 1f);
        ApplyAllSortingLayersToLight(light2D);

        CreateBackdrop(new Color(0.10f, 0.12f, 0.24f, 1f), 0f);

        // Floor top at y = -0.96, width = 42
        CreateGroundBlock("ArenaFloor", new Vector3(0f, -1.6f, 0f), new Vector2(42f, 1.28f), new Color(0.68f, 0.72f, 0.82f, 1f));
        CreateGroundBlock("LeftArenaWall", new Vector3(minX - 0.6f, 5.6f, 0f), new Vector2(1.2f, 15.6f), new Color(0.42f, 0.45f, 0.56f, 1f), usePillarSprite: true);
        CreateGroundBlock("RightArenaWall", new Vector3(maxX + 0.6f, 5.6f, 0f), new Vector2(1.2f, 15.6f), new Color(0.42f, 0.45f, 0.56f, 1f), usePillarSprite: true);
        CreateGroundBlock("ArenaCeiling", new Vector3(0f, 12.6f, 0f), new Vector2(42f, 1.2f), new Color(0.42f, 0.45f, 0.56f, 1f));

        // Multi-tiered One-Way Platforms cleanly spaced inside Player's 2.45 jump cadence
        CreateGroundBlock("LeftLowLedge", new Vector3(-11.5f, 1.05f, 0f), new Vector2(4.6f, 0.45f), new Color(0.64f, 0.72f, 0.86f, 1f), usePillarSprite: true, oneWay: true);
        CreateGroundBlock("RightLowLedge", new Vector3(11.5f, 1.05f, 0f), new Vector2(4.6f, 0.45f), new Color(0.64f, 0.72f, 0.86f, 1f), usePillarSprite: true, oneWay: true);
        CreateGroundBlock("CenterSanctuary", new Vector3(0f, 3.15f, 0f), new Vector2(5.6f, 0.45f), new Color(0.58f, 0.76f, 0.92f, 1f), usePillarSprite: true, oneWay: true);
        CreateGroundBlock("LeftUpperLedge", new Vector3(-7.5f, 5.10f, 0f), new Vector2(4.0f, 0.45f), new Color(0.64f, 0.72f, 0.86f, 1f), usePillarSprite: true, oneWay: true);
        CreateGroundBlock("RightUpperLedge", new Vector3(7.5f, 5.10f, 0f), new Vector2(4.0f, 0.45f), new Color(0.64f, 0.72f, 0.86f, 1f), usePillarSprite: true, oneWay: true);

        // HUD & CoinManager
        GameObject hudObj = new GameObject("PuzzleHudDisplay");
        hudObj.AddComponent<PuzzleHudDisplay>();
        GameObject coinObj = new GameObject("CoinManager");
        coinObj.AddComponent<CoinManager>();

        // Entry Portal (auto-hidden cleanly by GolemArenaManager on arrival)
        GameObject entryGate = null;
        GameObject gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath);
        if (gatePrefab != null)
        {
            entryGate = (GameObject)PrefabUtility.InstantiatePrefab(gatePrefab);
            entryGate.name = "EntryPortal_ArrivalOnly";
            entryGate.transform.position = new Vector3(-17.0f, 0.02f, 0f);

            PortalExit exitComp = entryGate.GetComponent<PortalExit>();
            if (exitComp != null)
                UnityEngine.Object.DestroyImmediate(exitComp);

            Collider2D gateCol = entryGate.GetComponent<Collider2D>();
            if (gateCol != null)
                UnityEngine.Object.DestroyImmediate(gateCol);
        }

        // Player Spawn
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(-15.2f, -0.25f, 0f);
        }

        // Boss Magnus Spawn on Right Side of Floor
        GameObject bossObj = null;
        if (magnusPrefab != null)
        {
            bossObj = (GameObject)PrefabUtility.InstantiatePrefab(magnusPrefab);
            bossObj.transform.position = new Vector3(10.5f, -0.96f, 0f);
        }

        // Exit Portal Spawn Marker (spawns Gate ONLY after Magnus is defeated)
        GameObject exitMarker = new GameObject("ExitPortalSpawnPoint");
        exitMarker.transform.position = new Vector3(16.2f, 0.02f, 0f);

        GameObject arenaManagerObj = new GameObject("BossArenaManager");
        GolemArenaManager manager = arenaManagerObj.AddComponent<GolemArenaManager>();
        SerializedObject mgrSO = new SerializedObject(manager);
        if (bossObj != null)
        {
            EnemyHealth bossHp = bossObj.GetComponent<EnemyHealth>();
            SerializedProperty extraProp = mgrSO.FindProperty("extraArenaBosses");
            extraProp.arraySize = 1;
            extraProp.GetArrayElementAtIndex(0).objectReferenceValue = bossHp;
        }
        mgrSO.FindProperty("entryPortalObject").objectReferenceValue = entryGate;
        mgrSO.FindProperty("hideEntryPortalVisualOnEnter").boolValue = true;
        mgrSO.FindProperty("exitPortalPrefab").objectReferenceValue = gatePrefab;
        mgrSO.FindProperty("exitPortalSpawnPoint").objectReferenceValue = exitMarker.transform;
        mgrSO.FindProperty("nextSceneName").stringValue = "Map1";
        mgrSO.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, MagnusArenaScenePath);
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private static Sprite[] LoadFolderSpritesWithPivot(string folderPath, Vector2 pivot, float pixelsPerUnit = 100f)
    {
        if (!Directory.Exists(folderPath))
        {
            Debug.LogWarning("[MagnusBossAndArenaSetupEditor] Folder not found: " + folderPath);
            return Array.Empty<Sprite>();
        }

        string[] files = Directory.GetFiles(folderPath, "*.png", SearchOption.TopDirectoryOnly);
        Array.Sort(files, (a, b) => ExtractNumber(Path.GetFileNameWithoutExtension(a)).CompareTo(ExtractNumber(Path.GetFileNameWithoutExtension(b))));

        List<Sprite> sprites = new List<Sprite>(files.Length);
        foreach (string rawPath in files)
        {
            string assetPath = rawPath.Replace("\\", "/");
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                continue;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            bool needsReimport = importer.textureType != TextureImporterType.Sprite ||
                                 importer.spriteImportMode != SpriteImportMode.Single ||
                                 Mathf.Abs(importer.spritePixelsPerUnit - pixelsPerUnit) > 0.01f ||
                                 importer.filterMode != FilterMode.Bilinear ||
                                 settings.spriteMeshType != SpriteMeshType.FullRect ||
                                 settings.spriteAlignment != (int)SpriteAlignment.Custom ||
                                 Vector2.Distance(settings.spritePivot, pivot) > 0.002f;

            if (needsReimport)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;

                // Re-read settings after updating spriteImportMode & spritePixelsPerUnit so SetTextureSettings won't revert them!
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }

            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sp != null)
                sprites.Add(sp);
        }

        return sprites.ToArray();
    }

    private static int ExtractNumber(string name)
    {
        if (string.IsNullOrEmpty(name))
            return 0;

        int end = name.Length - 1;
        while (end >= 0 && !char.IsDigit(name[end]))
            end--;

        if (end < 0)
            return 0;

        int start = end;
        while (start >= 0 && char.IsDigit(name[start]))
            start--;

        string digits = name.Substring(start + 1, end - start);
        return int.TryParse(digits, out int n) ? n : 0;
    }

    private static AnimationClip CreateSpriteClip(string clipPath, Sprite[] sprites, float frameRate, bool loop)
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        bool isNew = clip == null;
        if (isNew)
            clip = new AnimationClip();

        clip.ClearCurves();
        AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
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

    private static void AssignVfxSprites(SerializedObject so, string propName, string sheetPath)
    {
        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(sheetPath);
        List<Sprite> sprites = new List<Sprite>();
        foreach (UnityEngine.Object obj in all)
        {
            if (obj is Sprite sp)
                sprites.Add(sp);
        }

        sprites.Sort((a, b) => ExtractNumber(a.name).CompareTo(ExtractNumber(b.name)));

        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null)
            return;

        prop.arraySize = sprites.Count;
        for (int i = 0; i < sprites.Count; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }

    private static AnimatorController LoadOrResetControllerAtPath(string ctrlPath)
    {
        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (ctrl == null)
            return AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

        for (int i = ctrl.layers.Length - 1; i >= 1; i--)
            ctrl.RemoveLayer(i);

        if (ctrl.layers.Length == 0)
        {
            ctrl.AddLayer("Base Layer");
        }
        else
        {
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            if (sm != null)
            {
                foreach (AnimatorStateTransition t in sm.anyStateTransitions)
                    sm.RemoveAnyStateTransition(t);
                foreach (ChildAnimatorState child in sm.states)
                    sm.RemoveState(child.state);
            }
        }

        for (int i = ctrl.parameters.Length - 1; i >= 0; i--)
            ctrl.RemoveParameter(i);

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        foreach (AnimatorControllerParameter p in controller.parameters)
        {
            if (p.name == name)
                return;
        }
        controller.AddParameter(name, type);
    }

    private static AnimatorState EnsureState(AnimatorStateMachine sm, string stateName, AnimationClip clip, Vector3 pos)
    {
        AnimatorState created = sm.AddState(stateName, pos);
        created.motion = clip;
        return created;
    }

    private static AnimatorCondition Cond(AnimatorConditionMode mode, float threshold, string parameter)
    {
        return new AnimatorCondition { mode = mode, threshold = threshold, parameter = parameter };
    }

    private static void EnsureTransition(AnimatorState from, AnimatorState to, AnimatorCondition[] conditions)
    {
        AnimatorStateTransition created = from.AddTransition(to);
        created.hasExitTime = false;
        created.duration = 0f;
        created.conditions = conditions;
    }

    private static void EnsureExitTransition(AnimatorState from, AnimatorState to, float exitTime)
    {
        AnimatorStateTransition created = from.AddTransition(to);
        created.hasExitTime = true;
        created.exitTime = exitTime;
        created.duration = 0f;
    }

    private static void EnsureAnyStateTransition(AnimatorStateMachine sm, AnimatorState to, AnimatorCondition[] conditions)
    {
        AnimatorStateTransition created = sm.AddAnyStateTransition(to);
        created.hasExitTime = false;
        created.canTransitionToSelf = false;
        created.duration = 0f;
        created.conditions = conditions;
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        string combined = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(combined))
            AssetDatabase.CreateFolder(parent, folderName);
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

    private static void CreateBackdrop(Color tint, float centerX)
    {
        GameObject bgRoot = new GameObject("ArenaBackdrop");
        bgRoot.transform.position = new Vector3(centerX, 4.0f, 10f);

        string[] paths = { BgLayer0Path, BgLayer1Path, BgLayer2Path };
        for (int i = 0; i < paths.Length; i++)
        {
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            if (sp == null)
                continue;

            GameObject layer = new GameObject($"BG_Layer_{i}");
            layer.transform.SetParent(bgRoot.transform, false);
            layer.transform.localScale = new Vector3(6.2f, 5.6f, 1f);

            SpriteRenderer sr = layer.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = -20 + i * 2;
            sr.color = Color.Lerp(Color.white, tint, 0.50f);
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
}
