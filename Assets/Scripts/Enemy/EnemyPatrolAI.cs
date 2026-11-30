
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyPatrolAI : MonoBehaviour
{
    [Header("Patrol")]
    [SerializeField] private float patrolDistance = 3f;
    [SerializeField] private float patrolSpeed = 2f;

    [Header("Player Detection")]
    [SerializeField] private float detectionRange = 5f;
    [SerializeField] private float chaseSpeed = 3f;

    [Header("Attack")]
    [SerializeField] private float attackRange = 1.2f;
    [SerializeField] private int attackDamage = 10;
    [SerializeField] private float attackCooldown = 1f;

    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Animator animator;

    private Rigidbody2D rb;

    private Vector2 startPosition;
    private float patrolDirection = 1f;

    private float lastAttackTime;
    private bool isDead;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        startPosition = transform.position;

        if (spriteRenderer == null)
        {
            spriteRenderer =
                GetComponentInChildren<SpriteRenderer>();
        }

        if (animator == null)
        {
            animator =
                GetComponentInChildren<Animator>();
        }
    }

    private void Start()
    {
        FindPlayer();
    }

    private void FixedUpdate()
    {
        if (isDead)
        {
            rb.linearVelocity = new Vector2(
                0f,
                rb.linearVelocity.y
            );

            return;
        }

        if (player == null)
        {
            FindPlayer();
        }

        if (player == null)
        {
            Patrol();
            return;
        }

        float distance =
            Vector2.Distance(transform.position, player.position);

        // Player ở trong tầm phát hiện
        if (distance <= detectionRange)
        {
            ChaseAndAttack();
        }
        else
        {
            Patrol();
        }
    }

    // =====================================
    // TÌM PLAYER
    // =====================================

    private void FindPlayer()
    {
        GameObject playerObject =
            GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
        }
    }

    // =====================================
    // TUẦN TRA QUA LẠI
    // =====================================

    private void Patrol()
    {
        float leftLimit =
            startPosition.x - patrolDistance;

        float rightLimit =
            startPosition.x + patrolDistance;

        // Đổi hướng khi đến giới hạn
        if (transform.position.x <= leftLimit)
        {
            patrolDirection = 1f;
        }
        else if (transform.position.x >= rightLimit)
        {
            patrolDirection = -1f;
        }

        Move(patrolDirection, patrolSpeed);
    }

    // =====================================
    // ĐUỔI THEO VÀ TẤN CÔNG PLAYER
    // =====================================

    private void ChaseAndAttack()
    {
        float horizontalDistance =
            player.position.x - transform.position.x;

        float verticalDistance =
            Mathf.Abs(player.position.y - transform.position.y);

        float direction =
            horizontalDistance >= 0f ? 1f : -1f;

        // Quay mặt về phía Player
        FaceDirection(direction);

        // Nếu Player nằm trong tầm đánh
        if (Mathf.Abs(horizontalDistance) <= attackRange &&
            verticalDistance <= attackRange)
        {
            StopMoving();

            AttackPlayer();

            return;
        }

        // Player còn xa thì đuổi theo
        Move(direction, chaseSpeed);
    }

    // =====================================
    // DI CHUYỂN ENEMY
    // =====================================

    private void Move(float direction, float speed)
    {
        rb.linearVelocity = new Vector2(
            direction * speed,
            rb.linearVelocity.y
        );

        FaceDirection(direction);

        if (animator != null)
        {
            animator.SetFloat("Speed", Mathf.Abs(direction * speed));
        }
    }

    private void StopMoving()
    {
        rb.linearVelocity = new Vector2(
            0f,
            rb.linearVelocity.y
        );

        if (animator != null)
        {
            animator.SetFloat("Speed", 0f);
        }
    }

    // =====================================
    // QUAY MẶT ENEMY
    // =====================================

    private void FaceDirection(float direction)
    {
        if (spriteRenderer == null)
            return;

        // Mặc định sprite hướng sang phải
        spriteRenderer.flipX = direction < 0f;
    }

    // =====================================
    // TẤN CÔNG PLAYER
    // =====================================

    private void AttackPlayer()
    {
        if (Time.time < lastAttackTime + attackCooldown)
            return;

        lastAttackTime = Time.time;

        PlayerHealth playerHealth =
            player.GetComponentInParent<PlayerHealth>();

        if (playerHealth == null)
        {
            Debug.LogWarning(
                "Enemy: Không tìm thấy PlayerHealth!"
            );

            return;
        }

        playerHealth.TakeDamage(attackDamage);

        Debug.Log(
            "Enemy tấn công Player gây "
            + attackDamage + " sát thương!"
        );

        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }
    }

    // =====================================
    // GỌI KHI ENEMY CHẾT
    // =====================================

    public void Die()
    {
        isDead = true;

        rb.linearVelocity = Vector2.zero;

        if (animator != null)
        {
            animator.SetTrigger("Die");
        }
    }

    // =====================================
    // HIỂN THỊ PHẠM VI TRONG EDITOR
    // =====================================

    private void OnDrawGizmosSelected()
    {
        // Tầm phát hiện Player
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position,
            detectionRange
        );

        // Tầm tấn công
        Gizmos.color = Color.red;

        Gizmos.DrawWireSphere(
            transform.position,
            attackRange
        );

        // Phạm vi tuần tra
        Gizmos.color = Color.green;

        Vector3 center = Application.isPlaying
            ? (Vector3)startPosition
            : transform.position;

        Gizmos.DrawLine(
            center + Vector3.left * patrolDistance,
            center + Vector3.right * patrolDistance
        );
    }
}
