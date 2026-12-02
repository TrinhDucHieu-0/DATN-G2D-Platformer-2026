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
        col.size = new Vector2(1.1f, 0.85f);

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = gameObject.AddComponent<SpriteRenderer>();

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
        if (Vector3.Distance(startPosition, transform.position) >= maxDistance)
        {
            Destroy(gameObject);
        }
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

        // Stop on solid ground/wall
        if (!other.isTrigger && ((1 << other.gameObject.layer) & groundMask) != 0)
        {
            hasImpacted = true;
            SpawnImpactVfx(transform.position);
            Destroy(gameObject);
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
}
