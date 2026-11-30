using UnityEngine;

public class CoinItem : MonoBehaviour
{
    [Header("Coin Settings")]
    [SerializeField] private int coinValue = 1;

    private bool collected;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected)
            return;

        if (!other.CompareTag("Player"))
            return;

        if (CoinManager.Instance == null)
        {
            Debug.LogWarning(
                "Chưa có CoinManager trong Scene!"
            );

            return;
        }

        collected = true;

        CoinManager.Instance.AddCoin(coinValue);

        Destroy(gameObject);
    }
}