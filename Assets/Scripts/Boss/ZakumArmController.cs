using System.Collections;
using UnityEngine;

/// <summary>
/// Controls a single Zakum arm (Arm1..Arm8) positioned around Zakum's body.
/// Handles idle/death animation state, side-matched Arm_die flipX, temporary disappearance during Arm down slams,
/// and damage/death reporting back to ZakumBossAI.
/// </summary>
[DisallowMultipleComponent]
public class ZakumArmController : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private int armIndex = 1;
    [SerializeField] private bool isLeftSide = true;

    [Header("Timing")]
    [SerializeField] private float dieAnimDuration = 1.45f;

    private EnemyHealth health;
    private SpriteRenderer spriteRenderer;
    private BoxCollider2D armCollider;
    private Animator animator;
    private ZakumBossAI ownerBoss;

    private bool isTemporarilyHidden;
    private bool hasDied;
    private float hitFlashTimer;
    private Color baseColor = Color.white;
    private Vector3 originalLocalPos;
    private Vector3 originalLocalScale = Vector3.one;
    private Coroutine tempVisibilityRoutine;

    public int ArmIndex => armIndex;
    public bool IsLeftSide => isLeftSide;
    public bool IsDead => hasDied || (health != null && health.IsDead);
    public bool IsTemporarilyHidden => isTemporarilyHidden;
    public int CurrentHealth => health != null ? health.CurrentHealth : 0;
    public int MaxHealth => health != null ? health.MaxHealth : 200;

    public void ConfigureMetadata(int index, bool leftSide, ZakumBossAI boss)
    {
        armIndex = index;
        isLeftSide = leftSide;
        ownerBoss = boss;
    }

    private void Awake()
    {
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0)
            gameObject.layer = enemyLayer;

        health = GetComponent<EnemyHealth>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        armCollider = GetComponent<BoxCollider2D>();
        animator = GetComponent<Animator>();

        if (spriteRenderer != null)
            baseColor = spriteRenderer.color;

        originalLocalPos = transform.localPosition;
        originalLocalScale = transform.localScale;

        if (armCollider != null)
            armCollider.isTrigger = true;

        if (health != null)
        {
            health.SetDestroyOnDie(false);
            health.SetAllowHitStun(false);
            health.OnDamaged += HandleDamaged;
            health.OnHealthChanged += HandleHealthChanged;
            health.OnDied += HandleDied;
        }
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnDamaged -= HandleDamaged;
            health.OnHealthChanged -= HandleHealthChanged;
            health.OnDied -= HandleDied;
        }
    }

    private void Update()
    {
        if (hitFlashTimer > 0f && spriteRenderer != null)
        {
            hitFlashTimer -= Time.deltaTime;
            if (hitFlashTimer <= 0f)
                spriteRenderer.color = baseColor;
        }
    }

    public void SetOwner(ZakumBossAI boss)
    {
        ownerBoss = boss;
    }

    public void InitializeCombatHealth(int maxHp)
    {
        if (health == null)
            health = GetComponent<EnemyHealth>();

        if (health != null)
            health.Configure(Mathf.Max(1, maxHp), 0.1f, dieAnimDuration, newDestroyOnDie: false, newAllowHitStun: false);
    }

    /// <summary>
    /// Smoothly retracts and fades out this arm while it casts Arm down on the floor, then emerges back cleanly.
    /// </summary>
    public void SetTemporarilyHidden(bool hidden)
    {
        if (hasDied || isTemporarilyHidden == hidden)
            return;

        isTemporarilyHidden = hidden;

        if (tempVisibilityRoutine != null)
        {
            StopCoroutine(tempVisibilityRoutine);
            tempVisibilityRoutine = null;
        }

        if (!gameObject.activeInHierarchy)
        {
            if (spriteRenderer != null)
                spriteRenderer.enabled = !hidden;
            if (armCollider != null)
                armCollider.enabled = !hidden;
            transform.localPosition = originalLocalPos;
            transform.localScale = originalLocalScale;
            return;
        }

        tempVisibilityRoutine = StartCoroutine(AnimateTemporaryVisibilityRoutine(hidden));
    }

    private IEnumerator AnimateTemporaryVisibilityRoutine(bool hide)
    {
        if (hide)
        {
            if (armCollider != null)
                armCollider.enabled = false;

            if (spriteRenderer == null)
                yield break;

            Vector3 startPos = transform.localPosition;
            Vector3 targetPos = originalLocalPos + new Vector3(isLeftSide ? 0.30f : -0.30f, -0.08f, 0f);
            Vector3 startScale = transform.localScale;
            Vector3 targetScale = originalLocalScale * 0.84f;
            float startAlpha = spriteRenderer.color.a;

            const float fadeOutDur = 0.22f;
            float t = 0f;
            while (t < fadeOutDur && !hasDied)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / fadeOutDur));
                transform.localPosition = Vector3.Lerp(startPos, targetPos, u);
                transform.localScale = Vector3.Lerp(startScale, targetScale, u);
                Color c = Color.Lerp(baseColor, new Color(0.65f, 0.50f, 0.50f, baseColor.a), u);
                c.a = Mathf.Lerp(startAlpha, 0f, u);
                spriteRenderer.color = c;
                yield return null;
            }

            if (!hasDied)
                spriteRenderer.enabled = false;
        }
        else
        {
            Vector3 retractedPos = originalLocalPos + new Vector3(isLeftSide ? 0.30f : -0.30f, -0.08f, 0f);
            Vector3 startScale = originalLocalScale * 0.84f;

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                Color startCol = baseColor;
                startCol.a = 0f;
                spriteRenderer.color = startCol;
            }

            transform.localPosition = retractedPos;
            transform.localScale = startScale;

            const float fadeInDur = 0.28f;
            float t = 0f;
            while (t < fadeInDur && !hasDied)
            {
                t += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / fadeInDur));
                transform.localPosition = Vector3.Lerp(retractedPos, originalLocalPos, u);
                float pop = Mathf.Sin(u * Mathf.PI) * 0.05f;
                transform.localScale = Vector3.Lerp(startScale, originalLocalScale, u) * (1f + pop);

                if (spriteRenderer != null)
                {
                    Color c = baseColor;
                    c.a = Mathf.Lerp(0f, baseColor.a, u);
                    spriteRenderer.color = c;
                }
                yield return null;
            }

            if (!hasDied)
            {
                transform.localPosition = originalLocalPos;
                transform.localScale = originalLocalScale;
                if (spriteRenderer != null)
                    spriteRenderer.color = baseColor;
                if (armCollider != null)
                    armCollider.enabled = true;
            }
        }

        tempVisibilityRoutine = null;
    }

    private void HandleDamaged(int amount)
    {
        if (hasDied || isTemporarilyHidden || spriteRenderer == null)
            return;

        hitFlashTimer = 0.12f;
        spriteRenderer.color = new Color(1f, 0.55f, 0.55f, baseColor.a);
    }

    private void HandleHealthChanged(int cur, int max)
    {
        ownerBoss?.NotifyArmHealthChanged(this);
    }

    private void HandleDied()
    {
        if (hasDied)
            return;

        hasDied = true;
        isTemporarilyHidden = false;

        if (tempVisibilityRoutine != null)
        {
            StopCoroutine(tempVisibilityRoutine);
            tempVisibilityRoutine = null;
        }

        transform.localPosition = originalLocalPos;
        transform.localScale = originalLocalScale;

        if (armCollider != null)
            armCollider.enabled = false;

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            spriteRenderer.color = baseColor;
            // Arm_die sprites unflipped face right (matching right side). Flip X for left-side arms.
            spriteRenderer.flipX = isLeftSide;
        }

        if (animator != null)
            animator.SetTrigger("Die");

        ownerBoss?.NotifyArmDied(this);
        StartCoroutine(FinishDieVisualRoutine());
    }

    private IEnumerator FinishDieVisualRoutine()
    {
        yield return new WaitForSeconds(dieAnimDuration);

        if (spriteRenderer != null)
        {
            // Gently fade arm out after Arm_die finishes
            Color c = spriteRenderer.color;
            float fade = 0.28f;
            float t = 0f;
            while (t < fade)
            {
                t += Time.deltaTime;
                c.a = Mathf.Lerp(1f, 0f, Mathf.Clamp01(t / fade));
                spriteRenderer.color = c;
                yield return null;
            }
            spriteRenderer.enabled = false;
        }
    }
}
