using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Simple HUD overlay shown in puzzle scenes displaying current Gold and Player HP.
/// </summary>
public class PuzzleHudDisplay : MonoBehaviour
{
    private Text goldText;
    private Text hpText;
    private PlayerHealth playerHealth;

    private void Awake()
    {
        Canvas canvas = PuzzleUIFactory.CreateOverlayCanvas("PuzzleStatusHudCanvas", 40);

        RectTransform box = PuzzleUIFactory.CreatePanel(
            canvas.transform,
            "StatusBox",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(145f, -48f),
            new Vector2(250f, 68f),
            new Color(0.05f, 0.07f, 0.12f, 0.78f)
        );

        goldText = PuzzleUIFactory.CreateText(
            box,
            "GoldText",
            "Vàng: 0",
            20,
            TextAnchor.MiddleLeft,
            new Color(1f, 0.88f, 0.35f),
            new Vector2(0f, 0.5f),
            new Vector2(1f, 1f),
            Vector2.zero,
            new Vector2(-24f, 0f)
        );

        hpText = PuzzleUIFactory.CreateText(
            box,
            "HpText",
            "HP: 100/100",
            20,
            TextAnchor.MiddleLeft,
            new Color(0.5f, 1f, 0.6f),
            new Vector2(0f, 0f),
            new Vector2(1f, 0.5f),
            Vector2.zero,
            new Vector2(-24f, 0f)
        );
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            playerHealth = playerObj.GetComponent<PlayerHealth>();
    }

    private void Update()
    {
        if (goldText != null)
        {
            int coins = CoinManager.Instance != null
                ? CoinManager.Instance.CoinCount
                : (PuzzleSessionManager.Instance != null ? PuzzleSessionManager.Instance.PersistentCoins : 0);
            goldText.text = $"Vàng: {coins}";
        }

        if (hpText != null && playerHealth != null)
        {
            hpText.text = $"HP: {playerHealth.CurrentHealth}/{playerHealth.MaxHealth}";
        }
    }
}
