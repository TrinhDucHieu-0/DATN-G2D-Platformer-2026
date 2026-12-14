using UnityEngine;

/// <summary>
/// Handles pit falls (e.g., Segment_01): deals 20% Max HP damage and respawns Player cleanly
/// at the nearest safe platform/grounded point without letting the camera sink into the void.
/// </summary>
public class PitHazardRespawn : MonoBehaviour
{
    [Header("Pit Penalty")]
    [SerializeField, Range(0.05f, 0.9f)] private float maxHealthDamagePercent = 0.20f;
    [SerializeField] private float triggerCooldown = 0.65f;
    [SerializeField] private float postRespawnInvulnerability = 0.85f;
    [SerializeField] private float respawnHeightOffset = 0.9f;

    [Header("Safe Respawn Anchor Fallbacks")]
    [SerializeField] private Transform[] safeRespawnPoints;

    private float nextAllowedTriggerTime;

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryHandlePitFall(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryHandlePitFall(other);
    }

    public void SetSafeRespawnPoints(Transform[] points)
    {
        safeRespawnPoints = points;
    }

    public void Configure(float damagePercent, Transform[] points)
    {
        maxHealthDamagePercent = Mathf.Clamp(damagePercent, 0.05f, 0.9f);
        safeRespawnPoints = points;
    }

    private void TryHandlePitFall(Collider2D other)
    {
        if (other == null || Time.time < nextAllowedTriggerTime)
            return;

        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerHealth>() == null)
            return;

        PlayerHealth playerHealth = other.GetComponentInParent<PlayerHealth>();
        if (playerHealth == null || playerHealth.IsDead)
            return;

        nextAllowedTriggerTime = Time.time + triggerCooldown;

        int damage = Mathf.Max(1, Mathf.RoundToInt(playerHealth.MaxHealth * maxHealthDamagePercent));
        playerHealth.TakeDamage(damage, bypassInvulnerability: true);

        if (playerHealth.IsDead)
            return;

        playerHealth.GrantInvulnerability(postRespawnInvulnerability);

        PlayerKnightController controller = playerHealth.GetComponent<PlayerKnightController>();
        Vector2 respawnPos = ResolveNearestSafePosition(playerHealth.transform.position, controller);

        if (controller != null)
        {
            controller.TeleportToSafePosition(respawnPos);
        }
        else
        {
            playerHealth.transform.position = respawnPos;
            Rigidbody2D rb = playerHealth.GetComponent<Rigidbody2D>();
            if (rb != null)
                rb.linearVelocity = Vector2.zero;
        }

        Debug.Log($"[PitHazardRespawn] Player rơi hố: trừ {damage} HP ({maxHealthDamagePercent * 100f:0}% MaxHP), hồi sinh tại {respawnPos}.");
    }

    private Vector2 ResolveNearestSafePosition(Vector3 fallPos, PlayerKnightController controller)
    {
        Vector2 bestCheckpoint = Vector2.zero;
        float bestDist = float.MaxValue;
        bool hasCheckpoint = false;

        if (safeRespawnPoints != null)
        {
            for (int i = 0; i < safeRespawnPoints.Length; i++)
            {
                Transform pt = safeRespawnPoints[i];
                if (pt == null)
                    continue;

                float dist = Mathf.Abs(pt.position.x - fallPos.x);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestCheckpoint = (Vector2)pt.position + new Vector2(0f, respawnHeightOffset);
                    hasCheckpoint = true;
                }
            }
        }

        // Prefer the nearest explicit safe anchor when within reasonable distance so Player lands safely away from edges
        if (hasCheckpoint && bestDist <= 9.0f)
            return bestCheckpoint;

        if (controller != null && controller.HasSafeGroundedPosition)
        {
            Vector2 safeGround = controller.LastSafeGroundedPosition;
            bool abovePit = safeGround.y > transform.position.y + 1.2f;
            float horizDist = Mathf.Abs(safeGround.x - fallPos.x);
            if (abovePit && (!hasCheckpoint || horizDist <= bestDist))
                return safeGround + new Vector2(0f, respawnHeightOffset * 0.65f);
        }

        if (hasCheckpoint)
            return bestCheckpoint;

        MapSegment seg = GetComponentInParent<MapSegment>();
        if (seg != null && seg.entryPoint != null)
            return (Vector2)seg.entryPoint.position + new Vector2(0.8f, respawnHeightOffset);

        return (Vector2)transform.position + new Vector2(0f, 4.5f);
    }
}
