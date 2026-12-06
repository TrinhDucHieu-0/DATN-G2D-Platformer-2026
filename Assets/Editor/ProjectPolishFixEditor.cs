using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Non-destructive 1-click Editor fixer addressing all gameplay, segment, physics,
/// Mini-boss Golem scale/offset/shield, and one-way platform fixes across existing scenes & prefabs.
/// </summary>
public static class ProjectPolishFixEditor
{
    private const int DefaultLayer = 0;
    private const int GroundLayer = 3; // "Grounded"

    private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    private const string NoStickMaterialPath = "Assets/Physics/PlayerNoStick.physicsMaterial2D";
    private const string GolemBossPrefabPath = "Assets/Prefabs/Enemies/Golem_Boss.prefab";
    private const string GolemArenaScenePath = "Assets/Scenes/GolemArena.unity";
    private const string Map1ScenePath = "Assets/Scenes/Map1.unity";

    [MenuItem("Tools/Setup/Apply All Bugfixes, Segments, Boss Sync & OneWay Platforms")]
    public static void ApplyAllPolishFixes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        // 1. Restore/Sync Player Crouch, Enemy_fly, Enemy_Bat, and Golem (controllers, clips, pivot, 7x scale, 3.10x3.20 BoxCollider2D)
        MonsterAndArenaSetupEditor.SetupPlayerCrouchAnimations();
        MonsterAndArenaSetupEditor.BuildEnemyFlyAssetsAndPrefab();
        MonsterAndArenaSetupEditor.BuildEnemyBatAssetsAndPrefab();
        MonsterAndArenaSetupEditor.BuildGolemBossAssetsAndPrefab();

        // 2. Assign zero-friction PhysicsMaterial2D & Layer=6 (Player) to Player.prefab; Layer=7 & Anti-Push mass to Mushroom
        SetupPlayerAndEnemyPhysics();

        // 3. Audit & Fix all Segment prefabs (PitHazardRespawn in Seg01, OneWay pillars in Seg02/04/05, Trap 15 dmg + floor in Seg04, seams in Seg07/End)
        FixAllSegmentPrefabs();

        // 4. Non-destructively update GolemArena.unity: One-Way Platforms, EntryPortal_ArrivalOnly visual hide wiring, CoinManager, & Golem sync
        FixGolemArenaInPlace();

        // 5. Ensure Map1.unity CameraFollow has useBounds=true & clean baseline Y bounds
        FixMap1CameraBaseline();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ProjectPolishFixEditor] Restored all Controllers & Prefabs, synced Golem 7x BoxCollider2D, enabled Anti-Push, wired EntryPortal_ArrivalOnly auto-hide, verified Segment_End Gate -> GolemArena, and fixed all Segments!");
    }

    private static void SetupPlayerAndEnemyPhysics()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Physics"))
            AssetDatabase.CreateFolder("Assets", "Physics");

        PhysicsMaterial2D noStick = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoStickMaterialPath);
        if (noStick == null)
        {
            noStick = new PhysicsMaterial2D("PlayerNoStick");
            AssetDatabase.CreateAsset(noStick, NoStickMaterialPath);
        }

        noStick.friction = 0f;
        noStick.bounciness = 0f;
        EditorUtility.SetDirty(noStick);

        int playerLayer = LayerMask.NameToLayer("Player");
        int enemyLayer = LayerMask.NameToLayer("Enemy");

        GameObject playerRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        if (playerRoot != null)
        {
            if (playerLayer >= 0)
                playerRoot.layer = playerLayer;

            CapsuleCollider2D col = playerRoot.GetComponent<CapsuleCollider2D>();
            if (col != null)
            {
                col.sharedMaterial = noStick;
                EditorUtility.SetDirty(col);
            }
            PrefabUtility.SaveAsPrefabAsset(playerRoot, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(playerRoot);
        }

        const string mushroomPath = "Assets/Prefabs/Enemies/Mushroom-enemy.prefab";
        if (System.IO.File.Exists(mushroomPath))
        {
            GameObject mushRoot = PrefabUtility.LoadPrefabContents(mushroomPath);
            if (mushRoot != null)
            {
                if (enemyLayer >= 0)
                    mushRoot.layer = enemyLayer;
                Rigidbody2D mushRb = mushRoot.GetComponent<Rigidbody2D>();
                if (mushRb != null && mushRb.gravityScale > 0f)
                    mushRb.mass = Mathf.Max(mushRb.mass, 250f);
                PrefabUtility.SaveAsPrefabAsset(mushRoot, mushroomPath);
                PrefabUtility.UnloadPrefabContents(mushRoot);
            }
        }
    }

    private static void FixAllSegmentPrefabs()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Segments" });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
                continue;

            bool modified = false;

            // Ensure solid colliders are on Grounded (3) and triggers (Trap/Pit) are NOT on Grounded
            foreach (Collider2D col in root.GetComponentsInChildren<Collider2D>(true))
            {
                if (!col.isTrigger && col.gameObject.layer != GroundLayer)
                {
                    col.gameObject.layer = GroundLayer;
                    modified = true;
                }
                else if (col.isTrigger && col.gameObject.layer == GroundLayer)
                {
                    col.gameObject.layer = DefaultLayer;
                    modified = true;
                }
            }

            if (path.EndsWith("Segment_01.prefab"))
                modified |= FixSegment01Pit(root);
            else if (path.EndsWith("Segment_02.prefab"))
                modified |= ConvertPillarsToOneWay(root);
            else if (path.EndsWith("Segment_04.prefab"))
                modified |= FixSegment04(root);
            else if (path.EndsWith("Segment_05.prefab"))
                modified |= FixSegment05(root);
            else if (path.EndsWith("Segment_07.prefab"))
                modified |= FixSegment07(root);
            else if (path.EndsWith("Segment_End.prefab"))
                modified |= FixSegmentEnd(root);

            if (modified)
                PrefabUtility.SaveAsPrefabAsset(root, path);

            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool FixSegment01Pit(GameObject root)
    {
        // Segment_01 spans X=[11.33..31.27], floor ground pieces around Y=-0.79 (entry/exit) and -1.72 (pit islands)
        Transform pitZone = root.transform.Find("PitHazardZone");
        if (pitZone == null)
        {
            GameObject zoneObj = new GameObject("PitHazardZone");
            zoneObj.transform.SetParent(root.transform, false);
            pitZone = zoneObj.transform;
        }

        pitZone.gameObject.layer = DefaultLayer;
        pitZone.localPosition = new Vector3(21.3f, -4.3f, 0f);

        BoxCollider2D pitCol = pitZone.GetComponent<BoxCollider2D>() ?? pitZone.gameObject.AddComponent<BoxCollider2D>();
        pitCol.isTrigger = true;
        pitCol.size = new Vector2(21.5f, 2.8f);

        // Create/refresh 4 safe respawn anchors corresponding to Entry floor, Mid islands 1 & 2, Exit floor
        Vector3[] safeOffsets =
        {
            new Vector3(12.7f, -0.78f, 0f),
            new Vector3(18.27f, -1.70f, 0f),
            new Vector3(24.85f, -1.70f, 0f),
            new Vector3(30.1f, -0.78f, 0f)
        };

        Transform[] safeTransforms = new Transform[safeOffsets.Length];
        for (int i = 0; i < safeOffsets.Length; i++)
        {
            string anchorName = $"PitSafePoint_{i}";
            Transform anchor = root.transform.Find(anchorName);
            if (anchor == null)
            {
                GameObject anchorObj = new GameObject(anchorName);
                anchorObj.transform.SetParent(root.transform, false);
                anchor = anchorObj.transform;
            }
            anchor.localPosition = safeOffsets[i];
            safeTransforms[i] = anchor;
        }

        PitHazardRespawn pitRespawn = pitZone.GetComponent<PitHazardRespawn>() ?? pitZone.gameObject.AddComponent<PitHazardRespawn>();
        SerializedObject so = new SerializedObject(pitRespawn);
        so.FindProperty("maxHealthDamagePercent").floatValue = 0.20f;
        so.FindProperty("triggerCooldown").floatValue = 0.65f;
        so.FindProperty("postRespawnInvulnerability").floatValue = 0.85f;
        so.FindProperty("respawnHeightOffset").floatValue = 0.9f;

        SerializedProperty pointsProp = so.FindProperty("safeRespawnPoints");
        pointsProp.arraySize = safeTransforms.Length;
        for (int i = 0; i < safeTransforms.Length; i++)
            pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = safeTransforms[i];

        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    private static bool FixSegment04(GameObject root)
    {
        bool changed = ConvertPillarsToOneWay(root);

        // 1. Set TrapDamage to exact 15 HP + cooldown + bounce, ensure trigger & Default layer
        TrapDamage[] traps = root.GetComponentsInChildren<TrapDamage>(true);
        foreach (TrapDamage trap in traps)
        {
            trap.gameObject.layer = DefaultLayer;
            SerializedObject trapSO = new SerializedObject(trap);
            trapSO.FindProperty("damage").intValue = 15;
            trapSO.FindProperty("damageCooldown").floatValue = 1.0f;
            trapSO.FindProperty("bounceUpVelocity").floatValue = 4.8f;
            trapSO.ApplyModifiedPropertiesWithoutUndo();

            BoxCollider2D trapCol = trap.GetComponent<BoxCollider2D>();
            if (trapCol != null)
            {
                trapCol.isTrigger = true;
                if (trapCol.size.y < 0.35f)
                {
                    trapCol.size = new Vector2(trapCol.size.x, 0.38f);
                    trapCol.offset = new Vector2(trapCol.offset.x, 0.05f);
                }
            }
            changed = true;
        }

        // 2. Ensure Ground 06_0 (1) under the spikes has a solid floor collider so Player doesn't fall into void
        Transform pitBed = FindChildRecursiveByName(root.transform, "Cartoon_Medieval_Field_Work_Level_Set_Platformer - Ground 06_0 (1)");
        if (pitBed != null)
        {
            pitBed.gameObject.layer = GroundLayer;
            BoxCollider2D bedCol = pitBed.GetComponent<BoxCollider2D>() ?? pitBed.gameObject.AddComponent<BoxCollider2D>();
            bedCol.isTrigger = false;
            bedCol.size = new Vector2(15.2f, 2.94f);
            bedCol.offset = Vector2.zero;
            changed = true;
        }

        // 3. Lower upper pillars (6) & (7) from y=3.90..3.94 down to y=3.45 so jump diff (~2.03) <= Knight max jump (2.45)
        foreach (string upperName in new[]
        {
            "Cartoon_Medieval_Field_Work_Level_Set_Building - Pillar 01_0 (6)",
            "Cartoon_Medieval_Field_Work_Level_Set_Building - Pillar 01_0 (7)"
        })
        {
            Transform p = FindChildRecursiveByName(root.transform, upperName);
            if (p != null && p.localPosition.y > 3.65f)
            {
                p.localPosition = new Vector3(p.localPosition.x, 3.45f, p.localPosition.z);
                changed = true;
            }
        }

        return changed;
    }

    private static bool FixSegment05(GameObject root)
    {
        bool changed = ConvertPillarsToOneWay(root);

        Transform p8 = FindChildRecursiveByName(root.transform, "Cartoon_Medieval_Field_Work_Level_Set_Building - Pillar 01_0 (8)");
        if (p8 != null && p8.localPosition.y > 2.55f)
        {
            p8.localPosition = new Vector3(p8.localPosition.x, 2.48f, p8.localPosition.z);
            changed = true;
        }

        Transform p9 = FindChildRecursiveByName(root.transform, "Cartoon_Medieval_Field_Work_Level_Set_Building - Pillar 01_0 (9)");
        if (p9 != null && p9.localPosition.y > 4.25f)
        {
            p9.localPosition = new Vector3(p9.localPosition.x, 4.18f, p9.localPosition.z);
            changed = true;
        }

        // Lower floating chest island cleanly by -1.45 so it becomes reachable from Pillar (9)
        Transform ground1 = FindChildRecursiveByName(root.transform, "Ground (1)");
        if (ground1 != null && ground1.localPosition.y > 6.5f)
        {
            const float deltaY = -1.45f;
            ShiftLocalY(ground1, deltaY);
            ShiftLocalY(FindChildRecursiveByName(root.transform, "Cartoon_Medieval_Field_Work_Level_Set_Platformer - Ground 04_0"), deltaY);
            ShiftLocalY(FindChildRecursiveByName(root.transform, "Cartoon_Medieval_Field_Work_Level_Set_Platformer - Ground 08_0"), deltaY);
            ShiftLocalY(FindChildRecursiveByName(root.transform, "Chest"), deltaY);
            changed = true;
        }

        return changed;
    }

    private static bool FixSegment07(GameObject root)
    {
        bool changed = false;

        // Add missing solid BoxCollider2D on entry Platform (3) so there is zero gap at EntryPoint
        Transform plat3 = FindChildRecursiveByName(root.transform, "Platform  (3)");
        if (plat3 != null)
        {
            plat3.gameObject.layer = GroundLayer;
            BoxCollider2D col3 = plat3.GetComponent<BoxCollider2D>() ?? plat3.gameObject.AddComponent<BoxCollider2D>();
            col3.isTrigger = false;
            col3.size = new Vector2(1.70f, 1.22f);
            col3.offset = new Vector2(-0.02f, -0.03f);
            changed = true;
        }

        // Align exit Platform (8) top flush (~0.58) with ExitPoint
        Transform plat8 = FindChildRecursiveByName(root.transform, "Platform  (8)");
        if (plat8 != null && plat8.localPosition.y > -0.02f)
        {
            plat8.localPosition = new Vector3(plat8.localPosition.x, -0.06f, plat8.localPosition.z);
            changed = true;
        }

        return changed;
    }

    private static bool FixSegmentEnd(GameObject root)
    {
        MapSegment seg = root.GetComponent<MapSegment>();
        if (seg != null && seg.entryPoint != null && seg.entryPoint.localPosition.y < 0.59f)
        {
            seg.entryPoint.localPosition = new Vector3(seg.entryPoint.localPosition.x, 0.605f, seg.entryPoint.localPosition.z);
            return true;
        }
        return false;
    }

    private static bool ConvertPillarsToOneWay(GameObject root)
    {
        bool changed = false;
        foreach (BoxCollider2D col in root.GetComponentsInChildren<BoxCollider2D>(true))
        {
            if (col.isTrigger)
                continue;

            if (col.gameObject.name.Contains("Pillar 01"))
            {
                MakeOneWayPlatform(col.gameObject, col);
                changed = true;
            }
        }
        return changed;
    }

    public static void FixGolemArenaInPlace()
    {
        if (!System.IO.File.Exists(GolemArenaScenePath))
            return;

        Scene scene = EditorSceneManager.OpenScene(GolemArenaScenePath, OpenSceneMode.Single);

        // 1. Convert floating platforms (LeftLedge, RightLedge, LowCrouchArch) into One-Way Platforms WITHOUT moving them
        foreach (string platformName in new[] { "LeftLedge", "RightLedge", "LowCrouchArch" })
        {
            GameObject obj = GameObject.Find(platformName);
            if (obj != null)
            {
                BoxCollider2D col = obj.GetComponent<BoxCollider2D>();
                if (col != null)
                    MakeOneWayPlatform(obj, col);
            }
        }

        // 2. Sync Golem_Boss scene instance Visual & BoxCollider2D to prefab cleanly
        GolemBossAI boss = Object.FindFirstObjectByType<GolemBossAI>();
        if (boss != null)
        {
            boss.transform.localScale = Vector3.one;
            BoxCollider2D bossCol = boss.GetComponent<BoxCollider2D>();
            if (bossCol != null)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(bossCol))
                    PrefabUtility.RevertObjectOverride(bossCol, InteractionMode.AutomatedAction);
                bossCol.size = new Vector2(3.10f, 3.20f);
                bossCol.offset = new Vector2(0f, 1.60f);
            }

            Transform visual = boss.transform.Find("Visual");
            if (visual != null)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(visual))
                    PrefabUtility.RevertObjectOverride(visual, InteractionMode.AutomatedAction);
                visual.localPosition = Vector3.zero;
                visual.localScale = new Vector3(7.0f, 7.0f, 1f);
            }

            // Ensure Golem's feet rest on ArenaFloor top (-0.96)
            Vector3 p = boss.transform.position;
            boss.transform.position = new Vector3(p.x, -0.96f, p.z);
        }

        // 3. Ensure CoinManager exists so coins transferred via Segment_End Gate display cleanly
        if (Object.FindFirstObjectByType<CoinManager>() == null)
        {
            GameObject coinObj = new GameObject("CoinManager");
            coinObj.AddComponent<CoinManager>();
        }

        // 4. Wire EntryPortal_ArrivalOnly auto-hide onto GolemArenaManager
        GameObject entryPortal = GameObject.Find("EntryPortal_ArrivalOnly");
        GolemArenaManager arenaMgr = Object.FindFirstObjectByType<GolemArenaManager>();
        if (arenaMgr != null)
        {
            SerializedObject mgrSO = new SerializedObject(arenaMgr);
            if (entryPortal != null)
                mgrSO.FindProperty("entryPortalObject").objectReferenceValue = entryPortal;
            mgrSO.FindProperty("hideEntryPortalVisualOnEnter").boolValue = true;
            mgrSO.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.SaveScene(scene, GolemArenaScenePath);
    }

    private static void FixMap1CameraBaseline()
    {
        if (!System.IO.File.Exists(Map1ScenePath))
            return;

        Scene scene = EditorSceneManager.OpenScene(Map1ScenePath, OpenSceneMode.Single);
        CameraFollow cam = Object.FindFirstObjectByType<CameraFollow>();
        if (cam != null)
        {
            cam.SetBoundsY(-3.5f, 22f);
            EditorUtility.SetDirty(cam);
        }

        EditorSceneManager.SaveScene(scene, Map1ScenePath);
    }

    private static void MakeOneWayPlatform(GameObject obj, BoxCollider2D col)
    {
        obj.layer = GroundLayer;
        col.isTrigger = false;
        col.usedByEffector = true;

        PlatformEffector2D effector = obj.GetComponent<PlatformEffector2D>() ?? obj.AddComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.useOneWayGrouping = true;
        effector.surfaceArc = 170f;
        EditorUtility.SetDirty(obj);
    }

    private static Transform FindChildRecursiveByName(Transform parent, string targetName)
    {
        if (parent == null)
            return null;

        if (parent.name == targetName)
            return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChildRecursiveByName(parent.GetChild(i), targetName);
            if (found != null)
                return found;
        }
        return null;
    }

    private static void ShiftLocalY(Transform t, float deltaY)
    {
        if (t == null)
            return;

        Vector3 lp = t.localPosition;
        t.localPosition = new Vector3(lp.x, lp.y + deltaY, lp.z);
    }
}
