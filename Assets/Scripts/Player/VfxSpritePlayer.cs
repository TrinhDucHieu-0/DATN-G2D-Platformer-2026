using UnityEngine;

/// <summary>
/// Plays a sliced sprite-sheet VFX sequence on a SpriteRenderer, either looping or destroying once finished.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class VfxSpritePlayer : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float fps = 18f;
    [SerializeField] private bool loop;
    [SerializeField] private bool destroyOnFinish = true;

    private SpriteRenderer spriteRenderer;
    private float timer;
    private int currentFrame;
    private bool initialized;

    public void Play(
        Sprite[] spriteFrames,
        float frameRate = 18f,
        bool shouldLoop = false,
        bool autoDestroy = true,
        Color? tint = null,
        bool flipX = false,
        int sortingLayerId = 0,
        int sortingOrder = 15)
    {
        frames = spriteFrames;
        fps = Mathf.Max(1f, frameRate);
        loop = shouldLoop;
        destroyOnFinish = autoDestroy;

        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        spriteRenderer.flipX = flipX;
        spriteRenderer.sortingLayerID = sortingLayerId;
        spriteRenderer.sortingOrder = sortingOrder;
        if (tint.HasValue)
            spriteRenderer.color = tint.Value;

        timer = 0f;
        currentFrame = 0;
        initialized = true;

        if (frames != null && frames.Length > 0)
            spriteRenderer.sprite = frames[0];
    }

    public void SetFrames(Sprite[] newFrames, Color? tint = null, bool flipX = false)
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        spriteRenderer.flipX = flipX;
        if (tint.HasValue)
            spriteRenderer.color = tint.Value;

        if (frames == newFrames)
            return;

        frames = newFrames;
        currentFrame = 0;
        timer = 0f;

        if (frames != null && frames.Length > 0)
            spriteRenderer.sprite = frames[0];
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (frames != null && frames.Length > 0 && !initialized)
        {
            spriteRenderer.sprite = frames[0];
            initialized = true;
        }
    }

    private void Update()
    {
        if (!initialized || frames == null || frames.Length == 0)
            return;

        timer += Time.deltaTime;
        float frameDuration = 1f / Mathf.Max(1f, fps);

        while (timer >= frameDuration)
        {
            timer -= frameDuration;
            currentFrame++;

            if (currentFrame >= frames.Length)
            {
                if (loop)
                {
                    currentFrame = 0;
                }
                else
                {
                    if (destroyOnFinish)
                        Destroy(gameObject);
                    else
                        enabled = false;
                    return;
                }
            }

            spriteRenderer.sprite = frames[currentFrame];
        }
    }
}
