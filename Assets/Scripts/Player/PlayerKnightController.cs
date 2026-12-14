
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerKnightController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 12f;

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.15f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Attack")]
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRadius = 0.7f;
    [SerializeField] private int attackDamage = 20;
    [SerializeField] private float singleAttackCooldown = 0.36f;
    [SerializeField] private float comboRecoveryCooldown = 0.30f;
    [SerializeField] private float comboDamageMultiplier = 1.35f;
    [SerializeField] private float airAttackDamageMultiplier = 0.85f;
    [SerializeField] private float attack1AnimSpeed = 0.80f;
    [SerializeField] private float crouchAttackDamageMultiplier = 0.75f;
    [SerializeField] private float crouchAttackCooldown = 0.42f;
    [SerializeField] private float crouchAttackRadiusMultiplier = 0.88f;
    [SerializeField] private float crouchAttackPointYOffset = -0.28f;
    [SerializeField] private LayerMask enemyLayer;

    [Header("Roll")]
    [SerializeField] private float rollSpeed = 8f;
    [SerializeField] private float rollBurstMultiplier = 1.22f;
    [SerializeField] private float rollEndMultiplier = 0.55f;
    [SerializeField] private float rollDuration = 0.38f;
    [SerializeField] private float rollCooldown = 0.65f;
    [SerializeField] private float rollInvulnerableDuration = 0.28f;
    [SerializeField] private int rollEnergyCost = 25;
    [SerializeField] private float meleeHitEnergyGain = 10f;

    [Header("Crouch")]
    [SerializeField] private float crouchMoveSpeed = 2.6f;
    [SerializeField, Range(0.4f, 0.85f)] private float crouchHeightRatio = 0.56f;
    [SerializeField] private float ceilingCheckPadding = 0.04f;

    [Header("Animator")]
    [SerializeField] private Animator animator;

    [Header("UI Portrait")]
    [SerializeField] private Sprite[] idlePortraitFrames;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private CapsuleCollider2D bodyCollider;

    private float moveInput;
    private int facingDirection = 1;

    private bool isGrounded;
    private bool isCrouching;
    private bool isAttacking;
    private bool isRolling;
    private bool isHit;
    private bool isDead;
    private bool isControlLocked;
    private bool isCharging;
    private bool suppressNextMeleeHit;
    private bool hasCrouchAnimParam;

    private Vector2 standingColliderSize;
    private Vector2 standingColliderOffset;
    private Vector2 crouchColliderSize;
    private Vector2 crouchColliderOffset;

    private Transform visualTransform;
    private Vector3 standingVisualLocalPos;
    private float visualBaseScaleY = 1f;
    private float standingSpriteBottomLocal = -0.71f;

    private Vector2 lastSafeGroundedPosition;
    private bool hasSafeGroundedPosition;

    private bool comboRequested;
    private bool attackHitDone;
    private bool isAttack2Active;
    private bool isCrouchAttacking;
    private float attackTimer;
    private float attackBufferTimer;
    private float nextAttackAllowedTime;
    private float standingAttackPointY;
    private float hitTimer;
    private float rollTimer;
    private float nextRollAllowedTime;
    private float rollInvulnerableUntil;

    private const float MaxAttack1Duration = 0.26f;
    private const float MaxAttack2Duration = 0.42f;
    private const float MaxCrouchAttackDuration = 0.34f;
    private const float AttackBufferDuration = 0.16f;
    private const float MaxHitStateDuration = 0.15f;

    private PlayerChargedRangedSkill chargedSkill;
    private PlayerHealth playerHealth;
    private PlayerEnergy playerEnergy;

    private bool baseStatsCached;
    private int baseAttackDamage;
    private float baseMoveSpeed;
    private float baseJumpForce;
    private float baseRollCooldown;
    private float baseRollInvulnerableDuration;
    private int baseRollEnergyCost;
    private float skillComboBonusMultiplier;
    private float skillLowHpDamageBonus;
    private float externalSlowMultiplier = 1f;
    private float externalSlowUntilTime;

    public int FacingDirection => facingDirection;
    public float MoveSlowMultiplier => Time.time < externalSlowUntilTime ? externalSlowMultiplier : 1f;
    public bool IsGrounded => isGrounded;
    public bool IsCrouching => isCrouching;
    public bool IsAttacking => isAttacking;
    public bool IsRolling => isRolling;
    public bool IsDead => isDead;
    public bool IsControlLocked => isControlLocked;
    public bool IsBusy => isAttacking || isRolling || isHit;
    public int BaseAttackDamage => attackDamage;
    public float MoveSpeed => moveSpeed;
    public float EffectiveMoveSpeed => moveSpeed * MoveSlowMultiplier;
    public float JumpForce => jumpForce;
    public float ComboDamageMultiplier => comboDamageMultiplier + skillComboBonusMultiplier;
    public float LowHpDamageBonus => skillLowHpDamageBonus;
    public float RollCooldownTotal => rollCooldown;
    public float RollInvulnerableDuration => rollInvulnerableDuration;
    public float RollCooldownRemaining => Mathf.Max(0f, nextRollAllowedTime - Time.time);
    public int RollEnergyCost => rollEnergyCost;
    public Transform AttackPoint => attackPoint;
    public Animator PlayerAnimator => animator;
    public Sprite[] IdlePortraitFrames => idlePortraitFrames;
    public Vector2 LastSafeGroundedPosition => lastSafeGroundedPosition;
    public bool HasSafeGroundedPosition => hasSafeGroundedPosition;

    public void ApplySkillTreeBonuses(
        int bonusMeleeDamage,
        float comboBonusMultiplier,
        float speedMultiplier,
        float jumpMultiplier,
        float rollCooldownMultiplier,
        float bonusRollInvulnDuration,
        float lowHpDamageBonus,
        int reducedRollEnergyCost = 0)
    {
        if (!baseStatsCached)
        {
            baseAttackDamage = attackDamage;
            baseMoveSpeed = moveSpeed;
            baseJumpForce = jumpForce;
            baseRollCooldown = rollCooldown;
            baseRollInvulnerableDuration = rollInvulnerableDuration;
            baseRollEnergyCost = rollEnergyCost;
            baseStatsCached = true;
        }

        attackDamage = Mathf.Max(1, baseAttackDamage + Mathf.Max(0, bonusMeleeDamage));
        moveSpeed = baseMoveSpeed * Mathf.Max(0.5f, speedMultiplier);
        jumpForce = baseJumpForce * Mathf.Max(0.5f, jumpMultiplier);
        rollCooldown = Mathf.Max(0.15f, baseRollCooldown * Mathf.Max(0.25f, rollCooldownMultiplier));
        rollInvulnerableDuration = Mathf.Max(0.05f, baseRollInvulnerableDuration + Mathf.Max(0f, bonusRollInvulnDuration));
        rollEnergyCost = Mathf.Max(5, baseRollEnergyCost - Mathf.Max(0, reducedRollEnergyCost));
        skillComboBonusMultiplier = Mathf.Max(0f, comboBonusMultiplier);
        skillLowHpDamageBonus = Mathf.Max(0f, lowHpDamageBonus);
    }

    public void TeleportToSafePosition(Vector2 targetPosition)
    {
        SetCrouchState(false);
        transform.position = targetPosition;
        if (rb != null)
        {
            rb.position = targetPosition;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
        Physics2D.SyncTransforms();
    }

    public void SetControlLocked(bool locked)
    {
        isControlLocked = locked;
        if (locked)
        {
            moveInput = 0f;
            if (rb != null)
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (animator != null && animator.runtimeAnimatorController != null)
                animator.SetFloat("Speed", 0f);
        }
    }

    public void SetChargingState(bool charging)
    {
        isCharging = charging;
        if (charging)
        {
            moveInput = 0f;
            if (rb != null)
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (animator != null && animator.runtimeAnimatorController != null)
                animator.SetFloat("Speed", 0f);
        }
    }

    public void TriggerMeleeAttackFromSkill()
    {
        suppressNextMeleeHit = false;
        RequestAttackInput();
    }

    public void PlayRangedReleaseSwing()
    {
        if (isDead || animator == null)
            return;

        isAttacking = true;
        isAttack2Active = false;
        attackTimer = 0f;
        attackBufferTimer = 0f;
        comboRequested = false;
        attackHitDone = true;
        suppressNextMeleeHit = true;

        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        animator.speed = 1f;
        animator.ResetTrigger("Attack");
        animator.ResetTrigger("Attack2");
        animator.Play("Attack", 0, 0.25f);
    }

    public void AddBonusDamage(int bonus)
    {
        if (bonus > 0)
            attackDamage += bonus;
    }

    public void ApplyTemporaryMoveSlow(float slowFraction, float duration)
    {
        float targetMultiplier = Mathf.Clamp(1f - Mathf.Clamp01(slowFraction), 0.25f, 1f);
        if (Time.time >= externalSlowUntilTime || targetMultiplier < externalSlowMultiplier)
            externalSlowMultiplier = targetMultiplier;

        externalSlowUntilTime = Mathf.Max(externalSlowUntilTime, Time.time + Mathf.Max(0.1f, duration));
    }

    private void Awake()
    {
        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer >= 0)
            gameObject.layer = playerLayer;

        rb = GetComponent<Rigidbody2D>();

        // Nếu chưa kéo Animator vào Inspector,
        // tự tìm Animator ở object con.
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        // Prevent duplicate Animator on Player root from conflicting with child visual Animator
        if (animator != null && animator.gameObject != gameObject)
        {
            Animator rootAnim = GetComponent<Animator>();
            if (rootAnim != null && rootAnim.enabled)
                rootAnim.enabled = false;
        }

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        bodyCollider = GetComponent<CapsuleCollider2D>();
        chargedSkill = GetComponent<PlayerChargedRangedSkill>();
        playerHealth = GetComponent<PlayerHealth>();
        playerEnergy = GetComponent<PlayerEnergy>() ?? gameObject.AddComponent<PlayerEnergy>();

        if (enemyLayer.value == 0)
            enemyLayer = LayerMask.GetMask("Enemy");

        if (spriteRenderer != null)
        {
            visualTransform = spriteRenderer.transform;
            standingVisualLocalPos = visualTransform.localPosition;
            visualBaseScaleY = Mathf.Abs(visualTransform.localScale.y) > 0.001f ? Mathf.Abs(visualTransform.localScale.y) : 1f;
            if (spriteRenderer.sprite != null)
                standingSpriteBottomLocal = standingVisualLocalPos.y + spriteRenderer.sprite.bounds.min.y * visualBaseScaleY;
        }

        if (bodyCollider != null)
        {
            standingColliderSize = bodyCollider.size;
            standingColliderOffset = bodyCollider.offset;

            if (spriteRenderer == null || spriteRenderer.sprite == null)
                standingSpriteBottomLocal = standingColliderOffset.y - standingColliderSize.y * 0.5f;

            float targetHeight = Mathf.Max(standingColliderSize.x, standingColliderSize.y * crouchHeightRatio);
            float bottomY = standingColliderOffset.y - standingColliderSize.y * 0.5f;
            crouchColliderSize = new Vector2(standingColliderSize.x, targetHeight);
            crouchColliderOffset = new Vector2(standingColliderOffset.x, bottomY + targetHeight * 0.5f);
        }

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.name == "IsCrouching" && param.type == AnimatorControllerParameterType.Bool)
                {
                    hasCrouchAnimParam = true;
                    break;
                }
            }
        }

        if (animator == null)
        {
            Debug.LogError(
                "PlayerKnightController: Không tìm thấy Animator!",
                this
            );
        }
        else if (animator.runtimeAnimatorController == null)
        {
            Debug.LogError(
                "Animator chưa được gán Animator Controller!",
                animator
            );
        }
        else
        {
            Debug.Log(
                "Animator đang dùng: " + animator.gameObject.name +
                " | Controller: " +
                animator.runtimeAnimatorController.name
            );
        }

        if (groundCheck == null)
            Debug.LogWarning("Chưa gán GroundCheck!", this);

        if (attackPoint == null)
            Debug.LogWarning("Chưa gán AttackPoint!", this);
        else
            standingAttackPointY = attackPoint.localPosition.y;
    }

    private void Update()
    {
        if (isDead || Time.timeScale <= 0f)
            return;

        CheckGround();

        if (isControlLocked || isCharging)
        {
            moveInput = 0f;
            if (!HasOverheadObstacle())
                SetCrouchState(false);
            UpdateAnimator();
            return;
        }

        // Input Manager cũ.
        moveInput = Input.GetAxisRaw("Horizontal");

        UpdateCrouch();
        UpdateFacingDirection();

        if (isAttacking)
        {
            attackTimer += Time.deltaTime;
            if (!attackHitDone && !suppressNextMeleeHit)
            {
                float fallbackHitTime = isCrouchAttacking ? 0.085f : (isAttack2Active ? 0.15f : 0.085f);
                if (attackTimer >= fallbackHitTime)
                    AttackHit();
            }

            float maxDur = isCrouchAttacking ? MaxCrouchAttackDuration : (isAttack2Active ? MaxAttack2Duration : MaxAttack1Duration);
            if (attackTimer >= maxDur)
            {
                if (!isCrouchAttacking && !isAttack2Active && comboRequested)
                {
                    AttackAnimationEnd();
                }
                else
                {
                    if (isAttack2Active)
                        nextAttackAllowedTime = Mathf.Max(nextAttackAllowedTime, Time.time + comboRecoveryCooldown);
                    if (animator != null && !isCharging)
                        animator.speed = 1f;
                    isAttacking = false;
                    isAttack2Active = false;
                    isCrouchAttacking = false;
                    comboRequested = false;
                    suppressNextMeleeHit = false;
                    attackTimer = 0f;
                    SyncAttackPointHeight(false);
                }
            }
        }

        if (isHit)
        {
            hitTimer += Time.deltaTime;
            if (hitTimer >= MaxHitStateDuration)
            {
                isHit = false;
                hitTimer = 0f;
            }
        }

        if (isRolling)
        {
            rollTimer += Time.deltaTime;
            if (rollTimer >= rollDuration + 0.08f)
                FinishRoll();
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            TryJump();
        }

        if (Input.GetKeyDown(KeyCode.J))
        {
            RequestAttackInput();
        }

        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            TryRoll();
        }

        if (attackBufferTimer > 0f)
        {
            attackBufferTimer -= Time.deltaTime;
            bool canBufferedCrouchAttack = isGrounded && (isCrouching || WantsCrouchInput());
            if (!isAttacking && !isRolling && !isHit && Time.time >= nextAttackAllowedTime &&
                (canBufferedCrouchAttack || !isCrouching || !HasOverheadObstacle()))
            {
                StartMeleeAttack();
            }
        }

        UpdateAnimator();
    }

    private bool WantsCrouchInput()
    {
        return Input.GetKey(KeyCode.S) ||
               Input.GetKey(KeyCode.DownArrow) ||
               Input.GetKey(KeyCode.LeftControl);
    }

    private void UpdateCrouch()
    {
        bool wantsCrouch = WantsCrouchInput();

        if (isRolling || isCrouchAttacking)
            return;

        if (!isGrounded || isAttacking || isHit)
        {
            if (!isCrouching || !HasOverheadObstacle())
                SetCrouchState(false);
            return;
        }

        if (wantsCrouch)
        {
            SetCrouchState(true);
        }
        else if (isCrouching && !HasOverheadObstacle())
        {
            SetCrouchState(false);
        }
    }

    private void SetCrouchState(bool crouch)
    {
        if (isCrouching == crouch)
            return;

        isCrouching = crouch;
        ApplyBodyColliderSize(crouch);
    }

    private bool HasOverheadObstacle()
    {
        if (bodyCollider == null || standingColliderSize == Vector2.zero)
            return false;

        float crouchTop = crouchColliderOffset.y + crouchColliderSize.y * 0.5f;
        float standTop = standingColliderOffset.y + standingColliderSize.y * 0.5f;
        float extraHeight = standTop - crouchTop;
        if (extraHeight <= 0.02f)
            return false;

        Vector2 checkCenter = (Vector2)transform.position +
                              new Vector2(standingColliderOffset.x, crouchTop + extraHeight * 0.5f);
        Vector2 checkSize = new Vector2(
            standingColliderSize.x * 0.85f,
            Mathf.Max(0.08f, extraHeight - ceilingCheckPadding)
        );

        LayerMask mask = groundLayer.value != 0
            ? groundLayer
            : LayerMask.GetMask("Grounded", "Default");

        Collider2D[] hits = Physics2D.OverlapBoxAll(checkCenter, checkSize, 0f, mask);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] != null && !hits[i].isTrigger && hits[i].gameObject != gameObject)
                return true;
        }

        return false;
    }

    private void FixedUpdate()
    {
        if (isDead)
            return;

        if (isHit)
        {
            rb.linearVelocity = new Vector2(
                0f,
                rb.linearVelocity.y
            );
            return;
        }

        if (isRolling)
        {
            float t = Mathf.Clamp01(rollTimer / Mathf.Max(0.05f, rollDuration));
            float speedFactor = Mathf.Lerp(rollBurstMultiplier, rollEndMultiplier, Mathf.SmoothStep(0f, 1f, t));
            rb.linearVelocity = new Vector2(
                facingDirection * rollSpeed * speedFactor,
                rb.linearVelocity.y
            );
            return;
        }

        if (isAttacking || isCharging)
        {
            float attackVx = (!isGrounded && isAttacking && !isCharging)
                ? moveInput * moveSpeed * 0.85f
                : 0f;
            rb.linearVelocity = new Vector2(
                attackVx,
                rb.linearVelocity.y
            );
            return;
        }

        float activeMoveSpeed = (isCrouching ? crouchMoveSpeed : moveSpeed) * MoveSlowMultiplier;
        rb.linearVelocity = new Vector2(
            moveInput * activeMoveSpeed,
            rb.linearVelocity.y
        );
    }

    // =================================
    // MOVEMENT
    // =================================

    private void CheckGround()
    {
        if (groundCheck == null)
        {
            isGrounded = false;
            return;
        }

        Vector2 footBoxSize = new Vector2(0.52f, Mathf.Max(0.14f, groundCheckRadius * 1.1f));
        Collider2D[] groundCols = Physics2D.OverlapBoxAll(
            groundCheck.position,
            footBoxSize,
            0f,
            groundLayer
        );

        Collider2D groundCol = null;
        for (int i = 0; i < groundCols.Length; i++)
        {
            Collider2D c = groundCols[i];
            if (c != null && !activeDropThroughColliders.Contains(c))
            {
                groundCol = c;
                break;
            }
        }

        isGrounded = groundCol != null;

        // Track last safe grounded spot (skip triggers/traps/one-frame edges)
        if (isGrounded && !isDead && !isHit && !groundCol.isTrigger && groundCol.GetComponentInParent<TrapDamage>() == null)
        {
            lastSafeGroundedPosition = transform.position;
            hasSafeGroundedPosition = true;
        }
    }

    private void LateUpdate()
    {
        SyncCrouchVisualAlignment();
    }

    private void SyncCrouchVisualAlignment()
    {
        if (visualTransform == null || spriteRenderer == null || spriteRenderer.sprite == null)
            return;

        if (!isCrouching)
        {
            if (visualTransform.localPosition != standingVisualLocalPos)
                visualTransform.localPosition = standingVisualLocalPos;
            return;
        }

        float currentBottomLocal = spriteRenderer.sprite.bounds.min.y * visualBaseScaleY;
        float deltaY = standingSpriteBottomLocal - currentBottomLocal;
        visualTransform.localPosition = new Vector3(
            standingVisualLocalPos.x,
            standingVisualLocalPos.y + deltaY,
            standingVisualLocalPos.z
        );
    }

    private void UpdateFacingDirection()
    {
        if (moveInput > 0)
            facingDirection = 1;
        else if (moveInput < 0)
            facingDirection = -1;

        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = facingDirection < 0;
        }

        if (attackPoint != null)
        {
            Vector3 localPos = attackPoint.localPosition;

            localPos.x =
                Mathf.Abs(localPos.x) * facingDirection;

            attackPoint.localPosition = localPos;
        }
    }

    private Coroutine dropThroughCoroutine;
    private readonly System.Collections.Generic.HashSet<Collider2D> activeDropThroughColliders =
        new System.Collections.Generic.HashSet<Collider2D>();

    private void TryJump()
    {
        if (!isGrounded)
            return;

        if (isAttacking || isRolling || isHit || isCharging)
            return;

        if ((WantsCrouchInput() || isCrouching) && TryDropThroughOneWayPlatform())
            return;

        if (isCrouching && HasOverheadObstacle())
            return;

        SetCrouchState(false);

        rb.linearVelocity = new Vector2(
            rb.linearVelocity.x,
            jumpForce
        );
        animator.SetTrigger("Jump");
    }

    private bool TryDropThroughOneWayPlatform()
    {
        if (groundCheck == null || bodyCollider == null)
            return false;

        Vector2 footBoxSize = new Vector2(0.56f, Mathf.Max(0.18f, groundCheckRadius * 1.35f));
        Collider2D[] hits = Physics2D.OverlapBoxAll(groundCheck.position, footBoxSize, 0f, groundLayer);
        if (hits == null || hits.Length == 0)
            return false;

        System.Collections.Generic.List<Collider2D> oneWayCols = new System.Collections.Generic.List<Collider2D>();
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null || col.isTrigger || col == bodyCollider)
                continue;

            bool isOneWay = col.usedByEffector && col.GetComponentInParent<PlatformEffector2D>() != null;
            if (!isOneWay)
                return false; // Standing on solid floor, do not drop through.

            oneWayCols.Add(col);
        }

        if (oneWayCols.Count == 0)
            return false;

        if (!HasOverheadObstacle())
            SetCrouchState(false);

        if (dropThroughCoroutine != null)
            StopCoroutine(dropThroughCoroutine);

        dropThroughCoroutine = StartCoroutine(DropThroughRoutine(oneWayCols));
        return true;
    }

    private System.Collections.IEnumerator DropThroughRoutine(System.Collections.Generic.List<Collider2D> platformCols)
    {
        for (int i = 0; i < platformCols.Count; i++)
        {
            if (platformCols[i] != null && bodyCollider != null)
            {
                Physics2D.IgnoreCollision(bodyCollider, platformCols[i], true);
                activeDropThroughColliders.Add(platformCols[i]);
            }
        }

        if (rb != null)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, -4.5f));

        isGrounded = false;

        float elapsed = 0f;
        const float minIgnoreTime = 0.24f;
        const float maxIgnoreTime = 0.55f;

        while (elapsed < maxIgnoreTime)
        {
            yield return null;
            elapsed += Time.deltaTime;
            if (elapsed < minIgnoreTime)
                continue;

            bool stillOverlapping = false;
            if (bodyCollider != null)
            {
                for (int i = 0; i < platformCols.Count; i++)
                {
                    if (platformCols[i] != null && bodyCollider.IsTouching(platformCols[i]))
                    {
                        stillOverlapping = true;
                        break;
                    }
                }
            }

            if (!stillOverlapping)
                break;
        }

        for (int i = 0; i < platformCols.Count; i++)
        {
            if (platformCols[i] != null)
            {
                activeDropThroughColliders.Remove(platformCols[i]);
                if (bodyCollider != null)
                    Physics2D.IgnoreCollision(bodyCollider, platformCols[i], false);
            }
        }

        dropThroughCoroutine = null;
    }

    // =================================
    // ANIMATOR
    // =================================

    private void UpdateAnimator()
    {
        if (animator == null)
            return;

        if (animator.runtimeAnimatorController == null)
            return;

        animator.SetFloat(
            "Speed",
            Mathf.Abs(moveInput)
        );

        animator.SetBool(
            "IsGrounded",
            isGrounded
        );

        float animYVel = (isGrounded && rb.linearVelocity.y <= 0.05f) ? 0f : rb.linearVelocity.y;
        animator.SetFloat(
            "YVelocity",
            animYVel
        );

        if (hasCrouchAnimParam)
        {
            animator.SetBool(
                "IsCrouching",
                isCrouching
            );
        }
    }

    // =================================
    // ATTACK
    // =================================

    private void RequestAttackInput()
    {
        if (isDead || isControlLocked || isCharging)
            return;

        // Nhấn J khi đang Attack1 để nối combo sang Attack2;
        // nếu đang CrouchAttack, Attack2, Roll hoặc Hit thì buffer input để ra đòn ngay khi hết hồi.
        if (isAttacking)
        {
            if (!isAttack2Active && !isCrouchAttacking)
                comboRequested = true;
            else
                attackBufferTimer = AttackBufferDuration;
            return;
        }

        if (isRolling || isHit || Time.time < nextAttackAllowedTime)
        {
            attackBufferTimer = AttackBufferDuration;
            return;
        }

        StartMeleeAttack();
    }

    private void StartMeleeAttack()
    {
        if (animator == null)
            return;

        if (isGrounded && (isCrouching || WantsCrouchInput()))
        {
            StartCrouchAttack();
            return;
        }

        if (isCrouching && HasOverheadObstacle())
            return;

        SetCrouchState(false);
        UpdateFacingDirection();
        SyncAttackPointHeight(false);

        isAttacking = true;
        isAttack2Active = false;
        isCrouchAttacking = false;
        attackTimer = 0f;
        attackBufferTimer = 0f;
        comboRequested = false;
        attackHitDone = false;
        suppressNextMeleeHit = false;
        nextAttackAllowedTime = Time.time + singleAttackCooldown;

        if (isGrounded)
        {
            rb.linearVelocity = new Vector2(
                0f,
                rb.linearVelocity.y
            );
        }

        animator.speed = Mathf.Clamp(attack1AnimSpeed, 0.55f, 1.2f);
        animator.ResetTrigger("Attack");
        animator.ResetTrigger("Attack2");
        animator.Play("Attack", 0, 0f);
    }

    private void StartCrouchAttack()
    {
        if (animator == null)
            return;

        SetCrouchState(true);
        UpdateFacingDirection();
        SyncAttackPointHeight(true);

        isAttacking = true;
        isAttack2Active = false;
        isCrouchAttacking = true;
        attackTimer = 0f;
        attackBufferTimer = 0f;
        comboRequested = false;
        attackHitDone = false;
        suppressNextMeleeHit = false;
        nextAttackAllowedTime = Time.time + crouchAttackCooldown;

        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        animator.speed = 1f;
        animator.ResetTrigger("Attack");
        animator.ResetTrigger("Attack2");
        animator.Play("CrouchAttack", 0, 0f);
    }

    private void SyncAttackPointHeight(bool crouched)
    {
        if (attackPoint == null)
            return;

        Vector3 localPos = attackPoint.localPosition;
        localPos.y = crouched ? standingAttackPointY + crouchAttackPointYOffset : standingAttackPointY;
        attackPoint.localPosition = localPos;
    }

    // Animation Event tại frame kiếm chạm Enemy.
    public void AttackHit()
    {
        if (isDead || attackHitDone)
            return;

        if (suppressNextMeleeHit)
        {
            suppressNextMeleeHit = false;
            attackHitDone = true;
            return;
        }

        attackHitDone = true;

        if (attackPoint == null)
        {
            Debug.LogWarning("Chưa gán AttackPoint!");
            return;
        }

        float dmg = attackDamage;
        if (isCrouchAttacking)
            dmg *= (crouchAttackDamageMultiplier + skillComboBonusMultiplier);
        else if (isAttack2Active)
            dmg *= (comboDamageMultiplier + skillComboBonusMultiplier);
        if (!isGrounded)
            dmg *= airAttackDamageMultiplier;
        if (skillLowHpDamageBonus > 0f && playerHealth != null && playerHealth.MaxHealth > 0 &&
            (playerHealth.CurrentHealth / (float)playerHealth.MaxHealth) < 0.40f)
        {
            dmg *= (1f + skillLowHpDamageBonus);
        }
        int finalDamage = Mathf.Max(1, Mathf.RoundToInt(dmg));

        float effectiveRadius = isCrouchAttacking ? attackRadius * crouchAttackRadiusMultiplier : attackRadius;

        Collider2D[] enemies = enemyLayer.value != 0
            ? Physics2D.OverlapCircleAll(attackPoint.position, effectiveRadius, enemyLayer)
            : Physics2D.OverlapCircleAll(attackPoint.position, effectiveRadius);

        bool hitAnyEnemy = false;
        foreach (Collider2D enemy in enemies)
        {
            if (enemy == null)
                continue;

            EnemyHealth enemyHealth =
                enemy.GetComponentInParent<EnemyHealth>();

            if (enemyHealth != null && !enemyHealth.IsDead)
            {
                enemyHealth.TakeDamage(finalDamage);
                hitAnyEnemy = true;
            }
        }

        if (hitAnyEnemy && playerEnergy != null && meleeHitEnergyGain > 0f)
        {
            playerEnergy.RestoreEnergy(meleeHitEnergyGain);
        }
    }

    // Animation Event ở cuối clip Attack.
    public void AttackAnimationEnd()
    {
        if (isDead || !isAttacking || isAttack2Active || isCrouchAttacking)
            return;

        if (animator != null)
            animator.speed = 1f;

        if (comboRequested)
        {
            comboRequested = false;
            attackHitDone = false;
            suppressNextMeleeHit = false;
            isAttack2Active = true;
            attackTimer = 0f;

            if (animator != null)
            {
                animator.ResetTrigger("Attack");
                animator.ResetTrigger("Attack2");
                animator.Play("Attack2", 0, 0f);
            }
        }
        else
        {
            isAttacking = false;
            isAttack2Active = false;
            suppressNextMeleeHit = false;
            attackTimer = 0f;
            SyncAttackPointHeight(false);
        }
    }

    // Animation Event ở cuối clip Attack2.
    public void Attack2AnimationEnd()
    {
        if (isDead)
            return;

        if (animator != null)
            animator.speed = 1f;

        isAttacking = false;
        isAttack2Active = false;
        isCrouchAttacking = false;
        comboRequested = false;
        suppressNextMeleeHit = false;
        attackTimer = 0f;
        SyncAttackPointHeight(false);
        nextAttackAllowedTime = Mathf.Max(nextAttackAllowedTime, Time.time + comboRecoveryCooldown);
    }

    // Animation Event ở cuối clip CrouchAttack.
    public void CrouchAttackAnimationEnd()
    {
        if (isDead)
            return;

        if (animator != null)
            animator.speed = 1f;

        isAttacking = false;
        isAttack2Active = false;
        isCrouchAttacking = false;
        comboRequested = false;
        suppressNextMeleeHit = false;
        attackTimer = 0f;
        SyncAttackPointHeight(false);
    }

    // =================================
    // ROLL
    // =================================

    private void TryRoll()
    {
        if (isDead || isRolling || isHit || isCharging)
            return;

        // Allow responsive dodge-cancel ONLY during post-hit attack recovery, never before strike
        if (isAttacking)
        {
            if (!attackHitDone)
                return;

            isAttacking = false;
            isAttack2Active = false;
            isCrouchAttacking = false;
            comboRequested = false;
            suppressNextMeleeHit = false;
            attackTimer = 0f;
            SyncAttackPointHeight(false);
            if (animator != null)
            {
                animator.speed = 1f;
                animator.ResetTrigger("Attack");
                animator.ResetTrigger("Attack2");
            }
        }

        if (!isGrounded || Time.time < nextRollAllowedTime)
            return;

        if (animator == null)
            return;

        if (playerEnergy != null && !playerEnergy.TryConsume(rollEnergyCost))
        {
            PuzzleToastBanner.Show($"Thiếu Nội năng để Lăn né! (Cần {rollEnergyCost})", new Color(1f, 0.84f, 0.30f), 1.1f);
            return;
        }

        if (Mathf.Abs(moveInput) > 0.1f)
        {
            facingDirection = moveInput > 0f ? 1 : -1;
            if (spriteRenderer != null)
                spriteRenderer.flipX = facingDirection < 0;
        }

        // Shrink collider cleanly to crouch height during Roll so Player tucks under high swings & ceilings
        isCrouching = false;
        ApplyBodyColliderSize(crouched: true);

        isRolling = true;
        rollTimer = 0f;
        nextRollAllowedTime = Time.time + rollCooldown;
        rollInvulnerableUntil = Time.time + rollInvulnerableDuration;

        if (playerHealth != null)
            playerHealth.GrantInvulnerability(rollInvulnerableDuration);

        rb.linearVelocity = new Vector2(
            facingDirection * rollSpeed * rollBurstMultiplier,
            rb.linearVelocity.y
        );

        animator.ResetTrigger("Roll");
        animator.SetTrigger("Roll");
    }

    // Animation Event ở cuối clip Roll.
    public void RollAnimationEnd()
    {
        if (isDead || !isRolling)
            return;

        FinishRoll();
    }

    private void FinishRoll()
    {
        isRolling = false;
        rollTimer = 0f;

        if (HasOverheadObstacle())
        {
            isCrouching = true;
            ApplyBodyColliderSize(crouched: true);
        }
        else
        {
            isCrouching = false;
            ApplyBodyColliderSize(crouched: false);
        }
    }

    private void ApplyBodyColliderSize(bool crouched)
    {
        if (bodyCollider != null && standingColliderSize != Vector2.zero)
        {
            bodyCollider.size = crouched ? crouchColliderSize : standingColliderSize;
            bodyCollider.offset = crouched ? crouchColliderOffset : standingColliderOffset;
        }
    }

    // =================================
    // HIT
    // =================================

    public void TakeHit()
    {
        if (isDead || isHit || Time.time < rollInvulnerableUntil)
            return;

        if (isRolling)
            FinishRoll();

        if (animator == null)
            return;

        if (chargedSkill != null)
            chargedSkill.CancelCharge();

        isAttacking = false;
        isAttack2Active = false;
        isCrouchAttacking = false;
        comboRequested = false;
        attackHitDone = false;
        suppressNextMeleeHit = false;
        attackTimer = 0f;
        attackBufferTimer = 0f;
        SyncAttackPointHeight(false);
        animator.speed = 1f;
        animator.ResetTrigger("Attack");
        animator.ResetTrigger("Attack2");
        isHit = true;
        hitTimer = 0f;

        rb.linearVelocity = new Vector2(
            0f,
            rb.linearVelocity.y
        );

        animator.SetTrigger("Hit");
    }

    // Animation Event ở cuối clip Hit.
    public void HitAnimationEnd()
    {
        if (isDead)
            return;

        isHit = false;
        hitTimer = 0f;
    }

    // =================================
    // DEATH
    // =================================

    public void Die()
    {
        if (isDead)
            return;

        isDead = true;

        isAttacking = false;
        isAttack2Active = false;
        isCrouchAttacking = false;
        isRolling = false;
        isHit = false;
        attackBufferTimer = 0f;
        SyncAttackPointHeight(false);
        SetCrouchState(false);

        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        if (animator != null)
        {
            animator.speed = 1f;
            animator.SetTrigger("Die");
        }
    }

    // =================================
    // DEBUG
    // =================================

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.green;

            Gizmos.DrawWireSphere(
                groundCheck.position,
                groundCheckRadius
            );
        }

        if (attackPoint != null)
        {
            Gizmos.color = Color.red;

            Gizmos.DrawWireSphere(
                attackPoint.position,
                attackRadius
            );
        }

        if (standingColliderSize != Vector2.zero)
        {
            float crouchTop = crouchColliderOffset.y + crouchColliderSize.y * 0.5f;
            float standTop = standingColliderOffset.y + standingColliderSize.y * 0.5f;
            float extraHeight = standTop - crouchTop;
            if (extraHeight > 0.02f)
            {
                Gizmos.color = Color.cyan;
                Vector3 checkCenter = transform.position +
                                      new Vector3(standingColliderOffset.x, crouchTop + extraHeight * 0.5f, 0f);
                Vector3 checkSize = new Vector3(
                    standingColliderSize.x * 0.85f,
                    Mathf.Max(0.08f, extraHeight - ceilingCheckPadding),
                    0f
                );
                Gizmos.DrawWireCube(checkCenter, checkSize);
            }
        }
    }
}
