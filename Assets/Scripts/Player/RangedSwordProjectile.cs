using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ranged sword wave projectile fired by PlayerChargedRangedSkill.
/// Scales damage, size, speed, and piercing ability based on charge duration.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public class RangedSwordProjectile : MonoBehaviour
{
    private int direction = 1;
    private float speed = 12f;
    private float maxDistance = 12f;
    private int damage = 35;
    private bool pierceEnemies;
    private LayerMask groundMask;

    private Sprite[] impactFrames;
    private Color impactColor = Color.white;
    private float impactScale = 1.4f;

    private Vector3 startPosition;
    private bool hasImpacted;
    private readonly HashSet<EnemyHealth> hitEnemies = new HashSet<EnemyHealth>();

    private SpriteRenderer mainSr;
    private Color baseTint = Color.white;
    private float nextTrailTime;
    private const float TrailSpawnInterval = 0.028f;

    public void Launch(
        int facingDir,
        float moveSpeed,
        float range,
        int hitDamage,
        bool canPierce,
        LayerMask groundLayerMask,
        Sprite[] flightVfx,
        Sprite[] impactVfx,
        Color tint,
        float scaleMultiplier,
        int sortingLayerId)
    {
        direction = facingDir >= 0 ? 1 : -1;
        speed = moveSpeed;
        maxDistance = range;
        damage = hitDamage;
        pierceEnemies = canPierce;
        groundMask = groundLayerMask;
        impactFrames = impactVfx;
        impactColor = tint;
        impactScale = Mathf.Max(1f, scaleMultiplier * 0.9f);

        startPosition = transform.position;
        transform.localScale = new Vector3(scaleMultiplier, scaleMultiplier, 1f);

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(direction * speed, 0f);

        BoxCollider2D col = GetComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(0.85f, 1.45f);

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = gameObject.AddComponent<SpriteRenderer>();
        sr.enabled = true;
        mainSr = sr;
        baseTint = tint;
        nextTrailTime = Time.time + TrailSpawnInterval;

        if (flightVfx != null && flightVfx.Length > 0)
        {
            VfxSpritePlayer vfx = GetComponent<VfxSpritePlayer>();
            if (vfx == null)
                vfx = gameObject.AddComponent<VfxSpritePlayer>();

            vfx.Play(
                flightVfx,
                frameRate: 20f,
                shouldLoop: true,
                autoDestroy: false,
                tint: tint,
                flipX: direction < 0,
                sortingLayerId: sortingLayerId,
                sortingOrder: 16
            );
        }
        else
        {
            sr.sprite = PuzzleUIFactory.GetWhiteSprite();
            sr.color = tint;
            sr.flipX = direction < 0;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = 16;
        }
    }

    private void Update()
    {
        float traveled = Vector3.Distance(startPosition, transform.position);
        if (traveled >= maxDistance)
        {
            Destroy(gameObject);
            return;
        }

        if (mainSr != null && maxDistance > 0.1f)
        {
            float fadeStart = maxDistance * 0.84f;
            float alphaMul = traveled > fadeStart
                ? Mathf.Clamp01(1f - (traveled - fadeStart) / Mathf.Max(0.05f, maxDistance - fadeStart))
                : 1f;
            Color c = baseTint;
            c.a *= alphaMul;
            mainSr.color = c;
        }

        if (Time.time >= nextTrailTime && mainSr != null && mainSr.sprite != null && traveled < maxDistance * 0.92f)
        {
            nextTrailTime = Time.time + TrailSpawnInterval;
            SpawnTrailEcho(mainSr);
        }
    }

    private void SpawnTrailEcho(SpriteRenderer src)
    {
        GameObject ghost = new GameObject("CrescentTrailEcho");
        ghost.transform.position = transform.position - Vector3.right * (direction * 0.12f);
        ghost.transform.localScale = transform.localScale * 0.97f;

        SpriteRenderer gsr = ghost.AddComponent<SpriteRenderer>();
        gsr.sprite = src.sprite;
        gsr.flipX = src.flipX;
        gsr.sortingLayerID = src.sortingLayerID;
        gsr.sortingOrder = src.sortingOrder - 2;
        gsr.color = new Color(0.45f, 0.85f, 1f, 0.30f * (src.color.a));

        CrescentTrailFade fader = ghost.AddComponent<CrescentTrailFade>();
        fader.Initialize(gsr, direction, 0.15f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasImpacted && !pierceEnemies)
            return;

        if (other.CompareTag("Player"))
            return;

        EnemyHealth enemy = other.GetComponentInParent<EnemyHealth>();
        if (enemy != null && !enemy.IsDead)
        {
            if (hitEnemies.Contains(enemy))
                return;

            hitEnemies.Add(enemy);
            enemy.TakeDamage(damage);
            SpawnImpactVfx(other.bounds.center);

            if (!pierceEnemies)
            {
                hasImpacted = true;
                Destroy(gameObject);
            }
            return;
        }

        // Stop only on solid walls/obstacles blocking the projectile center path (ignore floor below or one-way platforms)
        if (!other.isTrigger &&
            !other.usedByEffector &&
            other.GetComponent<PlatformEffector2D>() == null &&
            ((1 << other.gameObject.layer) & groundMask) != 0)
        {
            Bounds b = other.bounds;
            float cy = transform.position.y;
            if (b.max.y > cy - 0.15f && b.min.y < cy + 0.45f)
            {
                hasImpacted = true;
                SpawnImpactVfx(transform.position);
                Destroy(gameObject);
            }
        }
    }

    private void SpawnImpactVfx(Vector3 position)
    {
        if (impactFrames == null || impactFrames.Length == 0)
            return;

        GameObject impactObj = new GameObject("RangedSkillImpactVFX");
        impactObj.transform.position = position;
        impactObj.transform.localScale = Vector3.one * impactScale;

        SpriteRenderer sr = impactObj.AddComponent<SpriteRenderer>();
        VfxSpritePlayer player = impactObj.AddComponent<VfxSpritePlayer>();
        SpriteRenderer mySr = GetComponent<SpriteRenderer>();
        int layerId = mySr != null ? mySr.sortingLayerID : 0;

        player.Play(
            impactFrames,
            frameRate: 24f,
            shouldLoop: false,
            autoDestroy: true,
            tint: impactColor,
            flipX: direction < 0,
            sortingLayerId: layerId,
            sortingOrder: 18
        );
    }

    private sealed class CrescentTrailFade : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Color initialColor;
        private Vector3 initialScale;
        private int dir;
        private float duration;
        private float elapsed;

        public void Initialize(SpriteRenderer renderer, int facingDir, float fadeDuration)
        {
            sr = renderer;
            initialColor = renderer.color;
            initialScale = transform.localScale;
            dir = facingDir;
            duration = Mathf.Max(0.05f, fadeDuration);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (t >= 1f || sr == null)
            {
                Destroy(gameObject);
                return;
            }

            // Softly dissolve backward as a lingering sky-blue energy mist
            transform.position -= Vector3.right * (dir * 1.4f * Time.deltaTime);
            transform.localScale = new Vector3(
                initialScale.x * (1f + 0.08f * t),
                initialScale.y * (1f - 0.12f * t),
                initialScale.z
            );

            Color c = initialColor;
            c.a = initialColor.a * (1f - t) * (1f - t);
            sr.color = c;
        }
    }
}
