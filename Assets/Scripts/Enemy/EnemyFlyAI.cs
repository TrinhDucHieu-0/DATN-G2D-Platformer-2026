using UnityEngine;

/// <summary>
/// Smooth flying monster state machine for Enemy_fly:
/// Patrol (eased horizontal cruise + bob + tilt) -> Chase (diagonal swoop perch + obstacle/separation steering)
/// -> DiveWindup (coil & aim) -> DiveAttack (accelerated swoop/smash) -> DiveRecover (impact squash + arc lift-off).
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
    [SerializeField] private float patrolWidth = 4.2f;
    [SerializeField] private float patrolSpeed = 2.3f;
    [SerializeField] private float hoverAmplitude = 0f;
    [SerializeField] private float hoverFrequency = 2.0f;

    [Header("Detection & Smooth Chase")]
    [SerializeField] private Transform player;
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private float detectionRange = 7.0f;
    [SerializeField] private float loseTargetRange = 9.5f;
    [SerializeField] private float maxChaseDistanceFromSpawn = 10.5f;
    [SerializeField] private float chaseSpeed = 4.0f;
    [SerializeField] private float chaseHoverHeight = 2.4f;
    [SerializeField] private float chaseStandoffX = 1.85f;
    [SerializeField] private float steeringSmoothing = 8.5f;
    [SerializeField] private float enemySeparationRadius = 1.4f;
    [SerializeField] private float enemySeparationStrength = 2.4f;

    [Header("Dive / Swoop Attack")]
    [SerializeField] private float diveTriggerRange = 6.2f;
    [SerializeField] private float diveCooldown = 2.2f;
    [SerializeField] private float diveWindupDuration = 0.62f;
    [SerializeField] private float diveSpeed = 12.5f;
    [SerializeField] private float maxDiveDuration = 0.90f;
    [SerializeField] private float diveRecoverDuration = 0.58f;
    [SerializeField] private float smashPauseDuration = 0.20f;
    [SerializeField] private float diveOvershootDistance = 0.65f;
    [SerializeField] private int diveDamage = 15;
    [SerializeField] private float diveHitRadius = 0.72f;
    [SerializeField] private LayerMask obstacleLayer;

    [Header("Visual Polish")]
    [SerializeField] private bool enableVelocityTilt = false;
    [SerializeField] private float maxMoveTiltDegrees = 0f;
    [SerializeField] private float maxDiveTiltDegrees = 0f;

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform hitPoint;

    private Rigidbody2D rb;
    private EnemyHealth enemyHealth;
    private Transform visualTransform;

    private FlyState currentState = FlyState.Patrol;
    private FlyState stateBeforeHurt = FlyState.Patrol;

    private Vector2 spawnPosition;
    private int patrolDirection = 1;
    private int facingSign = -1;
    private int currentApproachSide = -1;
    private float stateTimer;
    private float nextDiveTime;
    private float hoverPhaseOffset;
    private Vector2 desiredVelocity;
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

        visualTransform = spriteRenderer != null ? spriteRenderer.transform : transform;

        if (hitPoint == null)
            hitPoint = transform;

        if (playerLayer.value == 0)
            playerLayer = LayerMask.GetMask("Player");

        if (obstacleLayer.value == 0)
            obstacleLayer = LayerMask.GetMask("Grounded");

        hoverPhaseOffset = (Mathf.Abs(GetInstanceID()) % 97) * 0.13f;

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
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
        desiredVelocity = Vector2.zero;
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
            desiredVelocity = Vector2.zero;
            UpdateVisualTilt(0f, 12f);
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

    private void FixedUpdate()
    {
        if (currentState == FlyState.Die)
            return;

        float accelRate = GetCurrentAccelRate();
        rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, desiredVelocity, 1f - Mathf.Exp(-accelRate * Time.fixedDeltaTime));
    }

    private float GetCurrentAccelRate()
    {
        switch (currentState)
        {
            case FlyState.DiveAttack:
                return 24f;
            case FlyState.DiveRecover:
                return stateTimer < smashPauseDuration ? 22f : 10f;
            case FlyState.DiveWindup:
                return 10f;
            case FlyState.Hurt:
                return 18f;
            default:
                return steeringSmoothing;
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
                if (player != null)
                    currentApproachSide = transform.position.x <= player.position.x ? -1 : 1;
                break;

            case FlyState.DiveWindup:
                hasDealtDiveDamage = false;
                LockDiveTarget();
                desiredVelocity = new Vector2(-diveDirection.x * 1.1f, 1.8f);
                SetAnimatorBool("IsDiving", false);
                TriggerAnimator("DiveStart");
                break;

            case FlyState.DiveAttack:
                hasDealtDiveDamage = false;
                SetAnimatorBool("IsDiving", true);
                desiredVelocity = diveDirection * Mathf.Max(4.5f, diveSpeed * 0.45f);
                break;

            case FlyState.DiveRecover:
                SetAnimatorBool("IsDiving", false);
                TriggerAnimator("DiveEnd");
                nextDiveTime = Time.time + diveCooldown;
                desiredVelocity = Vector2.zero;
                if (rb != null)
                    rb.linearVelocity *= 0.25f;
                break;

            case FlyState.Hurt:
                SetAnimatorBool("IsDiving", false);
                desiredVelocity = Vector2.zero;
                if (rb != null)
                    rb.linearVelocity = Vector2.zero;
                break;

            case FlyState.Die:
                SetAnimatorBool("IsDiving", false);
                SetAnimatorBool("IsMoving", false);
                desiredVelocity = Vector2.zero;
                if (rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                    rb.gravityScale = 2f;
                }
                UpdateVisualTilt(0f, 100f);
                Collider2D col = GetComponent<Collider2D>();
                if (col != null)
                    col.isTrigger = true;
                break;
        }
    }

    private void UpdatePatrol()
    {
        float halfPatrol = patrolWidth * 0.5f;
        float leftBound = spawnPosition.x - halfPatrol;
        float rightBound = spawnPosition.x + halfPatrol;

        if (transform.position.x <= leftBound)
            patrolDirection = 1;
        else if (transform.position.x >= rightBound)
            patrolDirection = -1;

        float distAhead = patrolDirection > 0
            ? Mathf.Max(0f, rightBound - transform.position.x)
            : Mathf.Max(0f, transform.position.x - leftBound);
        float edgeEase = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(distAhead / 0.85f));

        float targetY = spawnPosition.y + (hoverAmplitude > 0.001f ? Mathf.Sin(Time.time * hoverFrequency + hoverPhaseOffset) * hoverAmplitude : 0f);
        float vy = Mathf.Clamp((targetY - transform.position.y) * 3.4f, -patrolSpeed, patrolSpeed);

        desiredVelocity = new Vector2(patrolDirection * patrolSpeed * edgeEase, vy) + ComputeSeparationVelocity();
        FaceDirection(patrolDirection);
        UpdateVelocityTilt(maxMoveTiltDegrees, 8f);

        if (player != null && Vector2.Distance(transform.position, player.position) <= detectionRange &&
            Vector2.Distance(player.position, spawnPosition) <= maxChaseDistanceFromSpawn)
            EnterState(FlyState.Chase);
    }

    private void UpdateChase()
    {
        if (player == null)
        {
            EnterState(FlyState.Patrol);
            return;
        }

        float dist = Vector2.Distance(transform.position, player.position);
        float distFromHome = Vector2.Distance(transform.position, spawnPosition);
        if (dist > loseTargetRange || distFromHome > maxChaseDistanceFromSpawn)
        {
            EnterState(FlyState.Patrol);
            return;
        }

        // Stick to our current approach flank until player decisively crosses over
        float dxFromPlayer = transform.position.x - player.position.x;
        if (Mathf.Abs(dxFromPlayer) > 0.65f)
            currentApproachSide = dxFromPlayer < 0f ? -1 : 1;

        float bob = hoverAmplitude > 0.001f ? Mathf.Sin(Time.time * hoverFrequency + hoverPhaseOffset) * (hoverAmplitude * 0.55f) : 0f;
        Vector2 perchGoal = new Vector2(
            player.position.x + currentApproachSide * chaseStandoffX,
            player.position.y + chaseHoverHeight + bob
        );

        // Keep clear of low ceilings above the player
        RaycastHit2D ceilingHit = Physics2D.Raycast(player.position, Vector2.up, chaseHoverHeight + 0.7f, obstacleLayer);
        if (ceilingHit.collider != null)
            perchGoal.y = Mathf.Min(perchGoal.y, ceilingHit.point.y - 0.65f);

        Vector2 toGoal = perchGoal - (Vector2)transform.position;
        float distToGoal = toGoal.magnitude;
        float speedScale = Mathf.Clamp01(distToGoal / 0.75f);
        Vector2 steer = distToGoal > 0.05f ? (toGoal / distToGoal) * (chaseSpeed * speedScale) : Vector2.zero;

        desiredVelocity = steer + ComputeSeparationVelocity();

        float xDiff = player.position.x - transform.position.x;
        if (Mathf.Abs(xDiff) > 0.35f)
            FaceDirection(xDiff);

        UpdateVelocityTilt(maxMoveTiltDegrees, 9f);

        bool canDive = dist <= diveTriggerRange && Time.time >= nextDiveTime && transform.position.y >= player.position.y + 0.55f;
        if (canDive)
            EnterState(FlyState.DiveWindup);
    }

    private void LockDiveTarget()
    {
        if (player != null)
        {
            Vector2 aimPoint = (Vector2)player.position + Vector2.down * 0.1f;
            Vector2 toPlayer = aimPoint - (Vector2)transform.position;

            // Ensure dive always angles cleanly downward rather than shallow horizontal sliding
            if (toPlayer.y > -0.35f)
                toPlayer.y = -0.35f;

            diveDirection = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : Vector2.down;
            diveTargetPosition = aimPoint + diveDirection * diveOvershootDistance;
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
        if (player != null && stateTimer < diveWindupDuration * 0.50f)
            LockDiveTarget();

        // Coil smoothly upward-back into apex, settling near zero right before dive launch
        float t = Mathf.Clamp01(stateTimer / Mathf.Max(0.05f, diveWindupDuration));
        float recoilScale = 1f - Mathf.SmoothStep(0f, 1f, t);
        desiredVelocity = new Vector2(-diveDirection.x * 1.4f, 2.0f) * recoilScale;

        UpdateVisualTilt(facingSign * -10f * recoilScale, 10f);

        if (stateTimer >= diveWindupDuration)
            EnterState(FlyState.DiveAttack);
    }

    private void UpdateDiveAttack()
    {
        // Smooth launch acceleration ramp during first 0.11s so attack feels snappy yet fluid
        float ramp = Mathf.SmoothStep(0.35f, 1f, Mathf.Clamp01(stateTimer / 0.11f));

        // Curve gently toward target in mid-flight without sharp snap turns
        Vector2 toTarget = diveTargetPosition - (Vector2)transform.position;
        if (toTarget.y < -0.15f && toTarget.sqrMagnitude > 0.25f)
            diveDirection = Vector2.Lerp(diveDirection, toTarget.normalized, Time.deltaTime * 4f).normalized;

        desiredVelocity = diveDirection * (diveSpeed * ramp);
        UpdateVisualTilt(-diveDirection.x * maxDiveTiltDegrees, 14f);

        CheckDiveHitPlayer();
        if (currentState != FlyState.DiveAttack)
            return;

        bool reachedTarget = Vector2.Dot(diveTargetPosition - (Vector2)transform.position, diveDirection) <= 0.15f;
        bool hitWallOrFloor = Physics2D.OverlapCircle(hitPoint.position, diveHitRadius * 0.55f, obstacleLayer) != null;

        if (reachedTarget || hitWallOrFloor || stateTimer >= maxDiveDuration)
            EnterState(FlyState.DiveRecover);
    }

    private void UpdateDiveRecover()
    {
        if (stateTimer < smashPauseDuration)
        {
            // Hold briefly on smash impact so SmashEnd ground frames look weighty
            desiredVelocity = Vector2.zero;
            UpdateVisualTilt(0f, 16f);
        }
        else
        {
            float liftT = Mathf.Clamp01((stateTimer - smashPauseDuration) / Mathf.Max(0.1f, diveRecoverDuration - smashPauseDuration));
            float arcLift = Mathf.SmoothStep(0.4f, 1f, liftT);

            float targetY = player != null ? player.position.y + chaseHoverHeight : spawnPosition.y;
            float vy = transform.position.y < targetY ? chaseSpeed * 1.25f * arcLift : 0.4f;
            float retreatDir = player != null ? Mathf.Sign(transform.position.x - player.position.x) : patrolDirection;
            if (Mathf.Approximately(retreatDir, 0f))
                retreatDir = -facingSign;

            desiredVelocity = new Vector2(retreatDir * patrolSpeed * 0.85f, vy) + ComputeSeparationVelocity();
            UpdateVelocityTilt(maxMoveTiltDegrees * 0.7f, 8f);
        }

        if (stateTimer >= diveRecoverDuration)
        {
            if (player != null && Vector2.Distance(transform.position, player.position) <= loseTargetRange)
                EnterState(FlyState.Chase);
            else
                EnterState(FlyState.Patrol);
        }
    }

    private Vector2 ComputeSeparationVelocity()
    {
        var all = EnemyHealth.ActiveEnemies;
        Vector2 push = Vector2.zero;
        float radiusSq = enemySeparationRadius * enemySeparationRadius;

        for (int i = 0; i < all.Count; i++)
        {
            EnemyHealth other = all[i];
            if (other == null || other == enemyHealth || other.IsDead)
                continue;

            Vector2 offset = (Vector2)transform.position - (Vector2)other.transform.position;
            float sqrDist = offset.sqrMagnitude;
            if (sqrDist > 0.0001f && sqrDist < radiusSq)
            {
                float dist = Mathf.Sqrt(sqrDist);
                float weight = 1f - dist / enemySeparationRadius;
                push += (offset / dist) * (enemySeparationStrength * weight);
            }
        }

        return push;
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
        if (collision.gameObject == null)
            return;

        // Never let bumping another enemy cancel our dive mid-air
        if (collision.gameObject.GetComponentInParent<EnemyHealth>() != null)
            return;

        TryDealContactDiveDamage(collision.gameObject);
        if (currentState == FlyState.DiveAttack && ((1 << collision.gameObject.layer) & obstacleLayer.value) != 0)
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
        if (Mathf.Abs(xDir) < 0.05f)
            return;

        bool facingRight = xDir > 0f;
        facingSign = facingRight ? 1 : -1;
        if (spriteRenderer != null)
            spriteRenderer.flipX = spriteFacesRight ? !facingRight : facingRight;
    }

    private void UpdateVelocityTilt(float maxDeg, float speed)
    {
        float vx = rb != null ? rb.linearVelocity.x : desiredVelocity.x;
        float targetAngle = Mathf.Clamp(-vx * (maxDeg / Mathf.Max(1f, chaseSpeed)), -maxDeg, maxDeg);
        UpdateVisualTilt(targetAngle, speed);
    }

    private void UpdateVisualTilt(float targetZDegrees, float lerpSpeed)
    {
        if (visualTransform == null)
            return;

        if (!enableVelocityTilt || Mathf.Approximately(targetZDegrees, 0f))
        {
            if (visualTransform.localRotation != Quaternion.identity)
                visualTransform.localRotation = Quaternion.Slerp(visualTransform.localRotation, Quaternion.identity, Time.deltaTime * Mathf.Max(12f, lerpSpeed));
            return;
        }

        Quaternion target = Quaternion.Euler(0f, 0f, targetZDegrees);
        visualTransform.localRotation = Quaternion.Slerp(visualTransform.localRotation, target, Time.deltaTime * lerpSpeed);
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
