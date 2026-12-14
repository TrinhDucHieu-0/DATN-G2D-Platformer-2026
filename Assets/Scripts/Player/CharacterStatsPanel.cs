using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Hiệp sĩ bạc" Character Stats & Resources overlay panel matching the wireframe layout:
/// - Top-Left: Large crisp pixel-art animated upper-body Idle portrait (FilterMode.Point GPU copy + UV crop).
/// - Top-Right: Character Name ("HIỆP SĨ BẠC"), Skill Tree progress, live HP/Energy summary.
/// - Bottom Frame: Structured stats (Offense, Survival/Mobility), active skills list, and Gold/Resources,
///   with an extensible registration API for future custom stats and skills.
/// </summary>
public class CharacterStatsPanel : MonoBehaviour
{
    public readonly struct CustomStatEntry
    {
        public readonly string Label;
        public readonly string Value;
        public readonly Color ValueColor;

        public CustomStatEntry(string label, string value, Color valueColor)
        {
            Label = label;
            Value = value;
            ValueColor = valueColor;
        }
    }

    public readonly struct CustomSkillEntry
    {
        public readonly string Title;
        public readonly string KeyOrTag;

        public CustomSkillEntry(string title, string keyOrTag)
        {
            Title = title;
            KeyOrTag = keyOrTag;
        }
    }

    private const float UpperBodyCropRatio = 0.62f; // Top 62% of sprite height (helmet, scarf, chest, pauldrons)
    private const float IdleFrameRate = 12f;        // Matches Assets/Animation/idle.anim sample rate

    private static readonly List<Func<CustomStatEntry>> customStatProviders = new List<Func<CustomStatEntry>>();
    private static readonly List<Func<CustomSkillEntry>> customSkillProviders = new List<Func<CustomSkillEntry>>();

    private Canvas panelCanvas;
    private RawImage portraitRawImage;
    private Text portraitFallbackText;

    private Text headerSubtitleText;
    private Text headerVitalText;
    private Text offenseBodyText;
    private Text survivalBodyText;
    private Text skillsListText;
    private Text customStatsText;
    private Text resourcesBodyText;

    private PlayerHealth playerHealth;
    private PlayerEnergy playerEnergy;
    private PlayerKnightController playerController;
    private PlayerChargedRangedSkill chargedSkill;

    private Sprite[] idleFrames;
    private Texture2D cachedSourceTexture;
    private Texture2D crispPointTexture;
    private float animTimer;
    private int currentFrameIndex;
    private bool isOpen;

    public bool IsOpen => isOpen;

    /// <summary>
    /// Register additional runtime stat entries to display automatically when the panel refreshes.
    /// </summary>
    public static void RegisterCustomStat(Func<CustomStatEntry> provider)
    {
        if (provider != null && !customStatProviders.Contains(provider))
            customStatProviders.Add(provider);
    }

    /// <summary>
    /// Register additional runtime skills to list automatically in the Skills section.
    /// </summary>
    public static void RegisterCustomSkill(Func<CustomSkillEntry> provider)
    {
        if (provider != null && !customSkillProviders.Contains(provider))
            customSkillProviders.Add(provider);
    }

    public void Initialize()
    {
        if (panelCanvas != null)
            return;

        BuildPanelUi();
        SetOpen(false);
    }

    public void BindPlayer(
        PlayerHealth health,
        PlayerEnergy energy,
        PlayerKnightController controller,
        PlayerChargedRangedSkill rangedSkill)
    {
        playerHealth = health;
        playerEnergy = energy;
        playerController = controller;
        chargedSkill = rangedSkill;

        TryResolveIdleFrames();
    }

    public void SetOpen(bool open)
    {
        if (panelCanvas == null)
            BuildPanelUi();

        isOpen = open;
        panelCanvas.gameObject.SetActive(open);

        if (open)
        {
            TryResolveIdleFrames();
            RefreshStatsText();
            UpdatePortraitAnimation(forceImmediate: true);
        }
    }

    public void Toggle()
    {
        SetOpen(!isOpen);
    }

    public void TickUpdate()
    {
        if (!isOpen)
            return;

        TryResolveIdleFrames();
        UpdatePortraitAnimation(forceImmediate: false);
        RefreshStatsText();
    }

    private void OnDestroy()
    {
        ReleaseCrispTexture();
    }

    private void ReleaseCrispTexture()
    {
        if (crispPointTexture != null)
        {
            Destroy(crispPointTexture);
            crispPointTexture = null;
        }
        cachedSourceTexture = null;
    }

    // ==================== PORTRAIT RESOLUTION & CRISP PIXEL RENDERING ====================

    private void TryResolveIdleFrames()
    {
        if (playerController == null)
            return;

        Sprite[] assigned = playerController.IdlePortraitFrames;
        if (assigned != null && assigned.Length > 0)
        {
            if (idleFrames != assigned)
            {
                idleFrames = assigned;
                EnsureCrispPointTexture(idleFrames[0]);
            }
            return;
        }

        // Runtime fallback: capture from current SpriteRenderer if it's currently playing _Idle
        SpriteRenderer sr = playerController.GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sprite != null && sr.sprite.name.StartsWith("_Idle", StringComparison.OrdinalIgnoreCase))
        {
            if (idleFrames == null || idleFrames.Length == 0)
            {
                idleFrames = new[] { sr.sprite };
                EnsureCrispPointTexture(sr.sprite);
            }
        }
    }

    private void EnsureCrispPointTexture(Sprite sampleSprite)
    {
        if (sampleSprite == null || sampleSprite.texture == null)
            return;

        Texture2D src = sampleSprite.texture;
        if (cachedSourceTexture == src && crispPointTexture != null)
            return;

        ReleaseCrispTexture();
        cachedSourceTexture = src;

        // GPU blit + ReadPixels works even when importer has Read/Write Disabled, preserving razor-sharp Point pixels.
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Point;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;

        crispPointTexture = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        crispPointTexture.filterMode = FilterMode.Point;
        crispPointTexture.wrapMode = TextureWrapMode.Clamp;
        crispPointTexture.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
        crispPointTexture.Apply();

        RenderTexture.active = prevActive;
        RenderTexture.ReleaseTemporary(rt);
    }

    private void UpdatePortraitAnimation(bool forceImmediate)
    {
        if (portraitRawImage == null)
            return;

        if (idleFrames == null || idleFrames.Length == 0 || crispPointTexture == null)
        {
            portraitRawImage.enabled = false;
            if (portraitFallbackText != null)
                portraitFallbackText.gameObject.SetActive(true);
            return;
        }

        portraitRawImage.enabled = true;
        if (portraitFallbackText != null)
            portraitFallbackText.gameObject.SetActive(false);

        if (!forceImmediate && idleFrames.Length > 1)
        {
            animTimer += Time.unscaledDeltaTime;
            float frameDur = 1f / IdleFrameRate;
            while (animTimer >= frameDur)
            {
                animTimer -= frameDur;
                currentFrameIndex = (currentFrameIndex + 1) % idleFrames.Length;
            }
        }

        Sprite frame = idleFrames[Mathf.Clamp(currentFrameIndex, 0, idleFrames.Length - 1)];
        if (frame == null)
            return;

        if (portraitRawImage.texture != crispPointTexture)
            portraitRawImage.texture = crispPointTexture;

        Rect tr = frame.textureRect;
        float texW = crispPointTexture.width;
        float texH = crispPointTexture.height;

        float uX = tr.x / texW;
        float uW = tr.width / texW;
        float fullY = tr.y / texH;
        float fullH = tr.height / texH;

        // Crop upper 62% of the sprite (helmet, cloak, chestplate & arms)
        float cropH = fullH * UpperBodyCropRatio;
        float cropY = fullY + fullH * (1f - UpperBodyCropRatio);
        portraitRawImage.uvRect = new Rect(uX, cropY, uW, cropH);
    }

    // ==================== UI CONSTRUCTION (MATCHING WIREFRAME) ====================

    private void BuildPanelUi()
    {
        panelCanvas = PuzzleUIFactory.CreateOverlayCanvas("CharacterStatsPanelCanvas", 82);
        panelCanvas.transform.SetParent(transform, false);

        RectTransform backdrop = PuzzleUIFactory.CreatePanel(
            panelCanvas.transform,
            "StatsBackdrop",
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero,
            new Color(0.02f, 0.03f, 0.06f, 0.58f)
        );

        // Click outside backdrop closes the card cleanly
        Button bgCloseBtn = backdrop.gameObject.AddComponent<Button>();
        bgCloseBtn.transition = Selectable.Transition.None;
        bgCloseBtn.onClick.AddListener(() => SetOpen(false));

        // Outer Card (590 x 640)
        RectTransform card = CreateFramedPanel(
            backdrop,
            "SilverKnightCard",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(600f, 648f),
            new Color(0.07f, 0.09f, 0.14f, 0.98f),
            new Color(0.78f, 0.84f, 0.94f, 0.85f)
        );
        // Absorb clicks on card so clicking inside doesn't close via backdrop
        card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;

        // ----- TOP ROW: PORTRAIT BOX (LEFT) + "HIỆP SĨ BẠC" HEADER (RIGHT) -----
        RectTransform portraitFrame = CreateFramedPanel(
            card,
            "PortraitFrame",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(104f, -104f),
            new Vector2(148f, 148f),
            new Color(0.04f, 0.05f, 0.09f, 1f),
            new Color(0.88f, 0.76f, 0.38f, 0.92f)
        );

        // Inner dark metallic backdrop behind pixel portrait
        CreateFramedPanel(
            portraitFrame,
            "PortraitInnerBg",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(134f, 134f),
            new Color(0.11f, 0.14f, 0.21f, 1f),
            new Color(0.32f, 0.42f, 0.58f, 0.65f)
        );

        GameObject rawObj = new GameObject("AnimatedUpperBodyIdle");
        rawObj.transform.SetParent(portraitFrame, false);
        RectTransform rawRt = rawObj.AddComponent<RectTransform>();
        rawRt.anchorMin = new Vector2(0.5f, 0.5f);
        rawRt.anchorMax = new Vector2(0.5f, 0.5f);
        rawRt.anchoredPosition = new Vector2(0f, -4f);
        rawRt.sizeDelta = new Vector2(124f, 128f);
        portraitRawImage = rawObj.AddComponent<RawImage>();
        portraitRawImage.color = Color.white;

        portraitFallbackText = PuzzleUIFactory.CreateText(
            portraitFrame,
            "PortraitFallback",
            "HIỆP SĨ\nBẠC",
            18,
            TextAnchor.MiddleCenter,
            new Color(0.75f, 0.82f, 0.92f),
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero
        );
        portraitFallbackText.gameObject.SetActive(false);

        Text bustTag = PuzzleUIFactory.CreateText(
            portraitFrame,
            "BustLabel",
            "IDLE",
            10,
            TextAnchor.LowerRight,
            new Color(0.75f, 0.85f, 0.98f, 0.75f),
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(-6f, 12f),
            new Vector2(-12f, 18f)
        );
        bustTag.fontStyle = FontStyle.Bold;

        // Top-Right Identity Header ("HIỆP SĨ BẠC" + Quick Vitals)
        Text titleText = PuzzleUIFactory.CreateText(
            card,
            "KnightTitle",
            "HIỆP SĨ BẠC",
            31,
            TextAnchor.UpperLeft,
            new Color(0.96f, 0.97f, 1f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(88f, -34f),
            new Vector2(-216f, 44f)
        );
        titleText.fontStyle = FontStyle.Bold;

        headerSubtitleText = PuzzleUIFactory.CreateText(
            card,
            "KnightSubtitle",
            "Kiếm Sĩ Lang Thang • Cây Kỹ Năng: 0/14",
            15,
            TextAnchor.UpperLeft,
            new Color(0.95f, 0.80f, 0.36f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(88f, -74f),
            new Vector2(-216f, 26f)
        );
        headerSubtitleText.fontStyle = FontStyle.Bold;

        RectTransform vitalPill = CreateFramedPanel(
            card,
            "HeaderVitalPill",
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(88f, -138f),
            new Vector2(-216f, 66f),
            new Color(0.05f, 0.07f, 0.11f, 0.92f),
            new Color(0.38f, 0.48f, 0.65f, 0.6f)
        );

        headerVitalText = PuzzleUIFactory.CreateText(
            vitalPill,
            "HeaderVitalText",
            "",
            15,
            TextAnchor.MiddleLeft,
            new Color(0.88f, 0.94f, 1f),
            Vector2.zero,
            Vector2.one,
            new Vector2(4f, 0f),
            new Vector2(-24f, -10f)
        );

        // Close [X] Button top-right corner
        Button closeXBtn = PuzzleUIFactory.CreateButton(
            card,
            "CloseStatsBtn",
            "✕",
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-26f, -26f),
            new Vector2(32f, 32f),
            new Color(0.32f, 0.14f, 0.16f, 0.95f),
            16
        );
        closeXBtn.onClick.AddListener(() => SetOpen(false));

        // ----- BOTTOM LARGE BOX: STATS, SKILLS & GOLD -----
        RectTransform bottomBox = CreateFramedPanel(
            card,
            "StatsAndGoldBox",
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 240f),
            new Vector2(548f, 412f),
            new Color(0.04f, 0.06f, 0.10f, 0.95f),
            new Color(0.62f, 0.70f, 0.84f, 0.65f)
        );

        // Left Column: Offense
        RectTransform offenseCol = CreateFramedPanel(
            bottomBox,
            "OffenseColumn",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(138f, -110f),
            new Vector2(252f, 192f),
            new Color(0.07f, 0.09f, 0.14f, 0.9f),
            new Color(0.75f, 0.42f, 0.28f, 0.55f)
        );
        offenseBodyText = CreateSectionText(offenseCol, "OffenseText", "TẤN CÔNG & NỘI TẠI", new Color(1f, 0.72f, 0.45f));

        // Right Column: Survival & Mobility
        RectTransform survivalCol = CreateFramedPanel(
            bottomBox,
            "SurvivalColumn",
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-138f, -110f),
            new Vector2(252f, 192f),
            new Color(0.07f, 0.09f, 0.14f, 0.9f),
            new Color(0.32f, 0.72f, 0.88f, 0.55f)
        );
        survivalBodyText = CreateSectionText(survivalCol, "SurvivalText", "SINH TỒN & CƠ ĐỘNG", new Color(0.55f, 0.90f, 1f));

        // Middle Row: Active Skills & Future Custom Slots
        RectTransform skillsBox = CreateFramedPanel(
            bottomBox,
            "SkillsBox",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -45f),
            new Vector2(516f, 108f),
            new Color(0.07f, 0.09f, 0.14f, 0.9f),
            new Color(0.45f, 0.56f, 0.76f, 0.50f)
        );
        skillsListText = PuzzleUIFactory.CreateText(
            skillsBox,
            "SkillsListText",
            "",
            14,
            TextAnchor.UpperLeft,
            new Color(0.88f, 0.92f, 0.98f),
            new Vector2(0f, 0.35f),
            new Vector2(1f, 1f),
            new Vector2(0f, -6f),
            new Vector2(-22f, -10f)
        );
        customStatsText = PuzzleUIFactory.CreateText(
            skillsBox,
            "CustomStatsText",
            "",
            13,
            TextAnchor.LowerLeft,
            new Color(0.68f, 0.95f, 0.75f),
            new Vector2(0f, 0f),
            new Vector2(1f, 0.38f),
            new Vector2(0f, 4f),
            new Vector2(-22f, -6f)
        );

        // Bottom Gold & Resources Highlight Strip
        RectTransform goldBar = CreateFramedPanel(
            bottomBox,
            "GoldAndResourcesBar",
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 46f),
            new Vector2(516f, 66f),
            new Color(0.11f, 0.09f, 0.04f, 0.96f),
            new Color(0.95f, 0.78f, 0.28f, 0.85f)
        );
        resourcesBodyText = PuzzleUIFactory.CreateText(
            goldBar,
            "ResourcesText",
            "",
            15,
            TextAnchor.MiddleLeft,
            new Color(1f, 0.90f, 0.45f),
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            new Vector2(-24f, -8f)
        );
        resourcesBodyText.fontStyle = FontStyle.Bold;

        // Footer hint
        PuzzleUIFactory.CreateText(
            card,
            "StatsFooterHint",
            "Nhấn [C] hoặc [Esc] để đóng  •  Nâng cấp chỉ số tại Đền Cây Kỹ Năng",
            13,
            TextAnchor.MiddleCenter,
            new Color(0.66f, 0.72f, 0.82f),
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 16f),
            new Vector2(-24f, 24f)
        );
    }

    private static Text CreateSectionText(RectTransform box, string name, string headerTitle, Color headerColor)
    {
        Text hdr = PuzzleUIFactory.CreateText(
            box,
            name + "_Header",
            headerTitle,
            14,
            TextAnchor.UpperLeft,
            headerColor,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -15f),
            new Vector2(-20f, 22f)
        );
        hdr.fontStyle = FontStyle.Bold;

        return PuzzleUIFactory.CreateText(
            box,
            name,
            "",
            14,
            TextAnchor.UpperLeft,
            new Color(0.90f, 0.94f, 0.99f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, -14f),
            new Vector2(-20f, -34f)
        );
    }

    // ==================== LIVE DATA BINDING ====================

    private void RefreshStatsText()
    {
        SkillTreeManager tree = SkillTreeManager.Instance;
        int unlocked = tree != null ? tree.UnlockedCount : 0;
        int totalNodes = tree != null ? tree.TotalNodeCount : 14;
        int hubGold = tree != null ? tree.PersistentGold : 0;
        int runCoins = CoinManager.Instance != null ? CoinManager.Instance.CoinCount : 0;

        if (headerSubtitleText != null)
            headerSubtitleText.text = $"Kiếm Sĩ Lang Thang  •  Kỹ năng: {unlocked}/{totalNodes} node";

        if (headerVitalText != null)
        {
            string hpLine = playerHealth != null ? $"HP: {playerHealth.CurrentHealth} / {playerHealth.MaxHealth}" : "HP: --";
            string enLine = playerEnergy != null
                ? $"Nội năng: {playerEnergy.CurrentEnergyInt} / {playerEnergy.MaxEnergy}" + (playerEnergy.IsLimitBroken ? " (Đột phá)" : "")
                : "Nội năng: --";
            string potLine = playerHealth != null
                ? $"Bình máu [H]: {playerHealth.ReservePotions}/{playerHealth.MaxReservePotions}"
                : "";
            headerVitalText.text = $"{hpLine}   |   {enLine}\n{potLine}";
        }

        if (offenseBodyText != null)
        {
            int atk = playerController != null ? playerController.BaseAttackDamage : 20;
            float comboMult = playerController != null ? playerController.ComboDamageMultiplier : 1.35f;
            string lowHpTxt = (playerController != null && playerController.LowHpDamageBonus > 0f)
                ? $"+{Mathf.RoundToInt(playerController.LowHpDamageBonus * 100f)}% (<40% HP)"
                : "Chưa mở";
            string waveDmg = chargedSkill != null ? $"{chargedSkill.WeakDamage} – {chargedSkill.UltimateDamage}" : "26 – 95";
            string waveRange = chargedSkill != null ? $"{chargedSkill.MinRange:0.#}m – {chargedSkill.MaxRange:0.#}m" : "4.5m – 24m";
            string lifesteal = (tree != null && tree.IsUnlocked("R3_SoulDrain")) ? "+4 HP / +12 EN" : "Chưa mở";

            offenseBodyText.text =
                $"• Sát thương (ATK): <color=#FFD57A>{atk}</color>\n" +
                $"• Combo Đòn 2: <color=#FFD57A>x{comboMult:0.00}</color>\n" +
                $"• Kiếm Khí [Q]: <color=#7CE8FF>{waveDmg}</color>\n" +
                $"• Tầm Kiếm Khí: {waveRange}\n" +
                $"• Cuồng nộ: {lowHpTxt}\n" +
                $"• Hấp huyết: {lifesteal}";
        }

        if (survivalBodyText != null)
        {
            int maxHp = playerHealth != null ? playerHealth.MaxHealth : 100;
            int maxEn = playerEnergy != null ? playerEnergy.MaxEnergy : 100;
            float regenEn = playerEnergy != null ? playerEnergy.RegenPerSecond : 12f;
            float spd = playerController != null ? playerController.EffectiveMoveSpeed : 5f;
            bool slowed = playerController != null && playerController.MoveSlowMultiplier < 0.99f;
            string spdStr = slowed
                ? $"<color=#FF9955>{spd:0.0} (-{Mathf.RoundToInt((1f - playerController.MoveSlowMultiplier) * 100f)}%)</color>"
                : $"<color=#7CE8FF>{spd:0.0}</color>";
            float jmp = playerController != null ? playerController.JumpForce : 12f;
            float rollCd = playerController != null ? playerController.RollCooldownTotal : 0.65f;
            float rollIfr = playerController != null ? playerController.RollInvulnerableDuration : 0.28f;
            int rollCost = playerController != null ? playerController.RollEnergyCost : 25;

            survivalBodyText.text =
                $"• HP tối đa: <color=#8BFF9B>{maxHp}</color>\n" +
                $"• Nội năng: {maxEn} (+{regenEn:0.#}/s)\n" +
                $"• Tốc độ chạy: {spdStr}\n" +
                $"• Lực nhảy: {jmp:0.0}\n" +
                $"• Lăn né: CD {rollCd:0.00}s ({rollCost} EN)\n" +
                $"• Bất tử lăn: {rollIfr:0.00}s";
        }

        if (skillsListText != null)
        {
            List<string> items = new List<string>
            {
                "<color=#6CF2FF>◆1: Kiếm Khí [Q/K]</color>",
                "<color=#7E8CA4>◇2: (Trống)</color>",
                "<color=#7E8CA4>◇3: (Trống)</color>",
                "<color=#7E8CA4>◇4: (Trống)</color>"
            };
            for (int i = 0; i < customSkillProviders.Count; i++)
            {
                CustomSkillEntry entry = customSkillProviders[i].Invoke();
                string formatted = $"<color=#6CF2FF>◆{i + 2}: {entry.Title} [{entry.KeyOrTag}]</color>";
                if (i + 1 < items.Count)
                    items[i + 1] = formatted;
                else
                    items.Add(formatted);
            }
            skillsListText.text =
                "<color=#B8D4FF><b>KỸ NĂNG (4 Ô):</b></color>  " + string.Join("   ", items) +
                "\n<color=#FFD275><b>ULTIMATE:</b></color>  <color=#7E8CA4>◇ (Trống — chờ cập nhật kỹ năng mới)</color>";
        }

        if (customStatsText != null)
        {
            if (customStatProviders.Count == 0)
            {
                customStatsText.text = "<i>Mở rộng: có thể đăng ký thêm chỉ số/kỹ năng mới qua CharacterStatsPanel.RegisterCustomStat(...)</i>";
            }
            else
            {
                List<string> lines = new List<string>(customStatProviders.Count);
                for (int i = 0; i < customStatProviders.Count; i++)
                {
                    CustomStatEntry s = customStatProviders[i].Invoke();
                    string hex = ColorUtility.ToHtmlStringRGB(s.ValueColor);
                    lines.Add($"{s.Label}: <color=#{hex}>{s.Value}</color>");
                }
                customStatsText.text = string.Join("   |   ", lines);
            }
        }

        if (resourcesBodyText != null)
        {
            resourcesBodyText.text =
                $"VÀNG TRONG MÀN: {runCoins}     |     VÀNG SKILL TREE: {hubGold}\n" +
                $"Gợi ý: Vàng Skill Tree dùng để nâng cấp vĩnh viễn khi quay về Đền Cây Kỹ Năng.";
        }
    }

    private static RectTransform CreateFramedPanel(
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
}
