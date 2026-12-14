using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full in-game Player HUD overlay (Neon-Abyss inspired):
/// - Top-Left: Compact HP bar with damage trail, Reserve Health Potion [H] slot, Gold & ATK badge.
/// - Bottom-Left: Vertical 5-segment Energy bar (20 EN/block, Yellow 0..100 -> Purple >100..200),
///   4-diamond Skill cluster (Kiếm Khí [Q] + 3 empty slots for future skills) & empty Ultimate diamond.
/// - Top-Right: Current Zone banner, Character Stats [C] & Pause/Controls Menu [P] buttons.
/// </summary>
public class PuzzleHudDisplay : MonoBehaviour
{
    public readonly struct SkillSlotVisualState
    {
        public readonly bool HasSkill;
        public readonly float FillAmount; // 0..1 radial/vertical overlay (charge or cooldown)
        public readonly Color FrameTint;
        public readonly Color IconTint;
        public readonly string StatusText;

        public SkillSlotVisualState(bool hasSkill, float fillAmount, Color frameTint, Color iconTint, string statusText)
        {
            HasSkill = hasSkill;
            FillAmount = fillAmount;
            FrameTint = frameTint;
            IconTint = iconTint;
            StatusText = statusText;
        }
    }

    private const float HpBarWidth = 310f;
    private const float HpBarHeight = 20f;
    private const int EnergySegmentCount = 5;
    private const float EnergyPerSegment = 20f;

    // Cached procedural icons & Neon-Abyss UI sprites
    private static Sprite heartIconSprite;
    private static Sprite energySegmentSprite;
    private static Sprite diamondOutlineSprite;
    private static Sprite diamondFillSprite;
    private static Sprite ultimateFrameSprite;
    private static Sprite swordWaveIconSprite;
    private static Sprite flaskIconSprite;
    private static Sprite coinIconSprite;

    private Canvas hudCanvas;
    private Canvas pauseCanvas;

    // Top-Left Player Status
    private Image hpTrailFill;
    private Image hpFill;
    private Text hpText;
    private Image flaskBgImage;
    private Text potionText;
    private Text goldText;
    private Text atkText;
    private Text lowHpBadgeText;

    // Bottom-Left Vertical 5-Block Energy Bar (20 EN each; Purple when > 100)
    private Image[] energySegmentBgs;
    private Image[] energySegmentFills;
    private Image energySpineBar;
    private Text energyValueText;

    // Bottom-Left 4 Skill Diamonds + 1 Ultimate Diamond
    private readonly Image[] skillDiamondBgs = new Image[4];
    private readonly Image[] skillDiamondIcons = new Image[4];
    private readonly Image[] skillDiamondOverlays = new Image[4];
    private readonly Text[] skillDiamondTexts = new Text[4];
    private readonly System.Func<SkillSlotVisualState>[] customSkillStateProviders = new System.Func<SkillSlotVisualState>[4];

    private Image ultimateBg;
    private Image ultimateIcon;
    private Image ultimateOverlay;
    private Text ultimateText;
    private System.Func<SkillSlotVisualState> customUltimateStateProvider;

    // Top-Right Zone & Menu
    private Text zoneTitleText;
    private bool isPauseOpen;
    private Text pauseStatsText;
    private Button returnHubButton;
    private CharacterStatsPanel statsPanel;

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
        statsPanel = gameObject.AddComponent<CharacterStatsPanel>();
        statsPanel.Initialize();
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
        bool skillTreeOpen = SkillTreeManager.Instance != null && SkillTreeManager.Instance.IsTreeUiOpen;

        if (Input.GetKeyDown(KeyCode.P))
        {
            if (!skillTreeOpen)
                TogglePauseMenu();
        }
        else if (Input.GetKeyDown(KeyCode.C) && !isPauseOpen && !skillTreeOpen)
        {
            if (statsPanel != null)
                statsPanel.Toggle();
        }
        else if (Input.GetKeyDown(KeyCode.Escape) && statsPanel != null && statsPanel.IsOpen)
        {
            statsPanel.SetOpen(false);
        }

        ResolvePlayerRefs();
        UpdateTopLeftStatus();
        UpdateBottomLeftSkillBar();

        if (statsPanel != null)
        {
            statsPanel.BindPlayer(playerHealth, playerEnergy, playerController, chargedSkill);
            statsPanel.TickUpdate();
        }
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

        // --- TOP-LEFT: COMPACT PLAYER STATUS PANEL ---
        RectTransform statusBox = CreateBorderedPanel(
            hudCanvas.transform,
            "PlayerStatusPanel",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(205f, -68f),
            new Vector2(374f, 108f),
            new Color(0.05f, 0.07f, 0.12f, 0.86f),
            new Color(0.86f, 0.72f, 0.34f, 0.72f)
        );

        // Heart icon
        CreateIcon(statusBox, "HeartIcon", GetHeartIcon(), new Vector2(0f, 1f), new Vector2(24f, -22f), new Vector2(24f, 24f), Color.white);

        // HP Bar Track + Trail + Fill
        RectTransform hpTrack = PuzzleUIFactory.CreatePanel(
            statusBox,
            "HpTrack",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(198f, -22f),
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
            new Vector2(-58f, -22f),
            new Vector2(96f, 18f)
        );
        lowHpBadgeText.fontStyle = FontStyle.Bold;
        lowHpBadgeText.gameObject.SetActive(false);

        // Reserve Potion Clickable Slot [H]
        RectTransform potionSlot = PuzzleUIFactory.CreatePanel(
            statusBox,
            "PotionSlot",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(106f, -55f),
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
        CreateIcon(statusBox, "CoinIcon", GetCoinIcon(), new Vector2(0f, 0f), new Vector2(24f, 18f), new Vector2(20f, 20f), Color.white);
        goldText = PuzzleUIFactory.CreateText(
            statusBox,
            "GoldText",
            "Vàng: 0",
            17,
            TextAnchor.MiddleLeft,
            new Color(1f, 0.86f, 0.34f),
            new Vector2(0f, 0f),
            new Vector2(0f, 0f),
            new Vector2(124f, 18f),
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
            new Vector2(-64f, 18f),
            new Vector2(104f, 26f)
        );
        atkText.fontStyle = FontStyle.Bold;

        // --- BOTTOM-LEFT: VERTICAL 5-BLOCK ENERGY BAR (20 EN EACH) + 4 SKILL DIAMONDS + EMPTY ULTIMATE ---
        BuildBottomLeftNeonHud();

        // --- TOP-RIGHT: ZONE TITLE, STATS [C] & MENU [P] BUTTONS ---
        RectTransform topRightBox = CreateBorderedPanel(
            hudCanvas.transform,
            "ZoneMenuBar",
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-244f, -42f),
            new Vector2(456f, 52f),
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
            new Vector2(-94f, 0f),
            new Vector2(-214f, -8f)
        );
        zoneTitleText.fontStyle = FontStyle.Bold;

        Button statsBtn = PuzzleUIFactory.CreateButton(
            topRightBox,
            "StatsButton",
            "Chỉ Số [C]",
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(-150f, 0f),
            new Vector2(96f, 34f),
            new Color(0.16f, 0.32f, 0.44f, 0.96f),
            13
        );
        statsBtn.onClick.AddListener(() =>
        {
            bool skillTreeOpen = SkillTreeManager.Instance != null && SkillTreeManager.Instance.IsTreeUiOpen;
            if (!isPauseOpen && !skillTreeOpen && statsPanel != null)
                statsPanel.Toggle();
        });

        Button menuBtn = PuzzleUIFactory.CreateButton(
            topRightBox,
            "MenuButton",
            "Menu [P]",
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(-52f, 0f),
            new Vector2(90f, 34f),
            new Color(0.18f, 0.26f, 0.40f, 0.95f),
            13
        );
        menuBtn.onClick.AddListener(TogglePauseMenu);
    }

    private void BuildBottomLeftNeonHud()
    {
        // Vertical 5-segment slanted Energy Stack (left edge, above the 4-diamond cluster)
        energySegmentBgs = new Image[EnergySegmentCount];
        energySegmentFills = new Image[EnergySegmentCount];

        const float startX = 36f;
        const float startY = 148f;
        const float stepY = 33f;

        Sprite segSprite = GetEnergySegmentSprite();
        for (int i = 0; i < EnergySegmentCount; i++)
        {
            float y = startY + i * stepY;

            GameObject bgObj = new GameObject($"EnergySegBg_{i}");
            bgObj.transform.SetParent(hudCanvas.transform, false);
            RectTransform bgRt = bgObj.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.zero;
            bgRt.anchoredPosition = new Vector2(startX, y);
            bgRt.sizeDelta = new Vector2(24f, 34f);

            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.sprite = segSprite;
            bgImg.color = new Color(0.36f, 0.18f, 0.08f, 0.95f);
            energySegmentBgs[i] = bgImg;

            GameObject fillObj = new GameObject($"EnergySegFill_{i}");
            fillObj.transform.SetParent(bgObj.transform, false);
            RectTransform fillRt = fillObj.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.anchoredPosition = Vector2.zero;
            fillRt.sizeDelta = Vector2.zero;

            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.sprite = segSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Vertical;
            fillImg.fillOrigin = (int)Image.OriginVertical.Bottom;
            fillImg.fillAmount = 1f;
            fillImg.color = new Color(1f, 0.76f, 0.18f, 1f);
            energySegmentFills[i] = fillImg;
        }

        // Thin Neon-Abyss spine line next to the 5 segments
        RectTransform spineRt = PuzzleUIFactory.CreatePanel(
            hudCanvas.transform,
            "EnergySpine",
            Vector2.zero,
            Vector2.zero,
            new Vector2(startX + 18f, startY + 2f * stepY),
            new Vector2(3f, EnergySegmentCount * stepY - 6f),
            new Color(0.18f, 0.34f, 0.56f, 0.85f)
        );
        energySpineBar = spineRt.GetComponent<Image>();

        energyValueText = PuzzleUIFactory.CreateText(
            hudCanvas.transform,
            "EnergyValueText",
            "100",
            14,
            TextAnchor.MiddleLeft,
            new Color(1f, 0.82f, 0.25f),
            Vector2.zero,
            Vector2.zero,
            new Vector2(startX + 46f, startY + 2f),
            new Vector2(72f, 22f)
        );
        energyValueText.fontStyle = FontStyle.Bold;
        AddTextShadow(energyValueText);

        // 4 Skill Diamonds in cross formation (Slot 0 Top = Kiếm Khí [Q], Slots 1..3 = Empty for future skills)
        Vector2[] diamondPositions =
        {
            new Vector2(74f, 102f), // 0: Top (Kiếm Khí [Q])
            new Vector2(45f, 73f),  // 1: Left (Empty)
            new Vector2(103f, 73f), // 2: Right (Empty)
            new Vector2(74f, 44f)   // 3: Bottom (Empty)
        };

        for (int i = 0; i < 4; i++)
        {
            CreateDiamondSlot(
                $"SkillDiamond_{i}",
                diamondPositions[i],
                48f,
                i == 0 ? GetSwordWaveIconSprite() : null,
                i == 0 ? "Q" : string.Empty,
                isUltimate: false,
                out skillDiamondBgs[i],
                out skillDiamondIcons[i],
                out skillDiamondOverlays[i],
                out skillDiamondTexts[i]
            );
        }

        // Larger Ultimate Diamond right beside the cluster (Empty for future Ultimate)
        CreateDiamondSlot(
            "UltimateDiamond",
            new Vector2(166f, 68f),
            72f,
            null,
            string.Empty,
            isUltimate: true,
            out ultimateBg,
            out ultimateIcon,
            out ultimateOverlay,
            out ultimateText
        );
    }

    private void CreateDiamondSlot(
        string name,
        Vector2 pos,
        float size,
        Sprite defaultIcon,
        string defaultLabel,
        bool isUltimate,
        out Image bgImage,
        out Image iconImage,
        out Image overlayImage,
        out Text labelText)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(hudCanvas.transform, false);
        RectTransform rt = root.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.zero;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(size, size);

        // Dark diamond interior fill
        GameObject fillObj = new GameObject("FillBg");
        fillObj.transform.SetParent(root.transform, false);
        RectTransform fillRt = fillObj.AddComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.sizeDelta = Vector2.zero;
        bgImage = fillObj.AddComponent<Image>();
        bgImage.sprite = GetDiamondFillSprite();
        bgImage.color = defaultIcon != null
            ? new Color(0.08f, 0.22f, 0.36f, 0.96f)
            : new Color(0.05f, 0.08f, 0.14f, 0.88f);

        // Diamond frame outline (Ultimate uses larger chevron-bordered frame)
        GameObject borderObj = new GameObject("FrameBorder");
        borderObj.transform.SetParent(root.transform, false);
        RectTransform borderRt = borderObj.AddComponent<RectTransform>();
        borderRt.anchorMin = Vector2.zero;
        borderRt.anchorMax = Vector2.one;
        borderRt.sizeDelta = Vector2.zero;
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = isUltimate ? GetUltimateFrameSprite() : GetDiamondOutlineSprite();
        borderImg.color = defaultIcon != null
            ? new Color(0.32f, 0.84f, 1f, 0.95f)
            : new Color(0.18f, 0.30f, 0.48f, 0.85f);

        // Vertical charge/cooldown overlay clipped in diamond silhouette
        GameObject ovObj = new GameObject("StateOverlay");
        ovObj.transform.SetParent(root.transform, false);
        RectTransform ovRt = ovObj.AddComponent<RectTransform>();
        ovRt.anchorMin = Vector2.zero;
        ovRt.anchorMax = Vector2.one;
        ovRt.sizeDelta = Vector2.zero;
        overlayImage = ovObj.AddComponent<Image>();
        overlayImage.sprite = GetDiamondFillSprite();
        overlayImage.type = Image.Type.Filled;
        overlayImage.fillMethod = Image.FillMethod.Vertical;
        overlayImage.fillOrigin = (int)Image.OriginVertical.Bottom;
        overlayImage.fillAmount = 0f;
        overlayImage.color = new Color(0.35f, 0.90f, 1f, 0.42f);
        overlayImage.gameObject.SetActive(false);

        // Centered pixel icon
        GameObject icObj = new GameObject("Icon");
        icObj.transform.SetParent(root.transform, false);
        RectTransform icRt = icObj.AddComponent<RectTransform>();
        icRt.anchorMin = new Vector2(0.5f, 0.5f);
        icRt.anchorMax = new Vector2(0.5f, 0.5f);
        icRt.sizeDelta = new Vector2(size * 0.48f, size * 0.48f);
        iconImage = icObj.AddComponent<Image>();
        iconImage.sprite = defaultIcon;
        iconImage.preserveAspect = true;
        iconImage.color = defaultIcon != null ? new Color(0.52f, 0.96f, 1f, 1f) : Color.clear;
        iconImage.enabled = defaultIcon != null;

        labelText = PuzzleUIFactory.CreateText(
            root.transform,
            "KeyOrStateLabel",
            defaultLabel,
            isUltimate ? 11 : 10,
            TextAnchor.LowerCenter,
            new Color(1f, 0.92f, 0.52f),
            new Vector2(0f, 0f),
            new Vector2(1f, 0.42f),
            new Vector2(0f, -2f),
            Vector2.zero
        );
        labelText.fontStyle = FontStyle.Bold;
        AddTextShadow(labelText);
    }

    /// <summary>
    /// Binds a future active skill into one of the 4 Bottom-Left skill diamonds (index 0..3).
    /// </summary>
    public void ConfigureSkillDiamond(int slotIndex, Sprite icon, string keyLabel, System.Func<SkillSlotVisualState> stateProvider)
    {
        if (slotIndex < 0 || slotIndex >= 4)
            return;

        customSkillStateProviders[slotIndex] = stateProvider;
        if (skillDiamondIcons[slotIndex] != null)
        {
            skillDiamondIcons[slotIndex].sprite = icon;
            skillDiamondIcons[slotIndex].enabled = icon != null;
            skillDiamondIcons[slotIndex].color = icon != null ? Color.white : Color.clear;
        }
        if (skillDiamondTexts[slotIndex] != null)
            skillDiamondTexts[slotIndex].text = keyLabel ?? string.Empty;
    }

    /// <summary>
    /// Binds a future Ultimate skill into the Bottom-Left Ultimate diamond slot.
    /// </summary>
    public void ConfigureUltimateDiamond(Sprite icon, string keyLabel, System.Func<SkillSlotVisualState> stateProvider)
    {
        customUltimateStateProvider = stateProvider;
        if (ultimateIcon != null)
        {
            ultimateIcon.sprite = icon;
            ultimateIcon.enabled = icon != null;
            ultimateIcon.color = icon != null ? Color.white : Color.clear;
        }
        if (ultimateText != null)
            ultimateText.text = keyLabel ?? string.Empty;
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
            "• H : Uống Bình Máu dự trữ (Hồi 100% HP)  |  C : Bảng Chỉ Số Hiệp Sĩ Bạc\n" +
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
        if (playerEnergy == null || energySegmentFills == null || energySegmentBgs == null)
            return;

        float cur = playerEnergy.CurrentEnergy;
        int curInt = playerEnergy.CurrentEnergyInt;
        int maxInt = Mathf.Max(1, playerEnergy.MaxEnergy);
        bool isPurple = playerEnergy.IsOverchargedPurple;

        Color normalBg = new Color(0.40f, 0.20f, 0.08f, 0.96f);
        Color normalFill = new Color(1f, 0.78f, 0.16f, 1f);
        Color purpleBaseBg = new Color(0.34f, 0.14f, 0.52f, 0.96f);
        Color purpleOverFill = new Color(0.82f, 0.40f, 1f, 1f);

        float displayedEnergyIn5Blocks = isPurple ? Mathf.Max(0f, cur - PlayerEnergy.BaseMaxEnergy) : cur;

        for (int i = 0; i < EnergySegmentCount; i++)
        {
            float blockFill = Mathf.Clamp01((displayedEnergyIn5Blocks - i * EnergyPerSegment) / EnergyPerSegment);
            energySegmentBgs[i].color = isPurple ? purpleBaseBg : normalBg;
            energySegmentFills[i].color = isPurple ? purpleOverFill : normalFill;
            energySegmentFills[i].fillAmount = blockFill;
        }

        if (energySpineBar != null)
        {
            energySpineBar.color = isPurple
                ? new Color(0.75f, 0.40f, 0.98f, 0.92f)
                : new Color(0.24f, 0.46f, 0.72f, 0.85f);
        }

        if (energyValueText != null)
        {
            energyValueText.text = isPurple ? $"{curInt}/{maxInt}" : $"{curInt}";
            energyValueText.color = isPurple
                ? new Color(0.88f, 0.62f, 1f)
                : new Color(1f, 0.84f, 0.28f);
        }
    }

    private void UpdateBottomLeftSkillBar()
    {
        // Slot 0 default: Kiếm Khí [Q] (unless overridden by a custom skill provider)
        if (customSkillStateProviders[0] != null)
        {
            ApplySlotState(skillDiamondBgs[0], skillDiamondIcons[0], skillDiamondOverlays[0], skillDiamondTexts[0], customSkillStateProviders[0].Invoke());
        }
        else if (chargedSkill != null && skillDiamondBgs[0] != null)
        {
            float chargeNorm = chargedSkill.ChargeNormalized;
            float cd = chargedSkill.CooldownRemaining;
            float total = Mathf.Max(0.01f, chargedSkill.CooldownTotal);

            if (chargedSkill.IsCharging)
            {
                skillDiamondBgs[0].color = chargeNorm >= 0.99f
                    ? new Color(0.14f, 0.44f, 0.56f, 1f)
                    : new Color(0.10f, 0.26f, 0.42f, 1f);
                skillDiamondIcons[0].color = Color.white;
                skillDiamondOverlays[0].gameObject.SetActive(true);
                skillDiamondOverlays[0].fillAmount = chargeNorm;
                skillDiamondOverlays[0].color = chargeNorm >= 0.99f
                    ? new Color(0.45f, 0.98f, 1f, 0.55f)
                    : new Color(0.35f, 0.82f, 1f, 0.42f);
                skillDiamondTexts[0].text = chargeNorm >= 0.99f ? "MAX" : $"{Mathf.RoundToInt(chargeNorm * 100f)}%";
            }
            else if (cd > 0.05f)
            {
                skillDiamondBgs[0].color = new Color(0.06f, 0.10f, 0.16f, 0.95f);
                skillDiamondIcons[0].color = new Color(0.45f, 0.62f, 0.72f, 0.75f);
                skillDiamondOverlays[0].gameObject.SetActive(true);
                skillDiamondOverlays[0].fillAmount = Mathf.Clamp01(cd / total);
                skillDiamondOverlays[0].color = new Color(0f, 0f, 0f, 0.55f);
                skillDiamondTexts[0].text = $"{cd:0.1}s";
            }
            else if (playerEnergy != null && !playerEnergy.CanAfford(chargedSkill.MinRangedEnergyCost))
            {
                skillDiamondBgs[0].color = new Color(0.06f, 0.09f, 0.14f, 0.88f);
                skillDiamondIcons[0].color = new Color(0.38f, 0.48f, 0.58f, 0.70f);
                skillDiamondOverlays[0].gameObject.SetActive(false);
                skillDiamondTexts[0].text = $"{chargedSkill.MinRangedEnergyCost}";
            }
            else
            {
                skillDiamondBgs[0].color = new Color(0.08f, 0.24f, 0.38f, 0.96f);
                skillDiamondIcons[0].color = new Color(0.52f, 0.96f, 1f, 1f);
                skillDiamondOverlays[0].gameObject.SetActive(false);
                skillDiamondTexts[0].text = "Q";
            }
        }

        // Slots 1..3 & Ultimate (empty placeholders until future skills are bound)
        for (int i = 1; i < 4; i++)
        {
            if (customSkillStateProviders[i] != null)
                ApplySlotState(skillDiamondBgs[i], skillDiamondIcons[i], skillDiamondOverlays[i], skillDiamondTexts[i], customSkillStateProviders[i].Invoke());
        }

        if (customUltimateStateProvider != null)
            ApplySlotState(ultimateBg, ultimateIcon, ultimateOverlay, ultimateText, customUltimateStateProvider.Invoke());
    }

    private static void ApplySlotState(Image bg, Image icon, Image overlay, Text label, SkillSlotVisualState state)
    {
        if (bg != null)
            bg.color = state.FrameTint;
        if (icon != null)
            icon.color = state.HasSkill ? state.IconTint : Color.clear;
        if (overlay != null)
        {
            overlay.gameObject.SetActive(state.FillAmount > 0.01f);
            overlay.fillAmount = Mathf.Clamp01(state.FillAmount);
        }
        if (label != null)
            label.text = state.StatusText ?? string.Empty;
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
        if (isPauseOpen && statsPanel != null && statsPanel.IsOpen)
            statsPanel.SetOpen(false);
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

    private static Sprite GetEnergySegmentSprite()
    {
        if (energySegmentSprite != null)
            return energySegmentSprite;

        const int w = 24;
        const int h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;

        // Slanted Neon-Abyss parallelogram block (matching the 5 vertical energy segments)
        for (int y = 0; y < h; y++)
        {
            float t = y / (float)(h - 1);
            for (int x = 0; x < w; x++)
            {
                float nx = x / (float)(w - 1);
                float slantMin = nx * 0.22f;
                float slantMax = 0.78f + nx * 0.22f;
                bool inside = t >= slantMin && t <= slantMax && x >= 1 && x <= w - 2;
                if (!inside)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
                else
                {
                    bool edge = x == 1 || x == w - 2 || Mathf.Abs(t - slantMin) < 0.045f || Mathf.Abs(t - slantMax) < 0.045f;
                    tex.SetPixel(x, y, edge ? new Color(0.08f, 0.10f, 0.16f, 1f) : Color.white);
                }
            }
        }

        tex.Apply();
        energySegmentSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 24f);
        return energySegmentSprite;
    }

    private static Sprite GetDiamondFillSprite()
    {
        if (diamondFillSprite != null)
            return diamondFillSprite;

        diamondFillSprite = BuildDiamondSprite(48, isOutlineOnly: false, isUltimateFrame: false);
        return diamondFillSprite;
    }

    private static Sprite GetDiamondOutlineSprite()
    {
        if (diamondOutlineSprite != null)
            return diamondOutlineSprite;

        diamondOutlineSprite = BuildDiamondSprite(48, isOutlineOnly: true, isUltimateFrame: false);
        return diamondOutlineSprite;
    }

    private static Sprite GetUltimateFrameSprite()
    {
        if (ultimateFrameSprite != null)
            return ultimateFrameSprite;

        ultimateFrameSprite = BuildDiamondSprite(64, isOutlineOnly: true, isUltimateFrame: true);
        return ultimateFrameSprite;
    }

    private static Sprite BuildDiamondSprite(int size, bool isOutlineOnly, bool isUltimateFrame)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = (Mathf.Abs(x - half) + Mathf.Abs(y - half)) / half;
                if (!isOutlineOnly)
                {
                    tex.SetPixel(x, y, d <= 0.88f ? Color.white : Color.clear);
                }
                else if (!isUltimateFrame)
                {
                    bool ring = d >= 0.80f && d <= 0.94f;
                    tex.SetPixel(x, y, ring ? Color.white : Color.clear);
                }
                else
                {
                    bool outer = d >= 0.83f && d <= 0.95f;
                    bool inner = d >= 0.58f && d <= 0.67f;
                    bool wingGap = Mathf.Abs(x - half) < size * 0.08f || Mathf.Abs(y - half) < size * 0.08f;
                    tex.SetPixel(x, y, (outer || (inner && !wingGap)) ? Color.white : Color.clear);
                }
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite GetSwordWaveIconSprite()
    {
        if (swordWaveIconSprite != null)
            return swordWaveIconSprite;

        string[] rows =
        {
            "...........0000.",
            ".........001110.",
            "........0112210.",
            ".......0112210..",
            "......0112110...",
            "....00112110....",
            "...01112110.....",
            "..01122110......",
            "..0111110.......",
            "...00110........",
            "..01000.........",
            ".01210..........",
            "01100...........",
            "000............."
        };

        swordWaveIconSprite = CreatePixelIcon(16, 14, rows, c => c switch
        {
            '0' => new Color(0.04f, 0.14f, 0.22f, 1f),
            '1' => new Color(0.32f, 0.90f, 1f, 1f),
            '2' => new Color(0.90f, 0.99f, 1f, 1f),
            _ => Color.clear
        });
        return swordWaveIconSprite;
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
