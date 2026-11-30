using UnityEngine;
using TMPro;

public class CoinManager : MonoBehaviour
{
    public static CoinManager Instance { get; private set; }

    [Header("Coin UI")]
    [SerializeField] private TextMeshProUGUI coinText;

    private int coinCount;

    public int CoinCount => coinCount;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        UpdateCoinUI();
    }

    public void AddCoin(int amount)
    {
        if (amount <= 0)
            return;

        coinCount += amount;

        UpdateCoinUI();

        Debug.Log("Coin: " + coinCount);
    }

    private void UpdateCoinUI()
    {
        if (coinText != null)
        {
            coinText.text = "Coin: " + coinCount;
        }
    }
}