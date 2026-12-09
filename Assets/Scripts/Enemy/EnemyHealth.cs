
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
    [SerializeField] private bool destroyOnDie = true;
    [SerializeField] private bool allowHitStun = true;

    [Header("Anti-Push Physics")]
    [SerializeField] private bool preventPlayerPush = true;
    [SerializeField] private bool passThroughOtherEnemies = true;
    [SerializeField] private float antiPushMass = 250f;

    private static readonly System.Collections.Generic.List<EnemyHealth> activeEnemies =
        new System.Collections.Generic.List<EnemyHealth>();

    private float damageMultiplier = 1f;
    private bool isInvulnerable;
    private IEnemyAIController aiController;

    public static System.Collections.Generic.IReadOnlyList<EnemyHealth> ActiveEnemies => activeEnemies;

    public static event System.Action<EnemyHealth> OnAnyEnemyDied;

    public event System.Action<int, int> OnHealthChanged;
    public event System.Action<int> OnDamaged;
    public event System.Action OnAttackBlocked;
    public event System.Action OnDied;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsDead => isDead;
    public bool IsInvulnerable => isInvulnerable;

    public void SetAllowHitStun(bool value) => allowHitStun = value;
    public void SetDestroyOnDie(bool value) => destroyOnDie = value;
    public void SetInvulnerable(bool value) => isInvulnerable = value;
    public void SetDamageMultiplier(float multiplier) => damageMultiplier = Mathf.Clamp(multiplier, 0f, 5f);

    private IEnemyAIController ResolveAIController()
    {
        if (aiController == null)
            aiController = enemyAI != null ? enemyAI : GetComponent<IEnemyAIController>();

        return aiController;
    }

    private int currentHealth;
    private bool isDead;
    private bool isHit;

    private Coroutine hitCoroutine;
    private Coroutine dieCoroutine;

    private void Awake()
    {
        currentHealth = maxHealth;

        if (preventPlayerPush)
            ExcludePlayerFromBodyCollisions();

        if (passThroughOtherEnemies)
            ExcludeEnemyLayerFromBodyCollisions();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (enemyAI == null)
            enemyAI = GetComponent<EnemyPatrolAI>();

        ResolveAIController();
    }

    private void Start()
    {
        if (preventPlayerPush)
            IgnorePlayerNonTriggerColliders();

        if (passThroughOtherEnemies)
            IgnoreOtherEnemyColliders();
    }

    private void ExcludeEnemyLayerFromBodyCollisions()
    {
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer < 0)
            return;

        int enemyLayerMask = 1 << enemyLayer;
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] == null || colliders[i].isTrigger)
                continue;

            LayerMask excludedLayers = colliders[i].excludeLayers;
            excludedLayers.value |= enemyLayerMask;
            colliders[i].excludeLayers = excludedLayers;
        }
    }

    private void IgnoreOtherEnemyColliders()
    {
        Collider2D[] myCols = GetComponentsInChildren<Collider2D>(true);
        for (int a = 0; a < activeEnemies.Count; a++)
        {
            EnemyHealth other = activeEnemies[a];
            if (other == null || other == this || !other.passThroughOtherEnemies)
                continue;

            Collider2D[] otherCols = other.GetComponentsInChildren<Collider2D>(true);
            for (int m = 0; m < myCols.Length; m++)
            {
                if (myCols[m] == null || myCols[m].isTrigger)
                    continue;

                for (int o = 0; o < otherCols.Length; o++)
                {
                    if (otherCols[o] == null || otherCols[o].isTrigger)
                        continue;

                    Physics2D.IgnoreCollision(myCols[m], otherCols[o], true);
                }
            }
        }
    }

    private void ExcludePlayerFromBodyCollisions()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic && rb.gravityScale > 0f)
            rb.mass = Mathf.Max(rb.mass, antiPushMass);

        int playerLayer = LayerMask.NameToLayer("Player");
        if (playerLayer < 0)
            return;

        int playerLayerMask = 1 << playerLayer;
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] == null || colliders[i].isTrigger)
                continue;

            LayerMask excludedLayers = colliders[i].excludeLayers;
            excludedLayers.value |= playerLayerMask;
            colliders[i].excludeLayers = excludedLayers;
        }
    }

    private void IgnorePlayerNonTriggerColliders()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null)
            return;

        Collider2D[] playerCols = playerObj.GetComponentsInChildren<Collider2D>(true);
        Collider2D[] enemyCols = GetComponentsInChildren<Collider2D>(true);

        for (int e = 0; e < enemyCols.Length; e++)
        {
            if (enemyCols[e] == null || enemyCols[e].isTrigger)
                continue;

            for (int p = 0; p < playerCols.Length; p++)
            {
                if (playerCols[p] == null || playerCols[p].isTrigger)
                    continue;

                Physics2D.IgnoreCollision(enemyCols[e], playerCols[p], true);
            }
        }
    }

    private void OnEnable()
    {
        if (!activeEnemies.Contains(this))
            activeEnemies.Add(this);

        if (passThroughOtherEnemies)
            IgnoreOtherEnemyColliders();

        if (isDead)
        {
            if (destroyOnDie)
                dieCoroutine = StartCoroutine(DieRoutine());
            return;
        }

        if (isHit)
            hitCoroutine = StartCoroutine(HitRoutine());
    }

    private void OnDisable()
    {
        activeEnemies.Remove(this);

        if (hitCoroutine != null)
        {
            StopCoroutine(hitCoroutine);
            hitCoroutine = null;
        }

        if (dieCoroutine != null)
        {
            StopCoroutine(dieCoroutine);
            dieCoroutine = null;
        }
    }

    public void Configure(int newMaxHealth, float newHitDuration, float newDieDuration, bool newDestroyOnDie = true, bool newAllowHitStun = true)
    {
        maxHealth = Mathf.Max(1, newMaxHealth);
        currentHealth = maxHealth;
        hitDuration = Mathf.Max(0.05f, newHitDuration);
        dieDuration = Mathf.Max(0.1f, newDieDuration);
        destroyOnDie = newDestroyOnDie;
        allowHitStun = newAllowHitStun;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void ResetEnemy()
    {
        StopAllCoroutines();
        isDead = false;
        isHit = false;
        hitCoroutine = null;
        dieCoroutine = null;
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void TakeDamage(int damage)
    {
        if (isDead || damage <= 0)
            return;

        if (isInvulnerable)
        {
            Debug.Log($"{name} blocked incoming attack ({damage} dmg)!");
            OnAttackBlocked?.Invoke();
            return;
        }

        int finalDamage = Mathf.Max(1, Mathf.RoundToInt(damage * damageMultiplier));
        currentHealth -= finalDamage;
        currentHealth = Mathf.Max(currentHealth, 0);

        Debug.Log(
            name + " HP: " + currentHealth +
            "/" + maxHealth
        );

        OnDamaged?.Invoke(finalDamage);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        if (allowHitStun)
            PlayHit();
    }

    // ================= HIT =================

    private void PlayHit()
    {
        if (isDead)
            return;

        isHit = true;

        IEnemyAIController controller = ResolveAIController();
        if (controller != null)
            controller.SetHitState(true);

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

        IEnemyAIController controller = ResolveAIController();
        if (!isDead && controller != null)
            controller.SetHitState(false);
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

        IEnemyAIController controller = ResolveAIController();
        if (controller != null)
            controller.Die();

        if (animator != null)
        {
            animator.ResetTrigger(hitTrigger);
            animator.SetTrigger(dieTrigger);
        }

        OnDied?.Invoke();
        OnAnyEnemyDied?.Invoke(this);
        dieCoroutine = StartCoroutine(DieRoutine());
    }

    private IEnumerator DieRoutine()
    {
        yield return new WaitForSeconds(dieDuration);

        if (destroyOnDie)
            Destroy(gameObject);
    }
}
