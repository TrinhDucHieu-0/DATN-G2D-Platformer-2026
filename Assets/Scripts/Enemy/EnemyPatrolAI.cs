
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyPatrolAI : MonoBehaviour, IEnemyAIController
{
    [Header("Patrol")]
    [SerializeField] private float patrolDistance = 3f;
    [SerializeField] private float patrolSpeed = 2f;

    [Header("Player Detection")]
    [SerializeField] private Transform player;
    [SerializeField] private float detectionRange = 5f;
    [SerializeField] private float maxChaseExtraDistance = 6f;
    [SerializeField] private float chaseSpeed = 3f;

    [Header("Attack")]
    [SerializeField] private float attackRange = 1.2f;
    [SerializeField] private int attackDamage = 10;
    [SerializeField] private float attackCooldown = 1.5f;

    [Header("Attack Point")]
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRadius = 0.5f;
    [SerializeField] private LayerMask playerLayer;

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Animator Parameters")]
    [SerializeField] private string speedParameter = "Speed";
    [SerializeField] private string attackTrigger = "Attack";

    private Rigidbody2D rb;
    private Vector2 startPosition;

    private float nextAttackTime;

    private int patrolDirection = 1;

    private bool isHit;
    private bool isDead;
    private bool isAttacking;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        if (playerLayer.value == 0)
            playerLayer = LayerMask.GetMask("Player");

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    private void Start()
    {
        RefreshSpawnAnchor();
        ResolvePlayer();

        if (attackPoint == null)
            Debug.LogWarning(name + ": Chưa gán AttackPoint!");
    }

    public void RefreshSpawnAnchor()
    {
        startPosition = transform.position;
        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    private void ResolvePlayer()
    {
        if (player != null)
            return;

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
            player = playerObject.transform;
    }

    private void Update()
    {
        if (isDead)
            return;

        ResolvePlayer();

        if (isHit || isAttacking)
            return;

        if (player == null)
        {
            Patrol();
            return;
        }

        float distance = Vector2.Distance(
            transform.position,
            player.position
        );
        float horizontalOffsetFromHome = Mathf.Abs(transform.position.x - startPosition.x);
        float maxLeash = patrolDistance + maxChaseExtraDistance;

        if (distance <= detectionRange && horizontalOffsetFromHome <= maxLeash)
            ChasePlayer();
        else
            Patrol();
    }

    private void FixedUpdate()
    {
        if (isDead || isHit || isAttacking)
            StopHorizontalMovement();
    }

    // ================= PATROL =================

    private void Patrol()
    {
        float leftLimit = startPosition.x - patrolDistance;
        float rightLimit = startPosition.x + patrolDistance;

        if (transform.position.x <= leftLimit)
            patrolDirection = 1;

        if (transform.position.x >= rightLimit)
            patrolDirection = -1;

        Move(patrolDirection, patrolSpeed);
    }

    // ================= CHASE =================

    private void ChasePlayer()
    {
        float horizontalDistance =
            player.position.x - transform.position.x;

        float verticalDistance =
            Mathf.Abs(player.position.y - transform.position.y);

        if (Mathf.Abs(horizontalDistance) <= attackRange &&
            verticalDistance <= attackRange)
        {
            StopMoving();
            FaceDirection(horizontalDistance);
            TryAttack();
            return;
        }

        int direction = horizontalDistance >= 0f ? 1 : -1;

        Move(direction, chaseSpeed);
    }

    // ================= MOVEMENT =================

    private void Move(int direction, float speed)
    {
        if (isDead || isHit || isAttacking)
            return;

        rb.linearVelocity = new Vector2(
            direction * speed,
            rb.linearVelocity.y
        );

        FaceDirection(direction);

        if (animator != null)
        {
            animator.SetFloat(
                speedParameter,
                Mathf.Abs(rb.linearVelocity.x)
            );
        }
    }

    private void StopMoving()
    {
        StopHorizontalMovement();

        if (animator != null)
            animator.SetFloat(speedParameter, 0f);
    }

    private void StopHorizontalMovement()
    {
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(
                0f,
                rb.linearVelocity.y
            );
        }
    }

    // ================= FACE DIRECTION =================

    private void FaceDirection(float direction)
    {
        if (direction == 0f)
            return;

        if (spriteRenderer != null)
            spriteRenderer.flipX = direction < 0f;

        if (attackPoint != null)
        {
            Vector3 localPosition = attackPoint.localPosition;

            localPosition.x =
                Mathf.Abs(localPosition.x) * direction;

            attackPoint.localPosition = localPosition;
        }
    }

    // ================= ATTACK =================

    private void TryAttack()
    {
        if (Time.time < nextAttackTime)
            return;

        if (attackPoint == null)
            return;

        nextAttackTime = Time.time + attackCooldown;
        isAttacking = true;

        StopMoving();

        if (animator != null)
        {
            animator.ResetTrigger(attackTrigger);
            animator.SetTrigger(attackTrigger);
        }
        else
        {
            AttackHit();
            AttackAnimationEnd();
        }
    }

    // ANIMATION EVENT: frame Enemy đánh trúng Player
    public void AttackHit()
    {
        if (isDead || isHit || attackPoint == null)
            return;

        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(
            attackPoint.position,
            attackRadius,
            playerLayer
        );

        foreach (Collider2D hit in hitPlayers)
        {
            if (hit == null)
                continue;

            PlayerHealth playerHealth =
                hit.GetComponentInParent<PlayerHealth>();

            if (playerHealth != null)
            {
                playerHealth.TakeDamage(attackDamage);

                Debug.Log(
                    name + " gây " + attackDamage +
                    " sát thương cho Player"
                );
            }
        }
    }

    // ANIMATION EVENT: frame cuối animation Attack
    public void AttackAnimationEnd()
    {
        if (isDead)
            return;

        isAttacking = false;
    }

    // ================= HIT =================

    public void SetHitState(bool value)
    {
        if (isDead)
            return;

        isHit = value;

        if (value)
        {
            isAttacking = false;
            StopMoving();
        }
    }

    // ================= DIE =================

    public void Die()
    {
        if (isDead)
            return;

        isDead = true;
        isHit = false;
        isAttacking = false;

        StopMoving();

        if (rb != null)
            rb.simulated = false;

        if (animator != null)
            animator.SetFloat(speedParameter, 0f);
    }

    // ================= GIZMOS =================

    private void OnDrawGizmosSelected()
    {
        Vector3 center = Application.isPlaying
            ? (Vector3)startPosition
            : transform.position;

        Gizmos.color = Color.yellow;

        Gizmos.DrawLine(
            center + Vector3.left * patrolDistance,
            center + Vector3.right * patrolDistance
        );

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        if (attackPoint != null)
        {
            Gizmos.color = Color.magenta;

            Gizmos.DrawWireSphere(
                attackPoint.position,
                attackRadius
            );
        }
    }
}
