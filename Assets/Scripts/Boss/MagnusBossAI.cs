using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full AI controller for Boss Magnus:
/// - Synchronized Idle (8f), Move (8f), Attack1 (22f double cyan cyclone cleave), Attack2 (blazing fire pillars),
///   Ultimate (spirit blade nova + divine sky beams with >= 2x cooldown of normal skills), and Die (42f).
/// - Uses Animation Events placed on exact frames (with timer fallbacks) so damage aligns strictly with visual hits.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyHealth))]
public class MagnusBossAI : MonoBehaviour, IEnemyAIController, IBossController
{
    public enum MagnusState
    {
        Idle,
        Move,
        Attack1,
        Attack2,
        Ultimate,
        Die
    }

    [Header("Sprite Orientation")]
    [Tooltip("Magnus Idle/Move poses face slightly left by default; leave false unless sheet faces right.")]
    [SerializeField] private bool spriteFacesRight = false;

    [Header("Detection & Movement")]
    [SerializeField] private Transform player;
    [SerializeField] private float aggroRange = 28f;
    [SerializeField] private float moveSpeed = 3.8f;
    [SerializeField] private float enrageSpeedMultiplier = 1.35f;
    [SerializeField] private float attack1Range = 4.2f;
    [SerializeField] private float attack2PreferredRange = 11f;
    [SerializeField] private float decisionCooldown = 0.85f;
    [SerializeField] private float enrageThreshold = 0.5f;
    [SerializeField] private float arenaFloorY = -0.96f;

    [Header("Skill 1 - Cyan Cyclone Cleave (Attack1: 22 frames @ 16fps = 1.375s)")]
    [SerializeField] private int attack1HitDamage = 13;
    [SerializeField] private float attack1Cooldown = 2.2f;
    [SerializeField] private float attack1Duration = 1.38f;
    [SerializeField] private float attack1Hit1Time = 0.75f;  // Frame 12 / 16
    [SerializeField] private float attack1Hit2Time = 1.06f;  // Frame 17 / 16
    [SerializeField] private Vector2 attack1HitSize = new Vector2(5.6f, 2.3f);
    [SerializeField] private Vector2 attack1HitOffset = new Vector2(0f, 1.35f);
    [SerializeField] private LayerMask playerLayer;

    [Header("Skill 2 - Crimson Fire Slam & Pillars (Attack2: 50 frames @ 25fps = 2.00s)")]
    [SerializeField] private int attack2Damage = 20;
    [SerializeField] private float attack2Cooldown = 2.8f;
    [SerializeField] private float attack2Duration = 2.00f;
    [SerializeField] private float attack2WindupTime = 0.96f;     // Frame 24 / 25
    [SerializeField] private float attack2ImpactTime = 1.36f;     // Frame 34 / 25
    [SerializeField] private float attack2ImpactEndTime = 1.56f;  // Frame 39 / 25
    [SerializeField] private Vector2 attack2SlamBoxSize = new Vector2(4.4f, 5.4f);
    [SerializeField] private Vector2 attack2SlamOffset = new Vector2(0f, 2.7f);
    [SerializeField] private float attack2PillarSpacing = 3.6f;
    [SerializeField] private Vector2 attack2PillarBoxSize = new Vector2(1.55f, 4.5f);

    [Header("Ultimate - Aerial Twin Void Beams (Ultimate: 58 frames @ 24fps = 2.417s, >= 2x CD)")]
    [SerializeField] private int ultimateDamage = 34;
    [SerializeField] private float ultimateCooldown = 6.5f;
    [SerializeField] private float ultimateDuration = 2.42f;
    [SerializeField] private float ultimateChargeTime = 0.417f;   // Frame 10 / 24
    [SerializeField] private float ultimateImpactTime = 1.375f;   // Frame 33 / 24
    [SerializeField] private float ultimateBeamEndTime = 1.75f;   // Frame 42 / 24
    [SerializeField] private float ultimateTwinBeamOffsetX = 5.1f;
    [SerializeField] private Vector2 ultimateTwinBeamBoxSize = new Vector2(6.4f, 3.7f);
    [SerializeField] private int ultimateBeamCount = 4;
    [SerializeField] private float ultimateBeamSpreadX = 14f;

    [Header("VFX Sprite Arrays (Auto-bound by Editor Setup)")]
    [SerializeField] private Sprite[] attack2CastVfx;
    [SerializeField] private Sprite[] attack2PillarVfx;
    [SerializeField] private Sprite[] ultimateCircleVfx;
    [SerializeField] private Sprite[] ultimateNovaVfx;
    [SerializeField] private Sprite[] ultimateBeamVfx;

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Boss HUD")]
    [SerializeField] private bool showBossHealthBar = true;
    [SerializeField] private string bossDisplayName = "MAGNUS - ABYSSAL SOVEREIGN";

    private Rigidbody2D rb;
    private EnemyHealth enemyHealth;

    private MagnusState currentState = MagnusState.Idle;
    private int facingDirection = -1;
    private float stateTimer;
    private float nextDecisionTime;
    private float nextAttack1Time;
    private float nextAttack2Time;
    private float nextUltimateTime;

    private bool attack1Hit1Done;
    private bool attack1Hit2Done;
    private bool attack2WindupDone;
    private bool attack2ImpactDone;
    private bool attack2PlayerHit;
    private bool ultimateChargeDone;
    private bool ultimateImpactDone;
    private bool ultimatePlayerHit;
    private bool isEnraged;

    private GameObject activeCentralTelegraph;
    private GameObject activeLeftBeamTelegraph;
    private GameObject activeRightBeamTelegraph;

    private Color baseSpriteColor = Color.white;
    private Coroutine hitFlashCoroutine;

    // Runtime Boss HUD
    private Canvas bossHudCanvas;
    private Image hpFillImage;
    private Text hpLabelText;
    private Text ultStatusText;

    public event System.Action OnBossDefeated;
    public MagnusState CurrentState => currentState;
    public bool IsDead => currentState == MagnusState.Die;

    public float EffectiveUltimateCooldown =>
        Mathf.Max(ultimateCooldown, Mathf.Max(attack1Cooldown, attack2Cooldown) * 2.05f);

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        enemyHealth = GetComponent<EnemyHealth>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
            baseSpriteColor = spriteRenderer.color;

        if (playerLayer.value == 0)
            playerLayer = LayerMask.GetMask("Player");

        rb.freezeRotation = true;

        if (enemyHealth != null)
        {
            enemyHealth.SetDestroyOnDie(false);
            // Magnus keeps steady hyper-armor during attacks so animations stay crisp and synchronized
            enemyHealth.SetAllowHitStun(false);
            enemyHealth.OnHealthChanged += HandleHealthChanged;
            enemyHealth.OnDamaged += HandleDamaged;
            enemyHealth.OnDied += HandleEnemyDied;
        }
    }

    private void Start()
    {
        ResolvePlayer();
        if (showBossHealthBar)
            BuildBossHud();
        UpdateBossHud();

        // Enforce > 2x cooldown rule on initial Ultimate readiness too
        nextUltimateTime = Time.time + EffectiveUltimateCooldown * 0.45f;
        EnterState(MagnusState.Idle);
    }

    private void OnDestroy()
    {
        if (enemyHealth != null)
        {
            enemyHealth.OnHealthChanged -= HandleHealthChanged;
            enemyHealth.OnDamaged -= HandleDamaged;
            enemyHealth.OnDied -= HandleEnemyDied;
        }

        if (bossHudCanvas != null)
            Destroy(bossHudCanvas.gameObject);

        ClearActiveTelegraphs();
    }

    private void Update()
    {
        if (currentState == MagnusState.Die)
            return;

        ResolvePlayer();
        stateTimer += Time.deltaTime;

        switch (currentState)
        {
            case MagnusState.Idle:
                UpdateIdle();
                break;
            case MagnusState.Move:
                UpdateMove();
                break;
            case MagnusState.Attack1:
                UpdateAttack1();
                break;
            case MagnusState.Attack2:
                UpdateAttack2();
                break;
            case MagnusState.Ultimate:
                UpdateUltimate();
                break;
        }

        UpdateUltimateStatusHud();
    }

    private void FixedUpdate()
    {
        if (currentState == MagnusState.Die)
            return;

        if (currentState != MagnusState.Move)
            StopHorizontalMove();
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

    private void EnterState(MagnusState newState)
    {
        currentState = newState;
        stateTimer = 0f;

        attack1Hit1Done = false;
        attack1Hit2Done = false;
        attack2WindupDone = false;
        attack2ImpactDone = false;
        attack2PlayerHit = false;
        ultimateChargeDone = false;
        ultimateImpactDone = false;
        ultimatePlayerHit = false;
        ClearActiveTelegraphs();

        SetAnimatorBool("IsMoving", newState == MagnusState.Move);

        switch (newState)
        {
            case MagnusState.Idle:
                StopHorizontalMove();
                break;

            case MagnusState.Move:
                FacePlayer();
                break;

            case MagnusState.Attack1:
                StopHorizontalMove();
                FacePlayer();
                nextAttack1Time = Time.time + attack1Cooldown;
                TriggerAnimator("Attack1");
                break;

            case MagnusState.Attack2:
                StopHorizontalMove();
                FacePlayer();
                nextAttack2Time = Time.time + attack2Cooldown;
                TriggerAnimator("Attack2");
                break;

            case MagnusState.Ultimate:
                StopHorizontalMove();
                FacePlayer();
                nextUltimateTime = Time.time + EffectiveUltimateCooldown;
                TriggerAnimator("Ultimate");
                break;

            case MagnusState.Die:
                StopHorizontalMove();
                SetAnimatorBool("IsMoving", false);
                rb.simulated = false;
                Collider2D col = GetComponent<Collider2D>();
                if (col != null)
                    col.enabled = false;
                break;
        }
    }

    private void UpdateIdle()
    {
        StopHorizontalMove();
        if (player == null)
            return;

        float dist = Vector2.Distance(transform.position, player.position);
        if (dist > aggroRange)
            return;

        FacePlayer();

        if (Time.time >= nextDecisionTime)
            ChooseNextAction(dist);
    }

    private void UpdateMove()
    {
        if (player == null)
        {
            EnterState(MagnusState.Idle);
            return;
        }

        float dx = player.position.x - transform.position.x;
        float absDx = Mathf.Abs(dx);
        FaceDirection(dx);

        float speed = moveSpeed * (isEnraged ? enrageSpeedMultiplier : 1f);
        if (absDx > attack1Range * 0.72f)
            rb.linearVelocity = new Vector2(Mathf.Sign(dx) * speed, rb.linearVelocity.y);
        else
            StopHorizontalMove();

        if (Time.time >= nextUltimateTime && absDx <= attack2PreferredRange * 1.25f)
        {
            EnterState(MagnusState.Ultimate);
            return;
        }

        if (absDx <= attack1Range && Time.time >= nextAttack1Time)
        {
            EnterState(MagnusState.Attack1);
            return;
        }

        if (stateTimer >= 1.15f && Time.time >= nextDecisionTime)
            ChooseNextAction(absDx);
    }

    private void ChooseNextAction(float absDistX)
    {
        // Priority 1: Ultimate when its >= 2x cooldown is up
        if (Time.time >= nextUltimateTime)
        {
            EnterState(MagnusState.Ultimate);
            return;
        }

        // Priority 2: Close range Cyclone Cleave (Attack1)
        if (absDistX <= attack1Range && Time.time >= nextAttack1Time)
        {
            EnterState(MagnusState.Attack1);
            return;
        }

        // Priority 3: Mid-to-long range Fire Pillars (Attack2)
        if (absDistX <= attack2PreferredRange && Time.time >= nextAttack2Time)
        {
            EnterState(MagnusState.Attack2);
            return;
        }

        // Otherwise dash closer to engage
        EnterState(MagnusState.Move);
    }

    // =========================================================================
    // SKILL 1 - CYAN CYCLONE CLEAVE (Attack1: Hit 1 @ frame 12, Hit 2 @ frame 17)
    // =========================================================================

    private void UpdateAttack1()
    {
        StopHorizontalMove();

        if (!attack1Hit1Done && stateTimer >= attack1Hit1Time)
            OnAttack1Hit(1);

        if (!attack1Hit2Done && stateTimer >= attack1Hit2Time)
            OnAttack1Hit(2);

        if (stateTimer >= attack1Duration)
            OnBossAttackEnd();
    }

    public void OnAttack1Hit(int hitIndex)
    {
        if (currentState != MagnusState.Attack1)
            return;

        if (hitIndex == 1)
        {
            if (attack1Hit1Done)
                return;
            attack1Hit1Done = true;
        }
        else
        {
            if (attack1Hit2Done)
                return;
            attack1Hit2Done = true;
        }

        Vector2 boxCenter = (Vector2)transform.position + attack1HitOffset;
        bool unusedHit = false;
        TryDealBoxDamage(boxCenter, attack1HitSize, attack1HitDamage, ref unusedHit);
    }

    // =========================================================================
    // SKILL 2 - CRIMSON FIRE SLAM & PILLARS (Attack2: 50f @ 25fps)
    // =========================================================================

    private void UpdateAttack2()
    {
        StopHorizontalMove();

        if (!attack2WindupDone && stateTimer >= attack2WindupTime)
            OnAttack2Windup();

        if (!attack2ImpactDone && stateTimer >= attack2ImpactTime)
            OnAttack2Impact();

        if (attack2ImpactDone && !attack2PlayerHit && stateTimer <= attack2ImpactEndTime)
        {
            Vector2 slamCenter = (Vector2)transform.position + attack2SlamOffset;
            TryDealBoxDamage(slamCenter, attack2SlamBoxSize, attack2Damage, ref attack2PlayerHit);
        }

        if (stateTimer >= attack2Duration)
            OnBossAttackEnd();
    }

    public void OnAttack2Windup()
    {
        if (currentState != MagnusState.Attack2 || attack2WindupDone)
            return;

        attack2WindupDone = true;

        float delayToImpact = Mathf.Max(0.10f, attack2ImpactTime - stateTimer);

        SpawnOneShotVfx(
            attack2CastVfx,
            transform.position + new Vector3(0f, 1.5f, 0f),
            new Vector3(2.5f, 2.5f, 1f),
            24f,
            new Color(1f, 0.55f, 0.3f, 1f)
        );

        activeCentralTelegraph = SpawnFloorTelegraph(
            transform.position.x,
            attack2SlamBoxSize.x,
            new Color(1f, 0.25f, 0.1f, 0.55f)
        );

        // Telegraph 2 flanking fire pillars starting now so they erupt in sync on Frame 34 slam!
        float anchorX = player != null ? player.position.x : transform.position.x;
        float[] pillarOffsets = { -attack2PillarSpacing, attack2PillarSpacing };
        for (int i = 0; i < pillarOffsets.Length; i++)
        {
            float px = Mathf.Lerp(transform.position.x, anchorX, 0.35f) + pillarOffsets[i];
            SpawnPillarHazard(
                new Vector3(px, arenaFloorY, 0f),
                attack2PillarVfx,
                26f,
                new Vector3(2.1f, 2.5f, 1f),
                new Color(1f, 0.65f, 0.35f, 1f),
                new Color(1f, 0.25f, 0.1f, 0.55f),
                telegraphTime: delayToImpact,
                hitDelay: 0.02f,
                hitDuration: 0.24f,
                boxSize: attack2PillarBoxSize,
                hitDamage: attack2Damage
            );
        }
    }

    public void OnAttack2Impact()
    {
        if (currentState != MagnusState.Attack2 || attack2ImpactDone)
            return;

        attack2ImpactDone = true;
        DestroyTelegraph(ref activeCentralTelegraph);

        Vector2 slamCenter = (Vector2)transform.position + attack2SlamOffset;
        TryDealBoxDamage(slamCenter, attack2SlamBoxSize, attack2Damage, ref attack2PlayerHit);
    }

    // =========================================================================
    // SKILL 3 - ULTIMATE: AERIAL TWIN VOID BEAMS (50f @ 22fps, > 2x COOLDOWN)
    // =========================================================================

    private void UpdateUltimate()
    {
        StopHorizontalMove();

        if (!ultimateChargeDone && stateTimer >= ultimateChargeTime)
            OnUltimateCharge();

        if (!ultimateImpactDone && stateTimer >= ultimateImpactTime)
            OnUltimateImpact();

        if (ultimateImpactDone && !ultimatePlayerHit && stateTimer <= ultimateBeamEndTime)
            CheckTwinBeamDamage();

        if (stateTimer >= ultimateDuration)
            OnBossAttackEnd();
    }

    public void OnUltimateCharge()
    {
        if (currentState != MagnusState.Ultimate || ultimateChargeDone)
            return;

        ultimateChargeDone = true;

        float delayToImpact = Mathf.Max(0.15f, ultimateImpactTime - stateTimer);

        SpawnOneShotVfx(
            ultimateCircleVfx,
            transform.position + new Vector3(0f, 1.4f, 0f),
            new Vector3(3.6f, 3.6f, 1f),
            20f,
            new Color(0.75f, 0.45f, 1f, 0.95f)
        );

        // Show floor warning zones matching Magnus's real Twin Void Beam blast zones (left & right).
        Color beamWarnColor = new Color(0.72f, 0.22f, 1f, 0.55f);
        activeLeftBeamTelegraph = SpawnFloorTelegraph(transform.position.x - ultimateTwinBeamOffsetX, ultimateTwinBeamBoxSize.x, beamWarnColor);
        activeRightBeamTelegraph = SpawnFloorTelegraph(transform.position.x + ultimateTwinBeamOffsetX, ultimateTwinBeamBoxSize.x, beamWarnColor);

        // Telegraph outer sky beams now so they rain down ON Frame 33 impact!
        float targetX = player != null ? player.position.x : transform.position.x;
        int beamTotal = Mathf.Max(2, ultimateBeamCount);
        for (int i = 0; i < beamTotal; i++)
        {
            float t = beamTotal > 1 ? (float)i / (beamTotal - 1) - 0.5f : 0f;
            float beamX = i == 0
                ? targetX
                : transform.position.x + t * ultimateBeamSpreadX;

            SpawnPillarHazard(
                new Vector3(beamX, arenaFloorY, 0f),
                ultimateBeamVfx,
                22f,
                new Vector3(2.2f, 3.2f, 1f),
                new Color(0.78f, 0.55f, 1f, 1f),
                new Color(0.65f, 0.25f, 1f, 0.55f),
                telegraphTime: delayToImpact,
                hitDelay: 0.04f,
                hitDuration: 0.36f,
                boxSize: new Vector2(1.75f, 6.2f),
                hitDamage: ultimateDamage
            );
        }
    }

    public void OnUltimateImpact()
    {
        if (currentState != MagnusState.Ultimate || ultimateImpactDone)
            return;

        ultimateImpactDone = true;
        DestroyTelegraph(ref activeLeftBeamTelegraph);
        DestroyTelegraph(ref activeRightBeamTelegraph);

        SpawnOneShotVfx(
            ultimateNovaVfx,
            new Vector3(transform.position.x - ultimateTwinBeamOffsetX, arenaFloorY + 0.12f, 0f),
            new Vector3(3.4f, 3.4f, 1f),
            24f,
            new Color(0.85f, 0.45f, 1f, 0.95f)
        );
        SpawnOneShotVfx(
            ultimateNovaVfx,
            new Vector3(transform.position.x + ultimateTwinBeamOffsetX, arenaFloorY + 0.12f, 0f),
            new Vector3(3.4f, 3.4f, 1f),
            24f,
            new Color(0.85f, 0.45f, 1f, 0.95f)
        );

        CheckTwinBeamDamage();
    }

    private void CheckTwinBeamDamage()
    {
        float centerY = arenaFloorY + ultimateTwinBeamBoxSize.y * 0.5f;
        Vector2 leftCenter = new Vector2(transform.position.x - ultimateTwinBeamOffsetX, centerY);
        if (TryDealBoxDamage(leftCenter, ultimateTwinBeamBoxSize, ultimateDamage, ref ultimatePlayerHit))
            return;

        Vector2 rightCenter = new Vector2(transform.position.x + ultimateTwinBeamOffsetX, centerY);
        TryDealBoxDamage(rightCenter, ultimateTwinBeamBoxSize, ultimateDamage, ref ultimatePlayerHit);
    }

    private bool TryDealBoxDamage(Vector2 boxCenter, Vector2 boxSize, int hitDamage, ref bool alreadyHit)
    {
        Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f, playerLayer);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;

            PlayerHealth health = hits[i].GetComponent<PlayerHealth>() ?? hits[i].GetComponentInParent<PlayerHealth>();
            if (health != null && !health.IsDead)
            {
                alreadyHit = true;
                health.TakeDamage(hitDamage);
                return true;
            }
        }

        return false;
    }

    private GameObject SpawnFloorTelegraph(float centerX, float width, Color color)
    {
        GameObject obj = new GameObject("MagnusFloorTelegraph");
        obj.transform.position = new Vector3(centerX, arenaFloorY + 0.08f, 0f);
        obj.transform.localScale = new Vector3(width, 0.24f, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = PuzzleUIFactory.GetWhiteSprite();
        sr.color = color;
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 5;
        return obj;
    }

    private void ClearActiveTelegraphs()
    {
        DestroyTelegraph(ref activeCentralTelegraph);
        DestroyTelegraph(ref activeLeftBeamTelegraph);
        DestroyTelegraph(ref activeRightBeamTelegraph);
    }

    private static void DestroyTelegraph(ref GameObject telegraph)
    {
        if (telegraph != null)
        {
            Destroy(telegraph);
            telegraph = null;
        }
    }

    public void OnBossAttackEnd()
    {
        if (currentState == MagnusState.Die || currentState == MagnusState.Idle || currentState == MagnusState.Move)
            return;

        float cd = decisionCooldown * (isEnraged ? 0.7f : 1f);
        nextDecisionTime = Time.time + cd;
        EnterState(MagnusState.Idle);
    }

    private void SpawnPillarHazard(
        Vector3 floorPos,
        Sprite[] frames,
        float fps,
        Vector3 vfxScale,
        Color tint,
        Color telegraphColor,
        float telegraphTime,
        float hitDelay,
        float hitDuration,
        Vector2 boxSize,
        int hitDamage)
    {
        GameObject obj = new GameObject("MagnusSkillHazard");
        obj.transform.position = floorPos;
        MagnusHazardZone hazard = obj.AddComponent<MagnusHazardZone>();
        hazard.ConfigureBox(
            frames,
            fps,
            vfxScale,
            tint,
            telegraphColor,
            telegraphTime,
            hitDelay,
            hitDuration,
            boxSize,
            new Vector2(0f, boxSize.y * 0.5f),
            hitDamage,
            playerLayer
        );
    }

    private void SpawnOneShotVfx(Sprite[] frames, Vector3 pos, Vector3 scale, float fps, Color tint)
    {
        if (frames == null || frames.Length == 0)
            return;

        GameObject obj = new GameObject("MagnusCastVFX");
        obj.transform.position = pos;
        obj.transform.localScale = scale;

        VfxSpritePlayer vfx = obj.AddComponent<VfxSpritePlayer>();
        vfx.Play(
            frames,
            frameRate: fps,
            shouldLoop: false,
            autoDestroy: true,
            tint: tint,
            flipX: facingDirection < 0,
            sortingLayerId: SortingLayer.NameToID("Player"),
            sortingOrder: 9
        );
    }

    // =========================================================================
    // HEALTH, LIFECYCLE & HUD
    // =========================================================================

    private void HandleDamaged(int damage)
    {
        if (spriteRenderer == null || currentState == MagnusState.Die)
            return;

        if (hitFlashCoroutine != null)
            StopCoroutine(hitFlashCoroutine);
        hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = new Color(1f, 0.65f, 0.65f, 1f);
        yield return new WaitForSeconds(0.08f);
        spriteRenderer.color = baseSpriteColor;
        hitFlashCoroutine = null;
    }

    private void HandleHealthChanged(int current, int max)
    {
        if (!isEnraged && max > 0 && (float)current / max <= enrageThreshold)
            isEnraged = true;

        UpdateBossHud();
    }

    private void HandleEnemyDied()
    {
        UpdateBossHud();
        StartCoroutine(HideHudAfterDelay());
        OnBossDefeated?.Invoke();
    }

    private IEnumerator HideHudAfterDelay()
    {
        yield return new WaitForSeconds(1.8f);
        if (bossHudCanvas != null)
            bossHudCanvas.gameObject.SetActive(false);
    }

    public void SetHitState(bool isHit)
    {
        // Magnus maintains hyper-armor; visual flash handled by HandleDamaged
    }

    public void Die()
    {
        if (currentState == MagnusState.Die)
            return;

        EnterState(MagnusState.Die);
    }

    public void RefreshSpawnAnchor()
    {
        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    private void StopHorizontalMove()
    {
        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    private void FacePlayer()
    {
        if (player == null)
            return;

        FaceDirection(player.position.x - transform.position.x);
    }

    private void FaceDirection(float xDir)
    {
        if (Mathf.Abs(xDir) < 0.05f)
            return;

        facingDirection = xDir > 0f ? 1 : -1;

        if (spriteRenderer != null)
            spriteRenderer.flipX = spriteFacesRight ? facingDirection < 0 : facingDirection > 0;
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

    private void BuildBossHud()
    {
        bossHudCanvas = PuzzleUIFactory.CreateOverlayCanvas("MagnusBossHUD", 40);
        RectTransform barBg = PuzzleUIFactory.CreatePanel(
            bossHudCanvas.transform,
            "BossBarBg",
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -38f),
            new Vector2(600f, 58f),
            new Color(0.06f, 0.08f, 0.14f, 0.88f)
        );

        PuzzleUIFactory.CreateText(
            barBg,
            "BossTitle",
            bossDisplayName,
            18,
            TextAnchor.MiddleLeft,
            new Color(0.45f, 0.92f, 1f, 1f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 15f),
            new Vector2(560f, 22f)
        );

        hpLabelText = PuzzleUIFactory.CreateText(
            barBg,
            "BossHpLabel",
            string.Empty,
            15,
            TextAnchor.MiddleRight,
            Color.white,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 15f),
            new Vector2(560f, 22f)
        );

        RectTransform track = PuzzleUIFactory.CreatePanel(
            barBg,
            "HpTrack",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -11f),
            new Vector2(560f, 15f),
            new Color(0.16f, 0.07f, 0.11f, 1f)
        );

        RectTransform fillRect = PuzzleUIFactory.CreatePanel(
            track,
            "HpFill",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(560f, 15f),
            new Color(0.18f, 0.78f, 1f, 1f)
        );
        fillRect.pivot = new Vector2(0f, 0.5f);
        hpFillImage = fillRect.GetComponent<Image>();

        ultStatusText = PuzzleUIFactory.CreateText(
            barBg,
            "UltCooldownLabel",
            string.Empty,
            13,
            TextAnchor.MiddleCenter,
            new Color(0.7f, 0.95f, 1f, 0.95f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -35f),
            new Vector2(360f, 20f)
        );
    }

    private void UpdateBossHud()
    {
        if (enemyHealth == null)
            return;

        if (hpFillImage != null)
        {
            float ratio = enemyHealth.MaxHealth > 0
                ? Mathf.Clamp01((float)enemyHealth.CurrentHealth / enemyHealth.MaxHealth)
                : 0f;
            hpFillImage.rectTransform.sizeDelta = new Vector2(560f * ratio, 15f);
            hpFillImage.color = isEnraged
                ? new Color(0.95f, 0.25f, 0.42f, 1f)
                : new Color(0.18f, 0.78f, 1f, 1f);
        }

        if (hpLabelText != null)
            hpLabelText.text = $"{enemyHealth.CurrentHealth} / {enemyHealth.MaxHealth}";
    }

    private void UpdateUltimateStatusHud()
    {
        if (ultStatusText == null || enemyHealth == null || enemyHealth.IsDead)
            return;

        float remaining = Mathf.Max(0f, nextUltimateTime - Time.time);
        ultStatusText.text = currentState == MagnusState.Ultimate
            ? ">> CASTING ULTIMATE: SPIRIT BLADE STORM <<"
            : remaining <= 0.05f
                ? "[ULTIMATE READY]"
                : $"[ULTIMATE CD: {remaining:0.0}s]";
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, aggroRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(transform.position + (Vector3)attack1HitOffset, attack1HitSize);

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.position + (Vector3)attack2SlamOffset, attack2SlamBoxSize);

        Gizmos.color = Color.magenta;
        float beamCenterY = arenaFloorY + ultimateTwinBeamBoxSize.y * 0.5f;
        Gizmos.DrawWireCube(new Vector3(transform.position.x - ultimateTwinBeamOffsetX, beamCenterY, 0f), ultimateTwinBeamBoxSize);
        Gizmos.DrawWireCube(new Vector3(transform.position.x + ultimateTwinBeamOffsetX, beamCenterY, 0f), ultimateTwinBeamBoxSize);
    }
}
