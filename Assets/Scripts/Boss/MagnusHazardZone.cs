using System.Collections;
using UnityEngine;

/// <summary>
/// Frame-accurate VFX hazard zone for Boss Magnus (Attack2 Fire Pillars & Ultimate Divine Beams / Nova):
/// Phase 1: Floor telegraph warning (0 damage).
/// Phase 2: Plays VFX sprite frames and activates OverlapBox damage ONLY during the active strike window.
/// Phase 3: Fades/finishes safely with zero linger hitboxes.
/// </summary>
public class MagnusHazardZone : MonoBehaviour
{
    private Sprite[] vfxFrames;
    private float vfxFrameRate = 24f;
    private Vector3 vfxScale = Vector3.one;
    private Color vfxTint = Color.white;

    private float telegraphDuration = 0.4f;
    private float activeDelayAfterVfx = 0.10f;
    private float activeDamageDuration = 0.28f;

    private Vector2 hitboxSize = new Vector2(1.4f, 4.0f);
    private Vector2 hitboxOffset = new Vector2(0f, 1.8f);
    private int damage = 20;
    private LayerMask playerLayer;
    private bool useCircleCheck;
    private float circleRadius = 3.5f;

    private bool hasHitPlayer;
    private GameObject telegraphObj;

    public void ConfigureBox(
        Sprite[] frames,
        float frameRate,
        Vector3 scale,
        Color tint,
        Color telegraphColor,
        float telegraphTime,
        float hitDelay,
        float hitDuration,
        Vector2 boxSize,
        Vector2 boxOffset,
        int hitDamage,
        LayerMask targetLayer)
    {
        vfxFrames = frames;
        vfxFrameRate = frameRate;
        vfxScale = scale;
        vfxTint = tint;
        telegraphDuration = Mathf.Max(0.05f, telegraphTime);
        activeDelayAfterVfx = Mathf.Max(0f, hitDelay);
        activeDamageDuration = Mathf.Max(0.05f, hitDuration);
        hitboxSize = boxSize;
        hitboxOffset = boxOffset;
        damage = hitDamage;
        playerLayer = targetLayer.value != 0 ? targetLayer : LayerMask.GetMask("Player");
        useCircleCheck = false;

        StartCoroutine(RunRoutine(telegraphColor));
    }

    public void ConfigureNovaCircle(
        Sprite[] frames,
        float frameRate,
        Vector3 scale,
        Color tint,
        Color telegraphColor,
        float telegraphTime,
        float hitDelay,
        float hitDuration,
        float radius,
        int hitDamage,
        LayerMask targetLayer)
    {
        vfxFrames = frames;
        vfxFrameRate = frameRate;
        vfxScale = scale;
        vfxTint = tint;
        telegraphDuration = Mathf.Max(0.05f, telegraphTime);
        activeDelayAfterVfx = Mathf.Max(0f, hitDelay);
        activeDamageDuration = Mathf.Max(0.05f, hitDuration);
        circleRadius = Mathf.Max(0.5f, radius);
        damage = hitDamage;
        playerLayer = targetLayer.value != 0 ? targetLayer : LayerMask.GetMask("Player");
        useCircleCheck = true;

        StartCoroutine(RunRoutine(telegraphColor));
    }

    private IEnumerator RunRoutine(Color telegraphColor)
    {
        SpawnTelegraph(telegraphColor);
        yield return new WaitForSeconds(telegraphDuration);

        if (telegraphObj != null)
            Destroy(telegraphObj);

        float vfxDuration = PlayVfxObject();

        if (activeDelayAfterVfx > 0f)
            yield return new WaitForSeconds(activeDelayAfterVfx);

        float hitEnd = Time.time + activeDamageDuration;
        while (Time.time < hitEnd && !hasHitPlayer)
        {
            CheckHit();
            yield return null;
        }

        float remainingVfx = Mathf.Max(0.15f, vfxDuration - activeDelayAfterVfx - activeDamageDuration);
        yield return new WaitForSeconds(remainingVfx);

        Destroy(gameObject);
    }

    private void SpawnTelegraph(Color telegraphColor)
    {
        telegraphObj = new GameObject("HazardTelegraph");
        telegraphObj.transform.SetParent(transform, false);
        float width = useCircleCheck ? circleRadius * 2f : hitboxSize.x;
        telegraphObj.transform.localPosition = new Vector3(hitboxOffset.x, 0.08f, 0f);
        telegraphObj.transform.localScale = new Vector3(width, 0.22f, 1f);

        SpriteRenderer sr = telegraphObj.AddComponent<SpriteRenderer>();
        sr.sprite = PuzzleUIFactory.GetWhiteSprite();
        sr.color = telegraphColor;
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 5;
    }

    private float PlayVfxObject()
    {
        if (vfxFrames == null || vfxFrames.Length == 0)
            return 0.5f;

        GameObject vfxObj = new GameObject("HazardVFX");
        vfxObj.transform.SetParent(transform, false);
        vfxObj.transform.localPosition = useCircleCheck
            ? new Vector3(hitboxOffset.x, hitboxOffset.y, 0f)
            : new Vector3(hitboxOffset.x, hitboxSize.y * 0.45f, 0f);
        vfxObj.transform.localScale = vfxScale;

        int sortingLayerId = SortingLayer.NameToID("Player");
        VfxSpritePlayer vfx = vfxObj.AddComponent<VfxSpritePlayer>();
        vfx.Play(
            vfxFrames,
            frameRate: vfxFrameRate,
            shouldLoop: false,
            autoDestroy: true,
            tint: vfxTint,
            flipX: false,
            sortingLayerId: sortingLayerId,
            sortingOrder: 8
        );

        return vfxFrames.Length / Mathf.Max(1f, vfxFrameRate);
    }

    private void CheckHit()
    {
        if (hasHitPlayer)
            return;

        Collider2D[] hits;
        if (useCircleCheck)
        {
            Vector2 center = (Vector2)transform.position + hitboxOffset;
            hits = Physics2D.OverlapCircleAll(center, circleRadius, playerLayer);
        }
        else
        {
            Vector2 center = (Vector2)transform.position + hitboxOffset;
            hits = Physics2D.OverlapBoxAll(center, hitboxSize, 0f, playerLayer);
        }

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;

            PlayerHealth health = hits[i].GetComponent<PlayerHealth>() ?? hits[i].GetComponentInParent<PlayerHealth>();
            if (health != null && !health.IsDead)
            {
                health.TakeDamage(damage);
                hasHitPlayer = true;
                return;
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.85f);
        Vector3 center = transform.position + (Vector3)hitboxOffset;
        if (useCircleCheck)
            Gizmos.DrawWireSphere(center, circleRadius);
        else
            Gizmos.DrawWireCube(center, hitboxSize);
    }
}
