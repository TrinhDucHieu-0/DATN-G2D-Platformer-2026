using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PZ-01 Fishing Puzzle:
/// Player steers the hook into the green zone using A / D within 5 seconds.
/// Rewards: Random item + Fish gold (Small = 10, Medium = 20, Large = 30).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class FishingPuzzleController : MonoBehaviour
{
    public enum FishSize
    {
        Small,
        Medium,
        Large
    }

    [Header("Timing & Controls")]
    [SerializeField] private float roundDuration = 5f;
    [SerializeField] private float hookMoveSpeed = 1.15f;
    [SerializeField] private float fillRateInZone = 0.62f;
    [SerializeField] private float drainRateOutside = 0.16f;
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    [Header("Rewards")]
    [SerializeField] private Transform rewardSpawnPoint;
    [SerializeField] private GameObject optionalRewardPrefab;

    private const float TrackWidth = 760f;
    private const float HookWidth = 26f;

    private bool playerInZone;
    private bool isPlaying;
    private bool isCompleted;

    private PlayerKnightController playerController;
    private AudioSource audioSource;
    private AudioClip splashClip;
    private AudioClip tickClip;
    private AudioClip successClip;
    private AudioClip failClip;

    // Runtime UI
    private Canvas hudCanvas;
    private Text promptText;
    private RectTransform gamePanel;
    private Text headerText;
    private Text timerText;
    private Text statusText;
    private RectTransform greenZoneRect;
    private RectTransform hookRect;
    private RectTransform progressFillRect;
    private Image hookImage;

    // Gameplay state
    private FishSize currentFish;
    private float timeRemaining;
    private float hookPos = 0.5f; // normalized 0..1
    private float greenCenter = 0.5f; // normalized 0..1
    private float greenHalfWidth = 0.12f;
    private float greenDriftDir = 1f;
    private float greenDriftSpeed;
    private float catchProgress;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        splashClip = PuzzleAudioSynth.CreateTone(330f, 0.15f, 0.2f);
        tickClip = PuzzleAudioSynth.CreateTone(660f, 0.06f, 0.12f);
        successClip = PuzzleAudioSynth.CreateSuccessFanfare(0.24f);
        failClip = PuzzleAudioSynth.CreateErrorTone(0.28f, 0.2f);

        BuildUI();
    }

    private void Start()
    {
        PuzzleSessionManager.GetOrCreate();
        UpdatePrompt("Đi tới bến nước và nhấn [E] để Câu Cá (PZ-01)");
    }

    private void Update()
    {
        if (!isPlaying)
        {
            if (playerInZone && !isCompleted && Input.GetKeyDown(interactKey))
            {
                StartFishingRound();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelFishing();
            return;
        }

        UpdateFishingGameplay();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInZone = true;
        playerController = other.GetComponentInParent<PlayerKnightController>();

        if (!isCompleted && !isPlaying)
            UpdatePrompt("Nhấn [E] để bắt đầu Câu Cá (5 giây)");
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInZone = false;
        if (!isCompleted && !isPlaying)
            UpdatePrompt("Đi tới bến nước và nhấn [E] để Câu Cá (PZ-01)");
    }

    private void StartFishingRound()
    {
        isPlaying = true;
        if (playerController != null)
            playerController.SetControlLocked(true);

        // Roll fish size (Small = 10, Medium = 20, Large = 30)
        int roll = Random.Range(0, 100);
        if (roll < 40)
        {
            currentFish = FishSize.Small;
            greenHalfWidth = 0.14f;
            greenDriftSpeed = 0.08f;
        }
        else if (roll < 78)
        {
            currentFish = FishSize.Medium;
            greenHalfWidth = 0.105f;
            greenDriftSpeed = 0.16f;
        }
        else
        {
            currentFish = FishSize.Large;
            greenHalfWidth = 0.075f;
            greenDriftSpeed = 0.24f;
        }

        timeRemaining = roundDuration;
        catchProgress = 0f;
        hookPos = 0.2f;
        greenCenter = Random.Range(0.35f, 0.8f);
        greenDriftDir = Random.value > 0.5f ? 1f : -1f;

        if (splashClip != null)
            audioSource.PlayOneShot(splashClip);

        gamePanel.gameObject.SetActive(true);
        headerText.text = $"PZ-01: CÂU CÁ — Đang cắn câu: {GetFishLabel(currentFish)}";
        statusText.text = "Dùng phím [A] / [D] giữ móc câu trong vùng XANH!";
        RefreshVisuals(false);
    }

    private void UpdateFishingGameplay()
    {
        float dt = Time.deltaTime;
        timeRemaining -= dt;

        // Move hook with A / D (and Left / Right arrows as secondary convenience)
        float input = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
            input -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
            input += 1f;

        hookPos = Mathf.Clamp01(hookPos + input * hookMoveSpeed * dt);

        // Drift green zone gently
        greenCenter += greenDriftDir * greenDriftSpeed * dt;
        float minCenter = greenHalfWidth + 0.02f;
        float maxCenter = 1f - greenHalfWidth - 0.02f;
        if (greenCenter <= minCenter)
        {
            greenCenter = minCenter;
            greenDriftDir = 1f;
        }
        else if (greenCenter >= maxCenter)
        {
            greenCenter = maxCenter;
            greenDriftDir = -1f;
        }

        bool inGreen = Mathf.Abs(hookPos - greenCenter) <= greenHalfWidth;
        if (inGreen)
        {
            catchProgress = Mathf.Clamp01(catchProgress + fillRateInZone * dt);
        }
        else
        {
            catchProgress = Mathf.Clamp01(catchProgress - drainRateOutside * dt);
        }

        RefreshVisuals(inGreen);

        if (catchProgress >= 1f)
        {
            HandleWin();
            return;
        }

        if (timeRemaining <= 0f)
        {
            // Fair grace check: if inside green zone at 0s with >= 60% gauge, still succeed
            if (inGreen && catchProgress >= 0.6f)
                HandleWin();
            else
                HandleFail();
        }
    }

    private void RefreshVisuals(bool inGreen)
    {
        timerText.text = $"Thời gian: {Mathf.Max(0f, timeRemaining):0.0}s";

        float greenPixelWidth = greenHalfWidth * 2f * TrackWidth;
        greenZoneRect.sizeDelta = new Vector2(greenPixelWidth, 44f);
        greenZoneRect.anchoredPosition = new Vector2((greenCenter - 0.5f) * TrackWidth, 0f);

        hookRect.anchoredPosition = new Vector2((hookPos - 0.5f) * TrackWidth, 0f);
        hookImage.color = inGreen ? new Color(1f, 0.92f, 0.25f, 1f) : new Color(0.95f, 0.95f, 1f, 1f);

        progressFillRect.sizeDelta = new Vector2(TrackWidth * catchProgress, 24f);
    }

    private void HandleWin()
    {
        isPlaying = false;
        isCompleted = true;

        int fishGold = GetFishGold(currentFish);
        PuzzleSessionManager session = PuzzleSessionManager.GetOrCreate();
        session.AddCoins(fishGold);
        session.MarkPuzzleCompleted("PZ-01");

        Vector3 spawnPos = rewardSpawnPoint != null
            ? rewardSpawnPoint.position
            : transform.position + new Vector3(0f, 1.2f, 0f);

        string itemName = PuzzleRewardSpawner.SpawnRandomItem(spawnPos, optionalRewardPrefab);

        if (successClip != null)
            audioSource.PlayOneShot(successClip);

        statusText.text = $"THÀNH CÔNG! Bắt được {GetFishLabel(currentFish)} (+{fishGold} Vàng) & rơi {itemName}!";
        statusText.color = new Color(0.4f, 1f, 0.55f);

        UpdatePrompt("Đã hoàn thành PZ-01! Nhặt vật phẩm và qua Cổng Trở Về.");
        PuzzleToastBanner.Show($"PZ-01 Hoàn Thành: +{fishGold} Vàng & {itemName}", new Color(0.45f, 1f, 0.6f), 3f);

        StartCoroutine(ClosePanelAfterDelay(1.4f));
    }

    private void HandleFail()
    {
        isPlaying = false;
        if (failClip != null)
            audioSource.PlayOneShot(failClip);

        statusText.text = "Cá đã sổng mất! Hãy nhấn [E] tại bến câu để thử lại.";
        statusText.color = new Color(1f, 0.45f, 0.45f);
        UpdatePrompt("Trượt rồi! Nhấn [E] để câu lại.");

        StartCoroutine(ClosePanelAfterDelay(1.1f));
    }

    private void CancelFishing()
    {
        isPlaying = false;
        gamePanel.gameObject.SetActive(false);
        if (playerController != null)
            playerController.SetControlLocked(false);
    }

    private IEnumerator ClosePanelAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        gamePanel.gameObject.SetActive(false);
        if (playerController != null)
            playerController.SetControlLocked(false);
    }

    private void UpdatePrompt(string message)
    {
        if (promptText != null)
            promptText.text = message;
    }

    private static int GetFishGold(FishSize size)
    {
        return size switch
        {
            FishSize.Small => 10,
            FishSize.Medium => 20,
            FishSize.Large => 30,
            _ => 10
        };
    }

    private static string GetFishLabel(FishSize size)
    {
        return size switch
        {
            FishSize.Small => "Cá Nhỏ (10 Vàng)",
            FishSize.Medium => "Cá Trung Bình (20 Vàng)",
            FishSize.Large => "Cá Lớn (30 Vàng)",
            _ => "Cá"
        };
    }

    private void BuildUI()
    {
        hudCanvas = PuzzleUIFactory.CreateOverlayCanvas("FishingPuzzleCanvas", 60);

        RectTransform topBar = PuzzleUIFactory.CreatePanel(
            hudCanvas.transform,
            "TopPromptBar",
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -34f),
            new Vector2(820f, 48f),
            new Color(0.05f, 0.08f, 0.14f, 0.78f)
        );

        promptText = PuzzleUIFactory.CreateText(
            topBar,
            "PromptText",
            "",
            22,
            TextAnchor.MiddleCenter,
            Color.white,
            Vector2.zero,
            Vector2.one,
            Vector2.zero,
            new Vector2(-20f, -6f)
        );

        gamePanel = PuzzleUIFactory.CreatePanel(
            hudCanvas.transform,
            "FishingPanel",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(880f, 340f),
            new Color(0.07f, 0.11f, 0.18f, 0.94f)
        );

        headerText = PuzzleUIFactory.CreateText(
            gamePanel,
            "Header",
            "PZ-01: CÂU CÁ",
            28,
            TextAnchor.MiddleCenter,
            new Color(0.55f, 0.9f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -40f),
            new Vector2(820f, 44f)
        );

        timerText = PuzzleUIFactory.CreateText(
            gamePanel,
            "Timer",
            "Thời gian: 5.0s",
            24,
            TextAnchor.MiddleCenter,
            new Color(1f, 0.88f, 0.45f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -84f),
            new Vector2(400f, 36f)
        );

        // Track background
        RectTransform trackBg = PuzzleUIFactory.CreatePanel(
            gamePanel,
            "FishingTrack",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 4f),
            new Vector2(TrackWidth, 48f),
            new Color(0.14f, 0.19f, 0.28f, 1f)
        );

        greenZoneRect = PuzzleUIFactory.CreatePanel(
            trackBg,
            "GreenTargetZone",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(180f, 44f),
            new Color(0.18f, 0.82f, 0.36f, 0.9f)
        );

        hookRect = PuzzleUIFactory.CreatePanel(
            trackBg,
            "HookMarker",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(HookWidth, 56f),
            Color.white
        );
        hookImage = hookRect.GetComponent<Image>();

        // Catch progress bar
        RectTransform progressBg = PuzzleUIFactory.CreatePanel(
            gamePanel,
            "CatchProgressBg",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -62f),
            new Vector2(TrackWidth, 24f),
            new Color(0.1f, 0.12f, 0.16f, 1f)
        );

        progressFillRect = PuzzleUIFactory.CreatePanel(
            progressBg,
            "CatchProgressFill",
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            new Vector2(0f, 24f),
            new Color(0.25f, 0.85f, 1f, 1f)
        );
        progressFillRect.pivot = new Vector2(0f, 0.5f);
        progressFillRect.anchoredPosition = Vector2.zero;

        statusText = PuzzleUIFactory.CreateText(
            gamePanel,
            "StatusText",
            "",
            22,
            TextAnchor.MiddleCenter,
            Color.white,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 42f),
            new Vector2(820f, 48f)
        );

        gamePanel.gameObject.SetActive(false);
    }
}
