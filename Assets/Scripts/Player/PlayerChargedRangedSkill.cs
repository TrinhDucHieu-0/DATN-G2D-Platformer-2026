using UnityEngine;

/// <summary>
/// Charged ranged sword skill:
/// Hold J (or Q / K / Right Mouse) to raise the sword and charge up to 5 seconds:
/// - < 1.0s: executes normal melee attack.
/// - 1.0s .. < 5.0s: fires a weaker scaled ranged sword wave.
/// - >= 5.0s: fires the strongest piercing ranged sword skill.
/// </summary>
public class PlayerChargedRangedSkill : MonoBehaviour
{
    [Header("Charge Timing")]
    [SerializeField] private float holdThresholdToCharge = 0.18f;
    [SerializeField] private float minRangedChargeTime = 1.0f;
    [SerializeField] private float maxChargeTime = 5.0f;

    [Header("Input")]
    [SerializeField] private bool allowHoldAttackKey = true;
    [SerializeField] private KeyCode attackHoldKey = KeyCode.J;
    [SerializeField] private KeyCode dedicatedSkillKey = KeyCode.Q;
    [SerializeField] private KeyCode altSkillKey = KeyCode.K;
    [SerializeField] private bool allowRightMouse = true;

    [Header("Ranged Damage & Flight")]
    [SerializeField] private int weakDamage = 30;
    [SerializeField] private int midDamage = 75;
    [SerializeField] private int ultimateDamage = 110;
    [SerializeField] private float minSpeed = 11f;
    [SerializeField] private float maxSpeed = 18.5f;
    [SerializeField] private float minRange = 9f;
    [SerializeField] private float maxRange = 20f;
    [SerializeField] private LayerMask groundLayer = 8; // Layer 3 "Grounded"

    [Header("VFX Sprite Sheets (from Assets/Tile/vfx)")]
    [SerializeField] private Sprite[] chargeStage1Frames;
    [SerializeField] private Sprite[] chargeStage2Frames;
    [SerializeField] private Sprite[] maxReadyBurstFrames;
    [SerializeField] private Sprite[] weakProjectileFrames;
    [SerializeField] private Sprite[] strongProjectileFrames;
    [SerializeField] private Sprite[] ultimateProjectileFrames;
    [SerializeField] private Sprite[] impactFrames;

    private PlayerKnightController controller;
    private SpriteRenderer playerSpriteRenderer;
    private AudioSource audioSource;
    private AudioClip chargeTickClip;
    private AudioClip maxReadyClip;
    private AudioClip fireClip;

    private bool isHoldingInput;
    private bool isChargingStance;
    private bool maxReadyNotified;
    private float holdDuration;
    private int activeInputType; // 1 = attackKey, 2 = dedicatedKey, 3 = altKey, 4 = rightMouse

    // World-space charge VFX & overhead bar
    private GameObject chargeAuraObj;
    private VfxSpritePlayer chargeAuraVfx;
    private GameObject chargeBarRoot;
    private SpriteRenderer chargeBarFillSr;
    private TextMesh chargeBarLabel;

    public bool HandlesAttackKey => allowHoldAttackKey;
    public bool IsCharging => isChargingStance;

    private void Awake()
    {
        controller = GetComponent<PlayerKnightController>();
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
            if (controller.IsGrounded && !controller.IsBusy)
            {
                EnterChargeStance();
            }
            else if (IsCurrentKeyReleased())
            {
                // Released quickly while mid-air or busy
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
        // Dedicated skill keys enter charge stance faster than attack key J
        return activeInputType == 1 ? holdThresholdToCharge : 0.08f;
    }

    private void TryBeginHold()
    {
        if (allowHoldAttackKey && Input.GetKeyDown(attackHoldKey))
        {
            if (controller.IsBusy)
            {
                // Keep 2-hit melee combo instant when already attacking
                controller.TriggerMeleeAttackFromSkill();
                return;
            }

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
        if (controller.IsBusy)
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

        isHoldingInput = false;
        isChargingStance = false;
        activeInputType = 0;

        RestoreAnimatorAndHideVfx();

        if (wasCharging)
            controller.SetChargingState(false);

        if (charged < minRangedChargeTime)
        {
            // Under 1 second -> execute as normal melee attack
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

        int dmg;
        float speed = Mathf.Lerp(minSpeed, maxSpeed, t);
        float range = Mathf.Lerp(minRange, maxRange, t);
        float scale;
        Color tint;
        Sprite[] chosenFlightVfx;

        if (isUltimate)
        {
            dmg = ultimateDamage;
            scale = 2.2f;
            tint = new Color(1f, 0.92f, 0.35f, 1f);
            chosenFlightVfx = SelectAvailableSprites(ultimateProjectileFrames, strongProjectileFrames, weakProjectileFrames);
        }
        else if (chargeSeconds >= 3.0f)
        {
            float midT = (chargeSeconds - 3.0f) / 2.0f;
            dmg = Mathf.RoundToInt(Mathf.Lerp(weakDamage + 15, midDamage, midT));
            scale = Mathf.Lerp(1.35f, 1.75f, midT);
            tint = new Color(0.45f, 0.92f, 1f, 1f);
            chosenFlightVfx = SelectAvailableSprites(strongProjectileFrames, weakProjectileFrames, ultimateProjectileFrames);
        }
        else
        {
            float weakT = (chargeSeconds - 1.0f) / 2.0f;
            dmg = Mathf.RoundToInt(Mathf.Lerp(weakDamage, weakDamage + 15, weakT));
            scale = Mathf.Lerp(0.95f, 1.3f, weakT);
            tint = new Color(0.65f, 1f, 0.85f, 1f);
            chosenFlightVfx = SelectAvailableSprites(weakProjectileFrames, strongProjectileFrames, ultimateProjectileFrames);
        }

        controller.PlayRangedReleaseSwing();

        Vector3 spawnPos = controller.AttackPoint != null
            ? controller.AttackPoint.position
            : transform.position + Vector3.right * (controller.FacingDirection * 1.1f);

        GameObject projObj = new GameObject(isUltimate ? "UltimateSwordWave" : "RangedSwordWave");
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
            impactFrames,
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
        bool isMid = holdDuration >= 1.0f;

        if (isMax && !maxReadyNotified)
        {
            maxReadyNotified = true;
            if (maxReadyClip != null)
                audioSource.PlayOneShot(maxReadyClip);

            SpawnMaxBurstVfx();
        }

        // Update aura VFX stage
        if (chargeAuraVfx != null)
        {
            Sprite[] desired = isMax || holdDuration >= 3.0f
                ? SelectAvailableSprites(chargeStage2Frames, chargeStage1Frames, null)
                : SelectAvailableSprites(chargeStage1Frames, chargeStage2Frames, null);

            Color auraTint = isMax
                ? new Color(1f, 0.9f, 0.25f, 0.95f)
                : (isMid ? new Color(0.45f, 0.92f, 1f, 0.85f) : new Color(0.8f, 0.85f, 1f, 0.7f));

            chargeAuraVfx.SetFrames(desired, auraTint, controller.FacingDirection < 0);
            float auraScale = Mathf.Lerp(1.3f, 2.3f, ratio);
            chargeAuraObj.transform.localScale = new Vector3(auraScale, auraScale, 1f);
        }

        // Update overhead Charge Bar
        if (chargeBarFillSr != null)
        {
            chargeBarFillSr.transform.localScale = new Vector3(Mathf.Max(0.02f, ratio * 1.6f), 0.14f, 1f);
            chargeBarFillSr.transform.localPosition = new Vector3(-0.8f + (ratio * 0.8f), 0f, 0f);

            if (isMax)
                chargeBarFillSr.color = new Color(1f, 0.88f, 0.2f, 1f);
            else if (isMid)
                chargeBarFillSr.color = new Color(0.25f, 0.9f, 1f, 1f);
            else
                chargeBarFillSr.color = new Color(0.85f, 0.85f, 0.9f, 0.9f);
        }

        if (chargeBarLabel != null)
        {
            if (isMax)
                chargeBarLabel.text = "MAX 5.0s! (NHẢ ĐỂ BẮN)";
            else if (isMid)
                chargeBarLabel.text = $"Tụ tầm xa: {holdDuration:0.0}s / 5.0s";
            else
                chargeBarLabel.text = $"Giữ thêm ({holdDuration:0.0}s < 1s = đánh thường)";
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
        Sprite[] startFrames = SelectAvailableSprites(chargeStage1Frames, chargeStage2Frames, null);
        int layerId = playerSpriteRenderer != null ? playerSpriteRenderer.sortingLayerID : 0;

        if (startFrames != null && startFrames.Length > 0)
        {
            chargeAuraVfx.Play(
                startFrames,
                frameRate: 16f,
                shouldLoop: true,
                autoDestroy: false,
                tint: new Color(0.8f, 0.88f, 1f, 0.8f),
                flipX: controller.FacingDirection < 0,
                sortingLayerId: layerId,
                sortingOrder: 12
            );
        }
    }

    private void SpawnMaxBurstVfx()
    {
        if (maxReadyBurstFrames == null || maxReadyBurstFrames.Length == 0)
            return;

        GameObject burstObj = new GameObject("MaxChargeBurstVFX");
        burstObj.transform.position = transform.position + new Vector3(0f, 0.15f, 0f);
        burstObj.transform.localScale = Vector3.one * 2.2f;
        burstObj.AddComponent<SpriteRenderer>();
        VfxSpritePlayer vfx = burstObj.AddComponent<VfxSpritePlayer>();
        int layerId = playerSpriteRenderer != null ? playerSpriteRenderer.sortingLayerID : 0;

        vfx.Play(
            maxReadyBurstFrames,
            frameRate: 22f,
            shouldLoop: false,
            autoDestroy: true,
            tint: new Color(1f, 0.92f, 0.35f, 1f),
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
