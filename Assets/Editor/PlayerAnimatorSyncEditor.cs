using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Automatically keeps KnightAnimator.controller transitions & Player.prefab Animator hierarchy clean:
/// - Fixes Attack/Attack2 exit times so AnimationEvents always fire (prevents player input/movement lock).
/// - Adds direct idle->fall & Run->fall transitions when walking off ledges without jumping.
/// - Makes fall->idle and fall->Run instant (0s duration) on landing, plus roll->Run/idle smooth exits.
/// - Disables any redundant duplicate Animator component on the Player prefab root.
/// </summary>
[InitializeOnLoad]
public static class PlayerAnimatorSyncEditor
{
    private const string ControllerPath = "Assets/Animation/KnightAnimator.controller";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    private const string CrouchAttackClipPath = "Assets/Animation/CrouchAttack.anim";

    static PlayerAnimatorSyncEditor()
    {
        EditorApplication.delayCall += RunAutoSyncOnce;
    }

    private static void RunAutoSyncOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        SyncAll(logWhenUnchanged: false);
    }

    [MenuItem("Tools/Setup/Sync Player Animator & Transitions")]
    public static void SyncFromMenu()
    {
        SyncAll(logWhenUnchanged: true);
    }

    private static void SyncAll(bool logWhenUnchanged)
    {
        bool changed = false;
        changed |= SyncKnightController();
        changed |= CleanupDuplicateRootAnimator();

        if (changed)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("[PlayerAnimatorSyncEditor] Synchronized KnightAnimator transitions & Player prefab successfully.");
        }
        else if (logWhenUnchanged)
        {
            Debug.Log("[PlayerAnimatorSyncEditor] KnightAnimator & Player prefab are already up to date.");
        }
    }

    private static bool SyncKnightController()
    {
        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ctrl == null || ctrl.layers.Length == 0)
            return false;

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState idleState = FindState(sm, "idle");
        AnimatorState runState = FindState(sm, "Run");
        AnimatorState jumpState = FindState(sm, "jump");
        AnimatorState fallState = FindState(sm, "fall");
        AnimatorState atk1State = FindState(sm, "Attack");
        AnimatorState atk2State = FindState(sm, "Attack2");
        AnimatorState rollState = FindState(sm, "roll");
        AnimatorState hitState = FindState(sm, "hit");
        AnimatorState crouchState = FindState(sm, "Crouch");
        AnimatorState crouchWalkState = FindState(sm, "CrouchWalk");
        AnimatorState crouchAttackState = FindState(sm, "CrouchAttack");

        if (idleState == null || runState == null || jumpState == null || fallState == null)
            return false;

        bool dirty = false;

        // 1. Prevent Attack / Attack2 from exiting before AttackAnimationEnd / Attack2AnimationEnd fires
        if (atk1State != null)
        {
            dirty |= FixExitTransition(atk1State, idleState, exitTime: 0.98f, duration: 0f);
            dirty |= FixExitTransition(atk1State, runState, exitTime: 0.98f, duration: 0f);
            if (atk2State != null)
                dirty |= FixImmediateTransition(atk1State, atk2State, duration: 0f);
        }

        if (atk2State != null)
        {
            dirty |= FixExitTransition(atk2State, idleState, exitTime: 0.985f, duration: 0f);
            dirty |= FixExitTransition(atk2State, runState, exitTime: 0.985f, duration: 0f);
        }

        // Remove 0.25s crossfade lag on AnyState -> hit / roll (sprite clips shouldn't blend 250ms)
        if (hitState != null)
            dirty |= FixAnyStateTransitionDuration(sm, hitState, duration: 0f);
        if (rollState != null)
            dirty |= FixAnyStateTransitionDuration(sm, rollState, duration: 0f);

        // 2. Fall -> idle / Run: instant landing (duration = 0 instead of 0.8s lag)
        dirty |= FixImmediateTransition(fallState, idleState, duration: 0f);
        dirty |= FixImmediateTransition(fallState, runState, duration: 0f);

        // 3. Ledge drop without jumping: idle -> fall & Run -> fall when ungrounded & moving downward
        AnimatorCondition[] dropConditions =
        {
            new AnimatorCondition { mode = AnimatorConditionMode.IfNot, threshold = 0f, parameter = "IsGrounded" },
            new AnimatorCondition { mode = AnimatorConditionMode.Less, threshold = -0.1f, parameter = "YVelocity" }
        };
        dirty |= EnsureInstantTransition(idleState, fallState, dropConditions);
        dirty |= EnsureInstantTransition(runState, fallState, dropConditions);

        // 4. Jump landing on higher ground before YVelocity dips below 0
        AnimatorCondition[] landIdleConds =
        {
            new AnimatorCondition { mode = AnimatorConditionMode.If, threshold = 0f, parameter = "IsGrounded" },
            new AnimatorCondition { mode = AnimatorConditionMode.Less, threshold = 0.1f, parameter = "YVelocity" },
            new AnimatorCondition { mode = AnimatorConditionMode.Less, threshold = 0.1f, parameter = "Speed" }
        };
        AnimatorCondition[] landRunConds =
        {
            new AnimatorCondition { mode = AnimatorConditionMode.If, threshold = 0f, parameter = "IsGrounded" },
            new AnimatorCondition { mode = AnimatorConditionMode.Less, threshold = 0.1f, parameter = "YVelocity" },
            new AnimatorCondition { mode = AnimatorConditionMode.Greater, threshold = 0.1f, parameter = "Speed" }
        };
        dirty |= EnsureInstantTransition(jumpState, idleState, landIdleConds);
        dirty |= EnsureInstantTransition(jumpState, runState, landRunConds);

        // 5. Snappy roll -> Run / idle
        if (rollState != null)
        {
            dirty |= FixExitTransition(rollState, idleState, exitTime: 0.95f, duration: 0f);
            dirty |= EnsureExitConditionTransition(
                rollState,
                runState,
                exitTime: 0.95f,
                duration: 0f,
                new[] { new AnimatorCondition { mode = AnimatorConditionMode.Greater, threshold = 0.1f, parameter = "Speed" } }
            );
        }

        if (hitState != null)
            dirty |= FixExitTransition(hitState, idleState, exitTime: 0.98f, duration: 0f);

        // 6. CrouchAttack state & exits (keeps Knight crouched during Golem Laser / low tunnels)
        AnimationClip crouchAttackClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(CrouchAttackClipPath);
        if (crouchAttackClip != null)
        {
            if (crouchAttackState == null)
            {
                crouchAttackState = sm.AddState("CrouchAttack", new Vector3(390f, 270f, 0f));
                crouchAttackState.motion = crouchAttackClip;
                dirty = true;
            }
            else if (crouchAttackState.motion != crouchAttackClip)
            {
                crouchAttackState.motion = crouchAttackClip;
                dirty = true;
            }

            if (crouchWalkState != null)
            {
                dirty |= EnsureExitConditionTransition(
                    crouchAttackState,
                    crouchWalkState,
                    exitTime: 0.96f,
                    duration: 0f,
                    new[]
                    {
                        new AnimatorCondition { mode = AnimatorConditionMode.If, threshold = 0f, parameter = "IsCrouching" },
                        new AnimatorCondition { mode = AnimatorConditionMode.Greater, threshold = 0.1f, parameter = "Speed" }
                    }
                );
            }

            if (crouchState != null)
            {
                dirty |= EnsureExitConditionTransition(
                    crouchAttackState,
                    crouchState,
                    exitTime: 0.96f,
                    duration: 0f,
                    new[] { new AnimatorCondition { mode = AnimatorConditionMode.If, threshold = 0f, parameter = "IsCrouching" } }
                );
            }

            dirty |= EnsureExitConditionTransition(
                crouchAttackState,
                runState,
                exitTime: 0.96f,
                duration: 0f,
                new[]
                {
                    new AnimatorCondition { mode = AnimatorConditionMode.IfNot, threshold = 0f, parameter = "IsCrouching" },
                    new AnimatorCondition { mode = AnimatorConditionMode.Greater, threshold = 0.1f, parameter = "Speed" }
                }
            );
            dirty |= EnsureExitConditionTransition(
                crouchAttackState,
                idleState,
                exitTime: 0.96f,
                duration: 0f,
                new[] { new AnimatorCondition { mode = AnimatorConditionMode.IfNot, threshold = 0f, parameter = "IsCrouching" } }
            );
        }

        if (dirty)
            EditorUtility.SetDirty(ctrl);

        return dirty;
    }

    private static bool CleanupDuplicateRootAnimator()
    {
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefabAsset == null)
            return false;

        Animator rootAnim = prefabAsset.GetComponent<Animator>();
        if (rootAnim == null || !rootAnim.enabled)
            return false;

        GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        bool changed = false;
        Animator[] animators = contents.GetComponentsInChildren<Animator>(true);
        if (animators.Length > 1)
        {
            Animator editableRootAnim = contents.GetComponent<Animator>();
            if (editableRootAnim != null && editableRootAnim.enabled)
            {
                editableRootAnim.enabled = false;
                changed = true;
            }
        }

        if (changed)
            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);

        PrefabUtility.UnloadPrefabContents(contents);
        return changed;
    }

    private static AnimatorState FindState(AnimatorStateMachine sm, string name)
    {
        foreach (ChildAnimatorState s in sm.states)
        {
            if (s.state.name == name)
                return s.state;
        }
        return null;
    }

    private static bool FixExitTransition(AnimatorState from, AnimatorState to, float exitTime, float duration)
    {
        bool changed = false;
        foreach (AnimatorStateTransition t in from.transitions)
        {
            if (t.destinationState != to)
                continue;

            if (!t.hasExitTime || Mathf.Abs(t.exitTime - exitTime) > 0.01f || Mathf.Abs(t.duration - duration) > 0.005f)
            {
                t.hasExitTime = true;
                t.exitTime = exitTime;
                t.duration = duration;
                changed = true;
            }
        }
        return changed;
    }

    private static bool FixImmediateTransition(AnimatorState from, AnimatorState to, float duration)
    {
        bool changed = false;
        foreach (AnimatorStateTransition t in from.transitions)
        {
            if (t.destinationState != to)
                continue;

            if (t.hasExitTime || Mathf.Abs(t.duration - duration) > 0.005f)
            {
                t.hasExitTime = false;
                t.duration = duration;
                changed = true;
            }
        }
        return changed;
    }

    private static bool EnsureInstantTransition(AnimatorState from, AnimatorState to, AnimatorCondition[] conditions)
    {
        foreach (AnimatorStateTransition existing in from.transitions)
        {
            if (existing.destinationState == to)
            {
                if (existing.hasExitTime || Mathf.Abs(existing.duration) > 0.005f)
                {
                    existing.hasExitTime = false;
                    existing.duration = 0f;
                    existing.conditions = conditions;
                    return true;
                }
                return false;
            }
        }

        AnimatorStateTransition created = from.AddTransition(to);
        created.hasExitTime = false;
        created.duration = 0f;
        created.conditions = conditions;
        return true;
    }

    private static bool FixAnyStateTransitionDuration(AnimatorStateMachine sm, AnimatorState destination, float duration)
    {
        bool changed = false;
        foreach (AnimatorStateTransition t in sm.anyStateTransitions)
        {
            if (t.destinationState != destination)
                continue;

            if (Mathf.Abs(t.duration - duration) > 0.005f)
            {
                t.duration = duration;
                changed = true;
            }
        }
        return changed;
    }

    private static bool EnsureExitConditionTransition(AnimatorState from, AnimatorState to, float exitTime, float duration, AnimatorCondition[] conditions)
    {
        foreach (AnimatorStateTransition existing in from.transitions)
        {
            if (existing.destinationState == to)
                return false;
        }

        AnimatorStateTransition created = from.AddTransition(to);
        created.hasExitTime = true;
        created.exitTime = exitTime;
        created.duration = duration;
        created.conditions = conditions;
        return true;
    }
}
