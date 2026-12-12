using UnityEngine;

public class HealItem : MonoBehaviour
{
    [Header("Heal Settings")]
    [SerializeField] private int healAmount = 25;
    [SerializeField] private bool storeInReserveWhenFull = true;
    [SerializeField] private bool alwaysAddReservePotion = false;

    [Header("Visual Bob")]
    [SerializeField] private float bobSpeed = 2.6f;
    [SerializeField] private float bobAmplitude = 0.06f;

    private bool collected;
    private Vector3 baseLocalPosition;
    private float phaseOffset;

    private void Reset()
    {
        EnsureTriggerCollider();
    }

    private void Awake()
    {
        EnsureTriggerCollider();
        baseLocalPosition = transform.localPosition;
        phaseOffset = (transform.position.x + transform.position.y) * 0.7f;
    }

    private void Update()
    {
        if (collected || bobAmplitude <= 0f)
            return;

        float yOffset = Mathf.Sin((Time.time * bobSpeed) + phaseOffset) * bobAmplitude;
        transform.localPosition = baseLocalPosition + new Vector3(0f, yOffset, 0f);
    }

    private void EnsureTriggerCollider()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || other == null)
            return;

        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>() ?? other.GetComponentInParent<PlayerHealth>();
        if (playerHealth == null && !other.CompareTag("Player"))
            return;

        if (playerHealth == null)
        {
            Debug.LogWarning("HealItem: Không tìm thấy PlayerHealth!");
            return;
        }

        if (playerHealth.IsDead)
            return;

        bool needsHp = playerHealth.CurrentHealth < playerHealth.MaxHealth;

        if (alwaysAddReservePotion)
        {
            if (playerHealth.TryAddReservePotion(1) > 0)
            {
                CollectAndDestroy($"+1 Bình Máu Dự Trữ ({playerHealth.ReservePotions}/{playerHealth.MaxReservePotions})", new Color(0.45f, 1f, 0.7f));
                return;
            }

            if (needsHp)
            {
                int gained = HealImmediate(playerHealth);
                CollectAndDestroy($"+{gained} HP", new Color(0.4f, 1f, 0.55f));
            }
            return;
        }

        if (needsHp)
        {
            int gained = HealImmediate(playerHealth);
            CollectAndDestroy($"+{gained} HP", new Color(0.4f, 1f, 0.55f));
            return;
        }

        // Player is at full HP: store into reserve flask instead of wasting the pickup
        if (storeInReserveWhenFull && playerHealth.TryAddReservePotion(1) > 0)
        {
            CollectAndDestroy($"Đầy HP → Cất +1 Bình Máu ({playerHealth.ReservePotions}/{playerHealth.MaxReservePotions})", new Color(0.45f, 0.95f, 1f));
        }
    }

    private int HealImmediate(PlayerHealth playerHealth)
    {
        int before = playerHealth.CurrentHealth;
        playerHealth.Heal(healAmount);
        if (PuzzleSessionManager.Instance != null)
            PuzzleSessionManager.Instance.SaveCurrentPlayerHealth();
        return Mathf.Max(0, playerHealth.CurrentHealth - before);
    }

    private void CollectAndDestroy(string message, Color toastColor)
    {
        collected = true;
        Debug.Log($"[HealItem] {message}");
        PuzzleToastBanner.Show(message, toastColor, 1.8f);
        Destroy(gameObject);
    }
}
