using UnityEngine;

/// <summary>
/// Collectible random item spawned upon completing a puzzle minigame.
/// Supports Heal, Bonus Gold, Max HP boost, or Attack boost.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class PuzzleRewardItem : MonoBehaviour
{
    public enum RewardKind
    {
        HealPotion,
        GoldPouch,
        PowerRelic,
        VitalityCrystal
    }

    [SerializeField] private RewardKind rewardKind = RewardKind.GoldPouch;
    [SerializeField] private int value = 15;
    [SerializeField] private float bobSpeed = 3f;
    [SerializeField] private float bobHeight = 0.12f;

    private Vector3 basePosition;
    private bool collected;
    private float spawnTime;
    private SpriteRenderer spriteRenderer;

    public void Configure(RewardKind kind, int rewardValue)
    {
        rewardKind = kind;
        value = rewardValue;
        ApplyVisualTint();
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;
    }

    private void Start()
    {
        basePosition = transform.position;
        spawnTime = Time.time;
        ApplyVisualTint();
    }

    private void Update()
    {
        if (collected)
            return;

        float offset = Mathf.Sin((Time.time - spawnTime) * bobSpeed) * bobHeight;
        transform.position = basePosition + new Vector3(0f, offset, 0f);
    }

    private void ApplyVisualTint()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (spriteRenderer == null)
            return;

        spriteRenderer.color = rewardKind switch
        {
            RewardKind.HealPotion => new Color(0.35f, 1f, 0.45f, 1f),
            RewardKind.GoldPouch => new Color(1f, 0.85f, 0.2f, 1f),
            RewardKind.PowerRelic => new Color(1f, 0.4f, 0.35f, 1f),
            RewardKind.VitalityCrystal => new Color(0.45f, 0.85f, 1f, 1f),
            _ => Color.white
        };
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || !other.CompareTag("Player"))
            return;

        collected = true;
        string popupMessage = string.Empty;

        switch (rewardKind)
        {
            case RewardKind.HealPotion:
            {
                PlayerHealth hp = other.GetComponentInParent<PlayerHealth>();
                if (hp != null)
                {
                    if (hp.CurrentHealth < hp.MaxHealth)
                    {
                        hp.Heal(value);
                        popupMessage = $"+{value} HP (Bình Máu Cổ)";
                    }
                    else if (hp.TryAddReservePotion(1) > 0)
                    {
                        popupMessage = $"+1 Bình Máu Dự Trữ ({hp.ReservePotions}/{hp.MaxReservePotions})";
                    }
                    else
                    {
                        popupMessage = $"+{value} HP (Bình Máu Cổ)";
                    }
                    PuzzleSessionManager.GetOrCreate().SaveCurrentPlayerHealth();
                }
                else
                {
                    popupMessage = $"+{value} HP (Bình Máu Cổ)";
                }
                break;
            }
            case RewardKind.GoldPouch:
            {
                PuzzleSessionManager.GetOrCreate().AddCoins(value);
                popupMessage = $"+{value} Vàng (Túi Vàng Bí Ẩn)";
                break;
            }
            case RewardKind.PowerRelic:
            {
                PlayerKnightController controller = other.GetComponentInParent<PlayerKnightController>();
                if (controller != null)
                    controller.AddBonusDamage(value);
                PuzzleSessionManager.GetOrCreate().AddPuzzleBonusDamage(value);
                popupMessage = $"+{value} Sát Thương Kiếm (Ấn Ký Sức Mạnh)";
                break;
            }
            case RewardKind.VitalityCrystal:
            {
                PlayerHealth hp = other.GetComponentInParent<PlayerHealth>();
                if (hp != null)
                {
                    hp.IncreaseMaxHealth(value);
                    PuzzleSessionManager.GetOrCreate().SaveCurrentPlayerHealth();
                }
                PuzzleSessionManager.GetOrCreate().AddPuzzleBonusMaxHp(value);
                popupMessage = $"+{value} HP Tối Đa (Ngọc Sinh Mệnh)";
                break;
            }
        }

        PuzzleToastBanner.Show(popupMessage, new Color(1f, 0.92f, 0.4f));
        Destroy(gameObject);
    }
}
