using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full in-game Player HUD overlay:
/// - Top-Left: Smooth HP bar with damage trail, Reserve Health Potion [H] slot, Gold & ATK badge.
/// - Bottom-Left: Compact Combat Skill/Action bar (Slash [J], Charged Wave [Q], Roll [Shift], Crouch [S]).
/// - Top-Right: Current Zone banner + Pause / Controls Menu [P] button.
/// </summary>
public class PuzzleHudDisplay : MonoBehaviour
{
    private const float HpBarWidth = 310f;
    private const float HpBarHeight = 20f;
    private const float EnergyBarHeight = 16f;

    // Cached procedural icons
    private static Sprite heartIconSprite;
    private static Sprite energyIconSprite;
    private static Sprite flaskIconSprite;
    private static Sprite coinIconSprite;

    private Canvas hudCanvas;
    private Canvas pauseCanvas;

    // Top-Left Player Status
    private Image hpTrailFill;
    private Image hpFill;
    private Text hpText;
    private Image energyTrackBg;
    private Outline energyTrackOutline;
    private Image energyFill;
    private GameObject energyMidTick;
    private Text energyText;
    private Image flaskBgImage;
    private Text potionText;
    private Text goldText;
    private Text atkText;
    private Text lowHpBadgeText;

    // Bottom-Left Combat Action Slots
    private Image slashSlotBg;
    private Image waveSlotBg;
    private Image waveOverlayFill;
    private Text waveSubText;
    private Image rollSlotBg;
    private Image rollCooldownOverlay;
    private Text rollSubText;
    private Image crouchSlotBg;

    // Top-Right Zone & Menu
    private Text zoneTitleText;
    private bool isPauseOpen;
    private Text pauseStatsText;
    private Button returnHubButton;

    // Live gameplay refs
    private PlayerHealth playerHealth;
    private PlayerEnergy playerEnergy;
    private PlayerKnightController playerController;
    private PlayerChargedRangedSkill chargedSkill;
    private float displayedTrailRatio = 1f;
    private bool trailInitialized;

    private void Awake()
    {
        GameObject fallbackCoinCanvas = GameObject.Find("CoinHudCanvas");
        if (fallbackCoinCanvas != null)
            fallbackCoinCanvas.SetActive(false);

        EnsureEventSystemExists();
        BuildHudCanvas();
        BuildPauseModal();
    }

    private static void EnsureEventSystemExists()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
            return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }

    private void Start()
    {
        ResolvePlayerRefs();
        RefreshZoneBanner();
    }

    private void OnDisable()
    {
        if (isPauseOpen)
        {
            isPauseOpen = false;
            Time.timeScale = 1f;
        }
    }

    private void OnDestroy()
    {
        if (isPauseOpen)
        {
            Time.timeScale = 1f;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.P))
        {
            bool skillTreeOpen = SkillTreeManager.Instance != null && SkillTreeManager.Instance.IsTreeUiOpen;
            if (!skillTreeOpen)
                TogglePauseMenu();
        }

        ResolvePlayerRefs();
        UpdateTopLeftStatus();
        UpdateBottomLeftSkillBar();
    }

    private void ResolvePlayerRefs()
    {
        if (playerHealth == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerHealth = playerObj.GetComponent<PlayerHealth>();
                playerEnergy = playerObj.GetComponent<PlayerEnergy>();
                playerController = playerObj.GetComponent<PlayerKnightController>();
                chargedSkill = playerObj.GetComponent<PlayerChargedRangedSkill>();
            }
            else
            {
                playerHealth = FindFirstObjectByType<PlayerHealth>();
                if (playerHealth != null)
                {
                    playerEnergy = playerHealth.GetComponent<PlayerEnergy>();
                    playerController = playerHealth.GetComponent<PlayerKnightController>();
                    chargedSkill = playerHealth.GetComponent<PlayerChargedRangedSkill>();
                }
            }
        }
        else
        {
            if (playerEnergy == null)
                playerEnergy = playerHealth.GetComponent<PlayerEnergy>();
            if (playerController == null)
                playerController = playerHealth.GetComponent<PlayerKnightController>();
            if (chargedSkill == null)
                chargedSkill = playerHealth.GetComponent<PlayerChargedRangedSkill>();
        }
    }

    // =========================================================================
    // UI CONSTRUCTION
    // =========================================================================

    private void BuildHudCanvas()
    {
        hudCanvas = PuzzleUIFactory.CreateOverlayCanvas("PuzzleStatusHudCanvas", 40);

        // --- TOP-LEFT: PLAYER STATUS PANEL ---
        RectTransform statusBox = CreateBorderedPanel(
            hudCanvas.transform,
            "PlayerStatusPanel",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(205f, -81f),
            new Vector2(374f, 134f),
            new Color(0.05f, 0.07f, 0.12f, 0.86f),
            new Color(0.86f, 0.72f, 0.34f, 0.72f)
        );

        // Heart icon
        CreateIcon(statusBox, "HeartIcon", GetHeartIcon(), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(24f, 24f), Color.white);

        // HP Bar Track + Trail + Fill
        RectTransform hpTrack = PuzzleUIFactory.CreatePanel(
            statusBox,
            "HpTrack",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(198f, -24f),
            new Vector2(HpBarWidth, HpBarHeight),
            new Color(0.14f, 0.06f, 0.08f, 1f)
        );
        Outline trackOutline = hpTrack.gameObject.AddComponent<Outline>();
        trackOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        trackOutline.effectDistance = new Vector2(1.2f, -1.2f);

        RectTransform trailRect = PuzzleUIFactory.CreatePanel(
            hpTrack,
            "HpTrailFill",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(HpBarWidth, HpBarHeight),
            new Color(1f, 0.92f, 0.65f, 0.75f)
        );
        trailRect.pivot = new Vector2(0f, 0.5f);
        hpTrailFill = trailRect.GetComponent<Image>();

        RectTransform fillRect = PuzzleUIFactory.CreatePanel(
            hpTrack,
            "HpFill",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(HpBarWidth, HpBarHeight),
            new Color(0.24f, 0.85f, 0.48f, 1f)
        );
        fillRect.pivot = new Vector2(0f, 0.5f);
        hpFill = fillRect.GetComponent<Image>();

        hpText = PuzzleUIFactory.CreateText(
            hpTrack,
            "HpText",
            "100 / 100",
            14,
            TextAnchor.MiddleCenter,
            Color.white,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero
        );
        hpText.fontStyle = FontStyle.Bold;
        AddTextShadow(hpText);

        lowHpBadgeText = PuzzleUIFactory.CreateText(
            statusBox,
            "LowHpBadge",
            "Ý CHÍ +DMG",
            11,
            TextAnchor.MiddleRight,
            new Color(1f, 0.42f, 0.35f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-58f, -24f),
            new Vector2(96f, 18f)
        );
        lowHpBadgeText.fontStyle = FontStyle.Bold;
        lowHpBadgeText.gameObject.SetActive(false);

        // Energy Bar (Yellow 0..100, Purple > 100 up to 200 when Limit-Broken)
        CreateIcon(statusBox, "EnergyIcon", GetEnergyIcon(), new Vector2(0f, 1f), new Vector2(24f, -49f), new Vector2(22f, 22f), Color.white);

        RectTransform energyTrack = PuzzleUIFactory.CreatePanel(
            statusBox,
            "EnergyTrack",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(198f, -49f),
            new Vector2(HpBarWidth, EnergyBarHeight),
            new Color(0.14f, 0.11f, 0.04f, 1f)
        );
        energyTrackBg = energyTrack.GetComponent<Image>();
        energyTrackOutline = energyTrack.gameObject.AddComponent<Outline>();
        energyTrackOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        energyTrackOutline.effectDistance = new Vector2(1.1f, -1.1f);

        RectTransform energyFillRect = PuzzleUIFactory.CreatePanel(
            energyTrack,
            "EnergyFill",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(HpBarWidth, EnergyBarHeight),
            new Color(0.98f, 0.80f, 0.16f, 1f)
        );
        energyFillRect.pivot = new Vector2(0f, 0.5f);
        energyFill = energyFillRect.GetComponent<Image>();

        RectTransform tickRect = PuzzleUIFactory.CreatePanel(
            energyTrack,
            "Energy100Marker",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(2f, EnergyBarHeight + 2f),
            new Color(1f, 1f, 1f, 0.65f)
        );
        energyMidTick = tickRect.gameObject;
        energyMidTick.SetActive(false);

        energyText = PuzzleUIFactory.CreateText(
            energyTrack,
            "EnergyText",
            "Nội năng: 100 / 100",
            12,
            TextAnchor.MiddleCenter,
            Color.white,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero
        );
        energyText.fontStyle = FontStyle.Bold;
        AddTextShadow(energyText);

        // Reserve Potion Clickable Slot [H]
        RectTransform potionSlot = PuzzleUIFactory.CreatePanel(
            statusBox,
            "PotionSlot",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(106f, -81f),
            new Vector2(188f, 28f),
            new Color(0.10f, 0.17f, 0.24f, 0.95f)
        );
        flaskBgImage = potionSlot.GetComponent<Image>();
        Outline flaskOutline = potionSlot.gameObject.AddComponent<Outline>();
        flaskOutline.effectColor = new Color(0.38f, 0.86f, 0.98f, 0.65f);
        flaskOutline.effectDistance = new Vector2(1f, -1f);

        Button potionBtn = potionSlot.gameObject.AddComponent<Button>();
        potionBtn.targetGraphic = flaskBgImage;
        potionBtn.onClick.AddListener(() =>
        {
            if (playerHealth != null && Time.timeScale > 0f)
                playerHealth.TryUseReservePotion();
        });

        CreateIcon(potionSlot, "FlaskIcon", GetFlaskIcon(), new Vector2(0f, 0.5f), new Vector2(15f, 0f), new Vector2(20f, 20f), Color.white);
        potionText = PuzzleUIFactory.CreateText(
            potionSlot,
            "PotionText",
            "[H] Bình: 1/1",
            14,
            TextAnchor.MiddleLeft,
            new Color(0.62f, 0.96f, 1f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(13f, 0f),
            new Vector2(-32f, 0f)
        );
        potionText.fontStyle = FontStyle.Bold;

        // Gold & ATK Row
        CreateIcon(statusBox, "CoinIcon", GetCoinIcon(), new Vector2(0f, 0f), new Vector2(24f, 20f), new Vector2(20f, 20f), Color.white);
        goldText = PuzzleUIFactory.CreateText(
            statusBox,
            "GoldText",
            "Vàng: 0",
            17,
            TextAnchor.MiddleLeft,
            new Color(1f, 0.86f, 0.34f),
            new Vector2(0f, 0f),
            new Vector2(0f, 0f),
            new Vector2(124f, 20f),
            new Vector2(170f, 26f)
        );
        goldText.fontStyle = FontStyle.Bold;

        atkText = PuzzleUIFactory.CreateText(
            statusBox,
            "AtkText",
            "ATK: 20",
            15,
            TextAnchor.MiddleRight,
            new Color(0.95f, 0.68f, 0.42f),
            new Vector2(1f, 0f),
            new Vector2(1f, 0f),
            new Vector2(-64f, 20f),
            new Vector2(104f, 26f)
        );
        atkText.fontStyle = FontStyle.Bold;

        // --- BOTTOM-LEFT: COMPACT COMBAT SKILL BAR ---
        RectTransform skillBar = CreateBorderedPanel(
            hudCanvas.transform,
            "CombatSkillBar",
            new Vector2(0f, 0f),
            new Vector2(0f, 0f),
            new Vector2(184f, 44f),
            new Vector2(336f, 56f),
            new Color(0.05f, 0.07f, 0.12f, 0.84f),
            new Color(0.45f, 0.56f, 0.72f, 0.55f)
        );

        slashSlotBg = CreateSkillSlot(skillBar, "SlashSlot", -122f, "J", "Chém", new Color(0.18f, 0.22f, 0.30f, 0.95f), out _, out _);
        waveSlotBg = CreateSkillSlot(skillBar, "WaveSlot", -41f, "Q", "Kiếm Khí", new Color(0.14f, 0.22f, 0.34f, 0.95f), out waveOverlayFill, out waveSubText);
        rollSlotBg = CreateSkillSlot(skillBar, "RollSlot", 40f, "Shift", "Lăn Né", new Color(0.14f, 0.25f, 0.28f, 0.95f), out rollCooldownOverlay, out rollSubText);
        crouchSlotBg = CreateSkillSlot(skillBar, "CrouchSlot", 121f, "S/Ctrl", "Ngồi", new Color(0.18f, 0.20f, 0.26f, 0.95f), out _, out _);

        // --- TOP-RIGHT: ZONE TITLE & MENU BUTTON ---
        RectTransform topRightBox = CreateBorderedPanel(
            hudCanvas.transform,
            "ZoneMenuBar",
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-190f, -42f),
            new Vector2(348f, 52f),
            new Color(0.05f, 0.07f, 0.12f, 0.84f),
            new Color(0.86f, 0.72f, 0.34f, 0.65f)
        );

        zoneTitleText = PuzzleUIFactory.CreateText(
            topRightBox,
            "ZoneTitleText",
            "Khu Vực",
            16,
            TextAnchor.MiddleLeft,
            new Color(0.95f, 0.93f, 0.86f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(-42f, 0f),
            new Vector2(-108f, -8f)
        );
        zoneTitleText.fontStyle = FontStyle.Bold;

        Button menuBtn = PuzzleUIFactory.CreateButton(
            topRightBox,
            "MenuButton",
            "Menu [P]",
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(-54f, 0f),
            new Vector2(92f, 34f),
            new Color(0.18f, 0.26f, 0.40f, 0.95f),
            14
        );
        menuBtn.onClick.AddListener(TogglePauseMenu);
    }

    private Image CreateSkillSlot(
        Transform parent,
        string name,
        float xPos,
        string keyLabel,
        string actionLabel,
        Color bgColor,
        out Image overlayFill,
        out Text subText)
    {
        RectTransform slot = PuzzleUIFactory.CreatePanel(
            parent,
            name,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(xPos, 0f),
            new Vector2(74f, 42f),
            bgColor
        );
        Outline outline = slot.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.75f, 0.84f, 0.96f, 0.4f);
        outline.effectDistance = new Vector2(1f, -1f);

        RectTransform overlayRect = PuzzleUIFactory.CreatePanel(
            slot,
            "OverlayFill",
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.35f, 0.85f, 1f, 0.35f)
        );
        overlayRect.pivot = new Vector2(0.5f, 0f);
        overlayFill = overlayRect.GetComponent<Image>();
        overlayFill.gameObject.SetActive(false);

        Text keyTxt = PuzzleUIFactory.CreateText(
            slot,
            "Key",
            $"[{keyLabel}]",
            12,
            TextAnchor.UpperCenter,
            new Color(1f, 0.88f, 0.42f),
            new Vector2(0f, 0.46f),
            new Vector2(1f, 1f),
            Vector2.zero,
            new Vector2(-4f, -2f)
        );
        keyTxt.fontStyle = FontStyle.Bold;

        subText = PuzzleUIFactory.CreateText(
            slot,
            "Action",
            actionLabel,
            11,
            TextAnchor.LowerCenter,
            new Color(0.90f, 0.94f, 1f),
            new Vector2(0f, 0f),
            new Vector2(1f, 0.56f),
            Vector2.zero,
            new Vector2(-4f, -2f)
        );

        return slot.GetComponent<Image>();
    }

    private void BuildPauseModal()
    {
        pauseCanvas = PuzzleUIFactory.CreateOverlayCanvas("HudPauseMenuCanvas", 85);

        RectTransform backdrop = PuzzleUIFactory.CreatePanel(
            pauseCanvas.transform,
            "PauseBackdrop",
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero,
            new Color(0.02f, 0.03f, 0.06f, 0.76f)
        );

        RectTransform card = CreateBorderedPanel(
            backdrop,
            "PauseCard",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(680f, 520f),
            new Color(0.07f, 0.09f, 0.15f, 0.98f),
            new Color(0.88f, 0.74f, 0.36f, 0.85f)
        );

        Text title = PuzzleUIFactory.CreateText(
            card,
            "Title",
            "TẠM DỪNG & HƯỚNG DẪN",
            28,
            TextAnchor.MiddleCenter,
            new Color(1f, 0.88f, 0.45f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -42f),
            new Vector2(-40f, 44f)
        );
        title.fontStyle = FontStyle.Bold;

        pauseStatsText = PuzzleUIFactory.CreateText(
            card,
            "StatsSummary",
            string.Empty,
            17,
            TextAnchor.MiddleCenter,
            new Color(0.65f, 0.95f, 1f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -86f),
            new Vector2(-40f, 34f)
        );

        RectTransform guideBox = PuzzleUIFactory.CreatePanel(
            card,
            "ControlsBox",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 8f),
            new Vector2(600f, 260f),
            new Color(0.04f, 0.06f, 0.10f, 0.90f)
        );

        PuzzleUIFactory.CreateText(
            guideBox,
            "ControlsBody",
            "ĐIỀU KHIỂN NHÂN VẬT\n\n" +
            "• A / D hoặc Mũi tên Trái / Phải : Di chuyển\n" +
            "• Space : Nhảy (Nhảy xuyên bệ One-Way từ dưới lên)\n" +
            "• S / Mũi tên Xuống / Ctrl : Ngồi né đòn & chui hầm\n" +
            "• J : Đánh thường / Combo (S + J : Chém ngồi)\n" +
            "• Giữ Q / K / J / Chuột phải : Tụ lực phóng Kiếm Khí (30–60 Nội năng)\n" +
            "• Left Shift : Lăn né (25 Nội năng, bất tử ngắn)\n" +
            "• Đánh trúng quái (J) : Miễn phí & Hồi +10 Nội năng / nhát trúng\n" +
            "• H : Uống Bình Máu dự trữ (Hồi 100% HP)\n" +
            "• E : Vào cổng Puzzle / Nói chuyện NPC  |  Tab : Mở Cây Kỹ Năng (tại Hub)",
            16,
            TextAnchor.UpperLeft,
            new Color(0.90f, 0.93f, 0.98f),
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            new Vector2(-36f, -28f)
        );

        Button resumeBtn = PuzzleUIFactory.CreateButton(
            card,
            "ResumeButton",
            "Tiếp Tục [P]",
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(-135f, 52f),
            new Vector2(230f, 48f),
            new Color(0.16f, 0.52f, 0.30f, 1f),
            18
        );
        resumeBtn.onClick.AddListener(TogglePauseMenu);

        returnHubButton = PuzzleUIFactory.CreateButton(
            card,
            "ReturnHubButton",
            "Về Cây Kỹ Năng",
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(135f, 52f),
            new Vector2(230f, 48f),
            new Color(0.45f, 0.24f, 0.18f, 1f),
            18
        );
        returnHubButton.onClick.AddListener(() =>
        {
            isPauseOpen = false;
            Time.timeScale = 1f;
            pauseCanvas.gameObject.SetActive(false);
            SkillTreeManager.GetOrCreate().ReturnToHubFromMenu();
        });

        pauseCanvas.gameObject.SetActive(false);
    }

    // =========================================================================
    // LIVE UPDATES
    // =========================================================================

    private void UpdateTopLeftStatus()
    {
        if (goldText != null)
        {
            int coins = CoinManager.Instance != null
                ? CoinManager.Instance.CoinCount
                : (PuzzleSessionManager.Instance != null ? PuzzleSessionManager.Instance.PersistentCoins : 0);
            goldText.text = $"Vàng: {coins}";
        }

        if (playerHealth == null)
            return;

        int curHp = playerHealth.CurrentHealth;
        int maxHp = Mathf.Max(1, playerHealth.MaxHealth);
        float hpRatio = Mathf.Clamp01(curHp / (float)maxHp);

        if (!trailInitialized)
        {
            displayedTrailRatio = hpRatio;
            trailInitialized = true;
        }
        else if (hpRatio < displayedTrailRatio)
        {
            displayedTrailRatio = Mathf.MoveTowards(displayedTrailRatio, hpRatio, Time.unscaledDeltaTime * 0.45f);
        }
        else
        {
            displayedTrailRatio = hpRatio;
        }

        if (hpTrailFill != null)
            hpTrailFill.rectTransform.sizeDelta = new Vector2(HpBarWidth * displayedTrailRatio, HpBarHeight);

        if (hpFill != null)
        {
            hpFill.rectTransform.sizeDelta = new Vector2(HpBarWidth * hpRatio, HpBarHeight);
            hpFill.color = hpRatio <= 0.25f
                ? new Color(0.94f, 0.26f, 0.26f, 1f)
                : (hpRatio <= 0.50f ? new Color(0.95f, 0.72f, 0.22f, 1f) : new Color(0.22f, 0.84f, 0.48f, 1f));
        }

        if (hpText != null)
            hpText.text = $"HP: {curHp} / {maxHp}";

        if (lowHpBadgeText != null)
        {
            bool showLowHp = hpRatio < 0.40f && !playerHealth.IsDead &&
                             SkillTreeManager.Instance != null && SkillTreeManager.Instance.IsUnlocked("R3_LastStand");
            lowHpBadgeText.gameObject.SetActive(showLowHp);
        }

        if (potionText != null)
        {
            string keyLabel = playerHealth.UsePotionKey.ToString();
            float cd = playerHealth.PotionCooldownRemaining;
            if (playerHealth.ReservePotions <= 0)
            {
                potionText.text = $"[{keyLabel}] Bình: 0/{playerHealth.MaxReservePotions} (Hết)";
                potionText.color = new Color(0.62f, 0.65f, 0.72f);
                if (flaskBgImage != null)
                    flaskBgImage.color = new Color(0.09f, 0.10f, 0.14f, 0.90f);
            }
            else if (cd > 0.05f)
            {
                potionText.text = $"[{keyLabel}] Bình: {playerHealth.ReservePotions}/{playerHealth.MaxReservePotions} ({cd:0.0}s)";
                potionText.color = new Color(0.75f, 0.86f, 0.96f);
                if (flaskBgImage != null)
                    flaskBgImage.color = new Color(0.10f, 0.16f, 0.22f, 0.95f);
            }
            else
            {
                int healAmount = playerHealth.GetPotionHealAmount();
                string healLabel = healAmount >= playerHealth.MaxHealth ? "100%" : $"+{healAmount}";
                potionText.text = $"[{keyLabel}] Bình: {playerHealth.ReservePotions}/{playerHealth.MaxReservePotions} ({healLabel})";
                potionText.color = new Color(0.55f, 0.96f, 1f);
                if (flaskBgImage != null)
                    flaskBgImage.color = new Color(0.10f, 0.22f, 0.28f, 0.98f);
            }
        }

        if (atkText != null && playerController != null)
        {
            atkText.text = $"ATK: {playerController.BaseAttackDamage}";
        }

        UpdateEnergyBarVisuals();
    }

    private void UpdateEnergyBarVisuals()
    {
        if (playerEnergy == null || energyFill == null || energyText == null)
            return;

        int maxEn = Mathf.Max(1, playerEnergy.MaxEnergy);
        int curEnInt = playerEnergy.CurrentEnergyInt;
        float ratio = Mathf.Clamp01(playerEnergy.CurrentEnergy / maxEn);
        bool isPurple = playerEnergy.IsOverchargedPurple;

        energyFill.rectTransform.sizeDelta = new Vector2(HpBarWidth * ratio, EnergyBarHeight);
        energyFill.color = isPurple
            ? new Color(0.72f, 0.30f, 0.98f, 1f)
            : new Color(0.98f, 0.80f, 0.16f, 1f);

        if (energyTrackBg != null)
        {
            energyTrackBg.color = isPurple
                ? new Color(0.16f, 0.06f, 0.22f, 1f)
                : new Color(0.14f, 0.11f, 0.04f, 1f);
        }

        if (energyTrackOutline != null)
        {
            energyTrackOutline.effectColor = isPurple
                ? new Color(0.78f, 0.42f, 1f, 0.90f)
                : new Color(0f, 0f, 0f, 0.85f);
        }

        if (energyMidTick != null)
            energyMidTick.SetActive(playerEnergy.IsLimitBroken);

        energyText.text = isPurple
            ? $"Nội năng: {curEnInt} / {maxEn} (ĐỘT PHÁ)"
            : $"Nội năng: {curEnInt} / {maxEn}";
        energyText.color = isPurple ? new Color(0.96f, 0.88f, 1f) : Color.white;
    }

    private void UpdateBottomLeftSkillBar()
    {
        if (playerController == null)
            return;

        if (slashSlotBg != null)
        {
            slashSlotBg.color = playerController.IsAttacking
                ? new Color(0.42f, 0.34f, 0.14f, 1f)
                : new Color(0.16f, 0.20f, 0.28f, 0.95f);
        }

        if (crouchSlotBg != null)
        {
            crouchSlotBg.color = playerController.IsCrouching
                ? new Color(0.18f, 0.42f, 0.28f, 1f)
                : new Color(0.16f, 0.18f, 0.25f, 0.95f);
        }

        if (rollSlotBg != null && rollCooldownOverlay != null && rollSubText != null)
        {
            float cd = playerController.RollCooldownRemaining;
            float total = Mathf.Max(0.01f, playerController.RollCooldownTotal);
            if (playerController.IsRolling)
            {
                rollSlotBg.color = new Color(0.18f, 0.48f, 0.56f, 1f);
                rollCooldownOverlay.gameObject.SetActive(false);
                rollSubText.text = "Đang lăn";
            }
            else if (cd > 0.05f)
            {
                rollSlotBg.color = new Color(0.11f, 0.14f, 0.19f, 0.95f);
                rollCooldownOverlay.gameObject.SetActive(true);
                rollCooldownOverlay.color = new Color(0f, 0f, 0f, 0.55f);
                rollCooldownOverlay.rectTransform.anchorMax = new Vector2(1f, Mathf.Clamp01(cd / total));
                rollSubText.text = $"{cd:0.1}s";
            }
            else if (playerEnergy != null && !playerEnergy.CanAfford(playerController.RollEnergyCost))
            {
                rollSlotBg.color = new Color(0.10f, 0.12f, 0.16f, 0.85f);
                rollCooldownOverlay.gameObject.SetActive(false);
                rollSubText.text = $"{playerController.RollEnergyCost} EN";
            }
            else
            {
                rollSlotBg.color = new Color(0.14f, 0.25f, 0.28f, 0.95f);
                rollCooldownOverlay.gameObject.SetActive(false);
                rollSubText.text = "Lăn Né";
            }
        }

        if (chargedSkill != null && waveSlotBg != null && waveOverlayFill != null && waveSubText != null)
        {
            float chargeNorm = chargedSkill.ChargeNormalized;
            float cd = chargedSkill.CooldownRemaining;
            float total = Mathf.Max(0.01f, chargedSkill.CooldownTotal);

            if (chargedSkill.IsCharging)
            {
                waveSlotBg.color = chargeNorm >= 0.99f
                    ? new Color(0.18f, 0.52f, 0.62f, 1f)
                    : new Color(0.16f, 0.30f, 0.46f, 1f);
                waveOverlayFill.gameObject.SetActive(true);
                waveOverlayFill.color = chargeNorm >= 0.99f
                    ? new Color(0.45f, 0.95f, 1f, 0.55f)
                    : new Color(0.35f, 0.78f, 1f, 0.42f);
                waveOverlayFill.rectTransform.anchorMax = new Vector2(1f, chargeNorm);
                waveSubText.text = chargeNorm >= 0.99f ? "TỐI ĐA!" : $"{Mathf.RoundToInt(chargeNorm * 100f)}%";
            }
            else if (cd > 0.05f)
            {
                waveSlotBg.color = new Color(0.11f, 0.14f, 0.20f, 0.95f);
                waveOverlayFill.gameObject.SetActive(true);
                waveOverlayFill.color = new Color(0f, 0f, 0f, 0.55f);
                waveOverlayFill.rectTransform.anchorMax = new Vector2(1f, Mathf.Clamp01(cd / total));
                waveSubText.text = $"{cd:0.1}s";
            }
            else if (playerEnergy != null && !playerEnergy.CanAfford(chargedSkill.MinRangedEnergyCost))
            {
                waveSlotBg.color = new Color(0.10f, 0.12f, 0.16f, 0.85f);
                waveOverlayFill.gameObject.SetActive(false);
                waveSubText.text = $"{chargedSkill.MinRangedEnergyCost} EN";
            }
            else
            {
                waveSlotBg.color = new Color(0.14f, 0.22f, 0.34f, 0.95f);
                waveOverlayFill.gameObject.SetActive(false);
                waveSubText.text = "Kiếm Khí";
            }
        }
    }

    private void RefreshZoneBanner()
    {
        if (zoneTitleText == null)
            return;

        string sceneName = SceneManager.GetActiveScene().name;
        zoneTitleText.text = sceneName switch
        {
            "Map1" => "Chương 1: Rừng Cổ Thụ",
            "GolemArena" => "Đấu Trường: Stone Golem",
            "Map2" => "Chương 2: Di Tích Titan",
            "Map2BossArena" => "Đấu Trường: Di Tích Titan",
            "MagnusArena" => "Đấu Trường: Đại Tướng Magnus",
            "SkillTreeHub" => "Đền Cây Kỹ Năng",
            "Puzzle_Fishing" => "Thử Thách: Hồ Câu Cá",
            "Puzzle_Piano" => "Thử Thách: Sảnh Piano",
            "Puzzle_Music" => "Thử Thách: Đền Âm Nhạc",
            _ => sceneName
        };
    }

    private void TogglePauseMenu()
    {
        isPauseOpen = !isPauseOpen;
        if (pauseCanvas != null)
            pauseCanvas.gameObject.SetActive(isPauseOpen);

        Time.timeScale = isPauseOpen ? 0f : 1f;

        if (isPauseOpen)
        {
            if (pauseStatsText != null && playerHealth != null)
            {
                int coins = CoinManager.Instance != null ? CoinManager.Instance.CoinCount : 0;
                int atk = playerController != null ? playerController.BaseAttackDamage : 20;
                string enPart = playerEnergy != null ? $"   |   Nội Năng: {playerEnergy.CurrentEnergyInt}/{playerEnergy.MaxEnergy}" : string.Empty;
                pauseStatsText.text =
                    $"HP: {playerHealth.CurrentHealth}/{playerHealth.MaxHealth}{enPart}   |   ATK: {atk}   |   Vàng: {coins}";
            }

            if (returnHubButton != null)
            {
                string sceneName = SceneManager.GetActiveScene().name;
                bool canReturn = sceneName != SkillTreeManager.HubSceneName &&
                                 !sceneName.StartsWith("Puzzle_");
                returnHubButton.gameObject.SetActive(canReturn);
            }
        }
    }

    // =========================================================================
    // HELPERS & PROCEDURAL HUD ICONS
    // =========================================================================

    private static RectTransform CreateBorderedPanel(
        Transform parent,
        string name,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        Color bgColor,
        Color borderColor)
    {
        RectTransform rt = PuzzleUIFactory.CreatePanel(parent, name, anchorMin, anchorMax, anchoredPos, sizeDelta, bgColor);
        Outline outline = rt.gameObject.AddComponent<Outline>();
        outline.effectColor = borderColor;
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        return rt;
    }

    private static void AddTextShadow(Text text)
    {
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(1f, -1f);
    }

    private static void CreateIcon(
        Transform parent,
        string name,
        Sprite sprite,
        Vector2 anchor,
        Vector2 anchoredPos,
        Vector2 size,
        Color tint)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = obj.AddComponent<Image>();
        img.sprite = sprite;
        img.color = tint;
        img.preserveAspect = true;
    }

    private static Sprite GetHeartIcon()
    {
        if (heartIconSprite != null)
            return heartIconSprite;

        string[] rows =
        {
            "....0000..0000..",
            "...011110011110.",
            "..01221111111110",
            "..01211111111110",
            "..01111111111110",
            "..01111111111110",
            "...011111111110.",
            "....0111111110..",
            ".....01111110...",
            "......011110....",
            ".......0110.....",
            "........00......"
        };

        heartIconSprite = CreatePixelIcon(16, 12, rows, c => c switch
        {
            '0' => new Color(0.18f, 0.02f, 0.04f, 1f),
            '1' => new Color(0.92f, 0.22f, 0.26f, 1f),
            '2' => new Color(1f, 0.72f, 0.72f, 1f),
            _ => Color.clear
        });
        return heartIconSprite;
    }

    private static Sprite GetEnergyIcon()
    {
        if (energyIconSprite != null)
            return energyIconSprite;

        string[] rows =
        {
            "......00000.....",
            ".....011110.....",
            "....012110......",
            "...012110.......",
            "..011111110.....",
            "..000011110.....",
            ".....01110......",
            "....01210.......",
            "...01110........",
            "..0110..........",
            "..00............",
            "................"
        };

        energyIconSprite = CreatePixelIcon(16, 12, rows, c => c switch
        {
            '0' => new Color(0.22f, 0.14f, 0.02f, 1f),
            '1' => new Color(1f, 0.84f, 0.22f, 1f),
            '2' => new Color(1f, 0.98f, 0.78f, 1f),
            _ => Color.clear
        });
        return energyIconSprite;
    }

    private static Sprite GetFlaskIcon()
    {
        if (flaskIconSprite != null)
            return flaskIconSprite;

        string[] rows =
        {
            ".....000000.....",
            ".....022220.....",
            "......0000......",
            "......0110......",
            ".....011110.....",
            "....01333310....",
            "...0133443310...",
            "...0133333310...",
            "...0133333310...",
            "....01333310....",
            ".....000000....."
        };

        flaskIconSprite = CreatePixelIcon(16, 11, rows, c => c switch
        {
            '0' => new Color(0.06f, 0.12f, 0.18f, 1f),
            '1' => new Color(0.75f, 0.92f, 1f, 0.9f),
            '2' => new Color(0.78f, 0.56f, 0.34f, 1f),
            '3' => new Color(0.24f, 0.92f, 0.78f, 1f),
            '4' => new Color(0.85f, 1f, 0.98f, 1f),
            _ => Color.clear
        });
        return flaskIconSprite;
    }

    private static Sprite GetCoinIcon()
    {
        if (coinIconSprite != null)
            return coinIconSprite;

        string[] rows =
        {
            "....000000....",
            "..0011111100..",
            ".011221111110.",
            ".012211221110.",
            "01121112211110",
            "01121112211110",
            "01111112211110",
            ".011111111110.",
            ".011111111110.",
            "..0011111100..",
            "....000000...."
        };

        coinIconSprite = CreatePixelIcon(14, 11, rows, c => c switch
        {
            '0' => new Color(0.28f, 0.16f, 0.02f, 1f),
            '1' => new Color(1f, 0.80f, 0.22f, 1f),
            '2' => new Color(1f, 0.96f, 0.72f, 1f),
            _ => Color.clear
        });
        return coinIconSprite;
    }

    private static Sprite CreatePixelIcon(int width, int height, string[] rows, System.Func<char, Color> palette)
    {
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;

        for (int y = 0; y < height; y++)
        {
            string row = rows[height - 1 - y];
            for (int x = 0; x < width; x++)
            {
                char ch = x < row.Length ? row[x] : '.';
                tex.SetPixel(x, y, palette(ch));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 16f);
    }
}
