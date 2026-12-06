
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
    [SerializeField] private int attackDamage = 25;
    [SerializeField] private LayerMask enemyLayer;

    [Header("Roll")]
    [SerializeField] private float rollSpeed = 8f;

    [Header("Crouch")]
    [SerializeField] private float crouchMoveSpeed = 2.6f;
    [SerializeField, Range(0.4f, 0.85f)] private float crouchHeightRatio = 0.56f;
    [SerializeField] private float ceilingCheckPadding = 0.04f;

    [Header("Animator")]
    [SerializeField] private Animator animator;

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

    private PlayerChargedRangedSkill chargedSkill;

    public int FacingDirection => facingDirection;
    public bool IsGrounded => isGrounded;
    public bool IsCrouching => isCrouching;
    public bool IsDead => isDead;
    public bool IsControlLocked => isControlLocked;
    public bool IsBusy => isAttacking || isRolling || isHit;
    public int BaseAttackDamage => attackDamage;
    public Transform AttackPoint => attackPoint;
    public Animator PlayerAnimator => animator;
    public Vector2 LastSafeGroundedPosition => lastSafeGroundedPosition;
    public bool HasSafeGroundedPosition => hasSafeGroundedPosition;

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
        TryAttack();
    }

    public void PlayRangedReleaseSwing()
    {
        if (isDead || animator == null)
            return;

        isAttacking = true;
        comboRequested = false;
        attackHitDone = true;
        suppressNextMeleeHit = true;

        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        animator.speed = 1f;
        animator.ResetTrigger("Attack2");
        animator.Play("Attack", 0, 0.25f);
    }

    public void AddBonusDamage(int bonus)
    {
        if (bonus > 0)
            attackDamage += bonus;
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

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        bodyCollider = GetComponent<CapsuleCollider2D>();
        chargedSkill = GetComponent<PlayerChargedRangedSkill>();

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
    }

    private void Update()
    {
        if (isDead)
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

        if (Input.GetKeyDown(KeyCode.Space))
        {
            TryJump();
        }

        if (Input.GetKeyDown(KeyCode.J))
        {
            if (chargedSkill == null || !chargedSkill.HandlesAttackKey)
            {
                TryAttack();
            }
        }

        if (Input.GetKeyDown(KeyCode.LeftShift))
        {
            TryRoll();
        }

        UpdateAnimator();
    }

    private void UpdateCrouch()
    {
        bool wantsCrouch = Input.GetKey(KeyCode.S) ||
                           Input.GetKey(KeyCode.DownArrow) ||
                           Input.GetKey(KeyCode.LeftControl);

        if (!isGrounded || isRolling || isAttacking || isHit)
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

        if (bodyCollider != null && standingColliderSize != Vector2.zero)
        {
            bodyCollider.size = crouch ? crouchColliderSize : standingColliderSize;
            bodyCollider.offset = crouch ? crouchColliderOffset : standingColliderOffset;
        }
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
            rb.linearVelocity = new Vector2(
                facingDirection * rollSpeed,
                rb.linearVelocity.y
            );
            return;
        }

        if (isAttacking || isCharging)
        {
            rb.linearVelocity = new Vector2(
                0f,
                rb.linearVelocity.y
            );
            return;
        }

        float activeMoveSpeed = isCrouching ? crouchMoveSpeed : moveSpeed;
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

        Collider2D groundCol = Physics2D.OverlapCircle(
            groundCheck.position,
            groundCheckRadius,
            groundLayer
        );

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

    private void TryJump()
    {
        if (!isGrounded)
            return;

        if (isAttacking || isRolling || isHit || isCharging)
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

        animator.SetFloat(
            "YVelocity",
            rb.linearVelocity.y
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

    private void TryAttack()
    {
        if (isDead || isRolling || isHit || isCharging)
            return;

        if (isCrouching && HasOverheadObstacle())
            return;

        SetCrouchState(false);

        // Nhấn J lần nữa khi đang Attack
        // để yêu cầu combo Attack2.
        if (isAttacking)
        {
            comboRequested = true;
            return;
        }

        if (!isGrounded)
            return;

        if (animator == null)
            return;

        isAttacking = true;
        comboRequested = false;
        attackHitDone = false;

        rb.linearVelocity = new Vector2(
            0f,
            rb.linearVelocity.y
        );

        animator.ResetTrigger("Attack2");
        animator.SetTrigger("Attack");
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

        Collider2D[] enemies = enemyLayer.value != 0
            ? Physics2D.OverlapCircleAll(attackPoint.position, attackRadius, enemyLayer)
            : Physics2D.OverlapCircleAll(attackPoint.position, attackRadius);

        foreach (Collider2D enemy in enemies)
        {
            if (enemy == null)
                continue;

            EnemyHealth enemyHealth =
                enemy.GetComponentInParent<EnemyHealth>();

            if (enemyHealth != null)
            {
                enemyHealth.TakeDamage(attackDamage);
            }
        }
    }

    // Animation Event ở cuối clip Attack.
    public void AttackAnimationEnd()
    {
        if (isDead)
            return;

        if (comboRequested)
        {
            comboRequested = false;
            attackHitDone = false;

            if (animator != null)
            {
                animator.SetTrigger("Attack2");
            }
        }
        else
        {
            isAttacking = false;
        }
    }

    // Animation Event ở cuối clip Attack2.
    public void Attack2AnimationEnd()
    {
        if (isDead)
            return;

        isAttacking = false;
        comboRequested = false;
    }

    // =================================
    // ROLL
    // =================================

    private void TryRoll()
    {
        if (isDead || isAttacking || isRolling || isHit || isCharging)
            return;

        if (!isGrounded)
            return;

        if (isCrouching && HasOverheadObstacle())
            return;

        SetCrouchState(false);

        if (animator == null)
            return;

        isRolling = true;

        rb.linearVelocity = new Vector2(
            facingDirection * rollSpeed,
            rb.linearVelocity.y
        );

        animator.SetTrigger("Roll");
    }

    // Animation Event ở cuối clip Roll.
    public void RollAnimationEnd()
    {
        if (isDead)
            return;

        isRolling = false;
    }

    // =================================
    // HIT
    // =================================

    public void TakeHit()
    {
        if (isDead || isRolling || isHit)
            return;

        if (animator == null)
            return;

        if (chargedSkill != null)
            chargedSkill.CancelCharge();

        isAttacking = false;
        comboRequested = false;
        attackHitDone = false;
        suppressNextMeleeHit = false;
        animator.ResetTrigger("Attack");
        animator.ResetTrigger("Attack2");
        isHit = true;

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
        isRolling = false;
        isHit = false;
        SetCrouchState(false);

        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        if (animator != null)
        {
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
