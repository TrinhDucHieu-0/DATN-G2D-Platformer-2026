using UnityEngine;

/// <summary>
/// Full flying monster state machine for Enemy_fly:
/// Idle/Fly Patrol -> Chase above Player -> AttackSmashStart (Windup) -> AttackSmashLoop (Dive/Swoop) -> SmashEnd (Recover) -> Patrol/Chase.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyFlyAI : MonoBehaviour, IEnemyAIController
{
    public enum FlyState
    {
        Patrol,
        Chase,
        DiveWindup,
        DiveAttack,
        DiveRecover,
        Hurt,
        Die
    }

    [Header("Sprite Orientation")]
    [Tooltip("Enemy_fly art looks left by default, so leave false unless sprite is flipped in asset.")]
    [SerializeField] private bool spriteFacesRight = false;

    [Header("Patrol & Hover")]
    [SerializeField] private float patrolWidth = 4f;
    [SerializeField] private float patrolSpeed = 2.2f;
    [SerializeField] private float hoverAmplitude = 0.35f;
    [SerializeField] private float hoverFrequency = 2.2f;

    [Header("Detection & Chase")]
    [SerializeField] private Transform player;
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private float detectionRange = 8.5f;
    [SerializeField] private float loseTargetRange = 12f;
    [SerializeField] private float chaseSpeed = 3.8f;
    [SerializeField] private float chaseHoverHeight = 2.2f;

    [Header("Dive / Swoop Attack")]
    [SerializeField] private float diveTriggerRange = 6.2f;
    [SerializeField] private float diveCooldown = 2.3f;
    [SerializeField] private float diveWindupDuration = 0.55f;
    [SerializeField] private float diveSpeed = 11.5f;
    [SerializeField] private float maxDiveDuration = 0.95f;
    [SerializeField] private float diveRecoverDuration = 0.5f;
    [SerializeField] private float diveOvershootDistance = 0.8f;
    [SerializeField] private int diveDamage = 15;
    [SerializeField] private float diveHitRadius = 0.65f;
    [SerializeField] private LayerMask obstacleLayer;

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform hitPoint;

    private Rigidbody2D rb;
    private EnemyHealth enemyHealth;

    private FlyState currentState = FlyState.Patrol;
    private FlyState stateBeforeHurt = FlyState.Patrol;

    private Vector2 spawnPosition;
    private int patrolDirection = 1;
    private float stateTimer;
    private float nextDiveTime;
    private Vector2 diveTargetPosition;
    private Vector2 diveDirection;
    private bool hasDealtDiveDamage;

    public FlyState CurrentState => currentState;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        enemyHealth = GetComponent<EnemyHealth>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (hitPoint == null)
            hitPoint = transform;

        if (playerLayer.value == 0)
            playerLayer = LayerMask.GetMask("Player");

        if (obstacleLayer.value == 0)
            obstacleLayer = LayerMask.GetMask("Grounded", "Default");

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
    }

    private void Start()
    {
        RefreshSpawnAnchor();
        ResolvePlayer();
        EnterState(FlyState.Patrol);
    }

    public void RefreshSpawnAnchor()
    {
        spawnPosition = transform.position;
        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        if (currentState == FlyState.Die)
            return;

        ResolvePlayer();

        if (currentState == FlyState.Hurt)
        {
            UpdateAnimatorParameters();
            return;
        }

        stateTimer += Time.deltaTime;

        switch (currentState)
        {
            case FlyState.Patrol:
                UpdatePatrol();
                break;
            case FlyState.Chase:
                UpdateChase();
                break;
            case FlyState.DiveWindup:
                UpdateDiveWindup();
                break;
            case FlyState.DiveAttack:
                UpdateDiveAttack();
                break;
            case FlyState.DiveRecover:
                UpdateDiveRecover();
                break;
        }

        UpdateAnimatorParameters();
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

    private void EnterState(FlyState newState)
    {
        currentState = newState;
        stateTimer = 0f;

        switch (newState)
        {
            case FlyState.Patrol:
                SetAnimatorBool("IsDiving", false);
                break;

            case FlyState.Chase:
                SetAnimatorBool("IsDiving", false);
                break;

            case FlyState.DiveWindup:
                rb.linearVelocity = Vector2.up * 0.8f;
                hasDealtDiveDamage = false;
                LockDiveTarget();
                SetAnimatorBool("IsDiving", false);
                TriggerAnimator("DiveStart");
                break;

            case FlyState.DiveAttack:
                hasDealtDiveDamage = false;
                SetAnimatorBool("IsDiving", true);
                rb.linearVelocity = diveDirection * diveSpeed;
                break;

            case FlyState.DiveRecover:
                SetAnimatorBool("IsDiving", false);
                TriggerAnimator("DiveEnd");
                nextDiveTime = Time.time + diveCooldown;
                rb.linearVelocity = new Vector2(diveDirection.x * patrolSpeed, chaseSpeed * 0.9f);
                break;

            case FlyState.Hurt:
                SetAnimatorBool("IsDiving", false);
                rb.linearVelocity = Vector2.zero;
                break;

            case FlyState.Die:
                SetAnimatorBool("IsDiving", false);
                SetAnimatorBool("IsMoving", false);
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = 2f;
                Collider2D col = GetComponent<Collider2D>();
                if (col != null)
                    col.isTrigger = true;
                break;
        }
    }

    private void UpdatePatrol()
    {
        float leftBound = spawnPosition.x - patrolWidth * 0.5f;
        float rightBound = spawnPosition.x + patrolWidth * 0.5f;

        if (transform.position.x <= leftBound)
            patrolDirection = 1;
        else if (transform.position.x >= rightBound)
            patrolDirection = -1;

        float targetY = spawnPosition.y + Mathf.Sin(Time.time * hoverFrequency) * hoverAmplitude;
        float vy = (targetY - transform.position.y) * 4f;
        rb.linearVelocity = new Vector2(patrolDirection * patrolSpeed, vy);
        FaceDirection(patrolDirection);

        if (player != null && Vector2.Distance(transform.position, player.position) <= detectionRange)
        {
            EnterState(FlyState.Chase);
        }
    }

    private void UpdateChase()
    {
        if (player == null)
        {
            EnterState(FlyState.Patrol);
            return;
        }

        float dist = Vector2.Distance(transform.position, player.position);
        if (dist > loseTargetRange)
        {
            EnterState(FlyState.Patrol);
            return;
        }

        Vector2 hoverGoal = new Vector2(
            player.position.x,
            player.position.y + chaseHoverHeight + Mathf.Sin(Time.time * hoverFrequency) * (hoverAmplitude * 0.6f)
        );
        Vector2 toGoal = hoverGoal - (Vector2)transform.position;
        Vector2 moveDir = toGoal.sqrMagnitude > 0.04f ? toGoal.normalized : Vector2.zero;

        rb.linearVelocity = moveDir * chaseSpeed;

        float xDiff = player.position.x - transform.position.x;
        if (Mathf.Abs(xDiff) > 0.1f)
            FaceDirection(xDiff);

        if (dist <= diveTriggerRange && Time.time >= nextDiveTime)
        {
            EnterState(FlyState.DiveWindup);
        }
    }

    private void LockDiveTarget()
    {
        if (player != null)
        {
            Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
            diveDirection = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : Vector2.down;
            diveTargetPosition = (Vector2)player.position + diveDirection * diveOvershootDistance;
            FaceDirection(toPlayer.x);
        }
        else
        {
            diveDirection = Vector2.down;
            diveTargetPosition = (Vector2)transform.position + Vector2.down * 3f;
        }
    }

    private void UpdateDiveWindup()
    {
        // Track player slightly during early windup so fast moving players remain targetable
        if (player != null && stateTimer < diveWindupDuration * 0.55f)
            LockDiveTarget();

        rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, new Vector2(-diveDirection.x * 0.7f, 0.9f), Time.deltaTime * 6f);

        if (stateTimer >= diveWindupDuration)
        {
            EnterState(FlyState.DiveAttack);
        }
    }

    private void UpdateDiveAttack()
    {
        rb.linearVelocity = diveDirection * diveSpeed;

        CheckDiveHitPlayer();

        bool reachedTarget = Vector2.Dot(diveTargetPosition - (Vector2)transform.position, diveDirection) <= 0.15f;
        bool hitWallOrFloor = Physics2D.OverlapCircle(hitPoint.position, diveHitRadius * 0.6f, obstacleLayer) != null;

        if (reachedTarget || hitWallOrFloor || stateTimer >= maxDiveDuration)
        {
            EnterState(FlyState.DiveRecover);
        }
    }

    private void UpdateDiveRecover()
    {
        float targetY = (player != null ? player.position.y + chaseHoverHeight : spawnPosition.y);
        float verticalVel = transform.position.y < targetY ? chaseSpeed * 1.15f : 0.4f;
        float horizontalVel = (player != null ? Mathf.Sign(player.position.x - transform.position.x) : patrolDirection) * patrolSpeed * 0.7f;
        rb.linearVelocity = new Vector2(horizontalVel, verticalVel);

        if (stateTimer >= diveRecoverDuration)
        {
            if (player != null && Vector2.Distance(transform.position, player.position) <= loseTargetRange)
                EnterState(FlyState.Chase);
            else
                EnterState(FlyState.Patrol);
        }
    }

    private void CheckDiveHitPlayer()
    {
        if (hasDealtDiveDamage)
            return;

        Collider2D[] hits = Physics2D.OverlapCircleAll(hitPoint.position, diveHitRadius, playerLayer);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;

            PlayerHealth health = hits[i].GetComponent<PlayerHealth>() ?? hits[i].GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                health.TakeDamage(diveDamage);
                hasDealtDiveDamage = true;
                EnterState(FlyState.DiveRecover);
                return;
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryDealContactDiveDamage(other.gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryDealContactDiveDamage(collision.gameObject);
        if (currentState == FlyState.DiveAttack)
            EnterState(FlyState.DiveRecover);
    }

    private void TryDealContactDiveDamage(GameObject other)
    {
        if (currentState != FlyState.DiveAttack || hasDealtDiveDamage || other == null)
            return;

        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerHealth>() == null)
            return;

        PlayerHealth health = other.GetComponent<PlayerHealth>() ?? other.GetComponentInParent<PlayerHealth>();
        if (health != null)
        {
            health.TakeDamage(diveDamage);
            hasDealtDiveDamage = true;
            EnterState(FlyState.DiveRecover);
        }
    }

    // Optional Animation Events if placed on clips
    public void OnDiveWindupComplete()
    {
        if (currentState == FlyState.DiveWindup)
            EnterState(FlyState.DiveAttack);
    }

    public void OnDiveHitFrame()
    {
        if (currentState == FlyState.DiveAttack)
            CheckDiveHitPlayer();
    }

    public void OnDiveRecoverEnd()
    {
        if (currentState == FlyState.DiveRecover)
        {
            if (player != null && Vector2.Distance(transform.position, player.position) <= loseTargetRange)
                EnterState(FlyState.Chase);
            else
                EnterState(FlyState.Patrol);
        }
    }

    public void SetHitState(bool isHit)
    {
        if (currentState == FlyState.Die)
            return;

        if (isHit)
        {
            if (currentState != FlyState.Hurt)
                stateBeforeHurt = currentState == FlyState.DiveAttack || currentState == FlyState.DiveWindup
                    ? FlyState.Chase
                    : currentState;
            EnterState(FlyState.Hurt);
        }
        else if (currentState == FlyState.Hurt)
        {
            FlyState resume = (player != null && Vector2.Distance(transform.position, player.position) <= loseTargetRange)
                ? FlyState.Chase
                : (stateBeforeHurt == FlyState.Hurt ? FlyState.Patrol : stateBeforeHurt);
            EnterState(resume);
        }
    }

    public void Die()
    {
        if (currentState == FlyState.Die)
            return;

        EnterState(FlyState.Die);
    }

    private void FaceDirection(float xDir)
    {
        if (Mathf.Abs(xDir) < 0.01f)
            return;

        bool facingRight = xDir > 0f;
        if (spriteRenderer != null)
            spriteRenderer.flipX = spriteFacesRight ? !facingRight : facingRight;
    }

    private void UpdateAnimatorParameters()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        float speed = rb != null ? rb.linearVelocity.magnitude : 0f;
        SetAnimatorFloat("Speed", speed);
        SetAnimatorBool("IsMoving", speed > 0.15f);
    }

    private void SetAnimatorFloat(string param, float value)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetFloat(param, value);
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
        Vector3 center = Application.isPlaying ? (Vector3)spawnPosition : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(center + Vector3.left * (patrolWidth * 0.5f), center + Vector3.right * (patrolWidth * 0.5f));

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, diveTriggerRange);

        Gizmos.color = Color.red;
        Transform hp = hitPoint != null ? hitPoint : transform;
        Gizmos.DrawWireSphere(hp.position, diveHitRadius);
    }
}
