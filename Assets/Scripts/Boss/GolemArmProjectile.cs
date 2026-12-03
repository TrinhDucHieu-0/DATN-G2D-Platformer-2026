using UnityEngine;

/// <summary>
/// Ranged arm projectile launched by Mini-boss Golem using arm_projectile_glowing animation.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class GolemArmProjectile : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float speed = 9.5f;
    [SerializeField] private int damage = 15;
    [SerializeField] private float maxLifetime = 4f;
    [SerializeField] private LayerMask obstacleLayer;

    [Header("Sprite Orientation")]
    [Tooltip("arm_projectile_glowing art tip points left by default; leave false to flip horizontally.")]
    [SerializeField] private bool artPointsRight = false;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Vector2 moveDirection = Vector2.right;
    private bool initialized;
    private bool hasHit;
    private float spawnTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;

        if (obstacleLayer.value == 0)
            obstacleLayer = LayerMask.GetMask("Grounded", "Default");
    }

    public void Initialize(Vector2 direction, int customDamage = -1, float customSpeed = -1f)
    {
        moveDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.right;
        if (customDamage > 0)
            damage = customDamage;
        if (customSpeed > 0f)
            speed = customSpeed;

        initialized = true;
        spawnTime = Time.time;

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
            spriteRenderer.flipX = !artPointsRight;

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        if (rb != null)
            rb.linearVelocity = moveDirection * speed;
    }

    private void Start()
    {
        if (!initialized)
            Initialize(moveDirection);
    }

    private void Update()
    {
        if (Time.time - spawnTime >= maxLifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (rb != null)
            rb.linearVelocity = moveDirection * speed;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || other == null)
            return;

        if (other.GetComponentInParent<GolemBossAI>() != null)
            return;

        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>() ?? other.GetComponentInParent<PlayerHealth>();
        if (playerHealth != null)
        {
            hasHit = true;
            playerHealth.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        if (!other.isTrigger && ((1 << other.gameObject.layer) & obstacleLayer.value) != 0)
        {
            hasHit = true;
            Destroy(gameObject);
        }
    }
}
