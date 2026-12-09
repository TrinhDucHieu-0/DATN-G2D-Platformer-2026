using UnityEngine;

/// <summary>
/// Full AI state machine for Enemy_Bat synced with Bat-Sleep, Bat-WakeUp, Bat-IdleFly, Bat-Run,
/// Bat-Attack1, Bat-Attack2, Bat-Hurt, and Bat-Die clips.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyBatAI : MonoBehaviour, IEnemyAIController
{
    public enum BatState
    {
        Sleep,
        WakeUp,
        IdleFly,
        Chase,
        Attack,
        Hurt,
        Die
    }

    [Header("Sprite Orientation")]
    [Tooltip("Bat sprites face left by default, so leave false unless the sheet is flipped.")]
    [SerializeField] private bool spriteFacesRight = false;

    [Header("Sleep / Wake")]
    [SerializeField] private bool startsAsleep = true;
    [SerializeField] private float wakeUpRange = 6.5f;
    [SerializeField] private float wakeUpDuration = 0.85f;

    [Header("Patrol & Flight")]
    [SerializeField] private float hoverPatrolRadius = 3f;
    [SerializeField] private float idleFlySpeed = 1.8f;
    [SerializeField] private float chaseSpeed = 4.0f;
    [SerializeField] private float detectionRange = 7.0f;
    [SerializeField] private float loseTargetRange = 9.5f;
    [SerializeField] private float maxChaseDistanceFromSpawn = 11f;
    [SerializeField] private float hoverBobAmplitude = 0.25f;
    [SerializeField] private float hoverBobFrequency = 3.0f;

    [Header("Attacks (Attack1 & Attack2)")]
    [SerializeField] private float attackRange = 1.55f;
    [SerializeField] private float attackCooldown = 1.35f;
    [SerializeField] private int attack1Damage = 10;
    [SerializeField] private int attack2Damage = 16;
    [SerializeField] private float attack1Duration = 0.6f;
    [SerializeField] private float attack2Duration = 0.78f;
    [SerializeField] private float attackHitRadius = 0.85f;
    [SerializeField] private float attackLungeSpeed = 4.5f;
    [SerializeField] private LayerMask playerLayer;

    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private Transform attackPoint;
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    private Rigidbody2D rb;
    private EnemyHealth enemyHealth;

    private BatState currentState;
    private Vector2 homePosition;
    private int patrolDir = 1;
    private float stateTimer;
    private float nextAttackTime;

    private bool useSecondAttackNext;
    private bool currentAttackIsHeavy;
    private bool attackHitApplied;
    private Vector2 attackLungeDir;

    public BatState CurrentState => currentState;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        enemyHealth = GetComponent<EnemyHealth>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (attackPoint == null)
            attackPoint = transform;

        if (playerLayer.value == 0)
            playerLayer = LayerMask.GetMask("Player");

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
    }

    private void Start()
    {
        RefreshSpawnAnchor();
        ResolvePlayer();

        if (startsAsleep)
        {
            EnterState(BatState.Sleep);
        }
        else
        {
            SetAnimatorBool("IsAwake", true);
            EnterState(BatState.IdleFly);
        }
    }

    public void RefreshSpawnAnchor()
    {
        homePosition = transform.position;
        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        if (currentState == BatState.Die)
            return;

        ResolvePlayer();

        if (currentState == BatState.Hurt)
            return;

        stateTimer += Time.deltaTime;

        switch (currentState)
        {
            case BatState.Sleep:
                UpdateSleep();
                break;
            case BatState.WakeUp:
                UpdateWakeUp();
                break;
            case BatState.IdleFly:
                UpdateIdleFly();
                break;
            case BatState.Chase:
                UpdateChase();
                break;
            case BatState.Attack:
                UpdateAttack();
                break;
        }
    }

    private void ResolvePlayer()
    {
        if (player != null)
            return;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            return;
        }

        PlayerKnightController controller = FindFirstObjectByType<PlayerKnightController>();
        if (controller != null)
            player = controller.transform;
    }

    private void EnterState(BatState newState)
    {
        currentState = newState;
        stateTimer = 0f;

        switch (newState)
        {
            case BatState.Sleep:
                rb.linearVelocity = Vector2.zero;
                SetAnimatorBool("IsAwake", false);
                SetAnimatorBool("IsChasing", false);
                break;

            case BatState.WakeUp:
                rb.linearVelocity = Vector2.zero;
                SetAnimatorBool("IsAwake", true);
                SetAnimatorBool("IsChasing", false);
                TriggerAnimator("WakeUp");
                break;

            case BatState.IdleFly:
                SetAnimatorBool("IsAwake", true);
                SetAnimatorBool("IsChasing", false);
                break;

            case BatState.Chase:
                SetAnimatorBool("IsAwake", true);
                SetAnimatorBool("IsChasing", true);
                break;

            case BatState.Attack:
                SetAnimatorBool("IsChasing", false);
                attackHitApplied = false;
                currentAttackIsHeavy = useSecondAttackNext;
                useSecondAttackNext = !useSecondAttackNext;

                Vector2 toTarget = player != null
                    ? ((Vector2)player.position - (Vector2)transform.position).normalized
                    : new Vector2(patrolDir, 0f);
                attackLungeDir = toTarget.sqrMagnitude > 0.01f ? toTarget : Vector2.left;
                FaceDirection(attackLungeDir.x);

                TriggerAnimator(currentAttackIsHeavy ? "Attack2" : "Attack1");
                break;

            case BatState.Hurt:
                SetAnimatorBool("IsAwake", true);
                SetAnimatorBool("IsChasing", false);
                rb.linearVelocity = Vector2.zero;
                break;

            case BatState.Die:
                SetAnimatorBool("IsChasing", false);
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = 2.2f;
                Collider2D col = GetComponent<Collider2D>();
                if (col != null)
                    col.isTrigger = true;
                break;
        }
    }

    private void UpdateSleep()
    {
        rb.linearVelocity = Vector2.zero;

        if (player != null && Vector2.Distance(transform.position, player.position) <= wakeUpRange)
        {
            EnterState(BatState.WakeUp);
        }
    }

    private void UpdateWakeUp()
    {
        rb.linearVelocity = Vector2.down * 0.4f;
        if (stateTimer >= wakeUpDuration)
        {
            if (player != null && Vector2.Distance(transform.position, player.position) <= detectionRange)
                EnterState(BatState.Chase);
            else
                EnterState(BatState.IdleFly);
        }
    }

    private void UpdateIdleFly()
    {
        float left = homePosition.x - hoverPatrolRadius;
        float right = homePosition.x + hoverPatrolRadius;

        if (transform.position.x <= left)
            patrolDir = 1;
        else if (transform.position.x >= right)
            patrolDir = -1;

        float targetY = homePosition.y + Mathf.Sin(Time.time * hoverBobFrequency) * hoverBobAmplitude;
        rb.linearVelocity = new Vector2(patrolDir * idleFlySpeed, (targetY - transform.position.y) * 4f);
        FaceDirection(patrolDir);

        if (player != null && Vector2.Distance(transform.position, player.position) <= detectionRange)
        {
            EnterState(BatState.Chase);
        }
    }

    private void UpdateChase()
    {
        if (player == null)
        {
            EnterState(BatState.IdleFly);
            return;
        }

        float dist = Vector2.Distance(transform.position, player.position);
        float distFromHome = Vector2.Distance(transform.position, homePosition);
        if (dist > loseTargetRange || distFromHome > maxChaseDistanceFromSpawn)
        {
            EnterState(BatState.IdleFly);
            return;
        }

        if (dist <= attackRange && Time.time >= nextAttackTime)
        {
            EnterState(BatState.Attack);
            return;
        }

        Vector2 desiredPos = (Vector2)player.position + new Vector2(0f, 0.35f + Mathf.Sin(Time.time * hoverBobFrequency) * 0.2f);
        Vector2 dir = (desiredPos - (Vector2)transform.position).normalized;
        rb.linearVelocity = dir * chaseSpeed;
        FaceDirection(player.position.x - transform.position.x);
    }

    private void UpdateAttack()
    {
        float duration = currentAttackIsHeavy ? attack2Duration : attack1Duration;
        float hitMoment = duration * 0.48f;

        if (stateTimer < hitMoment)
        {
            rb.linearVelocity = attackLungeDir * (attackLungeSpeed * 0.35f);
        }
        else if (stateTimer < duration * 0.78f)
        {
            rb.linearVelocity = attackLungeDir * attackLungeSpeed;
            if (!attackHitApplied)
                AttackHit();
        }
        else
        {
            rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, Vector2.zero, Time.deltaTime * 10f);
        }

        if (stateTimer >= duration)
        {
            FinishAttack();
        }
    }

    // Can also be invoked from an Animation Event on Bat-Attack1 / Bat-Attack2
    public void AttackHit()
    {
        if (currentState != BatState.Attack || attackHitApplied)
            return;

        Transform point = attackPoint != null ? attackPoint : transform;
        Collider2D[] hits = Physics2D.OverlapCircleAll(point.position, attackHitRadius, playerLayer);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;

            PlayerHealth health = hits[i].GetComponent<PlayerHealth>() ?? hits[i].GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                int damage = currentAttackIsHeavy ? attack2Damage : attack1Damage;
                health.TakeDamage(damage);
                attackHitApplied = true;
                return;
            }
        }
    }

    // Can also be invoked from an Animation Event at end of Bat-Attack1 / Bat-Attack2
    public void AttackAnimationEnd()
    {
        if (currentState == BatState.Attack)
            FinishAttack();
    }

    private void FinishAttack()
    {
        nextAttackTime = Time.time + attackCooldown;

        if (player != null && Vector2.Distance(transform.position, player.position) <= loseTargetRange)
            EnterState(BatState.Chase);
        else
            EnterState(BatState.IdleFly);
    }

    public void SetHitState(bool isHit)
    {
        if (currentState == BatState.Die)
            return;

        if (isHit)
        {
            EnterState(BatState.Hurt);
        }
        else if (currentState == BatState.Hurt)
        {
            if (player != null && Vector2.Distance(transform.position, player.position) <= loseTargetRange)
                EnterState(BatState.Chase);
            else
                EnterState(BatState.IdleFly);
        }
    }

    public void Die()
    {
        if (currentState == BatState.Die)
            return;

        EnterState(BatState.Die);
    }

    private void FaceDirection(float xDir)
    {
        if (Mathf.Abs(xDir) < 0.01f)
            return;

        bool facingRight = xDir > 0f;
        if (spriteRenderer != null)
            spriteRenderer.flipX = spriteFacesRight ? !facingRight : facingRight;

        if (attackPoint != null && attackPoint != transform)
        {
            Vector3 localPos = attackPoint.localPosition;
            localPos.x = Mathf.Abs(localPos.x) * (facingRight ? 1f : -1f);
            attackPoint.localPosition = localPos;
        }
    }

    private void SetAnimatorBool(string param, bool value)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetBool(param, value);
    }

    private void TriggerAnimator(string param)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.ResetTrigger(param);
            animator.SetTrigger(param);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = Application.isPlaying ? (Vector3)homePosition : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(center, hoverPatrolRadius);

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, wakeUpRange);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.red;
        Transform point = attackPoint != null ? attackPoint : transform;
        Gizmos.DrawWireSphere(point.position, attackHitRadius);
    }
}
