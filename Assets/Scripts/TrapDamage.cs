using UnityEngine;

public class TrapDamage : MonoBehaviour
{
    [Header("Trap Settings")]
    [SerializeField] private int damage = 10;

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Kiểm tra Player
        if (!other.CompareTag("Player"))
            return;

        // Tìm PlayerHealth trên Player
        PlayerHealth playerHealth =
            other.GetComponent<PlayerHealth>();

        if (playerHealth == null)
        {
            Debug.LogWarning(
                "Player chưa có script PlayerHealth!"
            );

            return;
        }

        // Gây sát thương
        playerHealth.TakeDamage(damage);

        Debug.Log("Player bị Trap gây " + damage + " sát thương!");
    }
}