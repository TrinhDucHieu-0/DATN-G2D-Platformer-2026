using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configures all Zakum sprite importers, generates body/arm AnimationClips and AnimatorControllers,
/// and non-destructively wires Zakum, Arm1..Arm8, and the 6 one-way floating platforms in Map2BossArena.unity.
/// </summary>
[InitializeOnLoad]
public static class ZakumSetupEditor
{
    private const string ZakumArtRoot = "Assets/Tile/Boss/Boss/Zakum";
    private const string AnimOutputRoot = "Assets/Animation/BossZakum";
    private const string ArenaScenePath = "Assets/Scenes/Map2BossArena.unity";
    private const int SetupVersion = 5;

    private static string GetVersionPrefKey() => $"ZakumSetupEditor_Ver_{Application.dataPath.GetHashCode()}";

    static ZakumSetupEditor()
    {
        EditorApplication.delayCall += EnsureSetupOnceOnLoad;
    }

    private static void EnsureSetupOnceOnLoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (!File.Exists(ArenaScenePath) || !Directory.Exists(ZakumArtRoot))
            return;

        bool needsBuild = !File.Exists($"{AnimOutputRoot}/ZakumBody.controller") ||
                          !File.Exists($"{AnimOutputRoot}/ZakumArm_1.overrideController") ||
                          EditorPrefs.GetInt(GetVersionPrefKey(), 0) < SetupVersion;

        if (needsBuild)
        {
            SetupZakumAll(interactive: false);
            return;
        }

        // Also check active scene or Map2BossArena if Zakum isn't wired yet
        Scene active = SceneManager.GetActiveScene();
        if (active.path == ArenaScenePath)
        {
            GameObject zakum = GameObject.Find("Zakum");
            if (zakum != null && zakum.GetComponent<ZakumBossAI>() == null)
                SetupZakumAll(interactive: false);
        }
    }

    [MenuItem("Tools/Boss/Setup Zakum Boss & Arena (Map2BossArena)")]
    public static void SetupZakumMenu()
    {
        SetupZakumAll(interactive: true);
    }

    public static void SetupZakumAll(bool interactive)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ZakumSetupEditor] Cannot run setup during Play Mode.");
            return;
        }

        EnsureDirectory(AnimOutputRoot);
        ConfigureAllSpriteImporters();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        RuntimeAnimatorController bodyController = BuildBodyAnimatorController();
        AnimatorOverrideController[] armControllers = BuildArmAnimatorControllers();

        Sprite portrait = LoadSortedSprites($"{ZakumArtRoot}/idle_phase1").FirstOrDefault();
        Sprite[] armDownSprites = LoadSortedSprites($"{ZakumArtRoot}/Arm down");
        Sprite[] rockSprites = LoadSortedSprites($"{ZakumArtRoot}/Đá rơi");

        AssetDatabase.SaveAssets();
        WireMap2BossArenaScene(bodyController, armControllers, portrait, armDownSprites, rockSprites, interactive);
        EditorPrefs.SetInt(GetVersionPrefKey(), SetupVersion);
        Debug.Log("[ZakumSetupEditor] Zakum sprites, animators, and Map2BossArena wiring complete.");
    }

    // ==================== SPRITE IMPORTERS ====================

    private static void ConfigureAllSpriteImporters()
    {
        ConfigureFolderImporters($"{ZakumArtRoot}/idle_phase1", 100f, new Vector2(0.5f, 0.5f));
        ConfigureFolderImporters($"{ZakumArtRoot}/idle_phase2", 100f, new Vector2(0.5f, 0.5f));
        ConfigureFolderImporters($"{ZakumArtRoot}/idle_phase3", 100f, new Vector2(0.5f, 0.5f));
        ConfigureFolderImporters($"{ZakumArtRoot}/Die_phase1", 100f, new Vector2(0.5f, 0.5f));
        // Die_phase2 (405x421, stone body 385x416, padBot=5px): align X center and pedestal floor Y identically to Die_phase1
        ConfigureFolderImporters($"{ZakumArtRoot}/Die_phase2", 100f, new Vector2(0.521f, 0.4655f));
        // Die_phase3 (1903/2048x1993 including smoke/dust): 280 PPU keeps crumbled statue same ~3.85m size as Die_phase1 & aligns floor Y
        ConfigureFolderImporters($"{ZakumArtRoot}/Die_phase3", 280f, new Vector2(0.50f, 0.290f));
        ConfigureFolderImporters($"{ZakumArtRoot}/Skill_phase 3", 100f, new Vector2(0.5f, 0.5f));

        for (int i = 1; i <= 8; i++)
            ConfigureFolderImporters($"{ZakumArtRoot}/Arm{i}", 100f, new Vector2(0.5f, 0.5f));

        ConfigureFolderImporters($"{ZakumArtRoot}/Arm_die", 100f, new Vector2(0.5f, 0.5f));
        ConfigureFolderImporters($"{ZakumArtRoot}/Arm down", 100f, new Vector2(0.5f, 0.265f));
        ConfigureFolderImporters($"{ZakumArtRoot}/Đá rơi", 100f, new Vector2(0.5f, 0.048f));
    }

    private static void ConfigureFolderImporters(string folderPath, float ppu, Vector2 pivot)
    {
        if (!Directory.Exists(folderPath))
            return;

        string[] pngFiles = Directory.GetFiles(folderPath, "*.png", SearchOption.TopDirectoryOnly);
        for (int i = 0; i < pngFiles.Length; i++)
        {
            string assetPath = pngFiles[i].Replace('\\', '/');
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                continue;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (Mathf.Abs(importer.spritePixelsPerUnit - ppu) > 0.1f)
            {
                importer.spritePixelsPerUnit = ppu;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteAlignment != (int)SpriteAlignment.Custom ||
                Vector2.Distance(settings.spritePivot, pivot) > 0.01f)
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                importer.SetTextureSettings(settings);
                dirty = true;
            }

            if (dirty)
                importer.SaveAndReimport();
        }
    }

    // ==================== ANIMATIONS & CONTROLLERS ====================

    private static RuntimeAnimatorController BuildBodyAnimatorController()
    {
        // All clips slowed down by +0.40s relative to baseline timings
        AnimationClip idle1 = CreateOrUpdateClip($"{ZakumArtRoot}/idle_phase1", $"{AnimOutputRoot}/Zakum_Idle_Phase1.anim", 6.67f, true);
        AnimationClip die1 = CreateOrUpdateClip($"{ZakumArtRoot}/Die_phase1", $"{AnimOutputRoot}/Zakum_Die_Phase1.anim", 7.14f, false);
        AnimationClip idle2 = CreateOrUpdateClip($"{ZakumArtRoot}/idle_phase2", $"{AnimOutputRoot}/Zakum_Idle_Phase2.anim", 6.67f, true);
        AnimationClip die2 = CreateOrUpdateClip($"{ZakumArtRoot}/Die_phase2", $"{AnimOutputRoot}/Zakum_Die_Phase2.anim", 7.14f, false);
        AnimationClip idle3 = CreateOrUpdateClip($"{ZakumArtRoot}/idle_phase3", $"{AnimOutputRoot}/Zakum_Idle_Phase3.anim", 6.67f, true);
        AnimationClip skill3 = CreateOrUpdateClip($"{ZakumArtRoot}/Skill_phase 3", $"{AnimOutputRoot}/Zakum_Skill_Phase3.anim", 8.00f, false);
        AnimationClip die3 = CreateOrUpdateClip($"{ZakumArtRoot}/Die_phase3", $"{AnimOutputRoot}/Zakum_Die_Phase3.anim", 5.90f, false);

        string controllerPath = $"{AnimOutputRoot}/ZakumBody.controller";
        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (ctrl == null)
            ctrl = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);

        ResetController(ctrl);
        ctrl.AddParameter("Phase", AnimatorControllerParameterType.Int);
        ctrl.AddParameter("ToPhase2", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("ToPhase3", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("CastSkill", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState sIdle1 = sm.AddState("Idle_Phase1");
        sIdle1.motion = idle1;
        sm.defaultState = sIdle1;

        AnimatorState sDie1 = sm.AddState("Die_Phase1");
        sDie1.motion = die1;

        AnimatorState sIdle2 = sm.AddState("Idle_Phase2");
        sIdle2.motion = idle2;

        AnimatorState sDie2 = sm.AddState("Die_Phase2");
        sDie2.motion = die2;

        AnimatorState sIdle3 = sm.AddState("Idle_Phase3");
        sIdle3.motion = idle3;

        AnimatorState sSkill3 = sm.AddState("Skill_Phase3");
        sSkill3.motion = skill3;

        AnimatorState sDie3 = sm.AddState("Die_Phase3");
        sDie3.motion = die3;

        AddTriggerTransition(sIdle1, sDie1, "ToPhase2");
        AddExitTransition(sDie1, sIdle2);

        AddAnyStateTriggerTransition(sm, sDie2, "ToPhase3");
        AddExitTransition(sDie2, sIdle3);

        AddTriggerTransition(sIdle3, sSkill3, "CastSkill");
        AddExitTransition(sSkill3, sIdle3);

        AddAnyStateTriggerTransition(sm, sDie3, "Die");

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static AnimatorOverrideController[] BuildArmAnimatorControllers()
    {
        AnimationClip armDieClip = CreateOrUpdateClip($"{ZakumArtRoot}/Arm_die", $"{AnimOutputRoot}/Zakum_Arm_Die.anim", 13.25f, false);
        AnimationClip[] armIdleClips = new AnimationClip[8];
        for (int i = 1; i <= 8; i++)
            armIdleClips[i - 1] = CreateOrUpdateClip($"{ZakumArtRoot}/Arm{i}", $"{AnimOutputRoot}/Zakum_Arm{i}_Idle.anim", 6.67f, true);

        string baseControllerPath = $"{AnimOutputRoot}/ZakumArm.controller";
        AnimatorController baseCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(baseControllerPath);
        if (baseCtrl == null)
            baseCtrl = AnimatorController.CreateAnimatorControllerAtPath(baseControllerPath);

        ResetController(baseCtrl);
        baseCtrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = baseCtrl.layers[0].stateMachine;
        AnimatorState sIdle = sm.AddState("Idle");
        sIdle.motion = armIdleClips[0];
        sm.defaultState = sIdle;

        AnimatorState sDie = sm.AddState("Die");
        sDie.motion = armDieClip;

        AddAnyStateTriggerTransition(sm, sDie, "Die");
        EditorUtility.SetDirty(baseCtrl);

        AnimatorOverrideController[] overrides = new AnimatorOverrideController[8];
        for (int i = 1; i <= 8; i++)
        {
            string overridePath = $"{AnimOutputRoot}/ZakumArm_{i}.overrideController";
            AnimatorOverrideController ov = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
            if (ov == null)
            {
                ov = new AnimatorOverrideController(baseCtrl);
                AssetDatabase.CreateAsset(ov, overridePath);
            }
            else
            {
                ov.runtimeAnimatorController = baseCtrl;
            }

            List<KeyValuePair<AnimationClip, AnimationClip>> pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            ov.GetOverrides(pairs);
            for (int p = 0; p < pairs.Count; p++)
            {
                if (pairs[p].Key == armIdleClips[0])
                    pairs[p] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[p].Key, armIdleClips[i - 1]);
            }
            ov.ApplyOverrides(pairs);
            EditorUtility.SetDirty(ov);
            overrides[i - 1] = ov;
        }

        return overrides;
    }

    private static AnimationClip CreateOrUpdateClip(string spriteFolder, string clipPath, float fps, bool loop)
    {
        Sprite[] sprites = LoadSortedSprites(spriteFolder);
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, clipPath);
        }

        clip.frameRate = Mathf.Max(1f, fps);
        EditorCurveBinding binding = new EditorCurveBinding
        {
            type = typeof(SpriteRenderer),
            path = string.Empty,
            propertyName = "m_Sprite"
        };

        ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe
            {
                time = i / clip.frameRate,
                value = sprites[i]
            };
        }
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        SerializedObject so = new SerializedObject(clip);
        SerializedProperty settings = so.FindProperty("m_AnimationClipSettings");
        if (settings != null)
        {
            settings.FindPropertyRelative("m_LoopTime").boolValue = loop;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static Sprite[] LoadSortedSprites(string folderPath)
    {
        if (!Directory.Exists(folderPath))
            return Array.Empty<Sprite>();

        string[] files = Directory.GetFiles(folderPath, "*.png", SearchOption.TopDirectoryOnly);
        Array.Sort(files, CompareFilePathsNaturally);

        List<Sprite> sprites = new List<Sprite>(files.Length);
        for (int i = 0; i < files.Length; i++)
        {
            string assetPath = files[i].Replace('\\', '/');
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sp != null)
                sprites.Add(sp);
        }
        return sprites.ToArray();
    }

    private static int CompareFilePathsNaturally(string a, string b)
    {
        string nameA = Path.GetFileNameWithoutExtension(a) ?? string.Empty;
        string nameB = Path.GetFileNameWithoutExtension(b) ?? string.Empty;

        int ia = 0, ib = 0;
        while (ia < nameA.Length && ib < nameB.Length)
        {
            bool digitA = char.IsDigit(nameA[ia]);
            bool digitB = char.IsDigit(nameB[ib]);

            if (digitA && digitB)
            {
                int startA = ia;
                while (ia < nameA.Length && char.IsDigit(nameA[ia])) ia++;
                int startB = ib;
                while (ib < nameB.Length && char.IsDigit(nameB[ib])) ib++;

                if (long.TryParse(nameA.Substring(startA, ia - startA), out long numA) &&
                    long.TryParse(nameB.Substring(startB, ib - startB), out long numB))
                {
                    int numCmp = numA.CompareTo(numB);
                    if (numCmp != 0)
                        return numCmp;
                }
            }
            else
            {
                int charCmp = char.ToUpperInvariant(nameA[ia]).CompareTo(char.ToUpperInvariant(nameB[ib]));
                if (charCmp != 0)
                    return charCmp;
                ia++;
                ib++;
            }
        }

        return (nameA.Length - ia).CompareTo(nameB.Length - ib);
    }

    // ==================== NON-DESTRUCTIVE SCENE WIRING ====================

    private static void WireMap2BossArenaScene(
        RuntimeAnimatorController bodyController,
        AnimatorOverrideController[] armControllers,
        Sprite portrait,
        Sprite[] armDownSprites,
        Sprite[] rockSprites,
        bool interactive)
    {
        if (!File.Exists(ArenaScenePath))
        {
            Debug.LogWarning($"[ZakumSetupEditor] Arena scene not found at {ArenaScenePath}");
            return;
        }

        Scene originalScene = SceneManager.GetActiveScene();
        bool alreadyOpen = originalScene.path == ArenaScenePath;
        if (!alreadyOpen && originalScene.isDirty)
        {
            if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (!interactive)
                return;
        }

        Scene arenaScene = alreadyOpen
            ? originalScene
            : EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);

        try
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (enemyLayer < 0) enemyLayer = 7;
            if (groundLayer < 0) groundLayer = 3;

            GameObject zakumObj = GameObject.Find("Zakum");
            if (zakumObj == null)
            {
                Debug.LogWarning("[ZakumSetupEditor] GameObject 'Zakum' not found in Map2BossArena.unity!");
                return;
            }

            zakumObj.layer = enemyLayer;
            Animator bodyAnim = EnsureComponent<Animator>(zakumObj);
            bodyAnim.runtimeAnimatorController = bodyController;

            BoxCollider2D bodyCol = EnsureComponent<BoxCollider2D>(zakumObj);
            bodyCol.isTrigger = true;
            bodyCol.size = new Vector2(2.75f, 3.1f);
            bodyCol.offset = Vector2.zero;

            EnemyHealth bodyHealth = EnsureComponent<EnemyHealth>(zakumObj);
            SetEnemyHealthFields(bodyHealth, maxHp: 2600, hitDur: 0.1f, dieDur: 2.2f);

            ZakumBossAI bossAi = EnsureComponent<ZakumBossAI>(zakumObj);

            // Wire 8 Arms
            ZakumArmController[] armCtrls = new ZakumArmController[8];
            for (int i = 1; i <= 8; i++)
            {
                Transform armTr = zakumObj.transform.Find($"Arm{i}");
                if (armTr == null)
                    continue;

                GameObject armObj = armTr.gameObject;
                armObj.layer = enemyLayer;

                SpriteRenderer armSr = armObj.GetComponent<SpriteRenderer>();
                if (armSr != null)
                    armSr.flipX = false;

                Animator armAnim = EnsureComponent<Animator>(armObj);
                armAnim.runtimeAnimatorController = armControllers[i - 1];

                BoxCollider2D armCol = EnsureComponent<BoxCollider2D>(armObj);
                armCol.isTrigger = true;
                armCol.size = new Vector2(2.15f, 1.95f);
                armCol.offset = Vector2.zero;

                EnemyHealth armHp = EnsureComponent<EnemyHealth>(armObj);
                SetEnemyHealthFields(armHp, maxHp: 1300, hitDur: 0.1f, dieDur: 1.45f);

                ZakumArmController armCtrl = EnsureComponent<ZakumArmController>(armObj);
                bool isLeft = (i % 2) == 1; // Arm1,3,5,7 = left; Arm2,4,6,8 = right
                armCtrl.ConfigureMetadata(i, isLeft, bossAi);
                SerializedObject armCtrlSo = new SerializedObject(armCtrl);
                SerializedProperty armDieDurProp = armCtrlSo.FindProperty("dieAnimDuration");
                if (armDieDurProp != null)
                    armDieDurProp.floatValue = 1.45f;
                armCtrlSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(armObj);

                armCtrls[i - 1] = armCtrl;
            }

            // Wire 6 Temporary One-Way Floating Platforms
            List<GameObject> platforms = new List<GameObject>();
            GameObject[] rootObjects = arenaScene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                CollectMatchingPlatforms(rootObjects[i], platforms);
            }

            platforms.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
            for (int i = 0; i < platforms.Count; i++)
            {
                GameObject plat = platforms[i];
                plat.layer = groundLayer;
                plat.SetActive(true); // Visible in editor; hidden by ZakumBossAI.Start()

                BoxCollider2D col = EnsureComponent<BoxCollider2D>(plat);
                col.isTrigger = false;
                col.usedByEffector = true;
                col.size = new Vector2(3.45f, 0.28f);
                col.offset = Vector2.zero;

                PlatformEffector2D eff = EnsureComponent<PlatformEffector2D>(plat);
                eff.useOneWay = true;
                eff.surfaceArc = 165f;
                eff.useColliderMask = false;
                EditorUtility.SetDirty(plat);
            }

            // Disable leftover static ruins ledges so Ground Fire forces using the 6 temporary platforms
            DisableIfFound("LeftRuinsLedge");
            DisableIfFound("RightRuinsLedge");

            // Serialize ZakumBossAI references cleanly
            SerializedObject aiSo = new SerializedObject(bossAi);
            SetObjectArray(aiSo, "arms", armCtrls);
            SetObjectArray(aiSo, "temporaryPlatforms", platforms.ToArray());
            aiSo.FindProperty("portraitSprite").objectReferenceValue = portrait;
            SetObjectArray(aiSo, "armDownFrames", armDownSprites);
            SetObjectArray(aiSo, "fallingRockFrames", rockSprites);
            aiSo.FindProperty("playerLayer").intValue = LayerMask.GetMask("Player");
            aiSo.FindProperty("armMaxHealth").intValue = 1300;
            aiSo.FindProperty("bodyMaxHealth").intValue = 2600;
            aiSo.FindProperty("phase3DamageMultiplier").floatValue = 0.60f;
            aiSo.FindProperty("armDownFps").floatValue = 9.77f;
            aiSo.FindProperty("rockAnimFps").floatValue = 10.08f;
            aiSo.FindProperty("phase3RockCooldown").floatValue = 2.8f;
            aiSo.FindProperty("fallingRockSlowFraction").floatValue = 0.10f;
            aiSo.FindProperty("fallingRockSlowDuration").floatValue = 3.0f;
            aiSo.FindProperty("phase3NukeCooldown").floatValue = 9.5f;
            aiSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(zakumObj);

            // Quiet generic Golem banner inside Zakum arena while keeping portal logic intact
            GolemArenaManager arenaMgr = UnityEngine.Object.FindFirstObjectByType<GolemArenaManager>();
            if (arenaMgr != null)
            {
                SerializedObject mgrSo = new SerializedObject(arenaMgr);
                SerializedProperty showProp = mgrSo.FindProperty("showArenaMessages");
                if (showProp != null)
                    showProp.boolValue = false;
                mgrSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(arenaMgr);
            }

            EditorSceneManager.MarkSceneDirty(arenaScene);
            EditorSceneManager.SaveScene(arenaScene);
        }
        finally
        {
            if (!alreadyOpen && !string.IsNullOrEmpty(originalScene.path) && File.Exists(originalScene.path))
                EditorSceneManager.OpenScene(originalScene.path, OpenSceneMode.Single);
        }
    }

    private static void CollectMatchingPlatforms(GameObject obj, List<GameObject> results)
    {
        if (obj.name.StartsWith("Cartoon_Medieval_Field_Work_Level_Set_Building - Ladder", StringComparison.OrdinalIgnoreCase))
            results.Add(obj);

        Transform tr = obj.transform;
        for (int i = 0; i < tr.childCount; i++)
            CollectMatchingPlatforms(tr.GetChild(i).gameObject, results);
    }

    private static void DisableIfFound(string objName)
    {
        GameObject obj = GameObject.Find(objName);
        if (obj != null && obj.activeSelf)
        {
            obj.SetActive(false);
            EditorUtility.SetDirty(obj);
        }
    }

    private static void SetEnemyHealthFields(EnemyHealth hp, int maxHp, float hitDur, float dieDur)
    {
        SerializedObject so = new SerializedObject(hp);
        so.FindProperty("maxHealth").intValue = maxHp;
        so.FindProperty("hitDuration").floatValue = hitDur;
        so.FindProperty("dieDuration").floatValue = dieDur;
        so.FindProperty("destroyOnDie").boolValue = false;
        so.FindProperty("allowHitStun").boolValue = false;
        so.FindProperty("preventPlayerPush").boolValue = true;
        so.FindProperty("dieTrigger").stringValue = "Die";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetObjectArray<T>(SerializedObject so, string propName, T[] items) where T : UnityEngine.Object
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null)
            return;

        int len = items != null ? items.Length : 0;
        prop.arraySize = len;
        for (int i = 0; i < len; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    private static T EnsureComponent<T>(GameObject obj) where T : Component
    {
        T comp = obj.GetComponent<T>();
        return comp != null ? comp : obj.AddComponent<T>();
    }

    private static void ResetController(AnimatorController ctrl)
    {
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        ChildAnimatorState[] states = sm.states.ToArray();
        for (int i = 0; i < states.Length; i++)
            sm.RemoveState(states[i].state);

        AnimatorStateTransition[] anyTransitions = sm.anyStateTransitions.ToArray();
        for (int i = 0; i < anyTransitions.Length; i++)
            sm.RemoveAnyStateTransition(anyTransitions[i]);

        AnimatorControllerParameter[] parameters = ctrl.parameters.ToArray();
        for (int i = 0; i < parameters.Length; i++)
            ctrl.RemoveParameter(parameters[i]);
    }

    private static void AddTriggerTransition(AnimatorState from, AnimatorState to, string triggerName)
    {
        AnimatorStateTransition tr = from.AddTransition(to);
        tr.hasExitTime = false;
        tr.duration = 0.05f;
        tr.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
    }

    private static void AddAnyStateTriggerTransition(AnimatorStateMachine sm, AnimatorState to, string triggerName)
    {
        AnimatorStateTransition tr = sm.AddAnyStateTransition(to);
        tr.hasExitTime = false;
        tr.canTransitionToSelf = false;
        tr.duration = 0.05f;
        tr.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
    }

    private static void AddExitTransition(AnimatorState from, AnimatorState to)
    {
        AnimatorStateTransition tr = from.AddTransition(to);
        tr.hasExitTime = true;
        tr.exitTime = 0.96f;
        tr.duration = 0.05f;
    }

    private static void EnsureDirectory(string assetFolder)
    {
        if (AssetDatabase.IsValidFolder(assetFolder))
            return;

        string parent = Path.GetDirectoryName(assetFolder)?.Replace('\\', '/');
        string folderName = Path.GetFileName(assetFolder);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            EnsureDirectory(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
