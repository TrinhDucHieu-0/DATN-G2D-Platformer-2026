
using System.Collections;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 100;

    [Header("Animator")]
    [SerializeField] private Animator animator;
    [SerializeField] private string hitTrigger = "Hit";
    [SerializeField] private string dieTrigger = "Die";

    [Header("Animation Duration")]
    [SerializeField] private float hitDuration = 0.4f;
    [SerializeField] private float dieDuration = 0.8f;

    [Header("References")]
    [SerializeField] private EnemyPatrolAI enemyAI;

    private int currentHealth;
    private bool isDead;
    private bool isHit;

    private Coroutine hitCoroutine;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsDead => isDead;

    private void Awake()
    {
        currentHealth = maxHealth;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (enemyAI == null)
            enemyAI = GetComponent<EnemyPatrolAI>();
    }

    public void TakeDamage(int damage)
    {
        if (isDead || damage <= 0)
            return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);

        Debug.Log(
            name + " HP: " + currentHealth +
            "/" + maxHealth
        );

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        PlayHit();
    }

    // ================= HIT =================

    private void PlayHit()
    {
        if (isDead)
            return;

        isHit = true;

        if (enemyAI != null)
            enemyAI.SetHitState(true);

        if (animator != null)
        {
            animator.ResetTrigger(hitTrigger);
            animator.SetTrigger(hitTrigger);
        }

        if (hitCoroutine != null)
            StopCoroutine(hitCoroutine);

        hitCoroutine = StartCoroutine(HitRoutine());
    }

    private IEnumerator HitRoutine()
    {
        yield return new WaitForSeconds(hitDuration);

        FinishHit();
    }

    // ANIMATION EVENT: frame cuối animation Hit
    public void HitAnimationEnd()
    {
        if (isDead || !isHit)
            return;

        if (hitCoroutine != null)
        {
            StopCoroutine(hitCoroutine);
            hitCoroutine = null;
        }

        FinishHit();
    }

    private void FinishHit()
    {
        isHit = false;
        hitCoroutine = null;

        if (!isDead && enemyAI != null)
            enemyAI.SetHitState(false);
    }

    // ================= DIE =================

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;
        isHit = false;

        if (hitCoroutine != null)
        {
            StopCoroutine(hitCoroutine);
            hitCoroutine = null;
        }

        if (enemyAI != null)
            enemyAI.Die();

        if (animator != null)
        {
            animator.ResetTrigger(hitTrigger);
            animator.SetTrigger(dieTrigger);
        }

        StartCoroutine(DieRoutine());
    }

    private IEnumerator DieRoutine()
    {
        yield return new WaitForSeconds(dieDuration);

        Destroy(gameObject);
    }
}
