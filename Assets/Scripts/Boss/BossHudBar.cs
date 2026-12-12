using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// MapleStory-style Boss Health HUD:
/// - Left silver-framed square Boss Portrait cropped cleanly from the Boss's sprite.
/// - Right long, sharp-cornered rectangular red gradient HP bar displaying ONLY % HP (no raw HP numbers).
/// - Smooth damage trail + subtle Boss name & status badge neatly tucked beneath the bar.
/// </summary>
public class BossHudBar : MonoBehaviour
{
    private const float BarTotalWidth = 810f;
    private const float BarHeight = 30f;

    private static Sprite cachedRedGradientSprite;

    private Canvas canvas;
    private Image hpTrailImage;
    private Image hpFillImage;
    private Text hpPercentText;
    private Text statusBadgeText;

    private float targetRatio = 1f;
    private float trailRatio = 1f;
    private bool trailInitialized;

    public Text StatusBadgeText => statusBadgeText;

    public static BossHudBar Create(
        string canvasName,
        string bossName,
        Sprite portraitSprite,
        Rect portraitUvCrop)
    {
        Canvas canvas = PuzzleUIFactory.CreateOverlayCanvas(canvasName, 40);
        BossHudBar hud = canvas.gameObject.AddComponent<BossHudBar>();
        hud.canvas = canvas;
        hud.BuildVisuals(bossName, portraitSprite, portraitUvCrop);
        return hud;
    }

    public void SetVisible(bool visible)
    {
        if (canvas != null && canvas.gameObject.activeSelf != visible)
            canvas.gameObject.SetActive(visible);
    }

    public void UpdateHealth(int currentHealth, int maxHealth, bool isEnraged)
    {
        float ratio = maxHealth > 0
            ? Mathf.Clamp01((float)currentHealth / maxHealth)
            : 0f;

        targetRatio = ratio;
        if (!trailInitialized)
        {
            trailRatio = ratio;
            trailInitialized = true;
            if (hpTrailImage != null)
                hpTrailImage.rectTransform.sizeDelta = new Vector2(BarTotalWidth * trailRatio, BarHeight);
        }
        else if (ratio > trailRatio)
        {
            trailRatio = ratio;
            if (hpTrailImage != null)
                hpTrailImage.rectTransform.sizeDelta = new Vector2(BarTotalWidth * trailRatio, BarHeight);
        }

        if (hpFillImage != null)
        {
            hpFillImage.rectTransform.sizeDelta = new Vector2(BarTotalWidth * ratio, BarHeight);
            hpFillImage.color = isEnraged
                ? new Color(1f, 0.86f, 0.82f, 1f)
                : Color.white;
        }

        if (hpPercentText != null)
        {
            if (currentHealth <= 0 || ratio <= 0f)
                hpPercentText.text = "0% HP";
            else if (ratio >= 0.9995f)
                hpPercentText.text = "100% HP";
            else
                hpPercentText.text = $"{Mathf.Clamp(ratio * 100f, 0.1f, 99.9f):0.0}% HP";
        }
    }

    private void Update()
    {
        if (!trailInitialized || hpTrailImage == null)
            return;

        if (trailRatio > targetRatio)
        {
            trailRatio = Mathf.MoveTowards(trailRatio, targetRatio, Time.unscaledDeltaTime * 0.40f);
            hpTrailImage.rectTransform.sizeDelta = new Vector2(BarTotalWidth * trailRatio, BarHeight);
        }
    }

    private void BuildVisuals(string bossName, Sprite portraitSprite, Rect portraitUvCrop)
    {
        // Root container centered at top (Portrait 70px + Gap 6px + Bar 820px = 896px)
        RectTransform root = PuzzleUIFactory.CreatePanel(
            canvas.transform,
            "BossHudContainer",
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -44f),
            new Vector2(896f, 70f),
            Color.clear
        );

        // --- LEFT: SILVER-FRAMED SQUARE PORTRAIT BOX ---
        RectTransform portraitOuter = PuzzleUIFactory.CreatePanel(
            root,
            "PortraitOuter",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(35f, 0f),
            new Vector2(70f, 70f),
            new Color(0.86f, 0.89f, 0.95f, 0.98f)
        );
        AddOutline(portraitOuter.gameObject, new Color(0.08f, 0.09f, 0.13f, 0.98f), 1.8f);

        RectTransform portraitBevel = PuzzleUIFactory.CreatePanel(
            portraitOuter,
            "PortraitSilverBevel",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(62f, 62f),
            new Color(0.18f, 0.20f, 0.26f, 1f)
        );

        RectTransform portraitInner = PuzzleUIFactory.CreatePanel(
            portraitBevel,
            "PortraitInnerBg",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(56f, 56f),
            new Color(0.08f, 0.08f, 0.12f, 1f)
        );

        if (portraitSprite != null && portraitSprite.texture != null)
        {
            GameObject rawObj = new GameObject("BossPortraitImage");
            rawObj.transform.SetParent(portraitInner, false);
            RectTransform rawRt = rawObj.AddComponent<RectTransform>();
            rawRt.anchorMin = Vector2.zero;
            rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = Vector2.zero;
            rawRt.offsetMax = Vector2.zero;

            RawImage rawImg = rawObj.AddComponent<RawImage>();
            Texture2D tex = portraitSprite.texture;
            Rect srRect = portraitSprite.rect;
            float baseU = srRect.x / tex.width;
            float baseV = srRect.y / tex.height;
            float baseW = srRect.width / tex.width;
            float baseH = srRect.height / tex.height;

            rawImg.texture = tex;
            rawImg.uvRect = new Rect(
                baseU + baseW * portraitUvCrop.x,
                baseV + baseH * portraitUvCrop.y,
                baseW * portraitUvCrop.width,
                baseH * portraitUvCrop.height
            );
        }

        // --- RIGHT: LARGE SQUARE-CORNERED BOSS RED HP BAR ---
        RectTransform barOuter = PuzzleUIFactory.CreatePanel(
            root,
            "HpBarOuterFrame",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(486f, 8f),
            new Vector2(820f, 40f),
            new Color(0.86f, 0.89f, 0.95f, 0.98f)
        );
        AddOutline(barOuter.gameObject, new Color(0.08f, 0.09f, 0.13f, 0.98f), 1.8f);

        RectTransform barInnerBevel = PuzzleUIFactory.CreatePanel(
            barOuter,
            "HpBarInnerBevel",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(814f, 34f),
            new Color(0.10f, 0.05f, 0.06f, 1f)
        );

        RectTransform track = PuzzleUIFactory.CreatePanel(
            barInnerBevel,
            "HpTrack",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(BarTotalWidth, BarHeight),
            new Color(0.16f, 0.04f, 0.04f, 1f)
        );

        RectTransform trailRect = PuzzleUIFactory.CreatePanel(
            track,
            "HpTrailFill",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(BarTotalWidth, BarHeight),
            new Color(1f, 0.76f, 0.42f, 0.85f)
        );
        trailRect.pivot = new Vector2(0f, 0.5f);
        hpTrailImage = trailRect.GetComponent<Image>();

        RectTransform fillRect = PuzzleUIFactory.CreatePanel(
            track,
            "HpFill",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(BarTotalWidth, BarHeight),
            Color.white
        );
        fillRect.pivot = new Vector2(0f, 0.5f);
        hpFillImage = fillRect.GetComponent<Image>();
        hpFillImage.sprite = GetRedGradientSprite();

        hpPercentText = PuzzleUIFactory.CreateText(
            track,
            "HpPercentText",
            "100% HP",
            19,
            TextAnchor.MiddleCenter,
            Color.white,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            Vector2.zero
        );
        hpPercentText.fontStyle = FontStyle.Bold;
        Shadow txtShadow = hpPercentText.gameObject.AddComponent<Shadow>();
        txtShadow.effectColor = new Color(0f, 0f, 0f, 0.94f);
        txtShadow.effectDistance = new Vector2(1.4f, -1.4f);

        // --- SUBTLE BOTTOM LABELS BELOW THE RED BAR ---
        Text nameTag = PuzzleUIFactory.CreateText(
            root,
            "BossNameSubLabel",
            bossName,
            13,
            TextAnchor.MiddleLeft,
            new Color(0.95f, 0.90f, 0.78f, 0.95f),
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(276f, -24f),
            new Vector2(400f, 20f)
        );
        nameTag.fontStyle = FontStyle.Bold;

        statusBadgeText = PuzzleUIFactory.CreateText(
            root,
            "StatusBadgeText",
            string.Empty,
            13,
            TextAnchor.MiddleRight,
            new Color(0.65f, 0.92f, 1f, 1f),
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(696f, -24f),
            new Vector2(400f, 20f)
        );
        statusBadgeText.fontStyle = FontStyle.Bold;
    }

    private static void AddOutline(GameObject obj, Color color, float dist)
    {
        Outline outline = obj.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(dist, -dist);
    }

    private static Sprite GetRedGradientSprite()
    {
        if (cachedRedGradientSprite != null)
            return cachedRedGradientSprite;

        const int w = 4;
        const int h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1); // 0 = bottom, 1 = top
            Color c;
            if (v > 0.84f)
            {
                // Crisp top glossy highlight
                float t = (v - 0.84f) / 0.16f;
                c = Color.Lerp(new Color(0.98f, 0.24f, 0.12f, 1f), new Color(1f, 0.52f, 0.36f, 1f), t);
            }
            else if (v > 0.42f)
            {
                float t = (v - 0.42f) / 0.42f;
                c = Color.Lerp(new Color(0.82f, 0.09f, 0.04f, 1f), new Color(0.98f, 0.24f, 0.12f, 1f), t);
            }
            else
            {
                float t = v / 0.42f;
                c = Color.Lerp(new Color(0.54f, 0.04f, 0.02f, 1f), new Color(0.82f, 0.09f, 0.04f, 1f), t);
            }

            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, c);
        }

        tex.Apply();
        cachedRedGradientSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
        return cachedRedGradientSprite;
    }
}
