using UnityEngine;

/// <summary>
/// Two-stage beam fired by Mini-boss Golem using Laser_sheet:
/// Phase 1: Charge telegraph orb (no damage).
/// Phase 2: Full horizontal beam across the arena (crouch or jump to dodge).
/// </summary>
public class GolemLaserBeam : MonoBehaviour
{
    [Header("Timing")]
    [SerializeField] private float chargeDuration = 0.85f;
    [SerializeField] private float fireDuration = 0.7f;
    [SerializeField] private float hitInterval = 0.45f;

    [Header("Beam Geometry & Damage")]
    [SerializeField] private int damage = 22;
    [SerializeField] private float beamLength = 18f;
    [SerializeField] private float beamThickness = 0.40f;
    [SerializeField] private LayerMask playerLayer;

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    private Vector2 beamDirection = Vector2.right;
    private float elapsed;
    private bool isFiring;
    private float nextHitTime;
    private float baseScaleX = 1f;
    private float baseScaleY = 1f;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (playerLayer.value == 0)
            playerLayer = LayerMask.GetMask("Player");

        baseScaleX = Mathf.Abs(transform.localScale.x) > 0.01f ? Mathf.Abs(transform.localScale.x) : 1f;
        baseScaleY = Mathf.Abs(transform.localScale.y) > 0.01f ? Mathf.Abs(transform.localScale.y) : 1f;
    }

    public void Initialize(Vector2 direction, int customDamage = -1, float customLength = -1f)
    {
        beamDirection = direction.x >= 0f ? Vector2.right : Vector2.left;
        if (customDamage > 0)
            damage = customDamage;
        if (customLength > 0f)
            beamLength = customLength;

        elapsed = 0f;
        isFiring = false;
        nextHitTime = 0f;

        ApplyDirectionScale(false);

        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetBool("IsFiring", false);
    }

    private void ApplyDirectionScale(bool firing)
    {
        float dirSign = beamDirection.x >= 0f ? 1f : -1f;
        // Laser_sheet beam spans ~2.5 world units at 100 PPU (300px wide, ~250px beam from pivot x=0.17).
        float xStretch = firing ? Mathf.Max(baseScaleX, beamLength / 2.45f) : baseScaleX;
        transform.localScale = new Vector3(dirSign * xStretch, baseScaleY, 1f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;

        if (!isFiring)
        {
            if (elapsed >= chargeDuration)
            {
                isFiring = true;
                elapsed = 0f;
                ApplyDirectionScale(true);

                if (animator != null && animator.runtimeAnimatorController != null)
                    animator.SetBool("IsFiring", true);
            }
            return;
        }

        if (Time.time >= nextHitTime)
        {
            CheckBeamHit();
        }

        if (elapsed >= fireDuration)
        {
            Destroy(gameObject);
        }
    }

    private void CheckBeamHit()
    {
        Vector2 origin = transform.position;
        Vector2 center = origin + beamDirection * (beamLength * 0.5f);
        Vector2 size = new Vector2(beamLength, beamThickness);

        Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f, playerLayer);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;

            PlayerHealth health = hits[i].GetComponent<PlayerHealth>() ?? hits[i].GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                health.TakeDamage(damage);
                nextHitTime = Time.time + hitInterval;
                return;
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Vector3 dir = beamDirection.x >= 0f ? Vector3.right : Vector3.left;
        Vector3 center = transform.position + dir * (beamLength * 0.5f);
        Gizmos.DrawWireCube(center, new Vector3(beamLength, beamThickness, 0f));
    }
}
