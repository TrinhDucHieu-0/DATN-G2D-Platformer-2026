using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Spawns random puzzle completion rewards and displays floating toast notifications.
/// </summary>
public static class PuzzleRewardSpawner
{
    private static Sprite orbSprite;

    public static string SpawnRandomItem(Vector3 position, GameObject optionalPrefab = null)
    {
        int roll = Random.Range(0, 4);
        PuzzleRewardItem.RewardKind kind;
        int amount;
        string itemName;

        switch (roll)
        {
            case 0:
                kind = PuzzleRewardItem.RewardKind.HealPotion;
                amount = 35;
                itemName = "Bình Máu (+35 HP)";
                break;
            case 1:
                kind = PuzzleRewardItem.RewardKind.GoldPouch;
                amount = 20;
                itemName = "Túi Vàng (+20 Vàng)";
                break;
            case 2:
                kind = PuzzleRewardItem.RewardKind.PowerRelic;
                amount = 5;
                itemName = "Ấn Ký Sức Mạnh (+5 ATK)";
                break;
            default:
                kind = PuzzleRewardItem.RewardKind.VitalityCrystal;
                amount = 15;
                itemName = "Ngọc Sinh Mệnh (+15 Max HP)";
                break;
        }

        GameObject itemObj;
        if (optionalPrefab != null)
        {
            itemObj = Object.Instantiate(optionalPrefab, position, Quaternion.identity);
        }
        else
        {
            itemObj = new GameObject($"PuzzleReward_{kind}");
            itemObj.transform.position = position;

            SpriteRenderer sr = itemObj.AddComponent<SpriteRenderer>();
            sr.sprite = GetOrCreateOrbSprite();
            sr.sortingOrder = 15;

            CircleCollider2D col = itemObj.AddComponent<CircleCollider2D>();
            col.radius = 0.45f;
            col.isTrigger = true;
        }

        PuzzleRewardItem reward = itemObj.GetComponent<PuzzleRewardItem>();
        if (reward == null)
            reward = itemObj.AddComponent<PuzzleRewardItem>();

        reward.Configure(kind, amount);
        return itemName;
    }

    private static Sprite GetOrCreateOrbSprite()
    {
        if (orbSprite != null)
            return orbSprite;

        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
        float maxRadius = size * 0.44f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                if (dist <= maxRadius)
                {
                    float t = dist / maxRadius;
                    float alpha = t > 0.78f ? Mathf.Lerp(1f, 0.25f, (t - 0.78f) / 0.22f) : 1f;
                    float brightness = Mathf.Lerp(1f, 0.72f, t);
                    tex.SetPixel(x, y, new Color(brightness, brightness, 1f, alpha));
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }

        tex.Apply();
        orbSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 40f);
        return orbSprite;
    }
}

public class PuzzleToastBanner : MonoBehaviour
{
    private static PuzzleToastBanner instance;
    private Text label;
    private CanvasGroup group;
    private float timer;

    public static void Show(string message, Color color, float duration = 2.6f)
    {
        if (string.IsNullOrEmpty(message))
            return;

        if (instance == null)
        {
            Canvas canvas = PuzzleUIFactory.CreateOverlayCanvas("PuzzleToastCanvas", 95);
            DontDestroyOnLoad(canvas.gameObject);

            RectTransform panel = PuzzleUIFactory.CreatePanel(
                canvas.transform,
                "ToastPanel",
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -90f),
                new Vector2(680f, 64f),
                new Color(0.08f, 0.08f, 0.14f, 0.88f)
            );

            instance = canvas.gameObject.AddComponent<PuzzleToastBanner>();
            instance.group = panel.gameObject.AddComponent<CanvasGroup>();
            instance.label = PuzzleUIFactory.CreateText(
                panel,
                "ToastText",
                message,
                26,
                TextAnchor.MiddleCenter,
                color,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                new Vector2(-24f, -10f)
            );
        }

        instance.label.text = message;
        instance.label.color = color;
        instance.timer = duration;
        instance.group.alpha = 1f;
    }

    private void Update()
    {
        if (group == null)
            return;

        if (timer > 0f)
        {
            timer -= Time.deltaTime;
            if (timer < 0.5f)
                group.alpha = Mathf.Clamp01(timer / 0.5f);
        }
        else
        {
            group.alpha = 0f;
        }
    }
}
