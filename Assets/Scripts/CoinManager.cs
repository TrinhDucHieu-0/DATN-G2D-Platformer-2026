using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CoinManager : MonoBehaviour
{
    public static CoinManager Instance { get; private set; }

    [Header("Coin UI")]
    [SerializeField] private TextMeshProUGUI coinText;
    [SerializeField] private Text fallbackCoinText;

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

        if (coinText == null && fallbackCoinText == null && FindFirstObjectByType<PuzzleHudDisplay>() == null)
        {
            CreateFallbackHud();
        }

        if (PuzzleSessionManager.Instance != null && PuzzleSessionManager.Instance.HasSyncedCoins)
        {
            coinCount = PuzzleSessionManager.Instance.PersistentCoins;
        }

        UpdateCoinUI();
    }

    private void CreateFallbackHud()
    {
        Canvas canvas = PuzzleUIFactory.CreateOverlayCanvas("CoinHudCanvas", 35);
        RectTransform box = PuzzleUIFactory.CreatePanel(
            canvas.transform,
            "CoinPanel",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(125f, -40f),
            new Vector2(210f, 46f),
            new Color(0.05f, 0.07f, 0.12f, 0.75f)
        );

        fallbackCoinText = PuzzleUIFactory.CreateText(
            box,
            "FallbackCoinText",
            "Vàng: 0",
            22,
            TextAnchor.MiddleLeft,
            new Color(1f, 0.88f, 0.35f),
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            new Vector2(-24f, 0f)
        );
    }

    public void AddCoin(int amount)
    {
        if (amount <= 0)
            return;

        coinCount += amount;

        if (PuzzleSessionManager.Instance != null)
        {
            PuzzleSessionManager.Instance.PersistentCoins = coinCount;
        }

        UpdateCoinUI();

        Debug.Log("Coin: " + coinCount);
    }

    public void SetCoins(int amount)
    {
        coinCount = Mathf.Max(0, amount);
        UpdateCoinUI();
    }

    private void UpdateCoinUI()
    {
        if (coinText != null)
        {
            coinText.text = "Coin: " + coinCount;
        }

        if (fallbackCoinText != null)
        {
            fallbackCoinText.text = "Vàng: " + coinCount;
        }
    }
}