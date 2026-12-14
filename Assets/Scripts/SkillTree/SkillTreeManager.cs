using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Persistent Roguelite Skill Tree progression & Death-Return Hub coordinator.
/// - Saves/loads unlocked skill nodes & persistent Gold in JSON (skill_tree_save.json).
/// - Applies passive combat/survival bonuses to Player on every scene load.
/// - Awards persistent Gold + optional Vampiric heal whenever enemies die.
/// - Automatically returns Player to SkillTreeHub scene after dying in combat maps.
/// </summary>
public class SkillTreeManager : MonoBehaviour
{
    public const string HubSceneName = "SkillTreeHub";
    public const string DefaultRunSceneName = "maptest";

    public enum SkillBranch
    {
        LeftOffense,
        RightSurvival
    }

    [Serializable]
    public class SkillNodeDef
    {
        public string id;
        public string title;
        public string description;
        public SkillBranch branch;
        public int tier; // 1 = bottom, 2 = mid, 3 = top
        public int cost;
        public string[] prerequisites;
        public Vector2 treeWorldPos;
    }

    [Serializable]
    private class SkillTreeSaveData
    {
        public int gold;
        public bool starterGiftClaimed;
        public List<string> unlockedIds = new List<string>();
    }

    private static SkillTreeManager instance;
    public static SkillTreeManager Instance => instance;

    private static readonly List<SkillNodeDef> allNodes = BuildNodeDefinitions();
    private readonly HashSet<string> unlockedIds = new HashSet<string>();

    private int persistentGold;
    private bool starterGiftClaimed;
    private bool isReturningOnDeath;
    private bool isTreeUiOpen;

    // Runtime Skill Tree UI overlay
    private Canvas treeUiCanvas;
    private Text treeUiGoldText;
    private Text treeUiSummaryText;
    private readonly Dictionary<string, Button> uiNodeButtons = new Dictionary<string, Button>();
    private readonly Dictionary<string, Text> uiNodeLabels = new Dictionary<string, Text>();
    private readonly Dictionary<string, Image> uiNodeBackgrounds = new Dictionary<string, Image>();

    public static IReadOnlyList<SkillNodeDef> NodeDefinitions => allNodes;
    public IReadOnlyList<SkillNodeDef> AllNodes => allNodes;
    public int UnlockedCount => unlockedIds.Count;
    public int TotalNodeCount => allNodes.Count;
    public int PersistentGold => persistentGold;
    public bool StarterGiftClaimed => starterGiftClaimed;
    public bool IsTreeUiOpen => isTreeUiOpen;

    public event Action OnSkillTreeChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoBootstrap()
    {
        GetOrCreate();
    }

    public static SkillTreeManager GetOrCreate()
    {
        if (instance != null)
            return instance;

        instance = FindFirstObjectByType<SkillTreeManager>();
        if (instance != null)
            return instance;

        GameObject go = new GameObject(nameof(SkillTreeManager));
        instance = go.AddComponent<SkillTreeManager>();
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        LoadFromDisk();
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnemyHealth.OnAnyEnemyDied += HandleAnyEnemyDied;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            EnemyHealth.OnAnyEnemyDied -= HandleAnyEnemyDied;
            instance = null;
        }
    }

    private void Update()
    {
        if (SceneManager.GetActiveScene().name == HubSceneName && Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleTreeOverlay();
        }
    }

    // =========================================================================
    // NODE DEFINITIONS (Matches 6-branch, 15-node sketch: 7 Left + 8 Right)
    // =========================================================================

    private static List<SkillNodeDef> BuildNodeDefinitions()
    {
        return new List<SkillNodeDef>
        {
            // --- LEFT BRANCH: KIẾM THUẬT & KIẾM KHÍ (7 nodes) ---
            new SkillNodeDef
            {
                id = "L1_SharpEdge",
                title = "Lưỡi Kiếm Sắc",
                description = "+5 Sát thương đánh thường",
                branch = SkillBranch.LeftOffense,
                tier = 1,
                cost = 15,
                prerequisites = Array.Empty<string>(),
                treeWorldPos = new Vector2(-2.7f, 1.35f)
            },
            new SkillNodeDef
            {
                id = "L1_HeavyStrike",
                title = "Trọng Kích",
                description = "+8 Sát thương đánh thường",
                branch = SkillBranch.LeftOffense,
                tier = 1,
                cost = 30,
                prerequisites = new[] { "L1_SharpEdge" },
                treeWorldPos = new Vector2(-5.2f, 1.15f)
            },
            new SkillNodeDef
            {
                id = "L2_WavePower",
                title = "Sóng Kiếm Khí",
                description = "+12 Sát thương Kiếm khí",
                branch = SkillBranch.LeftOffense,
                tier = 2,
                cost = 35,
                prerequisites = new[] { "L1_SharpEdge" },
                treeWorldPos = new Vector2(-2.2f, 3.65f)
            },
            new SkillNodeDef
            {
                id = "L2_FastCharge",
                title = "Tụ Lực & Khai Mở",
                description = "Giảm 20% tụ Kiếm khí & Phá giới hạn Nội năng 200 (+4/s)",
                branch = SkillBranch.LeftOffense,
                tier = 2,
                cost = 50,
                prerequisites = new[] { "L2_WavePower" },
                treeWorldPos = new Vector2(-4.4f, 3.45f)
            },
            new SkillNodeDef
            {
                id = "L2_LongArc",
                title = "Vòng Cung Xa",
                description = "+4m tầm bay Kiếm khí",
                branch = SkillBranch.LeftOffense,
                tier = 2,
                cost = 60,
                prerequisites = new[] { "L2_FastCharge" },
                treeWorldPos = new Vector2(-6.6f, 3.30f)
            },
            new SkillNodeDef
            {
                id = "L3_ComboMaster",
                title = "Liên Hoàn Trảm",
                description = "+20% sát thương Combo & Đánh ngồi",
                branch = SkillBranch.LeftOffense,
                tier = 3,
                cost = 85,
                prerequisites = new[] { "L2_FastCharge" },
                treeWorldPos = new Vector2(-3.2f, 5.85f)
            },
            new SkillNodeDef
            {
                id = "L3_ValkyrieWrath",
                title = "Thịnh Nộ Valkyrie",
                description = "+16 Sát thương toàn bộ đòn đánh",
                branch = SkillBranch.LeftOffense,
                tier = 3,
                cost = 120,
                prerequisites = new[] { "L3_ComboMaster" },
                treeWorldPos = new Vector2(-5.5f, 5.65f)
            },

            // --- RIGHT BRANCH: SINH TỒN & THÂN PHÁP (8 nodes) ---
            new SkillNodeDef
            {
                id = "R1_Vitality1",
                title = "Sinh Lực I",
                description = "+20 HP tối đa",
                branch = SkillBranch.RightSurvival,
                tier = 1,
                cost = 15,
                prerequisites = Array.Empty<string>(),
                treeWorldPos = new Vector2(2.5f, 1.30f)
            },
            new SkillNodeDef
            {
                id = "R1_SwiftStep",
                title = "Bước Chân Nhẹ",
                description = "+12% Tốc độ di chuyển",
                branch = SkillBranch.RightSurvival,
                tier = 1,
                cost = 25,
                prerequisites = new[] { "R1_Vitality1" },
                treeWorldPos = new Vector2(4.6f, 1.05f)
            },
            new SkillNodeDef
            {
                id = "R1_Vitality2",
                title = "Sinh Lực II",
                description = "+30 HP tối đa",
                branch = SkillBranch.RightSurvival,
                tier = 1,
                cost = 40,
                prerequisites = new[] { "R1_SwiftStep" },
                treeWorldPos = new Vector2(6.7f, 1.25f)
            },
            new SkillNodeDef
            {
                id = "R2_QuickRoll",
                title = "Lăn Né Nhanh",
                description = "Giảm 22% hồi chiêu & tốn ít Nội năng Lăn (25→18)",
                branch = SkillBranch.RightSurvival,
                tier = 2,
                cost = 45,
                prerequisites = new[] { "R1_Vitality1" },
                treeWorldPos = new Vector2(2.3f, 3.60f)
            },
            new SkillNodeDef
            {
                id = "R2_ShadowDodge",
                title = "Ảnh Bộ Bất Tử",
                description = "+0.12s thời gian bất tử khi Lăn",
                branch = SkillBranch.RightSurvival,
                tier = 2,
                cost = 60,
                prerequisites = new[] { "R2_QuickRoll" },
                treeWorldPos = new Vector2(4.5f, 3.40f)
            },
            new SkillNodeDef
            {
                id = "R2_SkyLeap",
                title = "Nhảy Vút Cao",
                description = "+10% Lực nhảy",
                branch = SkillBranch.RightSurvival,
                tier = 2,
                cost = 70,
                prerequisites = new[] { "R2_ShadowDodge" },
                treeWorldPos = new Vector2(6.6f, 3.25f)
            },
            new SkillNodeDef
            {
                id = "R3_SoulDrain",
                title = "Hấp Huyết",
                description = "Hồi +4 HP & +12 Nội năng mỗi khi hạ 1 quái",
                branch = SkillBranch.RightSurvival,
                tier = 3,
                cost = 95,
                prerequisites = new[] { "R2_ShadowDodge" },
                treeWorldPos = new Vector2(3.2f, 5.80f)
            },
            new SkillNodeDef
            {
                id = "R3_LastStand",
                title = "Ý Chí Bất Khuất",
                description = "+50 HP tối đa & +20% Sát thương khi HP < 40%",
                branch = SkillBranch.RightSurvival,
                tier = 3,
                cost = 130,
                prerequisites = new[] { "R3_SoulDrain" },
                treeWorldPos = new Vector2(5.5f, 5.65f)
            }
        };
    }

    // =========================================================================
    // QUERY / UNLOCK / REFUND API
    // =========================================================================

    public SkillNodeDef GetNode(string nodeId)
    {
        for (int i = 0; i < allNodes.Count; i++)
        {
            if (allNodes[i].id == nodeId)
                return allNodes[i];
        }
        return null;
    }

    public bool IsUnlocked(string nodeId)
    {
        return !string.IsNullOrEmpty(nodeId) && unlockedIds.Contains(nodeId);
    }

    public bool ArePrerequisitesMet(SkillNodeDef node)
    {
        if (node == null || node.prerequisites == null || node.prerequisites.Length == 0)
            return true;

        for (int i = 0; i < node.prerequisites.Length; i++)
        {
            if (!unlockedIds.Contains(node.prerequisites[i]))
                return false;
        }
        return true;
    }

    public bool CanUnlock(string nodeId, out string reason)
    {
        SkillNodeDef node = GetNode(nodeId);
        if (node == null)
        {
            reason = "Không tồn tại ô kỹ năng";
            return false;
        }

        if (IsUnlocked(nodeId))
        {
            reason = "Đã mở khóa";
            return false;
        }

        if (!ArePrerequisitesMet(node))
        {
            reason = "Cần mở ô trước đó";
            return false;
        }

        SyncGoldFromLiveScene();
        if (persistentGold < node.cost)
        {
            reason = $"Thiếu {node.cost - persistentGold} Vàng";
            return false;
        }

        reason = $"Nhấn [E] để mở ({node.cost} Vàng)";
        return true;
    }

    public bool TryUnlockNode(string nodeId)
    {
        if (!CanUnlock(nodeId, out _))
            return false;

        SkillNodeDef node = GetNode(nodeId);
        persistentGold -= node.cost;
        unlockedIds.Add(node.id);

        ApplyUnlockedGoldToLiveScene();
        ApplyBonusesToActivePlayer();
        SaveToDisk();

        RefreshTreeOverlay();
        OnSkillTreeChanged?.Invoke();
        return true;
    }

    public int RefundAllNodes()
    {
        if (unlockedIds.Count == 0)
            return 0;

        SyncGoldFromLiveScene();
        int refunded = 0;
        foreach (string id in unlockedIds)
        {
            SkillNodeDef node = GetNode(id);
            if (node != null)
                refunded += node.cost;
        }

        unlockedIds.Clear();
        persistentGold += refunded;
        ApplyUnlockedGoldToLiveScene();
        SaveToDisk();

        // Reload hub or re-sync player stats cleanly
        RefreshTreeOverlay();
        OnSkillTreeChanged?.Invoke();
        return refunded;
    }

    public bool TryClaimStarterGift(int amount = 30)
    {
        if (starterGiftClaimed)
            return false;

        SyncGoldFromLiveScene();
        starterGiftClaimed = true;
        persistentGold += amount;
        ApplyUnlockedGoldToLiveScene();
        SaveToDisk();

        RefreshTreeOverlay();
        OnSkillTreeChanged?.Invoke();
        return true;
    }

    public void SyncGoldFromLiveScene()
    {
        if (CoinManager.Instance != null)
        {
            persistentGold = Mathf.Max(persistentGold, CoinManager.Instance.CoinCount);
        }
        else if (PuzzleSessionManager.Instance != null && PuzzleSessionManager.Instance.HasSyncedCoins)
        {
            persistentGold = Mathf.Max(persistentGold, PuzzleSessionManager.Instance.PersistentCoins);
        }
    }

    private void ApplyUnlockedGoldToLiveScene()
    {
        if (CoinManager.Instance != null)
            CoinManager.Instance.SetCoins(persistentGold);

        if (PuzzleSessionManager.Instance != null)
            PuzzleSessionManager.Instance.PersistentCoins = persistentGold;
    }

    // =========================================================================
    // COMPUTED PLAYER BONUSES
    // =========================================================================

    public int GetBonusMaxHp()
    {
        int hp = 0;
        if (IsUnlocked("R1_Vitality1")) hp += 20;
        if (IsUnlocked("R1_Vitality2")) hp += 30;
        if (IsUnlocked("R3_LastStand")) hp += 50;
        return hp;
    }

    public int GetBonusMeleeDamage()
    {
        int dmg = 0;
        if (IsUnlocked("L1_SharpEdge")) dmg += 5;
        if (IsUnlocked("L1_HeavyStrike")) dmg += 8;
        if (IsUnlocked("L3_ValkyrieWrath")) dmg += 16;
        return dmg;
    }

    public float GetComboBonusMultiplier()
    {
        return IsUnlocked("L3_ComboMaster") ? 0.20f : 0f;
    }

    public int GetBonusRangedDamage()
    {
        int dmg = 0;
        if (IsUnlocked("L2_WavePower")) dmg += 12;
        if (IsUnlocked("L3_ValkyrieWrath")) dmg += 16;
        return dmg;
    }

    public float GetChargeTimeMultiplier()
    {
        return IsUnlocked("L2_FastCharge") ? 0.80f : 1f;
    }

    public float GetBonusRangedRange()
    {
        return IsUnlocked("L2_LongArc") ? 4f : 0f;
    }

    public float GetMoveSpeedMultiplier()
    {
        return IsUnlocked("R1_SwiftStep") ? 1.12f : 1f;
    }

    public float GetJumpForceMultiplier()
    {
        return IsUnlocked("R2_SkyLeap") ? 1.10f : 1f;
    }

    public float GetRollCooldownMultiplier()
    {
        return IsUnlocked("R2_QuickRoll") ? 0.78f : 1f;
    }

    public float GetBonusRollInvulnDuration()
    {
        return IsUnlocked("R2_ShadowDodge") ? 0.12f : 0f;
    }

    public int GetKillHealAmount()
    {
        return IsUnlocked("R3_SoulDrain") ? 4 : 0;
    }

    public float GetLowHpBonusDamageMultiplier()
    {
        return IsUnlocked("R3_LastStand") ? 0.20f : 0f;
    }

    public bool HasEnergyLimitBreak()
    {
        return IsUnlocked("L2_FastCharge");
    }

    public int GetReducedRollEnergyCost()
    {
        return IsUnlocked("R2_QuickRoll") ? 7 : 0;
    }

    public int GetKillEnergyAmount()
    {
        return IsUnlocked("R3_SoulDrain") ? 12 : 0;
    }

    // =========================================================================
    // SCENE LOAD & DEATH RETURN TO SKILL TREE HUB
    // =========================================================================

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        isTreeUiOpen = false;
        if (treeUiCanvas != null)
            treeUiCanvas.gameObject.SetActive(false);

        if (CoinManager.Instance != null)
        {
            if (CoinManager.Instance.CoinCount > persistentGold)
                persistentGold = CoinManager.Instance.CoinCount;
            else
                CoinManager.Instance.SetCoins(persistentGold);
        }

        if (PuzzleSessionManager.Instance != null)
            PuzzleSessionManager.Instance.PersistentCoins = persistentGold;

        ApplyBonusesToActivePlayer();

        if (scene.name == HubSceneName)
        {
            if (PuzzleSessionManager.Instance != null)
                PuzzleSessionManager.Instance.ResetPotionsSyncForNewRun();

            PlayerHealth ph = FindFirstObjectByType<PlayerHealth>();
            if (ph != null)
            {
                ph.SetHealth(ph.MaxHealth);
                ph.ResetReservePotionsToStart();
            }

            PlayerEnergy pe = FindFirstObjectByType<PlayerEnergy>();
            if (pe != null)
                pe.RefillFull();
        }

        SaveToDisk();
    }

    public void ApplyBonusesToActivePlayer()
    {
        PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null)
            playerHealth.ApplySkillTreeMaxHpBonus(GetBonusMaxHp());

        PlayerEnergy playerEnergy = FindFirstObjectByType<PlayerEnergy>();
        if (playerEnergy != null)
            playerEnergy.ApplySkillTreeEnergyBonus(HasEnergyLimitBreak(), 0f);

        PlayerKnightController controller = FindFirstObjectByType<PlayerKnightController>();
        if (controller != null)
        {
            controller.ApplySkillTreeBonuses(
                GetBonusMeleeDamage(),
                GetComboBonusMultiplier(),
                GetMoveSpeedMultiplier(),
                GetJumpForceMultiplier(),
                GetRollCooldownMultiplier(),
                GetBonusRollInvulnDuration(),
                GetLowHpBonusDamageMultiplier(),
                GetReducedRollEnergyCost()
            );
        }

        PlayerChargedRangedSkill rangedSkill = FindFirstObjectByType<PlayerChargedRangedSkill>();
        if (rangedSkill != null)
        {
            rangedSkill.ApplySkillTreeBonuses(
                GetBonusRangedDamage(),
                GetChargeTimeMultiplier(),
                GetBonusRangedRange()
            );
        }
    }

    private void HandleAnyEnemyDied(EnemyHealth enemy)
    {
        if (enemy == null)
            return;

        bool isBoss = enemy.GetComponent<IBossController>() != null;
        int goldReward = isBoss ? 50 : 5;

        persistentGold += goldReward;
        ApplyUnlockedGoldToLiveScene();
        SaveToDisk();

        int killHeal = GetKillHealAmount();
        if (killHeal > 0)
        {
            PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerHealth != null && !playerHealth.IsDead)
                playerHealth.Heal(killHeal);
        }

        int killEnergy = GetKillEnergyAmount();
        if (killEnergy > 0)
        {
            PlayerEnergy playerEnergy = FindFirstObjectByType<PlayerEnergy>();
            if (playerEnergy != null)
                playerEnergy.RestoreEnergy(killEnergy);
        }
    }

    public void TriggerDefeatReturnToHub(float delay = 1.6f)
    {
        if (isReturningOnDeath)
            return;

        if (!Application.CanStreamedLevelBeLoaded(HubSceneName))
        {
            Debug.LogWarning($"[SkillTreeManager] Scene '{HubSceneName}' chưa có trong Build Settings!");
            return;
        }

        SyncGoldFromLiveScene();
        SaveToDisk();
        StartCoroutine(ReturnToHubRoutine(delay));
    }

    private IEnumerator ReturnToHubRoutine(float delay)
    {
        isReturningOnDeath = true;

        Canvas bannerCanvas = PuzzleUIFactory.CreateOverlayCanvas("DefeatReturnBanner", 120);
        RectTransform panel = PuzzleUIFactory.CreatePanel(
            bannerCanvas.transform,
            "Overlay",
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero,
            new Color(0.03f, 0.04f, 0.08f, 0.72f)
        );

        PuzzleUIFactory.CreateText(
            panel,
            "DefeatTitle",
            "BẠN ĐÃ THẤT BẠI\nĐang quay trở về Cây Kỹ Năng...",
            30,
            TextAnchor.MiddleCenter,
            new Color(1f, 0.45f, 0.42f, 1f),
            new Vector2(0.15f, 0.35f),
            new Vector2(0.85f, 0.65f),
            Vector2.zero,
            Vector2.zero
        );

        yield return new WaitForSeconds(delay);

        // Reset run-only state (puzzles/preserved map) while preserving Gold & Skill Tree unlocks
        if (PuzzleSessionManager.Instance != null)
            PuzzleSessionManager.Instance.ResetRunForHubRespawn(persistentGold);

        isReturningOnDeath = false;
        Destroy(bannerCanvas.gameObject);
        SceneManager.LoadScene(HubSceneName);
    }

    public void ReturnToHubFromMenu()
    {
        if (isReturningOnDeath)
            return;

        if (!Application.CanStreamedLevelBeLoaded(HubSceneName))
        {
            Debug.LogWarning($"[SkillTreeManager] Scene '{HubSceneName}' chưa có trong Build Settings!");
            return;
        }

        Time.timeScale = 1f;
        SyncGoldFromLiveScene();
        SaveToDisk();

        if (PuzzleSessionManager.Instance != null)
            PuzzleSessionManager.Instance.ResetRunForHubRespawn(persistentGold);

        SceneManager.LoadScene(HubSceneName);
    }

    // =========================================================================
    // OPTIONAL QUICK SKILL TREE UI OVERLAY (Press TAB in SkillTreeHub or via NPC)
    // =========================================================================

    public void ToggleTreeOverlay()
    {
        if (treeUiCanvas == null)
            BuildTreeOverlay();

        isTreeUiOpen = !isTreeUiOpen;
        treeUiCanvas.gameObject.SetActive(isTreeUiOpen);

        PlayerKnightController player = FindFirstObjectByType<PlayerKnightController>();
        if (player != null)
            player.SetControlLocked(isTreeUiOpen);

        if (isTreeUiOpen)
            RefreshTreeOverlay();
    }

    public void CloseTreeOverlay()
    {
        if (!isTreeUiOpen)
            return;

        isTreeUiOpen = false;
        if (treeUiCanvas != null)
            treeUiCanvas.gameObject.SetActive(false);

        PlayerKnightController player = FindFirstObjectByType<PlayerKnightController>();
        if (player != null)
            player.SetControlLocked(false);
    }

    private void BuildTreeOverlay()
    {
        treeUiCanvas = PuzzleUIFactory.CreateOverlayCanvas("SkillTreeOverlayCanvas", 95);
        RectTransform root = PuzzleUIFactory.CreatePanel(
            treeUiCanvas.transform,
            "Backdrop",
            new Vector2(0.06f, 0.06f),
            new Vector2(0.94f, 0.94f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.05f, 0.08f, 0.13f, 0.95f)
        );

        PuzzleUIFactory.CreateText(
            root,
            "HeaderTitle",
            "CÂY KỸ NĂNG VALKYRIE (NHẤN TAB ĐỂ ĐÓNG)",
            24,
            TextAnchor.MiddleCenter,
            new Color(0.75f, 0.96f, 1f),
            new Vector2(0.15f, 0.89f),
            new Vector2(0.85f, 0.98f),
            Vector2.zero,
            Vector2.zero
        );

        treeUiGoldText = PuzzleUIFactory.CreateText(
            root,
            "GoldInfo",
            "Vàng hiện có: 0",
            20,
            TextAnchor.MiddleLeft,
            new Color(1f, 0.88f, 0.35f),
            new Vector2(0.03f, 0.89f),
            new Vector2(0.30f, 0.98f),
            Vector2.zero,
            Vector2.zero
        );

        treeUiSummaryText = PuzzleUIFactory.CreateText(
            root,
            "SummaryInfo",
            "Click vào ô để mở khóa | Trái: Chiến đấu | Phải: Sinh tồn",
            17,
            TextAnchor.MiddleCenter,
            new Color(0.82f, 0.90f, 0.98f),
            new Vector2(0.10f, 0.02f),
            new Vector2(0.75f, 0.10f),
            Vector2.zero,
            Vector2.zero
        );

        // Close button
        Button closeBtn = PuzzleUIFactory.CreateButton(
            root,
            "CloseBtn",
            "Đóng [TAB]",
            new Vector2(0.86f, 0.90f),
            new Vector2(0.98f, 0.97f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.45f, 0.18f, 0.20f, 0.95f),
            16
        );
        closeBtn.onClick.AddListener(CloseTreeOverlay);
        closeBtn.GetComponentInChildren<Text>().color = Color.white;

        // Refund button
        Button refundBtn = PuzzleUIFactory.CreateButton(
            root,
            "RefundBtn",
            "Hoàn trả hết",
            new Vector2(0.77f, 0.025f),
            new Vector2(0.97f, 0.095f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.22f, 0.28f, 0.38f, 0.95f),
            16
        );
        refundBtn.onClick.AddListener(() => { RefundAllNodes(); });
        refundBtn.GetComponentInChildren<Text>().color = new Color(1f, 0.9f, 0.65f);

        // Branch column headers & central trunk divider
        PuzzleUIFactory.CreateText(
            root,
            "LeftBranchTitle",
            "NHÁNH TRÁI: KIẾM THUẬT & KIẾM KHÍ",
            18,
            TextAnchor.MiddleCenter,
            new Color(0.55f, 0.88f, 1f),
            new Vector2(0.05f, 0.83f),
            new Vector2(0.46f, 0.89f),
            Vector2.zero,
            Vector2.zero
        );

        PuzzleUIFactory.CreateText(
            root,
            "RightBranchTitle",
            "NHÁNH PHẢI: SINH TỒN & THÂN PHÁP",
            18,
            TextAnchor.MiddleCenter,
            new Color(0.55f, 1f, 0.78f),
            new Vector2(0.54f, 0.83f),
            new Vector2(0.95f, 0.89f),
            Vector2.zero,
            Vector2.zero
        );

        // Central luminous trunk spine
        PuzzleUIFactory.CreatePanel(
            root,
            "TrunkSpine",
            new Vector2(0.495f, 0.14f),
            new Vector2(0.505f, 0.82f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.32f, 0.82f, 0.68f, 0.35f)
        );

        // Connector lines behind node cards linking prerequisites -> child nodes
        for (int i = 0; i < allNodes.Count; i++)
        {
            SkillNodeDef child = allNodes[i];
            Vector2 cNorm = new Vector2(
                Mathf.Clamp((child.treeWorldPos.x + 8.5f) / 17f, 0.08f, 0.92f),
                Mathf.Clamp((child.treeWorldPos.y - 0.2f) / 6.8f, 0.16f, 0.80f)
            );

            if (child.prerequisites == null || child.prerequisites.Length == 0)
            {
                // Root branch connector from central trunk
                CreateUiConnector(root, new Vector2(0.5f, cNorm.y), cNorm, new Color(0.45f, 0.88f, 0.68f, 0.48f));
                continue;
            }

            for (int p = 0; p < child.prerequisites.Length; p++)
            {
                SkillNodeDef parent = GetNode(child.prerequisites[p]);
                if (parent == null)
                    continue;

                Vector2 pNorm = new Vector2(
                    Mathf.Clamp((parent.treeWorldPos.x + 8.5f) / 17f, 0.08f, 0.92f),
                    Mathf.Clamp((parent.treeWorldPos.y - 0.2f) / 6.8f, 0.16f, 0.80f)
                );
                CreateUiConnector(root, pNorm, cNorm, new Color(0.45f, 0.88f, 0.68f, 0.48f));
            }
        }

        // Node grid positioned faithfully like the 6-branch tree
        uiNodeButtons.Clear();
        uiNodeLabels.Clear();
        uiNodeBackgrounds.Clear();

        for (int i = 0; i < allNodes.Count; i++)
        {
            SkillNodeDef node = allNodes[i];
            float normX = Mathf.Clamp((node.treeWorldPos.x + 8.5f) / 17f, 0.08f, 0.92f);
            float normY = Mathf.Clamp((node.treeWorldPos.y - 0.2f) / 6.8f, 0.16f, 0.80f);

            Vector2 anchorMin = new Vector2(normX - 0.082f, normY - 0.062f);
            Vector2 anchorMax = new Vector2(normX + 0.082f, normY + 0.062f);

            string capturedId = node.id;
            Button btn = PuzzleUIFactory.CreateButton(
                root,
                $"NodeBtn_{node.id}",
                node.title,
                anchorMin,
                anchorMax,
                Vector2.zero,
                Vector2.zero,
                new Color(0.12f, 0.26f, 0.18f, 0.95f),
                13
            );
            btn.onClick.AddListener(() => TryUnlockNode(capturedId));

            Outline btnOutline = btn.gameObject.AddComponent<Outline>();
            btnOutline.effectColor = new Color(0.42f, 0.92f, 0.68f, 0.75f);
            btnOutline.effectDistance = new Vector2(1.5f, -1.5f);

            uiNodeButtons[node.id] = btn;
            uiNodeBackgrounds[node.id] = btn.GetComponent<Image>();
            uiNodeLabels[node.id] = btn.GetComponentInChildren<Text>();
        }

        treeUiCanvas.gameObject.SetActive(false);
    }

    private static void CreateUiConnector(RectTransform parent, Vector2 aNorm, Vector2 bNorm, Color color)
    {
        Vector2 mid = (aNorm + bNorm) * 0.5f;
        Vector2 diff = new Vector2((bNorm.x - aNorm.x) * 1680f, (bNorm.y - aNorm.y) * 940f);
        float length = diff.magnitude;
        float angleDeg = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

        RectTransform line = PuzzleUIFactory.CreatePanel(
            parent,
            "UiBranchLine",
            mid,
            mid,
            Vector2.zero,
            new Vector2(length, 4f),
            color
        );
        line.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
    }

    private void RefreshTreeOverlay()
    {
        if (treeUiCanvas == null)
            return;

        SyncGoldFromLiveScene();
        if (treeUiGoldText != null)
            treeUiGoldText.text = $"Vàng hiện có: {persistentGold}";

        if (treeUiSummaryText != null)
            treeUiSummaryText.text = $"Đã mở: {unlockedIds.Count}/{allNodes.Count} ô | +HP: {GetBonusMaxHp()} | +Cận chiến: {GetBonusMeleeDamage()} | +Kiếm khí: {GetBonusRangedDamage()}";

        for (int i = 0; i < allNodes.Count; i++)
        {
            SkillNodeDef node = allNodes[i];
            if (!uiNodeLabels.TryGetValue(node.id, out Text lbl))
                continue;

            bool unlocked = IsUnlocked(node.id);
            bool canBuy = CanUnlock(node.id, out _);
            bool prereqOk = ArePrerequisitesMet(node);

            if (unlocked)
            {
                uiNodeBackgrounds[node.id].color = new Color(0.18f, 0.62f, 0.36f, 1f);
                lbl.text = $"{node.title}\n[ĐÃ MỞ]\n{node.description}";
                lbl.color = Color.white;
            }
            else if (canBuy)
            {
                uiNodeBackgrounds[node.id].color = new Color(0.15f, 0.45f, 0.24f, 1f);
                lbl.text = $"{node.title}\n({node.cost} Vàng - MỞ)\n{node.description}";
                lbl.color = new Color(0.85f, 1f, 0.85f);
            }
            else if (prereqOk)
            {
                uiNodeBackgrounds[node.id].color = new Color(0.16f, 0.22f, 0.20f, 0.95f);
                lbl.text = $"{node.title}\n({node.cost} Vàng)\n{node.description}";
                lbl.color = new Color(0.75f, 0.82f, 0.78f);
            }
            else
            {
                uiNodeBackgrounds[node.id].color = new Color(0.12f, 0.14f, 0.18f, 0.90f);
                lbl.text = $"{node.title}\n[KHÓA - {node.cost}V]\n{node.description}";
                lbl.color = new Color(0.55f, 0.58f, 0.64f);
            }
        }
    }

    // =========================================================================
    // JSON SAVE / LOAD
    // =========================================================================

    private static string GetSaveFilePath()
    {
        return Path.Combine(Application.persistentDataPath, "skill_tree_save.json");
    }

    public void SaveToDisk()
    {
        try
        {
            SkillTreeSaveData data = new SkillTreeSaveData
            {
                gold = persistentGold,
                starterGiftClaimed = starterGiftClaimed,
                unlockedIds = new List<string>(unlockedIds)
            };
            File.WriteAllText(GetSaveFilePath(), JsonUtility.ToJson(data, true));
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SkillTreeManager] Failed to save progress: {ex.Message}");
        }
    }

    public void LoadFromDisk()
    {
        string path = GetSaveFilePath();
        if (!File.Exists(path))
            return;

        try
        {
            SkillTreeSaveData data = JsonUtility.FromJson<SkillTreeSaveData>(File.ReadAllText(path));
            if (data == null)
                return;

            persistentGold = Mathf.Max(0, data.gold);
            starterGiftClaimed = data.starterGiftClaimed;
            unlockedIds.Clear();
            if (data.unlockedIds != null)
            {
                for (int i = 0; i < data.unlockedIds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(data.unlockedIds[i]))
                        unlockedIds.Add(data.unlockedIds[i]);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SkillTreeManager] Failed to load progress: {ex.Message}");
        }
    }
}
