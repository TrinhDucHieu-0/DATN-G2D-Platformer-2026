using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Zakum 3-Phase Boss AI for Map2BossArena:
/// - Phase 1 (Arms 8 -> 5 alive): Body invulnerable. Arms cast Arm down (arm temporarily vanishes), falling rocks (2/wave), Ground Fire + 6 temp platforms + 4 tier lasers.
/// - Phase 2 (Arms 4 -> 1 alive after 4 arms killed -> Die_phase1): Body invulnerable. Faster雙-arm slams, falling rocks (4/wave), Ground Fire + lasers.
/// - Phase 3 (0 arms alive -> Die_phase2 -> remaining 20% HP on Body): Body vulnerable, 6 rocks/wave, Skill_phase 3 full-map 100% MaxHP nuke with random Protective Shield Dome.
/// - Defeat plays Die_phase3 and triggers IBossController.OnBossDefeated for GolemArenaManager exit portal spawn.
/// </summary>
[DisallowMultipleComponent]
public class ZakumBossAI : MonoBehaviour, IBossController
{
    public event System.Action OnBossDefeated;
    public bool IsDead => isDead;

    [Header("Arena Bounds & References")]
    [SerializeField] private float arenaMinX = -8.4f;
    [SerializeField] private float arenaMaxX = 8.4f;
    [SerializeField] private float arenaFloorY = -0.96f;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private ZakumArmController[] arms = new ZakumArmController[8];
    [SerializeField] private GameObject[] temporaryPlatforms = new GameObject[6];
    [SerializeField] private float[] platformTierHeights = new float[] { 0.52f, 2.17f, 3.90f };

    [Header("HP Balance (80% Arms / 20% Body — 4-5 Min Fight)")]
    [SerializeField] private int armMaxHealth = 1300;
    [SerializeField] private int bodyMaxHealth = 2600;
    [SerializeField, Range(0.25f, 1f)] private float phase3DamageMultiplier = 0.60f;

    [Header("Sprite Sequences (Populated by ZakumSetupEditor)")]
    [SerializeField] private Sprite portraitSprite;
    [SerializeField] private Sprite[] armDownFrames;
    [SerializeField] private Sprite[] fallingRockFrames;

    [Header("Phase 1 & 2 - Arm Down Slam")]
    [SerializeField] private float armDownPhase1Cooldown = 4.2f;
    [SerializeField] private float armDownPhase2Cooldown = 3.1f;
    [SerializeField] private float armDownFps = 9.77f;
    [SerializeField] private int armDownPhase1Damage = 18;
    [SerializeField] private int armDownPhase2Damage = 22;
    [SerializeField] private Vector2 armDownHitBoxSize = new Vector2(2.45f, 1.85f);

    [Header("All Phases - Falling Rocks (Đá rơi)")]
    [SerializeField] private int phase1RockCount = 2;
    [SerializeField] private int phase2RockCount = 4;
    [SerializeField] private int phase3RockCount = 6;
    [SerializeField] private float phase1RockCooldown = 4.8f;
    [SerializeField] private float phase2RockCooldown = 3.9f;
    [SerializeField] private float phase3RockCooldown = 2.8f;
    [SerializeField] private float rockAnimFps = 10.08f;
    [SerializeField] private int fallingRockDamage = 15;
    [SerializeField, Range(0f, 0.5f)] private float fallingRockSlowFraction = 0.10f;
    [SerializeField] private float fallingRockSlowDuration = 3.0f;
    [SerializeField] private Vector2 rockHitBoxSize = new Vector2(1.35f, 1.95f);

    [Header("Phase 1 & 2 - Ground Fire & 4 Tier Lasers")]
    [SerializeField] private float groundFireFirstDelay = 6.0f;
    [SerializeField] private float groundFirePhase1Cooldown = 14.5f;
    [SerializeField] private float groundFirePhase2Cooldown = 12.5f;
    [SerializeField] private float platformPreSpawnWarning = 2.3f;
    [SerializeField] private float groundFireTickInterval = 0.25f;
    [SerializeField] private float groundFirePercentPerSecond = 0.40f;
    [SerializeField] private float laserTelegraphDuration = 1.15f;
    [SerializeField] private float laserActiveDuration = 0.50f;
    [SerializeField] private float laserRecoveryDuration = 0.55f;
    [SerializeField] private int laserDamage = 18;
    [SerializeField] private float laserBeamHeight = 0.72f;

    [Header("Phase 3 - Body Map-Wide Explosion & Shield Dome")]
    [SerializeField] private float phase3NukeInitialDelay = 3.6f;
    [SerializeField] private float phase3NukeCooldown = 9.5f;
    [SerializeField] private float phase3NukeChargeTime = 3.6f;
    [SerializeField] private float shieldDomeRadius = 1.85f;
    [SerializeField] private float shieldDomeHeight = 3.1f;

    private EnemyHealth bodyHealth;
    private Animator animator;
    private SpriteRenderer bodyRenderer;
    private Collider2D bodyCollider;
    private BossHudBar bossHud;
    private AudioSource sfxSource;

    private PlayerHealth playerHealth;
    private PlayerKnightController playerController;

    private int currentPhase = 1;
    private int armsAliveCount = 8;
    private bool isTransitioningPhase;
    private bool isDead;
    private bool fightStarted;
    private bool isGroundFireEventActive;
    private bool isGroundFireBurning;
    private bool isCastingPhase3Nuke;

    private float nextArmDownTime;
    private float nextRockWaveTime;
    private float nextGroundFireTime;
    private float nextPhase3NukeTime;
    private float lastBlockedToastTime = -10f;
    private float hitFlashTimer;
    private Color baseBodyColor = Color.white;

    private int lastArmDownSoundFrameTime = -10;
    private int sortingLayerId;

    private readonly List<GameObject> activeHazardObjects = new List<GameObject>();
    private readonly List<GameObject> groundFireHazardObjects = new List<GameObject>();
    private Coroutine groundFireRoutine;
    private Coroutine groundFireBurnRoutine;
    private Coroutine activeTierLaserRoutine;
    private Coroutine phase3NukeRoutine;

    private AudioClip slamTone;
    private AudioClip warningTone;
    private AudioClip laserTone;
    private AudioClip explosionTone;
    private AudioClip shieldSaveTone;
    private AudioClip blockTone;

    private Canvas alertCanvas;
    private Text alertBannerText;
    private float alertClearTime;

    private void Awake()
    {
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0)
            gameObject.layer = enemyLayer;

        bodyHealth = GetComponent<EnemyHealth>();
        animator = GetComponent<Animator>();
        bodyRenderer = GetComponent<SpriteRenderer>();
        bodyCollider = GetComponent<Collider2D>();

        if (bodyCollider != null)
            bodyCollider.isTrigger = true;

        if (bodyRenderer != null)
        {
            baseBodyColor = bodyRenderer.color;
            sortingLayerId = bodyRenderer.sortingLayerID;
        }

        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null)
            sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;

        slamTone = PuzzleAudioSynth.CreateTone(115f, 0.28f, 0.25f, true);
        warningTone = PuzzleAudioSynth.CreateTone(587.33f, 0.16f, 0.20f, true);
        laserTone = PuzzleAudioSynth.CreateErrorTone(0.24f, 0.22f);
        explosionTone = PuzzleAudioSynth.CreateTone(82f, 0.55f, 0.32f, true);
        shieldSaveTone = PuzzleAudioSynth.CreateSuccessFanfare(0.20f);
        blockTone = PuzzleAudioSynth.CreateTone(420f, 0.10f, 0.18f, true);
    }

    private void Start()
    {
        ResolvePlayer();
        ResolvePlatformTiers();
        SetPlatformsVisible(false);
        InitializeArmsAndBody();
        CreateHudAndBanner();

        currentPhase = 1;
        if (animator != null)
            animator.SetInteger("Phase", 1);

        fightStarted = true;
        nextArmDownTime = Time.time + 2.4f;
        nextRockWaveTime = Time.time + 3.2f;
        nextGroundFireTime = Time.time + groundFireFirstDelay;
        nextPhase3NukeTime = Time.time + 999f;

        RefreshBossHud();
        ShowAlertBanner("TRẬN ĐẤU BOSS ZAKUM!\nPhase 1 & 2: Phá hủy toàn bộ 8 Cánh Tay trước khi tấn công Thân!", 4.2f);
    }

    private void OnDestroy()
    {
        CleanupAllHazards();

        if (bodyHealth != null)
        {
            bodyHealth.OnDamaged -= HandleBodyDamaged;
            bodyHealth.OnHealthChanged -= HandleBodyHealthChanged;
            bodyHealth.OnAttackBlocked -= HandleBodyAttackBlocked;
            bodyHealth.OnDied -= HandleBodyDied;
        }
    }

    private void ResolvePlayer()
    {
        if (playerTransform == null)
        {
            PlayerKnightController ctrl = FindFirstObjectByType<PlayerKnightController>();
            if (ctrl != null)
                playerTransform = ctrl.transform;
        }

        if (playerTransform != null)
        {
            playerController = playerTransform.GetComponent<PlayerKnightController>();
            playerHealth = playerTransform.GetComponent<PlayerHealth>();
        }

        if (playerLayer.value == 0)
            playerLayer = LayerMask.GetMask("Player");
    }

    private void ResolvePlatformTiers()
    {
        if (temporaryPlatforms == null || temporaryPlatforms.Length == 0)
            return;

        SortedSet<float> distinctY = new SortedSet<float>();
        for (int i = 0; i < temporaryPlatforms.Length; i++)
        {
            if (temporaryPlatforms[i] != null)
            {
                float roundedY = Mathf.Round(temporaryPlatforms[i].transform.position.y * 100f) * 0.01f;
                distinctY.Add(roundedY);
            }
        }

        if (distinctY.Count >= 3)
        {
            platformTierHeights = new float[distinctY.Count];
            distinctY.CopyTo(platformTierHeights);
        }
    }

    private void InitializeArmsAndBody()
    {
        if (arms == null || arms.Length == 0)
            arms = GetComponentsInChildren<ZakumArmController>(true);

        armsAliveCount = 0;
        for (int i = 0; i < arms.Length; i++)
        {
            ZakumArmController arm = arms[i];
            if (arm == null)
                continue;

            arm.SetOwner(this);
            arm.InitializeCombatHealth(armMaxHealth);
            if (!arm.IsDead)
                armsAliveCount++;
        }

        if (bodyHealth != null)
        {
            bodyHealth.SetDestroyOnDie(false);
            bodyHealth.SetAllowHitStun(false);
            bodyHealth.Configure(Mathf.Max(1, bodyMaxHealth), 0.1f, 2.2f, newDestroyOnDie: false, newAllowHitStun: false);
            bodyHealth.SetInvulnerable(armsAliveCount > 0);
            bodyHealth.OnDamaged += HandleBodyDamaged;
            bodyHealth.OnHealthChanged += HandleBodyHealthChanged;
            bodyHealth.OnAttackBlocked += HandleBodyAttackBlocked;
            bodyHealth.OnDied += HandleBodyDied;
        }
    }

    private void CreateHudAndBanner()
    {
        bossHud = BossHudBar.Create(
            "ZakumBossHudCanvas",
            "ZAKUM - HỎA NGỤC THẦN TƯỢNG",
            portraitSprite != null ? portraitSprite : (bodyRenderer != null ? bodyRenderer.sprite : null),
            new Rect(0.18f, 0.35f, 0.64f, 0.56f)
        );
        bossHud.SetVisible(true);

        alertCanvas = PuzzleUIFactory.CreateOverlayCanvas("ZakumAlertBannerCanvas", 70);
        alertCanvas.transform.SetParent(transform, false);

        RectTransform panel = PuzzleUIFactory.CreatePanel(
            alertCanvas.transform,
            "AlertPanel",
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -118f),
            new Vector2(860f, 72f),
            new Color(0.08f, 0.03f, 0.04f, 0.82f)
        );

        alertBannerText = PuzzleUIFactory.CreateText(
            panel,
            "AlertText",
            "",
            21,
            TextAnchor.MiddleCenter,
            new Color(1f, 0.88f, 0.45f, 1f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(830f, 64f)
        );
        alertBannerText.fontStyle = FontStyle.Bold;
        panel.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (alertCanvas != null && alertBannerText != null && alertBannerText.transform.parent.gameObject.activeSelf)
        {
            if (Time.time >= alertClearTime)
                alertBannerText.transform.parent.gameObject.SetActive(false);
        }

        if (hitFlashTimer > 0f && bodyRenderer != null)
        {
            hitFlashTimer -= Time.deltaTime;
            if (hitFlashTimer <= 0f)
                bodyRenderer.color = baseBodyColor;
        }

        if (!fightStarted || isDead)
            return;

        if (playerTransform == null)
            ResolvePlayer();

        if (isTransitioningPhase)
            return;

        // Falling Rocks active across all 3 phases
        if (Time.time >= nextRockWaveTime)
        {
            TriggerFallingRockWave();
            nextRockWaveTime = Time.time + GetRockCooldownForCurrentPhase();
        }

        if (currentPhase <= 2)
        {
            // Phase 1 & 2: Arm down slams (skip spawning new slams during ground fire climax? Actually keep pressure or allow light slams; wait: let Arm down continue except don't clutter ground fire start!)
            if (Time.time >= nextArmDownTime && !isGroundFireEventActive)
            {
                TriggerArmDownAttack();
                nextArmDownTime = Time.time + (currentPhase == 1 ? armDownPhase1Cooldown : armDownPhase2Cooldown);
            }

            if (Time.time >= nextGroundFireTime && !isGroundFireEventActive)
            {
                groundFireRoutine = StartCoroutine(GroundFireAndLaserEventRoutine());
            }
        }
        else
        {
            // Phase 3: Body Skill (Full-map lethal nuke + protective shield dome)
            if (Time.time >= nextPhase3NukeTime && !isCastingPhase3Nuke)
            {
                phase3NukeRoutine = StartCoroutine(Phase3ExplosionRoutine());
            }
        }
    }

    // ==================== PHASE & HEALTH TRACKING ====================

    public void NotifyArmHealthChanged(ZakumArmController arm)
    {
        RefreshBossHud();
    }

    public void NotifyArmDied(ZakumArmController arm)
    {
        int alive = 0;
        for (int i = 0; i < arms.Length; i++)
        {
            if (arms[i] != null && !arms[i].IsDead)
                alive++;
        }

        armsAliveCount = alive;
        RefreshBossHud();

        if (isDead || isTransitioningPhase)
            return;

        int destroyed = arms.Length - armsAliveCount;
        if (currentPhase == 1 && destroyed >= 4)
        {
            StartCoroutine(TransitionToPhase2Routine());
        }
        else if (currentPhase <= 2 && armsAliveCount <= 0)
        {
            StartCoroutine(TransitionToPhase3Routine());
        }
    }

    private IEnumerator TransitionToPhase2Routine()
    {
        isTransitioningPhase = true;
        AbortGroundFireIfRunning();

        currentPhase = 2;
        if (animator != null)
        {
            animator.SetInteger("Phase", 2);
            animator.SetTrigger("ToPhase2");
        }

        PlaySfx(explosionTone);
        ShowAlertBanner("⚡ ZAKUM PHASE 2! (4 Cánh Tay còn lại)\nĐá rơi dày đặc hơn & Đòn đập tay đôi!", 3.2f);
        RefreshBossHud();

        yield return new WaitForSeconds(1.55f);

        isTransitioningPhase = false;
        nextArmDownTime = Time.time + 1.5f;
        nextRockWaveTime = Time.time + 1.2f;
        nextGroundFireTime = Mathf.Max(nextGroundFireTime, Time.time + 5.5f);
    }

    private IEnumerator TransitionToPhase3Routine()
    {
        isTransitioningPhase = true;
        AbortGroundFireIfRunning();

        currentPhase = 3;
        if (animator != null)
        {
            animator.SetInteger("Phase", 3);
            animator.SetTrigger("ToPhase3");
        }

        PlaySfx(explosionTone);
        ShowAlertBanner("☠ ZAKUM PHASE 3 - LÕI THÂN MỞ KHÓA!\nGiáp Đá Cổ Đại (-40% Sát Thương)! Chạy vào Vòm Khiên khi tụ Bom Hủy Diệt!", 4.4f);

        yield return new WaitForSeconds(1.6f);

        if (bodyHealth != null && !isDead)
        {
            bodyHealth.SetDamageMultiplier(phase3DamageMultiplier);
            bodyHealth.SetInvulnerable(false);
        }

        RefreshBossHud();
        isTransitioningPhase = false;
        nextRockWaveTime = Time.time + 1.5f;
        nextPhase3NukeTime = Time.time + phase3NukeInitialDelay;
    }

    private void HandleBodyAttackBlocked()
    {
        if (Time.time - lastBlockedToastTime < 1.25f)
            return;

        lastBlockedToastTime = Time.time;
        PlaySfx(blockTone);
        ShowAlertBanner($"🛡 THÂN ZAKUM ĐANG BẤT TỬ! Hãy phá hủy {armsAliveCount} Cánh Tay còn lại trước!", 2.0f);
    }

    private void HandleBodyDamaged(int amount)
    {
        if (isDead)
            return;

        hitFlashTimer = 0.1f;
        if (bodyRenderer != null)
            bodyRenderer.color = new Color(1f, 0.6f, 0.6f, baseBodyColor.a);

        RefreshBossHud();
    }

    private void HandleBodyHealthChanged(int cur, int max)
    {
        RefreshBossHud();
    }

    private void HandleBodyDied()
    {
        if (isDead)
            return;

        isDead = true;
        isTransitioningPhase = false;
        StopAllEventCoroutines();
        CleanupAllHazards();
        SetPlatformsVisible(false);

        if (bodyCollider != null)
            bodyCollider.enabled = false;

        if (animator != null)
            animator.SetTrigger("Die");

        PlaySfx(explosionTone);
        RefreshBossHud();
        ShowAlertBanner("★ CHIẾN THẮNG! ZAKUM ĐÃ BỊ TIÊU DIỆT! ★", 3.5f);

        StartCoroutine(FinishBossDeathRoutine());
    }

    private IEnumerator FinishBossDeathRoutine()
    {
        yield return new WaitForSeconds(2.2f);
        if (bossHud != null)
            bossHud.SetVisible(false);

        OnBossDefeated?.Invoke();
    }

    private void RefreshBossHud()
    {
        if (bossHud == null)
            return;

        int totalCurrent = bodyHealth != null ? bodyHealth.CurrentHealth : 0;
        int totalMax = bodyHealth != null ? bodyHealth.MaxHealth : bodyMaxHealth;

        for (int i = 0; i < arms.Length; i++)
        {
            if (arms[i] == null)
                continue;

            totalMax += arms[i].MaxHealth;
            totalCurrent += arms[i].IsDead ? 0 : arms[i].CurrentHealth;
        }

        bossHud.UpdateHealth(totalCurrent, Mathf.Max(1, totalMax), currentPhase >= 2);

        if (bossHud.StatusBadgeText != null)
        {
            if (isDead)
                bossHud.StatusBadgeText.text = "ĐÃ TIÊU DIỆT";
            else if (currentPhase <= 2)
                bossHud.StatusBadgeText.text = $"PHASE {currentPhase} • {armsAliveCount}/8 TAY";
            else
                bossHud.StatusBadgeText.text = "PHASE 3 • GIÁP ĐÁ (-40% DMG)";
        }
    }

    // ==================== SKILL 1: ARM DOWN ====================

    private void TriggerArmDownAttack()
    {
        if (armDownFrames == null || armDownFrames.Length < 10)
            return;

        List<ZakumArmController> available = new List<ZakumArmController>();
        for (int i = 0; i < arms.Length; i++)
        {
            if (arms[i] != null && !arms[i].IsDead && !arms[i].IsTemporarilyHidden)
                available.Add(arms[i]);
        }

        if (available.Count == 0)
            return;

        int slamCount = (currentPhase >= 2 && available.Count >= 2) ? 2 : 1;
        float basePlayerX = playerTransform != null ? playerTransform.position.x : 0f;

        for (int s = 0; s < slamCount; s++)
        {
            int pickIdx = Random.Range(0, available.Count);
            ZakumArmController chosen = available[pickIdx];
            available.RemoveAt(pickIdx);

            float offset = slamCount == 1
                ? Random.Range(-0.9f, 0.9f)
                : (s == 0 ? -1.4f : 1.4f);

            float slamX = Mathf.Clamp(basePlayerX + offset, arenaMinX + 1.3f, arenaMaxX - 1.3f);
            StartCoroutine(ExecuteSingleArmDownRoutine(chosen, slamX));
        }
    }

    private IEnumerator ExecuteSingleArmDownRoutine(ZakumArmController arm, float slamX)
    {
        if (arm == null || arm.IsDead)
            yield break;

        arm.SetTemporarilyHidden(true);

        GameObject slamObj = new GameObject($"ZakumArmDown_{arm.ArmIndex}");
        slamObj.transform.position = new Vector3(slamX, arenaFloorY - 0.18f, 0f);
        slamObj.transform.localScale = Vector3.one * 1.15f;
        RegisterHazard(slamObj);

        SpriteRenderer sr = slamObj.AddComponent<SpriteRenderer>();
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = 14;
        // Arm down sprite unflipped has wrist top-right & fingers pointing left (matches left-side arms).
        // Flip X for right-side arms so wrist stays facing Zakum symmetrically.
        sr.flipX = !arm.IsLeftSide;

        // Subtle danger box telegraph along the floor
        GameObject warnBar = CreateWorldQuad("ArmDownWarnBar", new Vector3(slamX, arenaFloorY + 0.08f, 0f), new Vector2(armDownHitBoxSize.x, 0.16f), new Color(1f, 0.35f, 0.15f, 0.45f), 13);
        RegisterHazard(warnBar);

        int startFrame = 1; // frame_0002 (skip blank frame_0001)
        int endFrame = Mathf.Min(26, armDownFrames.Length - 1); // frame_0027 (skip blank frames 28-30)
        int impactFrame = 16; // frame_0017 = fist smash
        bool hitChecked = false;
        float frameDuration = 1f / Mathf.Max(4f, armDownFps);

        for (int f = startFrame; f <= endFrame; f++)
        {
            if (isDead || sr == null || slamObj == null)
                break;

            sr.sprite = armDownFrames[f];

            if (f >= impactFrame && !hitChecked)
            {
                hitChecked = true;
                DestroyHazard(warnBar);

                if (Time.frameCount != lastArmDownSoundFrameTime)
                {
                    lastArmDownSoundFrameTime = Time.frameCount;
                    PlaySfx(slamTone);
                }

                int dmg = currentPhase >= 2 ? armDownPhase2Damage : armDownPhase1Damage;
                DealDamageInBox(new Vector2(slamX, arenaFloorY + armDownHitBoxSize.y * 0.45f), armDownHitBoxSize, dmg, true);
            }

            yield return new WaitForSeconds(frameDuration);
        }

        DestroyHazard(warnBar);
        DestroyHazard(slamObj);

        if (arm != null && !arm.IsDead)
            arm.SetTemporarilyHidden(false);
    }

    // ==================== SKILL 2: FALLING ROCKS (ĐÁ RƠI) ====================

    private float GetRockCooldownForCurrentPhase()
    {
        if (currentPhase <= 1) return phase1RockCooldown;
        if (currentPhase == 2) return phase2RockCooldown;
        return phase3RockCooldown;
    }

    private void TriggerFallingRockWave()
    {
        if (fallingRockFrames == null || fallingRockFrames.Length < 6)
            return;

        int count = currentPhase == 1 ? phase1RockCount : (currentPhase == 2 ? phase2RockCount : phase3RockCount);
        List<float> chosenX = new List<float>(count);

        float safeMin = arenaMinX + 0.9f;
        float safeMax = arenaMaxX - 0.9f;

        if (playerTransform != null)
            chosenX.Add(Mathf.Clamp(playerTransform.position.x + Random.Range(-0.55f, 0.55f), safeMin, safeMax));

        int attempts = 0;
        while (chosenX.Count < count && attempts < 40)
        {
            attempts++;
            float candidate = Random.Range(safeMin, safeMax);
            bool tooClose = false;
            for (int i = 0; i < chosenX.Count; i++)
            {
                if (Mathf.Abs(chosenX[i] - candidate) < 1.65f)
                {
                    tooClose = true;
                    break;
                }
            }

            if (!tooClose)
                chosenX.Add(candidate);
        }

        for (int i = 0; i < chosenX.Count; i++)
            StartCoroutine(ExecuteFallingRockRoutine(chosenX[i], i * 0.09f));
    }

    private IEnumerator ExecuteFallingRockRoutine(float x, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        if (isDead)
            yield break;

        GameObject rockObj = new GameObject("ZakumFallingRock");
        rockObj.transform.position = new Vector3(x, arenaFloorY - 0.16f, 0f);
        rockObj.transform.localScale = Vector3.one * 1.15f;
        RegisterHazard(rockObj);

        SpriteRenderer sr = rockObj.AddComponent<SpriteRenderer>();
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = 15;

        float frameDuration = 1f / Mathf.Max(4f, rockAnimFps);
        bool hitPlayer = false;
        int impactStart = Mathf.RoundToInt(fallingRockFrames.Length * 0.55f);
        int impactEnd = Mathf.RoundToInt(fallingRockFrames.Length * 0.78f);

        for (int f = 0; f < fallingRockFrames.Length; f++)
        {
            if (isDead || sr == null || rockObj == null)
                break;

            sr.sprite = fallingRockFrames[f];

            if (!hitPlayer && f >= impactStart && f <= impactEnd)
            {
                if (DealDamageInBox(new Vector2(x, arenaFloorY + rockHitBoxSize.y * 0.5f), rockHitBoxSize, fallingRockDamage, true))
                {
                    hitPlayer = true;
                    if (playerController != null && fallingRockSlowFraction > 0f)
                    {
                        playerController.ApplyTemporaryMoveSlow(fallingRockSlowFraction, fallingRockSlowDuration);
                        ShowAlertBanner($"🪨 Trúng Đá Rơi! Tốc độ di chuyển giảm 10% trong {fallingRockSlowDuration:0.#}s", 1.8f);
                    }
                }
            }

            yield return new WaitForSeconds(frameDuration);
        }

        DestroyHazard(rockObj);
    }

    // ==================== SKILL 3: GROUND FIRE + 6 PLATFORMS + 4 TIER LASERS ====================

    private IEnumerator GroundFireAndLaserEventRoutine()
    {
        isGroundFireEventActive = true;
        isGroundFireBurning = false;

        // 1. Spawn the 6 platforms FIRST so Player has fair reaction time to climb!
        SetPlatformsVisible(true);
        PlaySfx(warningTone);
        ShowAlertBanner("🔥 NGỌN LỬA ĐỊA NGỤC SẮP BÙNG PHÁT!\nNhảy lên 6 Bệ Đá & Nhấn (S / Ctrl + Space) để nhảy xuống né Laser!", 3.2f);

        // Ember glow strip along the ground during pre-fire telegraph
        float spanWidth = (arenaMaxX - arenaMinX) + 0.8f;
        GameObject fireTelegraph = CreateWorldQuad(
            "GroundFireTelegraph",
            new Vector3((arenaMinX + arenaMaxX) * 0.5f, arenaFloorY + 0.15f, 0f),
            new Vector2(spanWidth, 0.30f),
            new Color(1f, 0.45f, 0.1f, 0.38f),
            12
        );
        RegisterGroundFireHazard(fireTelegraph);

        float elapsed = 0f;
        SpriteRenderer teleSr = fireTelegraph.GetComponent<SpriteRenderer>();
        while (elapsed < platformPreSpawnWarning && !isDead)
        {
            elapsed += Time.deltaTime;
            if (teleSr != null)
            {
                float pulse = 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(elapsed * 8f));
                teleSr.color = new Color(1f, 0.38f, 0.08f, pulse);
            }
            yield return null;
        }

        DestroyGroundFireHazard(fireTelegraph);
        if (isDead)
        {
            CleanupGroundFireState();
            yield break;
        }

        // 2. Ignite Ground Fire across the whole arena floor (40% MaxHP/sec)
        isGroundFireBurning = true;
        List<GameObject> fireVisuals = SpawnGroundFireVisuals();
        groundFireBurnRoutine = StartCoroutine(GroundFireBurnDamageRoutine(fireVisuals));

        // 3. Fire 4 Laser Waves randomly across the 3 platform tiers
        int previousTier = -1;
        for (int wave = 0; wave < 4 && !isDead && currentPhase <= 2; wave++)
        {
            int tierCount = platformTierHeights != null && platformTierHeights.Length > 0 ? platformTierHeights.Length : 3;
            int tier = Random.Range(0, tierCount);
            if (tier == previousTier && tierCount > 1)
                tier = (tier + Random.Range(1, tierCount)) % tierCount;
            previousTier = tier;

            float tierY = platformTierHeights[tier];
            // Chest height of Player standing on that tier (Player can drop down or move to another tier!)
            float laserCenterY = tierY + 0.72f;

            activeTierLaserRoutine = StartCoroutine(FireSingleTierLaserRoutine(laserCenterY, wave + 1, tier + 1));
            yield return activeTierLaserRoutine;
            activeTierLaserRoutine = null;

            if (wave < 3 && laserRecoveryDuration > 0f)
                yield return new WaitForSeconds(laserRecoveryDuration);
        }

        // 4. End Fire & Hide the 6 Platforms cleanly
        isGroundFireBurning = false;
        if (groundFireBurnRoutine != null)
        {
            StopCoroutine(groundFireBurnRoutine);
            groundFireBurnRoutine = null;
        }

        for (int i = 0; i < fireVisuals.Count; i++)
            DestroyGroundFireHazard(fireVisuals[i]);
        fireVisuals.Clear();

        yield return new WaitForSeconds(0.25f);
        SetPlatformsVisible(false);

        isGroundFireEventActive = false;
        nextGroundFireTime = Time.time + (currentPhase == 1 ? groundFirePhase1Cooldown : groundFirePhase2Cooldown);
    }

    private List<GameObject> SpawnGroundFireVisuals()
    {
        List<GameObject> visuals = new List<GameObject>();
        float totalWidth = arenaMaxX - arenaMinX;
        float centerX = (arenaMinX + arenaMaxX) * 0.5f;

        GameObject basePool = CreateWorldQuad(
            "GroundFirePool",
            new Vector3(centerX, arenaFloorY + 0.42f, 0f),
            new Vector2(totalWidth, 0.88f),
            new Color(0.95f, 0.24f, 0.05f, 0.72f),
            12
        );
        RegisterGroundFireHazard(basePool);
        visuals.Add(basePool);

        int pillarCount = 14;
        for (int i = 0; i < pillarCount; i++)
        {
            float px = Mathf.Lerp(arenaMinX + 0.5f, arenaMaxX - 0.5f, i / (float)(pillarCount - 1));
            float h = Random.Range(0.75f, 1.15f);
            Color col = i % 2 == 0
                ? new Color(1f, 0.58f, 0.10f, 0.85f)
                : new Color(1f, 0.25f, 0.05f, 0.85f);

            GameObject tongue = CreateWorldQuad(
                $"GroundFireTongue_{i}",
                new Vector3(px, arenaFloorY + h * 0.45f, 0f),
                new Vector2(totalWidth / pillarCount * 1.1f, h),
                col,
                13
            );
            RegisterGroundFireHazard(tongue);
            visuals.Add(tongue);
        }

        return visuals;
    }

    private IEnumerator GroundFireBurnDamageRoutine(List<GameObject> fireVisuals)
    {
        float nextBurnTick = Time.time + 0.1f;

        while (isGroundFireBurning && !isDead)
        {
            // Animate flame flicker
            float t = Time.time * 12f;
            for (int i = 1; i < fireVisuals.Count; i++)
            {
                if (fireVisuals[i] == null)
                    continue;
                Vector3 s = fireVisuals[i].transform.localScale;
                s.y = 0.85f + 0.28f * Mathf.Sin(t + i * 0.9f);
                fireVisuals[i].transform.localScale = s;
            }

            if (Time.time >= nextBurnTick)
            {
                nextBurnTick = Time.time + groundFireTickInterval;
                ApplyGroundFireBurnTick();
            }

            yield return null;
        }
    }

    private void ApplyGroundFireBurnTick()
    {
        if (playerHealth == null || playerHealth.IsDead || playerTransform == null)
            return;

        Collider2D pCol = playerTransform.GetComponent<Collider2D>();
        float playerFootY = pCol != null ? pCol.bounds.min.y : (playerTransform.position.y - 0.65f);

        // Floor fire hits from floor (-0.96) up to -0.10, safely below Tier 1 platform (+0.52)
        if (playerFootY <= arenaFloorY + 0.86f)
        {
            int tickDmg = Mathf.Max(1, Mathf.RoundToInt(playerHealth.MaxHealth * groundFirePercentPerSecond * groundFireTickInterval));
            // Critical: playHitStun = false so player never gets stun-locked in fire and can jump onto platforms!
            playerHealth.TakeDamage(tickDmg, bypassInvulnerability: true, playHitStun: false);
        }
    }

    private IEnumerator FireSingleTierLaserRoutine(float centerY, int waveNumber, int tierNumber)
    {
        float width = (arenaMaxX - arenaMinX) + 1.4f;
        float centerX = (arenaMinX + arenaMaxX) * 0.5f;

        GameObject warnLine = CreateWorldQuad(
            $"ZakumLaserWarn_W{waveNumber}",
            new Vector3(centerX, centerY, 0f),
            new Vector2(width, 0.14f),
            new Color(1f, 0.85f, 0.2f, 0.72f),
            16
        );
        RegisterGroundFireHazard(warnLine);
        PlaySfx(warningTone);

        SpriteRenderer warnSr = warnLine.GetComponent<SpriteRenderer>();
        float elapsed = 0f;
        while (elapsed < laserTelegraphDuration && !isDead && isGroundFireEventActive)
        {
            elapsed += Time.deltaTime;
            float ratio = Mathf.Clamp01(elapsed / laserTelegraphDuration);
            if (warnSr != null)
                warnSr.color = Color.Lerp(new Color(1f, 0.85f, 0.2f, 0.65f), new Color(1f, 0.18f, 0.1f, 0.95f), ratio);
            yield return null;
        }

        DestroyGroundFireHazard(warnLine);
        if (isDead || !isGroundFireEventActive)
            yield break;

        GameObject outerBeam = CreateWorldQuad(
            $"ZakumLaserBeam_W{waveNumber}",
            new Vector3(centerX, centerY, 0f),
            new Vector2(width, laserBeamHeight),
            new Color(1f, 0.15f, 0.15f, 0.92f),
            17
        );
        GameObject innerCore = CreateWorldQuad(
            $"ZakumLaserCore_W{waveNumber}",
            new Vector3(centerX, centerY, 0f),
            new Vector2(width, laserBeamHeight * 0.42f),
            new Color(1f, 0.96f, 0.82f, 0.98f),
            18
        );
        RegisterGroundFireHazard(outerBeam);
        RegisterGroundFireHazard(innerCore);
        PlaySfx(laserTone);

        bool hitThisWave = false;
        float beamElapsed = 0f;
        while (beamElapsed < laserActiveDuration && !isDead && isGroundFireEventActive)
        {
            beamElapsed += Time.deltaTime;
            if (!hitThisWave)
            {
                if (DealDamageInBox(new Vector2(centerX, centerY), new Vector2(width, laserBeamHeight * 0.88f), laserDamage, false))
                    hitThisWave = true;
            }
            yield return null;
        }

        DestroyGroundFireHazard(outerBeam);
        DestroyGroundFireHazard(innerCore);
    }

    private void AbortGroundFireIfRunning()
    {
        if (groundFireRoutine != null)
        {
            StopCoroutine(groundFireRoutine);
            groundFireRoutine = null;
        }
        if (activeTierLaserRoutine != null)
        {
            StopCoroutine(activeTierLaserRoutine);
            activeTierLaserRoutine = null;
        }
        if (groundFireBurnRoutine != null)
        {
            StopCoroutine(groundFireBurnRoutine);
            groundFireBurnRoutine = null;
        }
        CleanupGroundFireState();
    }

    private void CleanupGroundFireState()
    {
        isGroundFireEventActive = false;
        isGroundFireBurning = false;
        SetPlatformsVisible(false);
        CleanupGroundFireHazards();
    }

    // ==================== SKILL 4: PHASE 3 MAP EXPLOSION & SHIELD DOME ====================

    private IEnumerator Phase3ExplosionRoutine()
    {
        isCastingPhase3Nuke = true;

        float safeMin = arenaMinX + 2.0f;
        float safeMax = arenaMaxX - 2.0f;
        float domeX = Random.Range(safeMin, safeMax);

        if (animator != null)
            animator.SetTrigger("CastSkill");

        PlaySfx(warningTone);
        ShowAlertBanner("☠ ZAKUM ĐANG TỤ BOM HỦY DIỆT (100% HP)!\nCHẠY VÀO VÒM KHIÊN ĐỂ SỐNG SÓT!", phase3NukeChargeTime);

        GameObject domeRoot = SpawnProtectiveShieldDome(domeX);
        RegisterHazard(domeRoot);

        // Full-map tint pulse warning
        GameObject mapTint = CreateWorldQuad(
            "ZakumNukeChargeTint",
            new Vector3((arenaMinX + arenaMaxX) * 0.5f, arenaFloorY + 3.8f, 0f),
            new Vector2((arenaMaxX - arenaMinX) + 4f, 10f),
            new Color(1f, 0.15f, 0.05f, 0.04f),
            10
        );
        RegisterHazard(mapTint);
        SpriteRenderer tintSr = mapTint.GetComponent<SpriteRenderer>();

        float elapsed = 0f;
        float nextBeep = 0.9f;
        while (elapsed < phase3NukeChargeTime && !isDead)
        {
            elapsed += Time.deltaTime;
            float ratio = Mathf.Clamp01(elapsed / phase3NukeChargeTime);

            if (tintSr != null)
                tintSr.color = new Color(1f, 0.12f, 0.04f, Mathf.Lerp(0.03f, 0.24f, ratio * ratio));

            if (elapsed >= nextBeep)
            {
                nextBeep += 0.9f;
                PlaySfx(warningTone);
            }

            yield return null;
        }

        DestroyHazard(mapTint);
        if (isDead)
        {
            DestroyHazard(domeRoot);
            isCastingPhase3Nuke = false;
            yield break;
        }

        // DETONATE FULL-MAP EXPLOSION
        PlaySfx(explosionTone);
        GameObject flash = CreateWorldQuad(
            "ZakumNukeFlash",
            new Vector3((arenaMinX + arenaMaxX) * 0.5f, arenaFloorY + 3.8f, 0f),
            new Vector2((arenaMaxX - arenaMinX) + 4f, 10f),
            new Color(1f, 0.82f, 0.45f, 0.85f),
            19
        );
        RegisterHazard(flash);

        if (playerHealth != null && !playerHealth.IsDead && playerTransform != null)
        {
            bool insideDome = Mathf.Abs(playerTransform.position.x - domeX) <= shieldDomeRadius &&
                              playerTransform.position.y >= arenaFloorY - 0.5f &&
                              playerTransform.position.y <= arenaFloorY + shieldDomeHeight;

            if (insideDome)
            {
                PlaySfx(shieldSaveTone);
                ShowAlertBanner("🛡 ĐỨNG TRONG VÒM KHIÊN — ĐÃ CHẶN 100% SÁT THƯƠNG!", 2.0f);
            }
            else
            {
                playerHealth.TakeDamage(playerHealth.MaxHealth, bypassInvulnerability: true, playHitStun: true);
            }
        }

        float flashFade = 0.45f;
        float ft = 0f;
        SpriteRenderer flashSr = flash.GetComponent<SpriteRenderer>();
        while (ft < flashFade)
        {
            ft += Time.deltaTime;
            if (flashSr != null)
                flashSr.color = new Color(1f, 0.72f, 0.35f, Mathf.Lerp(0.85f, 0f, ft / flashFade));
            yield return null;
        }

        DestroyHazard(flash);
        yield return new WaitForSeconds(0.45f);
        DestroyHazard(domeRoot);

        isCastingPhase3Nuke = false;
        nextPhase3NukeTime = Time.time + phase3NukeCooldown;
    }

    private GameObject SpawnProtectiveShieldDome(float domeX)
    {
        GameObject domeRoot = new GameObject("ZakumProtectiveShieldDome");
        domeRoot.transform.position = new Vector3(domeX, arenaFloorY, 0f);

        // Floor safe circle indicator
        GameObject floorMark = CreateWorldQuad(
            "DomeFloorSafeZone",
            new Vector3(domeX, arenaFloorY + 0.08f, 0f),
            new Vector2(shieldDomeRadius * 2f, 0.16f),
            new Color(0.25f, 0.95f, 1f, 0.9f),
            16
        );
        floorMark.transform.SetParent(domeRoot.transform, true);

        // Dome translucent shell (built from procedural smooth circle sprite)
        GameObject shell = new GameObject("DomeShell");
        shell.transform.SetParent(domeRoot.transform, false);
        shell.transform.localPosition = new Vector3(0f, shieldDomeRadius * 0.45f, 0f);
        SpriteRenderer shellSr = shell.AddComponent<SpriteRenderer>();
        shellSr.sprite = CreateCircleDomeSprite(128);
        shellSr.color = new Color(0.22f, 0.85f, 1f, 0.42f);
        shellSr.sortingLayerID = sortingLayerId;
        shellSr.sortingOrder = 16;
        shell.transform.localScale = new Vector3(shieldDomeRadius * 2.15f, shieldDomeRadius * 1.95f, 1f);

        // Left & right pillar markers for instant visual clarity
        GameObject leftPillar = CreateWorldQuad("DomeLeftEdge", new Vector3(domeX - shieldDomeRadius, arenaFloorY + 1.1f, 0f), new Vector2(0.1f, 2.2f), new Color(0.45f, 1f, 1f, 0.82f), 17);
        GameObject rightPillar = CreateWorldQuad("DomeRightEdge", new Vector3(domeX + shieldDomeRadius, arenaFloorY + 1.1f, 0f), new Vector2(0.1f, 2.2f), new Color(0.45f, 1f, 1f, 0.82f), 17);
        leftPillar.transform.SetParent(domeRoot.transform, true);
        rightPillar.transform.SetParent(domeRoot.transform, true);

        return domeRoot;
    }

    private static Sprite cachedDomeSprite;
    private static Sprite CreateCircleDomeSprite(int size)
    {
        if (cachedDomeSprite != null)
            return cachedDomeSprite;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] cols = new Color[size * size];
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist > 1f || dy < -0.32f)
                {
                    cols[y * size + x] = Color.clear;
                }
                else
                {
                    float rim = Mathf.SmoothStep(0.32f, 1f, dist);
                    float alpha = Mathf.Lerp(0.28f, 0.92f, rim * rim);
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
        }

        tex.SetPixels(cols);
        tex.Apply();
        cachedDomeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedDomeSprite;
    }

    // ==================== HELPERS ====================

    private void SetPlatformsVisible(bool visible)
    {
        if (temporaryPlatforms == null)
            return;

        for (int i = 0; i < temporaryPlatforms.Length; i++)
        {
            if (temporaryPlatforms[i] != null)
                temporaryPlatforms[i].SetActive(visible);
        }
    }

    private bool DealDamageInBox(Vector2 center, Vector2 size, int damage, bool allowRollIframe)
    {
        Collider2D[] hits = playerLayer.value != 0
            ? Physics2D.OverlapBoxAll(center, size, 0f, playerLayer)
            : Physics2D.OverlapBoxAll(center, size, 0f);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;

            PlayerHealth hp = hits[i].GetComponentInParent<PlayerHealth>();
            if (hp != null && !hp.IsDead)
            {
                if (allowRollIframe && hp.IsInvulnerable)
                    continue;

                hp.TakeDamage(damage, bypassInvulnerability: !allowRollIframe, playHitStun: true);
                return true;
            }
        }

        return false;
    }

    private GameObject CreateWorldQuad(string objName, Vector3 pos, Vector2 worldSize, Color color, int sortOrder)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.position = pos;
        obj.transform.localScale = new Vector3(worldSize.x, worldSize.y, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = PuzzleUIFactory.GetWhiteSprite();
        sr.color = color;
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = sortOrder;
        return obj;
    }

    private void RegisterHazard(GameObject obj)
    {
        if (obj != null)
            activeHazardObjects.Add(obj);
    }

    private void DestroyHazard(GameObject obj)
    {
        if (obj == null)
            return;
        activeHazardObjects.Remove(obj);
        Destroy(obj);
    }

    private void RegisterGroundFireHazard(GameObject obj)
    {
        if (obj != null)
            groundFireHazardObjects.Add(obj);
    }

    private void DestroyGroundFireHazard(GameObject obj)
    {
        if (obj == null)
            return;
        groundFireHazardObjects.Remove(obj);
        Destroy(obj);
    }

    private void CleanupGroundFireHazards()
    {
        for (int i = groundFireHazardObjects.Count - 1; i >= 0; i--)
        {
            if (groundFireHazardObjects[i] != null)
                Destroy(groundFireHazardObjects[i]);
        }
        groundFireHazardObjects.Clear();
    }

    private void CleanupAllHazards()
    {
        CleanupGroundFireHazards();
        for (int i = activeHazardObjects.Count - 1; i >= 0; i--)
        {
            if (activeHazardObjects[i] != null)
                Destroy(activeHazardObjects[i]);
        }
        activeHazardObjects.Clear();
    }

    private void StopAllEventCoroutines()
    {
        AbortGroundFireIfRunning();
        if (phase3NukeRoutine != null)
        {
            StopCoroutine(phase3NukeRoutine);
            phase3NukeRoutine = null;
        }
    }

    private void ShowAlertBanner(string msg, float duration)
    {
        if (alertBannerText == null)
            return;

        alertBannerText.text = msg;
        alertBannerText.transform.parent.gameObject.SetActive(true);
        alertClearTime = Time.time + Mathf.Max(0.8f, duration);
    }

    private void PlaySfx(AudioClip clip)
    {
        if (sfxSource != null && clip != null)
            sfxSource.PlayOneShot(clip);
    }
}
