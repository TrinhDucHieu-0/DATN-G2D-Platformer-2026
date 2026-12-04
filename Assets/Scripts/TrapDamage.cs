using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Deals configurable trap damage (default 15 HP for Segment_04 spikes) with per-target cooldown
/// and a small upward knockback hop so Player does not take continuous per-frame damage.
/// </summary>
public class TrapDamage : MonoBehaviour
{
    [Header("Trap Settings")]
    [SerializeField] private int damage = 15;
    [SerializeField] private float damageCooldown = 1.0f;
    [SerializeField] private float bounceUpVelocity = 4.8f;

    private readonly Dictionary<int, float> nextDamageTimes = new Dictionary<int, float>();

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryDamageTarget(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryDamageTarget(other);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision != null)
            TryDamageTarget(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (collision != null)
            TryDamageTarget(collision.collider);
    }

    private void TryDamageTarget(Collider2D other)
    {
        if (other == null)
            return;

        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerHealth>() == null)
            return;

        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>() ?? other.GetComponentInParent<PlayerHealth>();
        if (playerHealth == null || playerHealth.IsDead)
            return;

        int id = playerHealth.GetInstanceID();
        if (nextDamageTimes.TryGetValue(id, out float nextAllowedTime) && Time.time < nextAllowedTime)
            return;

        nextDamageTimes[id] = Time.time + damageCooldown;
        playerHealth.TakeDamage(damage);
        playerHealth.GrantInvulnerability(Mathf.Min(damageCooldown * 0.65f, 0.75f));

        if (bounceUpVelocity > 0f && !playerHealth.IsDead)
        {
            Rigidbody2D rb = playerHealth.GetComponent<Rigidbody2D>();
            if (rb != null && rb.linearVelocity.y < bounceUpVelocity)
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, bounceUpVelocity);
        }

        Debug.Log($"Player bị Trap gây {damage} sát thương!");
    }
}
