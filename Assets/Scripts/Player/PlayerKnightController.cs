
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

    [Header("Animator")]
    [SerializeField] private Animator animator;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;

    private float moveInput;
    private int facingDirection = 1;

    private bool isGrounded;
    private bool isAttacking;
    private bool isRolling;
    private bool isHit;
    private bool isDead;
    private bool isControlLocked;
    private bool isCharging;
    private bool suppressNextMeleeHit;

    private bool comboRequested;
    private bool attackHitDone;

    private PlayerChargedRangedSkill chargedSkill;

    public int FacingDirection => facingDirection;
    public bool IsGrounded => isGrounded;
    public bool IsDead => isDead;
    public bool IsControlLocked => isControlLocked;
    public bool IsBusy => isAttacking || isRolling || isHit;
    public int BaseAttackDamage => attackDamage;
    public Transform AttackPoint => attackPoint;
    public Animator PlayerAnimator => animator;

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
        rb = GetComponent<Rigidbody2D>();

        // Nếu chưa kéo Animator vào Inspector,
        // tự tìm Animator ở object con.
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        chargedSkill = GetComponent<PlayerChargedRangedSkill>();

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
            UpdateAnimator();
            return;
        }

        // Input Manager cũ.
        moveInput = Input.GetAxisRaw("Horizontal");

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

        rb.linearVelocity = new Vector2(
            moveInput * moveSpeed,
            rb.linearVelocity.y
        );
    }

    // =================================
    // MOVEMENT
    // =================================

    private void CheckGround()
    {
        isGrounded = Physics2D.OverlapCircle(
            groundCheck.position,
            groundCheckRadius,
            groundLayer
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
    }

    // =================================
    // ATTACK
    // =================================

    private void TryAttack()
    {
        if (isDead || isRolling || isHit || isCharging)
            return;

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
    }
}
