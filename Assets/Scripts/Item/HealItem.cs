using UnityEngine;

public class HealItem : MonoBehaviour
{
    [Header("Heal Settings")]
    [SerializeField] private int healAmount = 25;

    private bool collected;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected)
            return;

        if (!other.CompareTag("Player"))
            return;

        PlayerHealth playerHealth =
            other.GetComponentInParent<PlayerHealth>();

        if (playerHealth == null)
        {
            Debug.LogWarning(
                "HealItem: Không tìm thấy PlayerHealth!"
            );

            return;
        }

        // Nếu Player đã đầy HP thì không nhặt
        if (playerHealth.CurrentHealth >= playerHealth.MaxHealth)
        {
            return;
        }

        collected = true;

        // Hồi máu
        playerHealth.Heal(healAmount);

        Debug.Log("Player nhặt Heal: +" + healAmount + " HP");

        Destroy(gameObject);
    }
}