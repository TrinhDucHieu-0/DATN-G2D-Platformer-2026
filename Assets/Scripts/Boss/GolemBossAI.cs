using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mini-boss Golem AI utilizing all animations from Character_sheet.png:
/// Idle, Move (Glow), MeleeSmash, RangedShoot (GolemArmProjectile), ShieldBlock, LaserCast (GolemLaserBeam), Hurt, and Die.
/// Also renders a runtime Boss HP Bar HUD and notifies GolemArenaManager on defeat.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyHealth))]
public class GolemBossAI : MonoBehaviour, IEnemyAIController, IBossController
{
    public enum BossState
    {
        Idle,
        Move,
        MeleeSmash,
        RangedShoot,
        LaserCast,
        PostLaserExhaust,
        ShieldBlock,
        Hurt,
        Die
    }

    [Header("Sprite Orientation")]
    [Tooltip("Golem Character_sheet faces right by default.")]
    [SerializeField] private bool spriteFacesRight = true;

    [Header("Detection & Movement")]
    [SerializeField] private Transform player;
    [SerializeField] private float aggroRange = 20f;
    [SerializeField] private float moveSpeed = 2.6f;
    [SerializeField] private float enrageSpeedMultiplier = 1.3f;
    [SerializeField] private float meleeRange = 4.2f;
    [SerializeField] private float rangedPreferredDistance = 8.5f;

    [Header("Melee Smash")]
    [SerializeField] private Transform meleeAttackPoint;
    [SerializeField] private float meleeRadius = 2.15f;
    [SerializeField] private int meleeDamage = 20;
    [SerializeField] private float meleeDuration = 1.12f;
    [SerializeField] private float meleeHitMoment = 0.65f;
    [SerializeField] private float meleeCooldown = 2.0f;
    [SerializeField] private LayerMask playerLayer;

    [Header("Ranged Arm Projectile")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform projectileFirePoint;
    [SerializeField] private int projectileDamage = 15;
    [SerializeField] private float projectileSpeed = 8.2f;
    [SerializeField] private float rangedDuration = 1.32f;
    [SerializeField] private float rangedFireMoment = 0.88f;
    [SerializeField] private float rangedCooldown = 6.0f;

    [Header("Laser Beam")]
    [SerializeField] private GameObject laserPrefab;
    [SerializeField] private Transform laserFirePoint;
    [SerializeField] private int laserDamage = 22;
    [SerializeField] private float laserLength = 18f;
    [SerializeField] private float laserCastDuration = 6.05f;
    [SerializeField] private float laserSpawnMoment = 0.55f;
    [SerializeField] private float laserCooldown = 12.0f;

    [Header("Shield / Block")]
    [SerializeField] private float shieldDuration = 2.60f;
    [SerializeField] private float postLaserShieldDelay = 3.0f;
    [SerializeField] private float shieldCooldown = 12.0f;
    [SerializeField] private int maxBlockedHitsBeforeCounter = 3;
    [SerializeField] private Color shieldTintColor = new Color(0.55f, 0.88f, 1f, 1f);
    [SerializeField] private AudioClip shieldBlockSfx;

    [Header("Cooldowns & Behavior")]
    [SerializeField] private float decisionCooldown = 0.35f;
    [SerializeField] private float enrageThreshold = 0.5f;

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Boss HUD")]
    [SerializeField] private bool showBossHealthBar = true;
    [SerializeField] private string bossDisplayName = "STONE GOLEM";

    private Rigidbody2D rb;
    private EnemyHealth enemyHealth;
    private AudioSource audioSource;

    private BossState currentState = BossState.Idle;
    private int facingDirection = 1;
    private float stateTimer;
    private float nextDecisionTime;
    private float nextMeleeTime;
    private float nextRangedTime;
    private float nextLaserTime;
    private float nextShieldTime;
    private bool actionTriggeredInState;
    private bool isEnraged;
    private int blockedHitsCount;
    private Color baseSpriteColor = Color.white;
    private Coroutine shieldFlashCoroutine;
    private GameObject activeLaserObj;

    // Runtime Boss HUD
    private Canvas bossHudCanvas;
    private Image hpFillImage;
    private Text hpLabelText;
    private Text shieldBadgeText;

    public event System.Action OnBossDefeated;
    public BossState CurrentState => currentState;
    public bool IsDead => currentState == BossState.Die;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        enemyHealth = GetComponent<EnemyHealth>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
            baseSpriteColor = spriteRenderer.color;

        if (playerLayer.value == 0)
            playerLayer = LayerMask.GetMask("Player");

        rb.freezeRotation = true;

        if (enemyHealth != null)
        {
            enemyHealth.SetDestroyOnDie(false);
            enemyHealth.OnHealthChanged += HandleHealthChanged;
            enemyHealth.OnAttackBlocked += HandleAttackBlocked;
            enemyHealth.OnDied += HandleEnemyDied;
        }
    }

    private void Start()
    {
        ResolvePlayer();
        if (showBossHealthBar)
            BuildBossHud();
        UpdateBossHud();
        nextMeleeTime = Time.time;
        nextRangedTime = Time.time + 1.5f;
        nextLaserTime = Time.time + 4.5f;
        EnterState(BossState.Idle);
    }

    private void OnDestroy()
    {
        if (enemyHealth != null)
        {
            enemyHealth.OnHealthChanged -= HandleHealthChanged;
            enemyHealth.OnAttackBlocked -= HandleAttackBlocked;
            enemyHealth.OnDied -= HandleEnemyDied;
        }

        if (bossHudCanvas != null)
            Destroy(bossHudCanvas.gameObject);
    }

    private void FixedUpdate()
    {
        if (currentState == BossState.Die)
            return;

        if (currentState != BossState.Move)
            StopHorizontalMove();
    }

    private void Update()
    {
        if (currentState == BossState.Die)
            return;

        ResolvePlayer();

        if (currentState == BossState.Hurt)
            return;

        stateTimer += Time.deltaTime;

        switch (currentState)
        {
            case BossState.Idle:
                UpdateIdle();
                break;
            case BossState.Move:
                UpdateMove();
                break;
            case BossState.MeleeSmash:
                UpdateMeleeSmash();
                break;
            case BossState.RangedShoot:
                UpdateRangedShoot();
                break;
            case BossState.LaserCast:
                UpdateLaserCast();
                break;
            case BossState.PostLaserExhaust:
                UpdatePostLaserExhaust();
                break;
            case BossState.ShieldBlock:
                UpdateShieldBlock();
                break;
        }
    }

    private void ResolvePlayer()
    {
        if (player != null)
            return;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            return;
        }

        PlayerKnightController controller = FindFirstObjectByType<PlayerKnightController>();
        if (controller != null)
            player = controller.transform;
    }

    private void EnterState(BossState newState)
    {
        if (currentState == BossState.ShieldBlock && newState != BossState.ShieldBlock)
            ExitShieldVisualsAndLock();
        if (currentState == BossState.PostLaserExhaust && newState != BossState.PostLaserExhaust && shieldBadgeText != null)
            shieldBadgeText.gameObject.SetActive(false);

        currentState = newState;
        stateTimer = 0f;
        actionTriggeredInState = false;

        SetAnimatorBool("IsMoving", newState == BossState.Move);
        SetAnimatorBool("IsShielding", newState == BossState.ShieldBlock);

        if (enemyHealth != null)
        {
            bool isShielding = newState == BossState.ShieldBlock;
            bool heavyHyperArmor = isShielding ||
                                   newState == BossState.LaserCast ||
                                   newState == BossState.MeleeSmash ||
                                   newState == BossState.PostLaserExhaust;
            enemyHealth.SetInvulnerable(isShielding);
            enemyHealth.SetAllowHitStun(!heavyHyperArmor);
            enemyHealth.SetDamageMultiplier(newState == BossState.LaserCast ? 0.75f : 1f);
        }

        switch (newState)
        {
            case BossState.Idle:
                StopHorizontalMove();
                break;

            case BossState.Move:
                FacePlayer();
                break;

            case BossState.MeleeSmash:
                StopHorizontalMove();
                FacePlayer();
                TriggerAnimator("MeleeAttack");
                break;

            case BossState.RangedShoot:
                StopHorizontalMove();
                FacePlayer();
                TriggerAnimator("RangedAttack");
                break;

            case BossState.LaserCast:
                StopHorizontalMove();
                FacePlayer();
                TriggerAnimator("LaserTrigger");
                break;

            case BossState.PostLaserExhaust:
                StopHorizontalMove();
                if (shieldBadgeText != null)
                {
                    shieldBadgeText.text = $"[OVERHEATED {postLaserShieldDelay:0.0}s - ATTACK!]";
                    shieldBadgeText.gameObject.SetActive(true);
                }
                break;

            case BossState.ShieldBlock:
                StopHorizontalMove();
                FacePlayer();
                blockedHitsCount = 0;
                if (rb != null)
                    rb.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;
                if (spriteRenderer != null)
                    spriteRenderer.color = shieldTintColor;
                TriggerAnimator("ShieldTrigger");
                nextShieldTime = Time.time + shieldCooldown;
                if (shieldBadgeText != null)
                {
                    shieldBadgeText.text = $"[SHIELDED - IMMUNE 0/{maxBlockedHitsBeforeCounter}]";
                    shieldBadgeText.gameObject.SetActive(true);
                }
                break;

            case BossState.Hurt:
                StopHorizontalMove();
                if (shieldBadgeText != null)
                    shieldBadgeText.gameObject.SetActive(false);
                break;

            case BossState.Die:
                StopHorizontalMove();
                if (activeLaserObj != null)
                {
                    Destroy(activeLaserObj);
                    activeLaserObj = null;
                }
                rb.simulated = false;
                Collider2D col = GetComponent<Collider2D>();
                if (col != null)
                    col.enabled = false;
                if (shieldBadgeText != null)
                    shieldBadgeText.gameObject.SetActive(false);
                break;
        }
    }

    private void UpdateIdle()
    {
        StopHorizontalMove();
        if (player == null)
            return;

        float dist = Vector2.Distance(transform.position, player.position);
        if (dist > aggroRange)
            return;

        FacePlayer();

        if (Time.time >= nextDecisionTime)
        {
            ChooseNextAction(dist);
        }
    }

    private void UpdateMove()
    {
        if (player == null)
        {
            EnterState(BossState.Idle);
            return;
        }

        float dx = player.position.x - transform.position.x;
        float absDx = Mathf.Abs(dx);
        FaceDirection(dx);

        float speed = moveSpeed * (isEnraged ? enrageSpeedMultiplier : 1f);
        if (absDx > meleeRange * 0.8f)
            rb.linearVelocity = new Vector2(Mathf.Sign(dx) * speed, rb.linearVelocity.y);
        else
            StopHorizontalMove();

        if (Time.time >= nextLaserTime)
        {
            EnterState(BossState.LaserCast);
            return;
        }

        if (absDx <= meleeRange && Time.time >= nextMeleeTime)
        {
            EnterState(BossState.MeleeSmash);
            return;
        }

        if (Time.time >= nextRangedTime && absDx > meleeRange * 0.75f)
        {
            EnterState(BossState.RangedShoot);
            return;
        }

        if (stateTimer >= 0.9f && Time.time >= nextDecisionTime)
        {
            ChooseNextAction(absDx);
        }
    }

    private void ChooseNextAction(float distanceToPlayer)
    {
        // Priority 1: 12s Laser signature attack
        if (Time.time >= nextLaserTime)
        {
            EnterState(BossState.LaserCast);
            return;
        }

        // Priority 2: 2s Melee Smash when player is close
        if (distanceToPlayer <= meleeRange && Time.time >= nextMeleeTime)
        {
            EnterState(BossState.MeleeSmash);
            return;
        }

        // Priority 3: 6s Ranged Arm Projectile
        if (Time.time >= nextRangedTime)
        {
            EnterState(BossState.RangedShoot);
            return;
        }

        // Fallback: close distance toward rangedPreferredDistance / meleeRange while waiting on cooldowns
        if (distanceToPlayer > rangedPreferredDistance || distanceToPlayer > meleeRange * 0.85f)
        {
            EnterState(BossState.Move);
        }
        else if (Time.time >= nextShieldTime && isEnraged && Random.value < 0.2f)
        {
            EnterState(BossState.ShieldBlock);
        }
    }

    private void UpdateMeleeSmash()
    {
        StopHorizontalMove();

        if (!actionTriggeredInState && stateTimer >= meleeHitMoment)
        {
            PerformMeleeHit();
        }

        if (stateTimer >= meleeDuration)
        {
            nextMeleeTime = Time.time + meleeCooldown;
            FinishAction();
        }
    }

    private void UpdateRangedShoot()
    {
        StopHorizontalMove();

        if (!actionTriggeredInState && stateTimer >= rangedFireMoment)
        {
            SpawnArmProjectile();
        }

        if (stateTimer >= rangedDuration)
        {
            nextRangedTime = Time.time + rangedCooldown;
            FinishAction();
        }
    }

    private void UpdateLaserCast()
    {
        StopHorizontalMove();

        if (!actionTriggeredInState && stateTimer >= laserSpawnMoment)
        {
            SpawnLaserBeam();
        }

        if (stateTimer >= laserCastDuration)
        {
            nextLaserTime = Time.time + laserCooldown;
            EnterState(BossState.PostLaserExhaust);
        }
    }

    private void UpdatePostLaserExhaust()
    {
        StopHorizontalMove();

        if (shieldBadgeText != null)
        {
            float remaining = Mathf.Max(0f, postLaserShieldDelay - stateTimer);
            shieldBadgeText.text = $"[OVERHEATED {remaining:0.0}s - ATTACK!]";
        }

        // Wait strictly 3s with zero attacks/movement, then ALWAYS enter ShieldBlock to restart the cycle
        if (stateTimer >= postLaserShieldDelay)
        {
            EnterState(BossState.ShieldBlock);
        }
    }

    private void UpdateShieldBlock()
    {
        StopHorizontalMove();

        // Exit Shield Block when duration expires OR after blocking maxBlockedHitsBeforeCounter hits.
        bool durationExpired = stateTimer >= shieldDuration;
        bool blockedEnoughHits = maxBlockedHitsBeforeCounter > 0 && blockedHitsCount >= maxBlockedHitsBeforeCounter;

        if (durationExpired || blockedEnoughHits)
        {
            ExitShieldVisualsAndLock();

            // Restart fresh combat skill loop after defense phase
            nextMeleeTime = Time.time + 0.5f;
            nextRangedTime = Time.time + 1.2f;
            nextLaserTime = Time.time + laserCooldown;

            if (blockedEnoughHits && player != null && Vector2.Distance(transform.position, player.position) <= meleeRange)
                EnterState(BossState.MeleeSmash);
            else
                FinishAction();
        }
    }

    private void ExitShieldVisualsAndLock()
    {
        if (shieldFlashCoroutine != null)
        {
            StopCoroutine(shieldFlashCoroutine);
            shieldFlashCoroutine = null;
        }

        if (rb != null)
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        if (spriteRenderer != null)
            spriteRenderer.color = baseSpriteColor;

        if (enemyHealth != null)
            enemyHealth.SetInvulnerable(false);

        if (animator != null && animator.runtimeAnimatorController != null)
            animator.ResetTrigger("ShieldTrigger");

        if (shieldBadgeText != null)
            shieldBadgeText.gameObject.SetActive(false);
    }

    private void HandleAttackBlocked()
    {
        if (currentState != BossState.ShieldBlock)
            return;

        blockedHitsCount++;

        if (shieldBadgeText != null)
        {
            shieldBadgeText.text = $"[SHIELD BLOCKED {blockedHitsCount}/{maxBlockedHitsBeforeCounter}]";
            shieldBadgeText.gameObject.SetActive(true);
        }

        if (audioSource != null)
        {
            if (shieldBlockSfx == null)
                shieldBlockSfx = PuzzleAudioSynth.CreateTone(880f, 0.14f, 0.28f, true);

            if (shieldBlockSfx != null)
                audioSource.PlayOneShot(shieldBlockSfx);
        }

        if (shieldFlashCoroutine != null)
            StopCoroutine(shieldFlashCoroutine);
        shieldFlashCoroutine = StartCoroutine(ShieldBlockFlashRoutine());
    }

    private IEnumerator ShieldBlockFlashRoutine()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.white;
            yield return new WaitForSeconds(0.08f);
            spriteRenderer.color = currentState == BossState.ShieldBlock ? shieldTintColor : baseSpriteColor;
        }
        shieldFlashCoroutine = null;
    }

    // Also exposed for optional Animation Events
    public void PerformMeleeHit()
    {
        if (actionTriggeredInState || currentState != BossState.MeleeSmash)
            return;

        actionTriggeredInState = true;
        Transform point = meleeAttackPoint != null ? meleeAttackPoint : transform;
        Collider2D[] hits = Physics2D.OverlapCircleAll(point.position, meleeRadius, playerLayer);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;

            PlayerHealth health = hits[i].GetComponent<PlayerHealth>() ?? hits[i].GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                health.TakeDamage(meleeDamage);
                return;
            }
        }
    }

    public void SpawnArmProjectile()
    {
        if (actionTriggeredInState || currentState != BossState.RangedShoot)
            return;

        actionTriggeredInState = true;
        Vector3 spawnPos = projectileFirePoint != null
            ? projectileFirePoint.position
            : transform.position + new Vector3(facingDirection * 2.05f, 2.34f, 0f);

        Vector2 dir;
        if (player != null)
        {
            Vector2 aimTarget = new Vector2(player.position.x, player.position.y + 0.15f);
            dir = (aimTarget - (Vector2)spawnPos).normalized;
        }
        else
        {
            dir = new Vector2(facingDirection, 0f);
        }

        GameObject projObj = projectilePrefab != null
            ? Instantiate(projectilePrefab, spawnPos, Quaternion.identity)
            : CreateFallbackProjectile(spawnPos);

        GolemArmProjectile proj = projObj.GetComponent<GolemArmProjectile>() ?? projObj.AddComponent<GolemArmProjectile>();
        proj.Initialize(dir, projectileDamage, projectileSpeed * (isEnraged ? 1.15f : 1f));
    }

    public void SpawnLaserBeam()
    {
        if (actionTriggeredInState || currentState != BossState.LaserCast)
            return;

        actionTriggeredInState = true;
        // Originates directly at Golem's glowing eye (0.15, 2.55): mega beam (3.0u) clears crouched Knight (0.77u) while hitting standing Knight (1.37u).
        Vector3 spawnPos = laserFirePoint != null
            ? laserFirePoint.position
            : transform.position + new Vector3(facingDirection * 0.15f, 2.55f, 0f);

        GameObject laserObj = laserPrefab != null
            ? Instantiate(laserPrefab, spawnPos, Quaternion.identity)
            : CreateFallbackLaser(spawnPos);

        activeLaserObj = laserObj;
        GolemLaserBeam beam = laserObj.GetComponent<GolemLaserBeam>() ?? laserObj.AddComponent<GolemLaserBeam>();
        beam.Initialize(new Vector2(facingDirection, 0f), laserDamage, laserLength);
    }

    private GameObject CreateFallbackProjectile(Vector3 pos)
    {
        GameObject obj = new GameObject("GolemProjectile_Runtime");
        obj.transform.position = pos;
        obj.transform.localScale = new Vector3(7f, 7f, 1f);
        CapsuleCollider2D col = obj.AddComponent<CapsuleCollider2D>();
        col.isTrigger = true;
        col.direction = CapsuleDirection2D.Horizontal;
        col.size = new Vector2(0.29f, 0.11f);
        Rigidbody2D projRb = obj.AddComponent<Rigidbody2D>();
        projRb.gravityScale = 0f;
        obj.AddComponent<GolemArmProjectile>();
        return obj;
    }

    private GameObject CreateFallbackLaser(Vector3 pos)
    {
        GameObject obj = new GameObject("GolemLaser_Runtime");
        obj.transform.position = pos;
        obj.AddComponent<GolemLaserBeam>();
        return obj;
    }

    private void FinishAction()
    {
        float cooldown = decisionCooldown * (isEnraged ? 0.65f : 1f);
        nextDecisionTime = Time.time + cooldown;
        EnterState(BossState.Idle);
    }

    private void HandleHealthChanged(int current, int max)
    {
        if (!isEnraged && max > 0 && (float)current / max <= enrageThreshold)
        {
            isEnraged = true;
        }

        UpdateBossHud();
    }

    private void HandleEnemyDied()
    {
        UpdateBossHud();
        StartCoroutine(HideHudAfterDelay());
        OnBossDefeated?.Invoke();
    }

    private IEnumerator HideHudAfterDelay()
    {
        yield return new WaitForSeconds(1.2f);
        if (bossHudCanvas != null)
            bossHudCanvas.gameObject.SetActive(false);
    }

    public void SetHitState(bool isHit)
    {
        if (currentState == BossState.Die)
            return;

        if (isHit)
        {
            EnterState(BossState.Hurt);
        }
        else if (currentState == BossState.Hurt)
        {
            nextDecisionTime = Time.time + 0.35f;
            EnterState(BossState.Idle);
        }
    }

    public void Die()
    {
        if (currentState == BossState.Die)
            return;

        EnterState(BossState.Die);
    }

    public void RefreshSpawnAnchor()
    {
        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    private void StopHorizontalMove()
    {
        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    private void FacePlayer()
    {
        if (player == null)
            return;

        FaceDirection(player.position.x - transform.position.x);
    }

    private void FaceDirection(float xDir)
    {
        if (Mathf.Abs(xDir) < 0.05f)
            return;

        facingDirection = xDir > 0f ? 1 : -1;

        if (spriteRenderer != null)
            spriteRenderer.flipX = spriteFacesRight ? facingDirection < 0 : facingDirection > 0;

        MirrorLocalPoint(meleeAttackPoint);
        MirrorLocalPoint(projectileFirePoint);
        MirrorLocalPoint(laserFirePoint);
    }

    private void MirrorLocalPoint(Transform point)
    {
        if (point == null || point == transform)
            return;

        Vector3 localPos = point.localPosition;
        localPos.x = Mathf.Abs(localPos.x) * facingDirection;
        point.localPosition = localPos;
    }

    private void SetAnimatorBool(string param, bool value)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetBool(param, value);
    }

    private void TriggerAnimator(string param)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.ResetTrigger(param);
            animator.SetTrigger(param);
        }
    }

    private void BuildBossHud()
    {
        bossHudCanvas = PuzzleUIFactory.CreateOverlayCanvas("BossHealthHUD", 40);
        RectTransform barBg = PuzzleUIFactory.CreatePanel(
            bossHudCanvas.transform,
            "BossBarBg",
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -38f),
            new Vector2(540f, 54f),
            new Color(0.08f, 0.09f, 0.13f, 0.86f)
        );

        PuzzleUIFactory.CreateText(
            barBg,
            "BossTitle",
            bossDisplayName,
            18,
            TextAnchor.MiddleLeft,
            new Color(0.95f, 0.85f, 0.45f, 1f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 14f),
            new Vector2(510f, 22f)
        );

        hpLabelText = PuzzleUIFactory.CreateText(
            barBg,
            "BossHpLabel",
            string.Empty,
            15,
            TextAnchor.MiddleRight,
            Color.white,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 14f),
            new Vector2(510f, 22f)
        );

        RectTransform track = PuzzleUIFactory.CreatePanel(
            barBg,
            "HpTrack",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -11f),
            new Vector2(510f, 14f),
            new Color(0.18f, 0.07f, 0.08f, 1f)
        );

        RectTransform fillRect = PuzzleUIFactory.CreatePanel(
            track,
            "HpFill",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(510f, 14f),
            new Color(0.24f, 0.72f, 0.96f, 1f)
        );
        fillRect.pivot = new Vector2(0f, 0.5f);
        hpFillImage = fillRect.GetComponent<Image>();

        shieldBadgeText = PuzzleUIFactory.CreateText(
            barBg,
            "ShieldBadge",
            "[SHIELDED - IMMUNE]",
            14,
            TextAnchor.MiddleCenter,
            new Color(0.55f, 0.9f, 1f, 1f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -34f),
            new Vector2(340f, 22f)
        );
        shieldBadgeText.gameObject.SetActive(false);
    }

    private void UpdateBossHud()
    {
        if (enemyHealth == null)
            return;

        if (hpFillImage != null)
        {
            float ratio = enemyHealth.MaxHealth > 0
                ? Mathf.Clamp01((float)enemyHealth.CurrentHealth / enemyHealth.MaxHealth)
                : 0f;
            hpFillImage.rectTransform.sizeDelta = new Vector2(510f * ratio, 14f);
            hpFillImage.color = isEnraged
                ? new Color(0.95f, 0.32f, 0.25f, 1f)
                : new Color(0.24f, 0.72f, 0.96f, 1f);
        }

        if (hpLabelText != null)
        {
            hpLabelText.text = $"{enemyHealth.CurrentHealth} / {enemyHealth.MaxHealth}";
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, aggroRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, meleeRange);

        Gizmos.color = Color.red;
        Transform mp = meleeAttackPoint != null ? meleeAttackPoint : transform;
        Gizmos.DrawWireSphere(mp.position, meleeRadius);
    }
}
