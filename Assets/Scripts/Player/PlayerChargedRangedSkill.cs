using UnityEngine;

/// <summary>
/// Charged ranged sword skill:
/// Hold Q / K / Right Mouse (or hold J continuously) up to 3.0 seconds:
/// - < 0.7s: normal melee attack.
/// - 0.7s .. < 3.0s: fires a white crescent sword arc whose size, speed, and damage scale smoothly with charge time.
/// - >= 3.0s: fires the largest piercing white crescent wave.
/// </summary>
public class PlayerChargedRangedSkill : MonoBehaviour
{
    [Header("Charge Timing")]
    [SerializeField] private float holdThresholdToCharge = 0.18f;
    [SerializeField] private float minRangedChargeTime = 0.7f;
    [SerializeField] private float maxChargeTime = 3.0f;
    [SerializeField] private float postFireCooldown = 0.65f;

    [Header("Input")]
    [SerializeField] private bool allowHoldAttackKey = true;
    [SerializeField] private KeyCode attackHoldKey = KeyCode.J;
    [SerializeField] private KeyCode dedicatedSkillKey = KeyCode.Q;
    [SerializeField] private KeyCode altSkillKey = KeyCode.K;
    [SerializeField] private bool allowRightMouse = true;

    [Header("Ranged Damage & Flight")]
    [SerializeField] private int weakDamage = 26;
    [SerializeField] private int midDamage = 58;
    [SerializeField] private int ultimateDamage = 95;
    [SerializeField] private float minSpeed = 12f;
    [SerializeField] private float maxSpeed = 19f;
    [SerializeField] private float minRange = 4.5f;
    [SerializeField] private float maxRange = 24f;
    [SerializeField] private float minArcScale = 0.85f;
    [SerializeField] private float maxArcScale = 2.75f;
    [SerializeField] private LayerMask groundLayer = 8; // Layer 3 "Grounded"

    [Header("White Crescent Arc VFX")]
    [SerializeField] private bool useWhiteCrescentArcVfx = true;
    [SerializeField] private Sprite[] chargeStage1Frames;
    [SerializeField] private Sprite[] chargeStage2Frames;
    [SerializeField] private Sprite[] maxReadyBurstFrames;
    [SerializeField] private Sprite[] weakProjectileFrames;
    [SerializeField] private Sprite[] strongProjectileFrames;
    [SerializeField] private Sprite[] ultimateProjectileFrames;
    [SerializeField] private Sprite[] impactFrames;

    [Header("Energy Cost")]
    [SerializeField] private int minRangedEnergyCost = 30;
    [SerializeField] private int maxRangedEnergyCost = 60;

    private PlayerKnightController controller;
    private PlayerEnergy playerEnergy;
    private SpriteRenderer playerSpriteRenderer;
    private AudioSource audioSource;
    private AudioClip chargeTickClip;
    private AudioClip maxReadyClip;
    private AudioClip fireClip;

    private bool isHoldingInput;
    private bool isChargingStance;
    private bool maxReadyNotified;
    private float holdDuration;
    private float nextChargeAllowedTime;
    private int activeInputType; // 1 = attackKey, 2 = dedicatedKey, 3 = altKey, 4 = rightMouse

    // World-space charge VFX & overhead bar
    private GameObject chargeAuraObj;
    private VfxSpritePlayer chargeAuraVfx;
    private GameObject chargeBarRoot;
    private SpriteRenderer chargeBarFillSr;
    private TextMesh chargeBarLabel;

    private bool baseStatsCached;
    private int baseWeakDamage;
    private int baseMidDamage;
    private int baseUltimateDamage;
    private float baseMaxChargeTime;
    private float baseMinRange;
    private float baseMaxRange;

    public bool HandlesAttackKey => allowHoldAttackKey;
    public bool IsCharging => isChargingStance;
    public float ChargeNormalized => isChargingStance && maxChargeTime > 0f ? Mathf.Clamp01(holdDuration / maxChargeTime) : 0f;
    public float CooldownTotal => postFireCooldown;
    public float CooldownRemaining => Mathf.Max(0f, nextChargeAllowedTime - Time.time);
    public int MinRangedEnergyCost => minRangedEnergyCost;
    public int MaxRangedEnergyCost => maxRangedEnergyCost;
    public int WeakDamage => weakDamage;
    public int MidDamage => midDamage;
    public int UltimateDamage => ultimateDamage;
    public float MaxChargeTime => maxChargeTime;
    public float MinRange => minRange;
    public float MaxRange => maxRange;

    public void ApplySkillTreeBonuses(int bonusDamage, float chargeTimeMultiplier, float bonusRange)
    {
        if (!baseStatsCached)
        {
            baseWeakDamage = weakDamage;
            baseMidDamage = midDamage;
            baseUltimateDamage = ultimateDamage;
            baseMaxChargeTime = maxChargeTime;
            baseMinRange = minRange;
            baseMaxRange = maxRange;
            baseStatsCached = true;
        }

        int extra = Mathf.Max(0, bonusDamage);
        weakDamage = baseWeakDamage + extra;
        midDamage = baseMidDamage + extra;
        ultimateDamage = baseUltimateDamage + extra;
        maxChargeTime = Mathf.Max(minRangedChargeTime + 0.35f, baseMaxChargeTime * Mathf.Clamp(chargeTimeMultiplier, 0.4f, 1.5f));
        minRange = baseMinRange + Mathf.Max(0f, bonusRange * 0.5f);
        maxRange = baseMaxRange + Mathf.Max(0f, bonusRange);
    }

    private void Awake()
    {
        controller = GetComponent<PlayerKnightController>();
        playerEnergy = GetComponent<PlayerEnergy>() ?? gameObject.AddComponent<PlayerEnergy>();
        playerSpriteRenderer = GetComponentInChildren<SpriteRenderer>();

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        chargeTickClip = PuzzleAudioSynth.CreateTone(440f, 0.08f, 0.12f);
        maxReadyClip = PuzzleAudioSynth.CreateSuccessFanfare(0.2f);
        fireClip = PuzzleAudioSynth.CreateTone(587.33f, 0.18f, 0.22f);

        CreateOverheadChargeBar();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        if (controller == null || controller.IsDead || controller.IsControlLocked)
        {
            CancelChargeIfActive();
            return;
        }

        if (!isHoldingInput)
        {
            TryBeginHold();
            return;
        }

        holdDuration += Time.deltaTime;

        if (!isChargingStance && holdDuration >= holdThresholdToEnterCharge())
        {
            bool hasEnergy = playerEnergy == null || playerEnergy.CanAfford(minRangedEnergyCost);
            if (!hasEnergy)
            {
                if (activeInputType != 1)
                    PuzzleToastBanner.Show($"Thiếu Nội năng để tụ Kiếm khí! (Cần {minRangedEnergyCost})", new Color(1f, 0.84f, 0.30f), 1.1f);
                isHoldingInput = false;
                activeInputType = 0;
                return;
            }

            if (Time.time >= nextChargeAllowedTime && controller.IsGrounded && !controller.IsBusy && !controller.IsCrouching)
            {
                EnterChargeStance();
            }
            else if (IsCurrentKeyReleased())
            {
                // Released quickly while mid-air, crouched, on cooldown, or busy
                ReleaseHold();
                return;
            }
        }

        if (isChargingStance)
        {
            UpdateChargeVisuals();
        }

        if (IsCurrentKeyReleased())
        {
            ReleaseHold();
        }
    }

    private float holdThresholdToEnterCharge()
    {
        // Dedicated skill keys enter charge stance faster; J waits until the instant initial slash finishes
        return activeInputType == 1 ? Mathf.Max(holdThresholdToCharge, 0.24f) : 0.08f;
    }

    private void TryBeginHold()
    {
        if (allowHoldAttackKey && Input.GetKeyDown(attackHoldKey))
        {
            // Melee slash already started instantly in PlayerKnightController;
            // only track continuous hold here in case Player wants to charge into ranged wave.
            isHoldingInput = true;
            activeInputType = 1;
            holdDuration = 0f;
            maxReadyNotified = false;
            return;
        }

        if (Input.GetKeyDown(dedicatedSkillKey))
        {
            BeginHold(2);
        }
        else if (Input.GetKeyDown(altSkillKey))
        {
            BeginHold(3);
        }
        else if (allowRightMouse && Input.GetMouseButtonDown(1))
        {
            BeginHold(4);
        }
    }

    private void BeginHold(int inputType)
    {
        if (controller.IsBusy || Time.time < nextChargeAllowedTime)
            return;

        isHoldingInput = true;
        activeInputType = inputType;
        holdDuration = 0f;
        maxReadyNotified = false;
    }

    private bool IsCurrentKeyReleased()
    {
        return activeInputType switch
        {
            1 => Input.GetKeyUp(attackHoldKey) || !Input.GetKey(attackHoldKey),
            2 => Input.GetKeyUp(dedicatedSkillKey) || !Input.GetKey(dedicatedSkillKey),
            3 => Input.GetKeyUp(altSkillKey) || !Input.GetKey(altSkillKey),
            4 => Input.GetMouseButtonUp(1) || !Input.GetMouseButton(1),
            _ => true
        };
    }

    private void EnterChargeStance()
    {
        isChargingStance = true;
        controller.SetChargingState(true);
        if (playerEnergy != null)
            playerEnergy.SetRegenPaused(true);

        // Pose knight with sword raised (frame 0 of Attack clip)
        Animator anim = controller.PlayerAnimator;
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            anim.Play("Attack", 0, 0f);
            anim.speed = 0f;
        }

        ShowChargeAura();
        if (chargeBarRoot != null)
            chargeBarRoot.SetActive(true);
    }

    private void ReleaseHold()
    {
        float charged = holdDuration;
        bool wasCharging = isChargingStance;
        int releasedInputType = activeInputType;

        isHoldingInput = false;
        isChargingStance = false;
        activeInputType = 0;

        RestoreAnimatorAndHideVfx();
        if (playerEnergy != null)
            playerEnergy.SetRegenPaused(false);

        if (wasCharging)
            controller.SetChargingState(false);

        if (charged < minRangedChargeTime)
        {
            // Attack key (J) already triggered melee immediately on KeyDown;
            // only dedicated skill keys fall back to melee on short tap.
            if (releasedInputType != 1)
                controller.TriggerMeleeAttackFromSkill();
            return;
        }

        FireChargedRangedSkill(charged);
    }

    private void FireChargedRangedSkill(float chargeSeconds)
    {
        float clamped = Mathf.Clamp(chargeSeconds, minRangedChargeTime, maxChargeTime);
        float t = (clamped - minRangedChargeTime) / Mathf.Max(0.01f, maxChargeTime - minRangedChargeTime);
        bool isUltimate = chargeSeconds >= maxChargeTime;

        nextChargeAllowedTime = Time.time + postFireCooldown;

        if (playerEnergy != null)
        {
            int desiredEnergyCost = Mathf.RoundToInt(Mathf.Lerp(minRangedEnergyCost, maxRangedEnergyCost, t));
            playerEnergy.ConsumeUpTo(Mathf.Max(minRangedEnergyCost, desiredEnergyCost));
        }

        int dmg;
        if (isUltimate)
        {
            dmg = ultimateDamage;
        }
        else if (t >= 0.5f)
        {
            float midT = (t - 0.5f) / 0.5f;
            dmg = Mathf.RoundToInt(Mathf.Lerp(midDamage, ultimateDamage - 12, midT));
        }
        else
        {
            float weakT = t / 0.5f;
            dmg = Mathf.RoundToInt(Mathf.Lerp(weakDamage, midDamage, weakT));
        }

        float speed = Mathf.Lerp(minSpeed, maxSpeed, t);
        float range = Mathf.Lerp(minRange, maxRange, t);
        // Scale strictly grows with charge time from compact crescent (0.85x) to giant wave (2.75x)
        float scale = Mathf.Lerp(minArcScale, maxArcScale, Mathf.Pow(t, 0.9f));
        Color tint = new Color(1f, 1f, 1f, Mathf.Lerp(0.90f, 1f, t));

        Sprite[] chosenFlightVfx = useWhiteCrescentArcVfx
            ? WhiteCrescentVfxLibrary.GetWaveFrames()
            : (isUltimate
                ? SelectAvailableSprites(ultimateProjectileFrames, strongProjectileFrames, weakProjectileFrames)
                : (t >= 0.5f
                    ? SelectAvailableSprites(strongProjectileFrames, weakProjectileFrames, ultimateProjectileFrames)
                    : SelectAvailableSprites(weakProjectileFrames, strongProjectileFrames, ultimateProjectileFrames)));

        Sprite[] chosenImpactVfx = useWhiteCrescentArcVfx
            ? WhiteCrescentVfxLibrary.GetImpactFrames()
            : impactFrames;

        controller.PlayRangedReleaseSwing();

        Vector3 spawnPos = controller.AttackPoint != null
            ? controller.AttackPoint.position
            : transform.position + Vector3.right * (controller.FacingDirection * 1.1f);
        spawnPos.y += Mathf.Max(0f, (scale - 1f) * 0.42f);

        GameObject projObj = new GameObject(isUltimate ? "UltimateWhiteCrescentWave" : "WhiteCrescentWave");
        projObj.transform.position = spawnPos;

        int layerId = playerSpriteRenderer != null ? playerSpriteRenderer.sortingLayerID : 0;
        RangedSwordProjectile projectile = projObj.AddComponent<RangedSwordProjectile>();
        projectile.Launch(
            controller.FacingDirection,
            speed,
            range,
            dmg,
            isUltimate,
            groundLayer,
            chosenFlightVfx,
            chosenImpactVfx,
            tint,
            scale,
            layerId
        );

        if (fireClip != null)
            audioSource.PlayOneShot(fireClip);
    }

    private void UpdateChargeVisuals()
    {
        float ratio = Mathf.Clamp01(holdDuration / maxChargeTime);
        bool isMax = holdDuration >= maxChargeTime;
        bool isMid = holdDuration >= minRangedChargeTime;

        if (isMax && !maxReadyNotified)
        {
            maxReadyNotified = true;
            if (maxReadyClip != null)
                audioSource.PlayOneShot(maxReadyClip);

            SpawnMaxBurstVfx();
        }

        // Update white crescent aura VFX scaling cleanly with charge duration
        if (chargeAuraVfx != null)
        {
            Sprite[] desired = useWhiteCrescentArcVfx
                ? WhiteCrescentVfxLibrary.GetChargeAuraFrames()
                : (isMax || holdDuration >= maxChargeTime * 0.6f
                    ? SelectAvailableSprites(chargeStage2Frames, chargeStage1Frames, null)
                    : SelectAvailableSprites(chargeStage1Frames, chargeStage2Frames, null));

            Color auraTint = useWhiteCrescentArcVfx
                ? new Color(1f, 1f, 1f, Mathf.Lerp(0.65f, 1f, ratio))
                : (isMax ? new Color(1f, 0.9f, 0.25f, 0.95f) : (isMid ? new Color(0.45f, 0.92f, 1f, 0.85f) : new Color(0.8f, 0.85f, 1f, 0.7f)));

            chargeAuraVfx.SetFrames(desired, auraTint, controller.FacingDirection < 0);
            float auraScale = Mathf.Lerp(0.75f, 2.35f, ratio);
            chargeAuraObj.transform.localScale = new Vector3(auraScale, auraScale, 1f);
        }

        // Update overhead Charge Bar
        if (chargeBarFillSr != null)
        {
            chargeBarFillSr.transform.localScale = new Vector3(Mathf.Max(0.02f, ratio * 1.6f), 0.14f, 1f);
            chargeBarFillSr.transform.localPosition = new Vector3(-0.8f + (ratio * 0.8f), 0f, 0f);

            if (isMax)
                chargeBarFillSr.color = new Color(0.85f, 0.97f, 1f, 1f);
            else if (isMid)
                chargeBarFillSr.color = new Color(0.32f, 0.80f, 1f, 1f);
            else
                chargeBarFillSr.color = new Color(0.65f, 0.82f, 0.95f, 0.9f);
        }

        if (chargeBarLabel != null)
        {
            float chargeNorm = Mathf.Clamp01((holdDuration - minRangedChargeTime) / Mathf.Max(0.01f, maxChargeTime - minRangedChargeTime));
            float projectedRange = Mathf.Lerp(minRange, maxRange, chargeNorm);

            if (isMax)
                chargeBarLabel.text = $"MAX {maxChargeTime:0.0}s! Tầm {maxRange:0.0}m (NHẢ ĐỂ CHÉM)";
            else if (isMid)
                chargeBarLabel.text = $"Tụ lực: {holdDuration:0.0}s / {maxChargeTime:0.0}s | Tầm {projectedRange:0.0}m";
            else
                chargeBarLabel.text = $"Giữ thêm ({holdDuration:0.0}s < {minRangedChargeTime:0.1}s = đánh thường)";
        }
    }

    private void ShowChargeAura()
    {
        if (chargeAuraObj == null)
        {
            chargeAuraObj = new GameObject("ChargeAuraVFX");
            chargeAuraObj.transform.SetParent(transform, false);
            chargeAuraObj.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            chargeAuraObj.AddComponent<SpriteRenderer>();
            chargeAuraVfx = chargeAuraObj.AddComponent<VfxSpritePlayer>();
        }

        chargeAuraObj.SetActive(true);
        chargeAuraObj.transform.localScale = Vector3.one * 0.75f;
        Sprite[] startFrames = useWhiteCrescentArcVfx
            ? WhiteCrescentVfxLibrary.GetChargeAuraFrames()
            : SelectAvailableSprites(chargeStage1Frames, chargeStage2Frames, null);
        int layerId = playerSpriteRenderer != null ? playerSpriteRenderer.sortingLayerID : 0;

        if (startFrames != null && startFrames.Length > 0)
        {
            chargeAuraVfx.Play(
                startFrames,
                frameRate: 18f,
                shouldLoop: true,
                autoDestroy: false,
                tint: new Color(1f, 1f, 1f, 0.75f),
                flipX: controller.FacingDirection < 0,
                sortingLayerId: layerId,
                sortingOrder: 12
            );
        }
    }

    private void SpawnMaxBurstVfx()
    {
        Sprite[] burstFrames = useWhiteCrescentArcVfx
            ? WhiteCrescentVfxLibrary.GetMaxReadyBurstFrames()
            : maxReadyBurstFrames;

        if (burstFrames == null || burstFrames.Length == 0)
            return;

        GameObject burstObj = new GameObject("MaxChargeBurstVFX");
        burstObj.transform.position = transform.position + new Vector3(0f, 0.15f, 0f);
        burstObj.transform.localScale = Vector3.one * 2.4f;
        burstObj.AddComponent<SpriteRenderer>();
        VfxSpritePlayer vfx = burstObj.AddComponent<VfxSpritePlayer>();
        int layerId = playerSpriteRenderer != null ? playerSpriteRenderer.sortingLayerID : 0;

        vfx.Play(
            burstFrames,
            frameRate: 22f,
            shouldLoop: false,
            autoDestroy: true,
            tint: Color.white,
            flipX: false,
            sortingLayerId: layerId,
            sortingOrder: 15
        );
    }

    private void RestoreAnimatorAndHideVfx()
    {
        if (controller != null && controller.PlayerAnimator != null)
            controller.PlayerAnimator.speed = 1f;

        if (chargeAuraObj != null)
            chargeAuraObj.SetActive(false);

        if (chargeBarRoot != null)
            chargeBarRoot.SetActive(false);
    }

    private void CancelChargeIfActive()
    {
        if (!isHoldingInput && !isChargingStance)
            return;

        isHoldingInput = false;
        isChargingStance = false;
        activeInputType = 0;
        RestoreAnimatorAndHideVfx();
        if (playerEnergy != null)
            playerEnergy.SetRegenPaused(false);
        if (controller != null)
            controller.SetChargingState(false);
    }

    public void CancelCharge()
    {
        CancelChargeIfActive();
    }

    private void CreateOverheadChargeBar()
    {
        chargeBarRoot = new GameObject("ChargeBarHUD");
        chargeBarRoot.transform.SetParent(transform, false);
        chargeBarRoot.transform.localPosition = new Vector3(0f, 1.35f, 0f);

        int layerId = playerSpriteRenderer != null ? playerSpriteRenderer.sortingLayerID : 0;
        Sprite white = PuzzleUIFactory.GetWhiteSprite();

        GameObject bgObj = new GameObject("BarBg");
        bgObj.transform.SetParent(chargeBarRoot.transform, false);
        bgObj.transform.localScale = new Vector3(1.68f, 0.2f, 1f);
        SpriteRenderer bgSr = bgObj.AddComponent<SpriteRenderer>();
        bgSr.sprite = white;
        bgSr.color = new Color(0.08f, 0.08f, 0.12f, 0.85f);
        bgSr.sortingLayerID = layerId;
        bgSr.sortingOrder = 20;

        GameObject fillObj = new GameObject("BarFill");
        fillObj.transform.SetParent(chargeBarRoot.transform, false);
        fillObj.transform.localScale = new Vector3(0.05f, 0.14f, 1f);
        chargeBarFillSr = fillObj.AddComponent<SpriteRenderer>();
        chargeBarFillSr.sprite = white;
        chargeBarFillSr.color = Color.white;
        chargeBarFillSr.sortingLayerID = layerId;
        chargeBarFillSr.sortingOrder = 21;

        GameObject labelObj = new GameObject("BarLabel");
        labelObj.transform.SetParent(chargeBarRoot.transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        labelObj.transform.localScale = Vector3.one * 0.09f;
        chargeBarLabel = labelObj.AddComponent<TextMesh>();
        chargeBarLabel.fontSize = 36;
        chargeBarLabel.characterSize = 0.7f;
        chargeBarLabel.alignment = TextAlignment.Center;
        chargeBarLabel.anchor = TextAnchor.LowerCenter;
        chargeBarLabel.color = Color.white;
        MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sortingLayerID = layerId;
            mr.sortingOrder = 22;
        }

        chargeBarRoot.SetActive(false);
    }

    private static Sprite[] SelectAvailableSprites(Sprite[] primary, Sprite[] fallback1, Sprite[] fallback2)
    {
        if (primary != null && primary.Length > 0)
            return primary;
        if (fallback1 != null && fallback1.Length > 0)
            return fallback1;
        return fallback2;
    }
}
