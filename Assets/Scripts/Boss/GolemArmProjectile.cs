using System.Collections;
using UnityEngine;

/// <summary>
/// Ranged arm projectile launched by Mini-boss Golem using arm_projectile_glowing animation.
/// Uses tight capsule hitbox, upright directional rotation, and clean impact burst.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class GolemArmProjectile : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float speed = 8.2f;
    [SerializeField] private int damage = 15;
    [SerializeField] private float maxLifetime = 4.5f;
    [SerializeField] private LayerMask obstacleLayer;

    [Header("Sprite Orientation")]
    [Tooltip("arm_projectile_glowing art tip points left by default; leave false.")]
    [SerializeField] private bool artPointsRight = false;

    [Header("Impact Burst")]
    [SerializeField] private Color impactBurstColor = new Color(0.32f, 0.9f, 1f, 0.9f);

    private Rigidbody2D rb;
    private Collider2D projCollider;
    private SpriteRenderer spriteRenderer;
    private Vector2 moveDirection = Vector2.right;
    private bool initialized;
    private bool hasHit;
    private float spawnTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        projCollider = GetComponent<Collider2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        if (projCollider != null)
            projCollider.isTrigger = true;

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
        hasHit = false;
        spawnTime = Time.time;

        if (projCollider != null)
            projCollider.enabled = true;

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        ApplyOrientation();

        if (rb != null)
            rb.linearVelocity = moveDirection * speed;
    }

    private void ApplyOrientation()
    {
        bool movingRight = moveDirection.x >= 0f;
        if (spriteRenderer != null)
        {
            // Keep sprite upright when firing left or right instead of flipping upside down at 180 deg
            spriteRenderer.flipX = movingRight ? !artPointsRight : artPointsRight;
            spriteRenderer.flipY = false;
        }

        float angle = movingRight
            ? Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg
            : Mathf.Atan2(-moveDirection.y, -moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Start()
    {
        if (!initialized)
            Initialize(moveDirection);
    }

    private void Update()
    {
        if (hasHit)
            return;

        if (Time.time - spawnTime >= maxLifetime)
        {
            Destroy(gameObject);
        }
    }

    private void FixedUpdate()
    {
        if (hasHit || rb == null)
            return;

        Vector2 desiredVelocity = moveDirection * speed;
        if ((rb.linearVelocity - desiredVelocity).sqrMagnitude > 0.01f)
            rb.linearVelocity = desiredVelocity;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || other == null)
            return;

        if (other.GetComponentInParent<EnemyHealth>() != null || other.GetComponentInParent<GolemBossAI>() != null)
            return;

        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>() ?? other.GetComponentInParent<PlayerHealth>();
        if (playerHealth != null)
        {
            ConsumeAndImpact(transform.position, playerHealth);
            return;
        }

        // Pass cleanly through one-way jump platforms; shatter only on solid arena walls/floor
        if (!other.isTrigger && !other.usedByEffector && other.GetComponent<PlatformEffector2D>() == null &&
            ((1 << other.gameObject.layer) & obstacleLayer.value) != 0)
        {
            ConsumeAndImpact(transform.position, null);
        }
    }

    private void ConsumeAndImpact(Vector3 hitPos, PlayerHealth hitPlayer)
    {
        hasHit = true;
        if (projCollider != null)
            projCollider.enabled = false;
        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        if (hitPlayer != null)
            hitPlayer.TakeDamage(damage);

        SpawnImpactBurst(hitPos);
        Destroy(gameObject);
    }

    private void SpawnImpactBurst(Vector3 pos)
    {
        GameObject burstObj = new GameObject("GolemProjectileImpact");
        burstObj.transform.position = pos;

        SpriteRenderer sr = burstObj.AddComponent<SpriteRenderer>();
        sr.sprite = PuzzleUIFactory.GetWhiteSprite();
        sr.color = impactBurstColor;
        if (spriteRenderer != null)
        {
            sr.sortingLayerID = spriteRenderer.sortingLayerID;
            sr.sortingOrder = spriteRenderer.sortingOrder + 1;
        }

        burstObj.AddComponent<GolemProjectileImpactFx>().Play(impactBurstColor);
    }
}

internal class GolemProjectileImpactFx : MonoBehaviour
{
    private SpriteRenderer sr;
    private Color startColor;
    private float elapsed;
    private const float Duration = 0.16f;

    public void Play(Color color)
    {
        sr = GetComponent<SpriteRenderer>();
        startColor = color;
        transform.localScale = new Vector3(0.35f, 0.35f, 1f);
        StartCoroutine(AnimateRoutine());
    }

    private IEnumerator AnimateRoutine()
    {
        while (elapsed < Duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Duration);
            float scale = Mathf.Lerp(0.35f, 0.95f, t);
            transform.localScale = new Vector3(scale, scale, 1f);
            transform.Rotate(0f, 0f, 360f * Time.deltaTime);
            if (sr != null)
            {
                Color c = startColor;
                c.a = Mathf.Lerp(startColor.a, 0f, t);
                sr.color = c;
            }
            yield return null;
        }

        Destroy(gameObject);
    }
}
