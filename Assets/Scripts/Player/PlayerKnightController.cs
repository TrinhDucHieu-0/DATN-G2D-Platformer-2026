
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(PlayerMana))]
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

    [Header("Magic Shot")]
    [SerializeField] private PlayerMana playerMana;
    [SerializeField] private float manaCostPerShot = 20f;
    [SerializeField] private int projectileDamage = 20;
    [SerializeField] private float projectileSpeed = 12f;
    [SerializeField] private float projectileLifetime = 3f;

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

    private bool comboRequested;
    private bool attackHitDone;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (playerMana == null)
            playerMana = GetComponent<PlayerMana>();

        // Nếu chưa kéo Animator vào Inspector,
        // tự tìm Animator ở object con.
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();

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

        if (GameHub.IsPaused)
        {
            moveInput = 0f;
            return;
        }

        CheckGround();

        // Input Manager cũ.
        moveInput = Input.GetAxisRaw("Horizontal");

        UpdateFacingDirection();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            TryJump();

        }

        if (Input.GetKeyDown(KeyCode.J))
        {
            TryAttack();
        }

        if (Input.GetKeyDown(KeyCode.K))
        {
            TryShoot();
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

        if (GameHub.IsPaused)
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

        if (isAttacking)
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

        Debug.Log("Grounded: " + isGrounded);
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

        if (isAttacking || isRolling || isHit)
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

        animator.SetBool("IsGrounded", isGrounded);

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
        if (isDead || isRolling || isHit)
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

    private void TryShoot()
    {
        if (isDead || isRolling || isHit || playerMana == null)
            return;

        if (!playerMana.TrySpendMana(manaCostPerShot))
            return;

        Vector3 spawnPosition = attackPoint != null
            ? attackPoint.position
            : transform.position + Vector3.right * (facingDirection * 0.6f);

        PlayerProjectile.Launch(
            spawnPosition,
            new Vector2(facingDirection, 0f),
            projectileSpeed,
            projectileDamage,
            projectileLifetime,
            transform
        );
    }

    // Animation Event tại frame kiếm chạm Enemy.
    public void AttackHit()
    {
        if (isDead || attackHitDone)
            return;

        attackHitDone = true;

        if (attackPoint == null)
        {
            Debug.LogWarning("Chưa gán AttackPoint!");
            return;
        }

        Collider2D[] enemies = Physics2D.OverlapCircleAll(
            attackPoint.position,
            attackRadius,
            enemyLayer
        );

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
        if (isDead || isAttacking || isRolling || isHit)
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
