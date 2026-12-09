using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click Editor builder for:
/// 1. Player Crouch & CrouchWalk animations + KnightAnimator transitions.
/// 2. Enemy_fly sprite slicing, AnimationClips, AnimatorController & Prefab.
/// 3. Enemy_Bat sprite slicing, AnimationClips, AnimatorController & Prefab.
/// 4. Mini-boss Golem + ArmProjectile + Laser sprite slicing, clips, controllers & Prefabs.
/// 5. Closed GolemArena.unity scene with entry portal only (exit portal spawns only upon Golem death).
/// </summary>
public static class MonsterAndArenaSetupEditor
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    private const string GatePrefabPath = "Assets/Prefabs/Gate.prefab";
    private const string KnightControllerPath = "Assets/Animation/KnightAnimator.controller";

    private const string KnightCrouchPng = "Assets/Tile/character/FreeKnight/Colour2/Outline/120x80_PNGSheets/_Crouch.png";
    private const string KnightCrouchWalkPng = "Assets/Tile/character/FreeKnight/Colour2/Outline/120x80_PNGSheets/_CrouchWalk.png";

    private const string EnemyFlyFolder = "Assets/Tile/Monster/Enemy_fly";
    private const string EnemyBatFolder = "Assets/Tile/Monster/Bat";
    private const string GolemSheetPath = "Assets/Tile/Boss/Mini-boss Golem/PNG sheet/Character_sheet.png";
    private const string GolemProjSheetPath = "Assets/Tile/Boss/Mini-boss Golem/weapon PNG/arm_projectile_glowing.png";
    private const string GolemLaserSheetPath = "Assets/Tile/Boss/Mini-boss Golem/weapon PNG/Laser_sheet.png";

    private const string GroundSpritePath = "Assets/Tile/map nhan gioi/Platformer/Cartoon_Medieval_Field_Work_Level_Set_Platformer - Ground 02.png";
    private const string PillarSpritePath = "Assets/Tile/map nhan gioi/Building/Cartoon_Medieval_Field_Work_Level_Set_Building - Pillar 01.png";
    private const string BgLayer0Path = "Assets/Tile/map nhan gioi/Background/Cartoon_Medieval_Field_Work_Level_Set_Background - Layer 00.png";
    private const string BgLayer1Path = "Assets/Tile/map nhan gioi/Background/Cartoon_Medieval_Field_Work_Level_Set_Background - Layer 01.png";
    private const string BgLayer2Path = "Assets/Tile/map nhan gioi/Background/Layer_2.png";

    private const string EnemyFlyPrefabPath = "Assets/Prefabs/Enemies/Enemy_fly.prefab";
    private const string EnemyBatPrefabPath = "Assets/Prefabs/Enemies/Enemy_Bat.prefab";
    private const string GolemBossPrefabPath = "Assets/Prefabs/Enemies/Golem_Boss.prefab";
    private const string GolemProjPrefabPath = "Assets/Prefabs/Boss/GolemProjectile.prefab";
    private const string GolemLaserPrefabPath = "Assets/Prefabs/Boss/GolemLaser.prefab";
    private const string GolemArenaScenePath = "Assets/Scenes/GolemArena.unity";

    private const int GroundLayer = 3; // "Grounded"
    private const int EnemyLayer = 7;  // "Enemy"

    [MenuItem("Tools/Setup/Build Crouch, Monsters, Golem Boss & Arena")]
    public static void BuildAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EnsureFolder("Assets", "Animation");
        EnsureFolder("Assets/Animation", "Enemy_fly");
        EnsureFolder("Assets/Animation", "Enemy_Bat");
        EnsureFolder("Assets/Animation", "Golem");
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets/Prefabs", "Enemies");
        EnsureFolder("Assets/Prefabs", "Boss");
        EnsureFolder("Assets", "Scenes");

        SetupPlayerCrouchAnimations();
        GameObject flyPrefab = BuildEnemyFlyAssetsAndPrefab();
        GameObject batPrefab = BuildEnemyBatAssetsAndPrefab();
        GameObject golemPrefab = BuildGolemBossAssetsAndPrefab();

        if (!File.Exists(GolemArenaScenePath))
            BuildGolemArenaScene(golemPrefab);
        else
            ProjectPolishFixEditor.FixGolemArenaInPlace();

        RegisterArenaSceneInBuildSettings();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"[MonsterAndArenaSetupEditor] Setup completed safely (existing Arena layout preserved)! Prefabs: {flyPrefab?.name}, {batPrefab?.name}, {golemPrefab?.name}."
        );
    }

    [MenuItem("Tools/Setup/Recreate Fresh Golem Arena Scene (Resets Layout)")]
    public static void RecreateFreshArenaScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        GameObject golemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GolemBossPrefabPath);
        if (golemPrefab == null)
            golemPrefab = BuildGolemBossAssetsAndPrefab();

        BuildGolemArenaScene(golemPrefab);
        RegisterArenaSceneInBuildSettings();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[MonsterAndArenaSetupEditor] Recreated fresh GolemArena.unity!");
    }

    // =========================================================================
    // 1. PLAYER CROUCH
    // =========================================================================

    public static void SetupPlayerCrouchAnimations()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(KnightControllerPath);
        if (controller == null)
        {
            Debug.LogError("[MonsterAndArenaSetupEditor] Missing KnightAnimator.controller at " + KnightControllerPath);
            return;
        }

        EnsureParameter(controller, "IsCrouching", AnimatorControllerParameterType.Bool);

        Sprite[] crouchSprites = LoadSortedSprites(KnightCrouchPng);
        Sprite[] crouchWalkSprites = LoadSortedSprites(KnightCrouchWalkPng);

        AnimationClip crouchClip = CreateOrUpdateSpriteClip("Assets/Animation/Crouch.anim", crouchSprites, 8f, loop: true);
        AnimationClip crouchWalkClip = CreateOrUpdateSpriteClip("Assets/Animation/CrouchWalk.anim", crouchWalkSprites, 10f, loop: true);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = FindState(sm, "idle");
        AnimatorState runState = FindState(sm, "Run");
        AnimatorState fallState = FindState(sm, "fall");

        AnimatorState crouchState = EnsureState(sm, "Crouch", crouchClip, new Vector3(260f, 180f, 0f));
        AnimatorState crouchWalkState = EnsureState(sm, "CrouchWalk", crouchWalkClip, new Vector3(520f, 180f, 0f));

        // Crouch <-> CrouchWalk
        EnsureTransition(crouchState, crouchWalkState, new[]
        {
            Cond(AnimatorConditionMode.Greater, 0.1f, "Speed")
        });
        EnsureTransition(crouchWalkState, crouchState, new[]
        {
            Cond(AnimatorConditionMode.Less, 0.1f, "Speed")
        });

        // idle / Run -> Crouch / CrouchWalk
        if (idleState != null)
        {
            EnsureTransition(idleState, crouchState, new[]
            {
                Cond(AnimatorConditionMode.If, 0f, "IsCrouching")
            });
            EnsureTransition(crouchState, idleState, new[]
            {
                Cond(AnimatorConditionMode.IfNot, 0f, "IsCrouching")
            });
            EnsureTransition(crouchWalkState, idleState, new[]
            {
                Cond(AnimatorConditionMode.IfNot, 0f, "IsCrouching"),
                Cond(AnimatorConditionMode.Less, 0.1f, "Speed")
            });
        }

        if (runState != null)
        {
            EnsureTransition(runState, crouchWalkState, new[]
            {
                Cond(AnimatorConditionMode.If, 0f, "IsCrouching"),
                Cond(AnimatorConditionMode.Greater, 0.1f, "Speed")
            });
            EnsureTransition(runState, crouchState, new[]
            {
                Cond(AnimatorConditionMode.If, 0f, "IsCrouching"),
                Cond(AnimatorConditionMode.Less, 0.1f, "Speed")
            });
            EnsureTransition(crouchWalkState, runState, new[]
            {
                Cond(AnimatorConditionMode.IfNot, 0f, "IsCrouching"),
                Cond(AnimatorConditionMode.Greater, 0.1f, "Speed")
            });
        }

        if (fallState != null)
        {
            EnsureTransition(crouchState, fallState, new[]
            {
                Cond(AnimatorConditionMode.IfNot, 0f, "IsGrounded")
            });
            EnsureTransition(crouchWalkState, fallState, new[]
            {
                Cond(AnimatorConditionMode.IfNot, 0f, "IsGrounded")
            });
        }

        EditorUtility.SetDirty(controller);
    }

    // =========================================================================
    // 2. ENEMY_FLY
    // =========================================================================

    public static GameObject BuildEnemyFlyAssetsAndPrefab()
    {
        Sprite[] idleSprites = EnsureUniformGridSliceAndLoad($"{EnemyFlyFolder}/Enemy3-Idle.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] flySprites = EnsureUniformGridSliceAndLoad($"{EnemyFlyFolder}/Enemy3-Fly.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] smashStartSprites = EnsureUniformGridSliceAndLoad($"{EnemyFlyFolder}/Enemy3-AttackSmashStart.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] smashLoopSprites = EnsureUniformGridSliceAndLoad($"{EnemyFlyFolder}/Enemy3-AttackSmashLoop.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] smashEndSprites = EnsureUniformGridSliceAndLoad($"{EnemyFlyFolder}/Enemy3-SmashEnd.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] hitSprites = EnsureUniformGridSliceAndLoad($"{EnemyFlyFolder}/Enemy3-Hit.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] dieSprites = EnsureUniformGridSliceAndLoad($"{EnemyFlyFolder}/Enemy3-Die.png", 64, 64, new Vector2(0.5f, 0.5f));

        AnimationClip idleClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_fly/Idle.anim", idleSprites, 10f, true);
        AnimationClip flyClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_fly/Fly.anim", flySprites, 12f, true);
        AnimationClip startClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_fly/AttackSmashStart.anim", smashStartSprites, 19f, false);
        AnimationClip loopClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_fly/AttackSmashLoop.anim", smashLoopSprites, 14f, true);
        AnimationClip endClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_fly/SmashEnd.anim", smashEndSprites, 15f, false);
        AnimationClip hitClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_fly/Hit.anim", hitSprites, 12f, false);
        AnimationClip dieClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_fly/Die.anim", dieSprites, 14f, false);

        string ctrlPath = "Assets/Animation/Enemy_fly/EnemyFly.controller";
        AnimatorController ctrl = LoadOrResetControllerAtPath(ctrlPath);
        EnsureParameter(ctrl, "Speed", AnimatorControllerParameterType.Float);
        EnsureParameter(ctrl, "IsMoving", AnimatorControllerParameterType.Bool);
        EnsureParameter(ctrl, "IsDiving", AnimatorControllerParameterType.Bool);
        EnsureParameter(ctrl, "DiveStart", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "DiveEnd", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "Hit", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idleState = EnsureState(sm, "Idle", idleClip, new Vector3(240f, 40f, 0f));
        AnimatorState flyState = EnsureState(sm, "Fly", flyClip, new Vector3(500f, 40f, 0f));
        AnimatorState diveStartState = EnsureState(sm, "AttackSmashStart", startClip, new Vector3(240f, 160f, 0f));
        AnimatorState diveLoopState = EnsureState(sm, "AttackSmashLoop", loopClip, new Vector3(500f, 160f, 0f));
        AnimatorState smashEndState = EnsureState(sm, "SmashEnd", endClip, new Vector3(760f, 160f, 0f));
        AnimatorState hitState = EnsureState(sm, "Hit", hitClip, new Vector3(240f, 280f, 0f));
        AnimatorState dieState = EnsureState(sm, "Die", dieClip, new Vector3(500f, 280f, 0f));
        sm.defaultState = idleState;

        EnsureTransition(idleState, flyState, new[] { Cond(AnimatorConditionMode.If, 0f, "IsMoving") });
        EnsureTransition(flyState, idleState, new[] { Cond(AnimatorConditionMode.IfNot, 0f, "IsMoving") });

        EnsureAnyStateTransition(sm, diveStartState, new[] { Cond(AnimatorConditionMode.If, 0f, "DiveStart") });
        EnsureTransition(diveStartState, diveLoopState, new[] { Cond(AnimatorConditionMode.If, 0f, "IsDiving") });
        EnsureTransition(diveLoopState, smashEndState, new[] { Cond(AnimatorConditionMode.IfNot, 0f, "IsDiving") });
        EnsureExitTransition(smashEndState, flyState, 0.95f);

        EnsureAnyStateTransition(sm, hitState, new[] { Cond(AnimatorConditionMode.If, 0f, "Hit") });
        EnsureExitTransition(hitState, flyState, 0.95f);

        EnsureAnyStateTransition(sm, dieState, new[] { Cond(AnimatorConditionMode.If, 0f, "Die") });

        EditorUtility.SetDirty(ctrl);

        GameObject root = new GameObject("Enemy_fly");
        root.layer = EnemyLayer;

        Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D col = root.AddComponent<CircleCollider2D>();
        col.radius = 0.48f;

        EnemyHealth health = root.AddComponent<EnemyHealth>();
        health.Configure(60, 0.35f, 1.25f, newDestroyOnDie: true, newAllowHitStun: true);

        root.AddComponent<EnemyFlyAI>();

        GameObject visual = CreateEnemyVisualChild(root, "Visual", idleSprites.Length > 0 ? idleSprites[0] : null, ctrl, new Vector3(1.6f, 1.6f, 1f));
        visual.AddComponent<EnemyAnimationEvent>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, EnemyFlyPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    // =========================================================================
    // 3. ENEMY_BAT
    // =========================================================================

    public static GameObject BuildEnemyBatAssetsAndPrefab()
    {
        Sprite[] sleepSprites = EnsureUniformGridSliceAndLoad($"{EnemyBatFolder}/Bat-Sleep.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] wakeSprites = EnsureUniformGridSliceAndLoad($"{EnemyBatFolder}/Bat-WakeUp.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] idleFlySprites = EnsureUniformGridSliceAndLoad($"{EnemyBatFolder}/Bat-IdleFly.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] runSprites = EnsureUniformGridSliceAndLoad($"{EnemyBatFolder}/Bat-Run.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] atk1Sprites = EnsureUniformGridSliceAndLoad($"{EnemyBatFolder}/Bat-Attack1.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] atk2Sprites = EnsureUniformGridSliceAndLoad($"{EnemyBatFolder}/Bat-Attack2.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] hurtSprites = EnsureUniformGridSliceAndLoad($"{EnemyBatFolder}/Bat-Hurt.png", 64, 64, new Vector2(0.5f, 0.5f));
        Sprite[] dieSprites = EnsureUniformGridSliceAndLoad($"{EnemyBatFolder}/Bat-Die.png", 64, 64, new Vector2(0.5f, 0.5f));

        AnimationClip sleepClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_Bat/Sleep.anim", sleepSprites, 6f, true);
        AnimationClip wakeClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_Bat/WakeUp.anim", wakeSprites, 16f, false);
        AnimationClip idleFlyClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_Bat/IdleFly.anim", idleFlySprites, 12f, true);
        AnimationClip runClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_Bat/Run.anim", runSprites, 14f, true);
        AnimationClip atk1Clip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_Bat/Attack1.anim", atk1Sprites, 14f, false);
        AnimationClip atk2Clip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_Bat/Attack2.anim", atk2Sprites, 14f, false);
        AnimationClip hurtClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_Bat/Hurt.anim", hurtSprites, 12f, false);
        AnimationClip dieClip = CreateOrUpdateSpriteClip("Assets/Animation/Enemy_Bat/Die.anim", dieSprites, 14f, false);

        string ctrlPath = "Assets/Animation/Enemy_Bat/EnemyBat.controller";
        AnimatorController ctrl = LoadOrResetControllerAtPath(ctrlPath);
        EnsureParameter(ctrl, "IsAwake", AnimatorControllerParameterType.Bool);
        EnsureParameter(ctrl, "WakeUp", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "IsChasing", AnimatorControllerParameterType.Bool);
        EnsureParameter(ctrl, "Attack1", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "Attack2", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "Hit", AnimatorControllerParameterType.Trigger);
        EnsureParameter(ctrl, "Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState sleepState = EnsureState(sm, "Sleep", sleepClip, new Vector3(120f, 40f, 0f));
        AnimatorState wakeState = EnsureState(sm, "WakeUp", wakeClip, new Vector3(340f, 40f, 0f));
        AnimatorState idleState = EnsureState(sm, "IdleFly", idleFlyClip, new Vector3(580f, 40f, 0f));
        AnimatorState runState = EnsureState(sm, "Run", runClip, new Vector3(820f, 40f, 0f));
        AnimatorState atk1State = EnsureState(sm, "Attack1", atk1Clip, new Vector3(340f, 160f, 0f));
        AnimatorState atk2State = EnsureState(sm, "Attack2", atk2Clip, new Vector3(580f, 160f, 0f));
        AnimatorState hurtState = EnsureState(sm, "Hurt", hurtClip, new Vector3(340f, 270f, 0f));
        AnimatorState dieState = EnsureState(sm, "Die", dieClip, new Vector3(580f, 270f, 0f));
        sm.defaultState = sleepState;

        EnsureTransition(sleepState, wakeState, new[] { Cond(AnimatorConditionMode.If, 0f, "WakeUp") });
        EnsureExitTransition(wakeState, idleState, 0.95f);
        EnsureTransition(sleepState, idleState, new[] { Cond(AnimatorConditionMode.If, 0f, "IsAwake") });

        EnsureTransition(idleState, runState, new[] { Cond(AnimatorConditionMode.If, 0f, "IsChasing") });
        EnsureTransition(runState, idleState, new[] { Cond(AnimatorConditionMode.IfNot, 0f, "IsChasing") });

        EnsureAnyStateTransition(sm, atk1State, new[] { Cond(AnimatorConditionMode.If, 0f, "Attack1") });
        EnsureExitTransition(atk1State, idleState, 0.95f);

        EnsureAnyStateTransition(sm, atk2State, new[] { Cond(AnimatorConditionMode.If, 0f, "Attack2") });
        EnsureExitTransition(atk2State, idleState, 0.95f);

        EnsureAnyStateTransition(sm, hurtState, new[] { Cond(AnimatorConditionMode.If, 0f, "Hit") });
        EnsureExitTransition(hurtState, idleState, 0.95f);

        EnsureAnyStateTransition(sm, dieState, new[] { Cond(AnimatorConditionMode.If, 0f, "Die") });

        EditorUtility.SetDirty(ctrl);

        GameObject root = new GameObject("Enemy_Bat");
        root.layer = EnemyLayer;

        Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D col = root.AddComponent<CircleCollider2D>();
        col.radius = 0.42f;

        EnemyHealth health = root.AddComponent<EnemyHealth>();
        health.Configure(45, 0.35f, 0.9f, newDestroyOnDie: true, newAllowHitStun: true);

        root.AddComponent<EnemyBatAI>();

        GameObject visual = CreateEnemyVisualChild(root, "Visual", idleFlySprites.Length > 0 ? idleFlySprites[0] : null, ctrl, new Vector3(1.65f, 1.65f, 1f));
        visual.AddComponent<EnemyAnimationEvent>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, EnemyBatPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    // =========================================================================
    // 4. MINI-BOSS GOLEM & WEAPON PREFABS
    // =========================================================================

    public static GameObject BuildGolemBossAssetsAndPrefab()
    {
        // Golem Character_sheet: 1000x1000 -> 10x10 cells of 100x100; exact feet center at (0.49, 0.30)
        Dictionary<string, Sprite> golemGrid = EnsureNamedGridSlice(GolemSheetPath, 100, 100, 10, 10, new Vector2(0.49f, 0.30f), "Golem");

        Sprite[] idleFrames = PickRowRange(golemGrid, "Golem", 0, 0, 4);
        Sprite[] moveFrames = PickRowRange(golemGrid, "Golem", 1, 0, 8);
        Sprite[] rangedFrames = PickRowRange(golemGrid, "Golem", 2, 0, 9);
        Sprite[] shieldFrames = PickRowRange(golemGrid, "Golem", 3, 0, 8);
        Sprite[] meleeFrames = PickRowRange(golemGrid, "Golem", 4, 0, 7);
        Sprite[] laserCastFrames = PickRowRange(golemGrid, "Golem", 5, 0, 7);
        Sprite[] hurtFrames = PickRowRange(golemGrid, "Golem", 6, 0, 10);

        List<Sprite> dieList = new List<Sprite>();
        dieList.AddRange(PickRowRange(golemGrid, "Golem", 7, 0, 10));
        dieList.AddRange(PickRowRange(golemGrid, "Golem", 8, 0, 4));
        Sprite[] dieFrames = dieList.ToArray();

        AnimationClip idleClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/Idle.anim", idleFrames, 8f, true);
        AnimationClip moveClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/Move.anim", moveFrames, 13f, true);
        AnimationClip meleeClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/MeleeSmash.anim", meleeFrames, 6.5f, false);
        AnimationClip rangedClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/RangedShoot.anim", rangedFrames, 7f, false);
        AnimationClip shieldClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/ShieldBlock.anim", shieldFrames, 7.25f, false);
        AnimationClip laserCastClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/LaserCast.anim", laserCastFrames, 5.6f, false);
        AnimationClip hurtClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/Hurt.anim", hurtFrames, 20f, false);
        AnimationClip dieClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/Die.anim", dieFrames, 14f, false);

        string golemCtrlPath = "Assets/Animation/Golem/Golem.controller";
        AnimatorController golemCtrl = LoadOrResetControllerAtPath(golemCtrlPath);
        EnsureParameter(golemCtrl, "IsMoving", AnimatorControllerParameterType.Bool);
        EnsureParameter(golemCtrl, "IsShielding", AnimatorControllerParameterType.Bool);
        EnsureParameter(golemCtrl, "MeleeAttack", AnimatorControllerParameterType.Trigger);
        EnsureParameter(golemCtrl, "RangedAttack", AnimatorControllerParameterType.Trigger);
        EnsureParameter(golemCtrl, "LaserTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParameter(golemCtrl, "ShieldTrigger", AnimatorControllerParameterType.Trigger);
        EnsureParameter(golemCtrl, "Hit", AnimatorControllerParameterType.Trigger);
        EnsureParameter(golemCtrl, "Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = golemCtrl.layers[0].stateMachine;
        AnimatorState idleState = EnsureState(sm, "Idle", idleClip, new Vector3(260f, 40f, 0f));
        AnimatorState moveState = EnsureState(sm, "Move", moveClip, new Vector3(540f, 40f, 0f));
        AnimatorState meleeState = EnsureState(sm, "MeleeSmash", meleeClip, new Vector3(120f, 180f, 0f));
        AnimatorState rangedState = EnsureState(sm, "RangedShoot", rangedClip, new Vector3(360f, 180f, 0f));
        AnimatorState laserState = EnsureState(sm, "LaserCast", laserCastClip, new Vector3(600f, 180f, 0f));
        AnimatorState shieldState = EnsureState(sm, "ShieldBlock", shieldClip, new Vector3(840f, 180f, 0f));
        AnimatorState hurtState = EnsureState(sm, "Hurt", hurtClip, new Vector3(260f, 300f, 0f));
        AnimatorState dieState = EnsureState(sm, "Die", dieClip, new Vector3(540f, 300f, 0f));
        sm.defaultState = idleState;

        EnsureTransition(idleState, moveState, new[] { Cond(AnimatorConditionMode.If, 0f, "IsMoving") });
        EnsureTransition(moveState, idleState, new[] { Cond(AnimatorConditionMode.IfNot, 0f, "IsMoving") });

        EnsureAnyStateTransition(sm, meleeState, new[] { Cond(AnimatorConditionMode.If, 0f, "MeleeAttack") });
        EnsureExitTransition(meleeState, idleState, 0.95f);

        EnsureAnyStateTransition(sm, rangedState, new[] { Cond(AnimatorConditionMode.If, 0f, "RangedAttack") });
        EnsureExitTransition(rangedState, idleState, 0.95f);

        EnsureAnyStateTransition(sm, laserState, new[] { Cond(AnimatorConditionMode.If, 0f, "LaserTrigger") });
        EnsureExitTransition(laserState, idleState, 0.95f);

        EnsureAnyStateTransition(sm, shieldState, new[] { Cond(AnimatorConditionMode.If, 0f, "ShieldTrigger") });
        EnsureTransition(shieldState, idleState, new[] { Cond(AnimatorConditionMode.IfNot, 0f, "IsShielding") });

        EnsureAnyStateTransition(sm, hurtState, new[] { Cond(AnimatorConditionMode.If, 0f, "Hit") });
        EnsureExitTransition(hurtState, idleState, 0.95f);

        EnsureAnyStateTransition(sm, dieState, new[] { Cond(AnimatorConditionMode.If, 0f, "Die") });
        EditorUtility.SetDirty(golemCtrl);

        // Arm projectile prefab
        GameObject projPrefab = BuildGolemProjectilePrefab();
        // Laser beam prefab
        GameObject laserPrefab = BuildGolemLaserPrefab();

        // Golem Boss prefab
        GameObject root = new GameObject("Golem_Boss");
        root.layer = EnemyLayer;

        Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
        rb.mass = 250f;
        rb.gravityScale = 3f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        BoxCollider2D col = root.AddComponent<BoxCollider2D>();
        col.size = new Vector2(3.10f, 3.20f);
        col.offset = new Vector2(0f, 1.60f);

        EnemyHealth health = root.AddComponent<EnemyHealth>();
        health.Configure(580, 0.45f, 1.6f, newDestroyOnDie: false, newAllowHitStun: true);

        GameObject visual = CreateEnemyVisualChild(root, "Visual", idleFrames.Length > 0 ? idleFrames[0] : null, golemCtrl, new Vector3(7.0f, 7.0f, 1f));
        visual.AddComponent<EnemyAnimationEvent>();

        Transform meleePoint = new GameObject("MeleeAttackPoint").transform;
        meleePoint.SetParent(root.transform, false);
        meleePoint.localPosition = new Vector3(2.35f, 1.35f, 0f);

        Transform projPoint = new GameObject("ProjectileFirePoint").transform;
        projPoint.SetParent(root.transform, false);
        projPoint.localPosition = new Vector3(2.05f, 2.34f, 0f);

        Transform laserPoint = new GameObject("LaserFirePoint").transform;
        laserPoint.SetParent(root.transform, false);
        // Positioned at Golem's glowing eye (0.15, 2.55): mega beam (3.0u) hits standing Knight (1.37u) while crouched Knight (0.77u) ducks underneath.
        laserPoint.localPosition = new Vector3(0.15f, 2.55f, 0f);

        GolemBossAI bossAI = root.AddComponent<GolemBossAI>();
        SerializedObject bossSO = new SerializedObject(bossAI);
        bossSO.FindProperty("meleeAttackPoint").objectReferenceValue = meleePoint;
        bossSO.FindProperty("projectileFirePoint").objectReferenceValue = projPoint;
        bossSO.FindProperty("laserFirePoint").objectReferenceValue = laserPoint;
        bossSO.FindProperty("projectilePrefab").objectReferenceValue = projPrefab;
        bossSO.FindProperty("laserPrefab").objectReferenceValue = laserPrefab;
        bossSO.FindProperty("animator").objectReferenceValue = visual.GetComponent<Animator>();
        bossSO.FindProperty("spriteRenderer").objectReferenceValue = visual.GetComponent<SpriteRenderer>();
        bossSO.ApplyModifiedPropertiesWithoutUndo();

        GameObject bossPrefab = PrefabUtility.SaveAsPrefabAsset(root, GolemBossPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        return bossPrefab;
    }

    private static GameObject BuildGolemProjectilePrefab()
    {
        Dictionary<string, Sprite> grid = EnsureNamedGridSlice(GolemProjSheetPath, 100, 100, 3, 3, new Vector2(0.77f, 0.635f), "GolemProj");
        List<Sprite> frames = new List<Sprite>();
        frames.AddRange(PickRowRange(grid, "GolemProj", 0, 0, 3));
        frames.AddRange(PickRowRange(grid, "GolemProj", 1, 0, 3));
        Sprite[] projFrames = frames.ToArray();

        AnimationClip clip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/ArmProjectile.anim", projFrames, 12f, true);
        AnimatorController ctrl = LoadOrResetControllerAtPath("Assets/Animation/Golem/GolemProjectile.controller");
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        sm.defaultState = EnsureState(sm, "Fly", clip, new Vector3(240f, 80f, 0f));
        EditorUtility.SetDirty(ctrl);

        GameObject obj = new GameObject("GolemProjectile");
        obj.transform.localScale = new Vector3(7.0f, 7.0f, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = projFrames.Length > 0 ? projFrames[0] : null;
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 6;

        Animator anim = obj.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;

        Rigidbody2D rb = obj.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.linearDamping = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CapsuleCollider2D col = obj.AddComponent<CapsuleCollider2D>();
        col.isTrigger = true;
        col.direction = CapsuleDirection2D.Horizontal;
        col.size = new Vector2(0.29f, 0.11f);

        obj.AddComponent<GolemArmProjectile>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(obj, GolemProjPrefabPath);
        UnityEngine.Object.DestroyImmediate(obj);
        return prefab;
    }

    private static GameObject BuildGolemLaserPrefab()
    {
        Dictionary<string, Sprite> grid = EnsureNamedGridSlice(GolemLaserSheetPath, 300, 100, 1, 15, new Vector2(0.17f, 0.67f), "GolemLaser");
        List<Sprite> chargeList = new List<Sprite>();
        for (int r = 1; r <= 8; r++)
            chargeList.AddRange(PickRowRange(grid, "GolemLaser", r, 0, 1));

        List<Sprite> fireList = new List<Sprite>();
        for (int r = 9; r <= 14; r++)
            fireList.AddRange(PickRowRange(grid, "GolemLaser", r, 0, 1));

        AnimationClip chargeClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/LaserCharge.anim", chargeList.ToArray(), 12f, true);
        AnimationClip fireClip = CreateOrUpdateSpriteClip("Assets/Animation/Golem/LaserFire.anim", fireList.ToArray(), 16f, true);

        AnimatorController ctrl = LoadOrResetControllerAtPath("Assets/Animation/Golem/GolemLaser.controller");
        EnsureParameter(ctrl, "IsFiring", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState chargeState = EnsureState(sm, "LaserCharge", chargeClip, new Vector3(240f, 80f, 0f));
        AnimatorState fireState = EnsureState(sm, "LaserFire", fireClip, new Vector3(500f, 80f, 0f));
        sm.defaultState = chargeState;
        EnsureTransition(chargeState, fireState, new[] { Cond(AnimatorConditionMode.If, 0f, "IsFiring") });
        EditorUtility.SetDirty(ctrl);

        GameObject obj = new GameObject("GolemLaser");
        obj.transform.localScale = new Vector3(2.0f, 13.5f, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = chargeList.Count > 0 ? chargeList[0] : null;
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 7;

        Animator anim = obj.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;

        GolemLaserBeam beam = obj.AddComponent<GolemLaserBeam>();
        SerializedObject beamSO = new SerializedObject(beam);
        beamSO.FindProperty("chargeDuration").floatValue = 1.45f;
        beamSO.FindProperty("fireDuration").floatValue = 4.0f;
        beamSO.FindProperty("hitInterval").floatValue = 0.50f;
        beamSO.FindProperty("beamThickness").floatValue = 3.0f;
        beamSO.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(obj, GolemLaserPrefabPath);
        UnityEngine.Object.DestroyImmediate(obj);
        return prefab;
    }

    // =========================================================================
    // 5. CLOSED MINI-BOSS ARENA SCENE
    // =========================================================================

    private static void BuildGolemArenaScene(GameObject golemPrefab)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        const float minX = -12f;
        const float maxX = 12f;

        // Main Camera
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5.8f;
        cam.backgroundColor = new Color(0.08f, 0.09f, 0.14f, 1f);
        camObj.transform.position = new Vector3(0f, 2.2f, -10f);
        camObj.AddComponent<AudioListener>();
        camObj.AddComponent<UniversalAdditionalCameraData>();

        CameraFollow follow = camObj.AddComponent<CameraFollow>();
        SerializedObject followSO = new SerializedObject(follow);
        followSO.FindProperty("offset").vector3Value = new Vector3(0f, 2.0f, -10f);
        followSO.FindProperty("useBounds").boolValue = true;
        followSO.FindProperty("minX").floatValue = minX + 1.5f;
        followSO.FindProperty("maxX").floatValue = maxX - 1.5f;
        followSO.FindProperty("minY").floatValue = -2f;
        followSO.FindProperty("maxY").floatValue = 7f;
        followSO.ApplyModifiedPropertiesWithoutUndo();

        // Global Light 2D covering ALL sorting layers (Default + Player)
        GameObject lightObj = new GameObject("Global Light 2D");
        Light2D light2D = lightObj.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Global;
        light2D.intensity = 1.05f;
        light2D.color = new Color(0.94f, 0.96f, 1f, 1f);
        ApplyAllSortingLayersToLight(light2D);

        CreateBackdrop(new Color(0.14f, 0.16f, 0.25f, 1f), 0f);

        // Floor top surface at y = -0.96
        CreateGroundBlock("ArenaFloor", new Vector3(0f, -1.6f, 0f), new Vector2(28f, 1.28f), new Color(0.75f, 0.78f, 0.85f, 1f));

        // Closed arena walls + ceiling (truly closed room)
        CreateWallWithVisual("LeftArenaWall", new Vector3(minX - 0.6f, 3.6f, 0f), new Vector2(1.2f, 11.5f), new Color(0.45f, 0.48f, 0.56f, 1f));
        CreateWallWithVisual("RightArenaWall", new Vector3(maxX + 0.6f, 3.6f, 0f), new Vector2(1.2f, 11.5f), new Color(0.45f, 0.48f, 0.56f, 1f));
        CreateGroundBlock("ArenaCeiling", new Vector3(0f, 8.8f, 0f), new Vector2(28f, 1.2f), new Color(0.45f, 0.48f, 0.56f, 1f));

        // Tactical one-way platforms (jump through from below, stand on top)
        CreateGroundBlock("LeftLedge", new Vector3(-6.2f, 1.45f, 0f), new Vector2(3.6f, 0.45f), new Color(0.68f, 0.72f, 0.8f, 1f), usePillarSprite: true, oneWay: true);
        CreateGroundBlock("RightLedge", new Vector3(6.8f, 3.8f, 0f), new Vector2(3.6f, 0.45f), new Color(0.68f, 0.72f, 0.8f, 1f), usePillarSprite: true, oneWay: true);
        CreateGroundBlock("LowCrouchArch", new Vector3(0.0f, 3.0f, 0f), new Vector2(3.2f, 0.45f), new Color(0.62f, 0.65f, 0.75f, 1f), usePillarSprite: true, oneWay: true);

        // HUD & CoinManager
        GameObject hudObj = new GameObject("PuzzleHudDisplay");
        hudObj.AddComponent<PuzzleHudDisplay>();

        GameObject coinObj = new GameObject("CoinManager");
        coinObj.AddComponent<CoinManager>();

        // Entry Portal ONLY (visual arrival gate with PortalExit removed; hidden cleanly on enter)
        GameObject entryGate = null;
        GameObject gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath);
        if (gatePrefab != null)
        {
            entryGate = (GameObject)PrefabUtility.InstantiatePrefab(gatePrefab);
            entryGate.name = "EntryPortal_ArrivalOnly";
            entryGate.transform.position = new Vector3(-10.2f, 0.02f, 0f);

            PortalExit exitComp = entryGate.GetComponent<PortalExit>();
            if (exitComp != null)
                UnityEngine.Object.DestroyImmediate(exitComp);

            Collider2D gateCol = entryGate.GetComponent<Collider2D>();
            if (gateCol != null)
                UnityEngine.Object.DestroyImmediate(gateCol);

            SpriteRenderer gateSr = entryGate.GetComponentInChildren<SpriteRenderer>();
            if (gateSr != null)
                gateSr.color = new Color(0.6f, 0.65f, 0.75f, 0.75f);
        }

        // Player Spawn at left entry
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(-9.2f, -0.25f, 0f);
        }

        // Mini-boss Golem on right side of arena floor
        GameObject bossInstance = null;
        if (golemPrefab != null)
        {
            bossInstance = (GameObject)PrefabUtility.InstantiatePrefab(golemPrefab);
            bossInstance.transform.position = new Vector3(5.8f, -0.96f, 0f);
        }

        // Exit Portal Spawn Marker (portal is NOT in scene yet; spawned by GolemArenaManager ONLY when Golem dies)
        GameObject exitSpawnMarker = new GameObject("ExitPortalSpawnPoint");
        exitSpawnMarker.transform.position = new Vector3(9.6f, 0.02f, 0f);

        GameObject arenaManagerObj = new GameObject("GolemArenaManager");
        GolemArenaManager manager = arenaManagerObj.AddComponent<GolemArenaManager>();
        SerializedObject mgrSO = new SerializedObject(manager);
        mgrSO.FindProperty("golemBoss").objectReferenceValue = bossInstance != null ? bossInstance.GetComponent<GolemBossAI>() : null;
        mgrSO.FindProperty("entryPortalObject").objectReferenceValue = entryGate;
        mgrSO.FindProperty("hideEntryPortalVisualOnEnter").boolValue = true;
        mgrSO.FindProperty("exitPortalPrefab").objectReferenceValue = gatePrefab;
        mgrSO.FindProperty("exitPortalSpawnPoint").objectReferenceValue = exitSpawnMarker.transform;
        mgrSO.FindProperty("nextSceneName").stringValue = "Map1";
        mgrSO.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, GolemArenaScenePath);
    }

    private static void RegisterArenaSceneInBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool exists = false;
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == GolemArenaScenePath)
            {
                exists = true;
                scenes[i].enabled = true;
                break;
            }
        }

        if (!exists)
            scenes.Add(new EditorBuildSettingsScene(GolemArenaScenePath, true));

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // =========================================================================
    // HELPERS: SLICING, ANIMATION CLIPS, TRANSITIONS, SCENE GEOMETRY
    // =========================================================================

    private static void EnsureFolder(string parent, string folderName)
    {
        string combined = $"{parent}/{folderName}";
        if (!AssetDatabase.IsValidFolder(combined))
            AssetDatabase.CreateFolder(parent, folderName);
    }

    private static Sprite[] EnsureUniformGridSliceAndLoad(string texturePath, int cellW, int cellH, Vector2 pivot)
    {
        TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[MonsterAndArenaSetupEditor] Texture not found: " + texturePath);
            return Array.Empty<Sprite>();
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.spritePixelsPerUnit = 100f;

        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (dataProvider != null)
        {
            dataProvider.InitSpriteEditorDataProvider();
            ITextureDataProvider texProvider = dataProvider.GetDataProvider<ITextureDataProvider>();
            texProvider.GetTextureActualWidthAndHeight(out int width, out int height);

            int cols = Mathf.Max(1, width / cellW);
            int rows = Mathf.Max(1, height / cellH);
            string baseName = Path.GetFileNameWithoutExtension(texturePath);

            Dictionary<string, GUID> existingIds = CollectExistingSpriteIds(dataProvider);
            List<SpriteRect> rects = new List<SpriteRect>(cols * rows);
            int idx = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int x = c * cellW;
                    int y = height - (r + 1) * cellH;
                    string spriteName = $"{baseName}_{idx}";
                    rects.Add(new SpriteRect
                    {
                        name = spriteName,
                        rect = new Rect(x, y, cellW, cellH),
                        alignment = SpriteAlignment.Custom,
                        pivot = pivot,
                        spriteID = existingIds.TryGetValue(spriteName, out GUID existingId) ? existingId : GUID.Generate()
                    });
                    idx++;
                }
            }

            dataProvider.SetSpriteRects(rects.ToArray());
            dataProvider.Apply();
        }

        importer.SaveAndReimport();
        return LoadSortedSprites(texturePath);
    }

    private static Dictionary<string, Sprite> EnsureNamedGridSlice(
        string texturePath,
        int cellW,
        int cellH,
        int cols,
        int rows,
        Vector2 pivot,
        string prefix)
    {
        TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        Dictionary<string, Sprite> result = new Dictionary<string, Sprite>();
        if (importer == null)
            return result;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.spritePixelsPerUnit = 100f;

        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (dataProvider != null)
        {
            dataProvider.InitSpriteEditorDataProvider();
            ITextureDataProvider texProvider = dataProvider.GetDataProvider<ITextureDataProvider>();
            texProvider.GetTextureActualWidthAndHeight(out int width, out int height);

            Dictionary<string, GUID> existingIds = CollectExistingSpriteIds(dataProvider);
            List<SpriteRect> rects = new List<SpriteRect>(cols * rows);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int x = c * cellW;
                    int y = height - (r + 1) * cellH;
                    if (x + cellW > width || y < 0)
                        continue;

                    string spriteName = $"{prefix}_r{r}_c{c}";
                    rects.Add(new SpriteRect
                    {
                        name = spriteName,
                        rect = new Rect(x, y, cellW, cellH),
                        alignment = SpriteAlignment.Custom,
                        pivot = pivot,
                        spriteID = existingIds.TryGetValue(spriteName, out GUID existingId) ? existingId : GUID.Generate()
                    });
                }
            }

            dataProvider.SetSpriteRects(rects.ToArray());
            dataProvider.Apply();
        }

        importer.SaveAndReimport();

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
        foreach (UnityEngine.Object asset in assets)
        {
            if (asset is Sprite sp)
                result[sp.name] = sp;
        }

        return result;
    }

    private static Sprite[] PickRowRange(Dictionary<string, Sprite> grid, string prefix, int row, int startCol, int count)
    {
        List<Sprite> list = new List<Sprite>(count);
        for (int c = startCol; c < startCol + count; c++)
        {
            string key = $"{prefix}_r{row}_c{c}";
            if (grid.TryGetValue(key, out Sprite sp))
                list.Add(sp);
        }
        return list.ToArray();
    }

    private static Sprite[] LoadSortedSprites(string assetPath)
    {
        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        List<Sprite> list = new List<Sprite>();
        foreach (UnityEngine.Object obj in all)
        {
            if (obj is Sprite sp)
                list.Add(sp);
        }

        list.Sort((a, b) => ExtractTrailingNumber(a.name).CompareTo(ExtractTrailingNumber(b.name)));
        return list.ToArray();
    }

    private static int ExtractTrailingNumber(string spriteName)
    {
        int underscore = spriteName.LastIndexOf('_');
        if (underscore >= 0 && int.TryParse(spriteName.Substring(underscore + 1), out int idx))
            return idx;
        return 0;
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

    private static Dictionary<string, GUID> CollectExistingSpriteIds(ISpriteEditorDataProvider dataProvider)
    {
        Dictionary<string, GUID> map = new Dictionary<string, GUID>();
        SpriteRect[] existing = dataProvider.GetSpriteRects();
        if (existing == null)
            return map;

        for (int i = 0; i < existing.Length; i++)
        {
            if (!string.IsNullOrEmpty(existing[i].name))
                map[existing[i].name] = existing[i].spriteID;
        }
        return map;
    }

    private static AnimatorController LoadOrResetControllerAtPath(string ctrlPath)
    {
        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
        if (ctrl == null)
            return AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

        // Preserve existing .controller GUID while safely resetting broken/old layers & parameters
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

    private static AnimatorState FindState(AnimatorStateMachine sm, string stateName)
    {
        foreach (ChildAnimatorState child in sm.states)
        {
            if (child.state.name == stateName)
                return child.state;
        }
        return null;
    }

    private static AnimatorState EnsureState(AnimatorStateMachine sm, string stateName, AnimationClip clip, Vector3 pos)
    {
        AnimatorState existing = FindState(sm, stateName);
        if (existing != null)
        {
            existing.motion = clip;
            return existing;
        }

        AnimatorState created = sm.AddState(stateName, pos);
        created.motion = clip;
        return created;
    }

    private static AnimatorCondition Cond(AnimatorConditionMode mode, float threshold, string parameter)
    {
        return new AnimatorCondition
        {
            mode = mode,
            threshold = threshold,
            parameter = parameter
        };
    }

    private static void EnsureTransition(AnimatorState from, AnimatorState to, AnimatorCondition[] conditions)
    {
        foreach (AnimatorStateTransition t in from.transitions)
        {
            if (t.destinationState == to && ConditionsMatch(t.conditions, conditions))
                return;
        }

        AnimatorStateTransition created = from.AddTransition(to);
        created.hasExitTime = false;
        created.duration = 0f;
        created.conditions = conditions;
    }

    private static void EnsureExitTransition(AnimatorState from, AnimatorState to, float exitTime)
    {
        foreach (AnimatorStateTransition t in from.transitions)
        {
            if (t.destinationState == to && t.hasExitTime)
                return;
        }

        AnimatorStateTransition created = from.AddTransition(to);
        created.hasExitTime = true;
        created.exitTime = exitTime;
        created.duration = 0f;
    }

    private static void EnsureAnyStateTransition(AnimatorStateMachine sm, AnimatorState to, AnimatorCondition[] conditions)
    {
        foreach (AnimatorStateTransition t in sm.anyStateTransitions)
        {
            if (t.destinationState == to && ConditionsMatch(t.conditions, conditions))
                return;
        }

        AnimatorStateTransition created = sm.AddAnyStateTransition(to);
        created.hasExitTime = false;
        created.canTransitionToSelf = false;
        created.duration = 0f;
        created.conditions = conditions;
    }

    private static bool ConditionsMatch(AnimatorCondition[] a, AnimatorCondition[] b)
    {
        if (a == null || b == null || a.Length != b.Length)
            return false;

        for (int i = 0; i < a.Length; i++)
        {
            if (a[i].parameter != b[i].parameter ||
                a[i].mode != b[i].mode ||
                !Mathf.Approximately(a[i].threshold, b[i].threshold))
                return false;
        }
        return true;
    }

    private static GameObject CreateEnemyVisualChild(GameObject parent, string name, Sprite initialSprite, AnimatorController ctrl, Vector3 scale)
    {
        GameObject visual = new GameObject(name);
        visual.transform.SetParent(parent.transform, false);
        visual.transform.localScale = scale;

        SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = initialSprite;
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 3;

        Animator anim = visual.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        return visual;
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
        bgRoot.transform.position = new Vector3(centerX, 2.5f, 10f);

        string[] paths = { BgLayer0Path, BgLayer1Path, BgLayer2Path };
        for (int i = 0; i < paths.Length; i++)
        {
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            if (sp == null)
                continue;

            GameObject layer = new GameObject($"BG_Layer_{i}");
            layer.transform.SetParent(bgRoot.transform, false);
            layer.transform.localScale = new Vector3(4.0f, 4.0f, 1f);

            SpriteRenderer sr = layer.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = -20 + i * 2;
            sr.color = Color.Lerp(Color.white, tint, 0.45f);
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

    private static void CreateWallWithVisual(string name, Vector3 position, Vector2 size, Color tint)
    {
        CreateGroundBlock(name, position, size, tint, usePillarSprite: true);
    }
}
