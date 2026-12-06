using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PZ-02 Piano Puzzle (Neon Abyss style):
/// Flat neon piano keys embedded on the floor with zero blocking obstacles.
/// Player runs/jumps across smoothly onto the glowing neon-beam target key in sequence.
/// </summary>
public class PianoPuzzleController : MonoBehaviour
{
    [Header("Puzzle Settings")]
    [SerializeField] private int sequenceLength = 6;
    [SerializeField] private float stepCooldown = 0.2f;
    [SerializeField] private int bonusGoldOnWin = 20;
    [SerializeField] private bool strictWrongKeyReset = false;

    [Header("References")]
    [SerializeField] private PianoKeyPlate[] keyPlates;
    [SerializeField] private Transform rewardSpawnPoint;
    [SerializeField] private GameObject optionalRewardPrefab;

    private static readonly string[] NoteNames = { "DO", "RE", "MI", "FA", "SOL", "LA", "SI" };
    private static readonly float[] NoteFrequencies = { 261.63f, 293.66f, 329.63f, 349.23f, 392.00f, 440.00f, 493.88f };
    private static readonly Color[] NeonColors =
    {
        new Color(0.22f, 0.90f, 1.00f, 1f), // Cyan
        new Color(0.35f, 0.60f, 1.00f, 1f), // Blue
        new Color(0.72f, 0.40f, 1.00f, 1f), // Violet
        new Color(1.00f, 0.35f, 0.80f, 1f), // Magenta
        new Color(1.00f, 0.62f, 0.22f, 1f), // Orange
        new Color(1.00f, 0.88f, 0.24f, 1f), // Gold
        new Color(0.28f, 0.96f, 0.62f, 1f)  // Emerald
    };

    private readonly List<int> targetSequence = new List<int>();
    private int currentStep;
    private float nextAllowedTriggerTime;
    private bool isCompleted;
    private float celebrationTimer;

    private AudioSource audioSource;
    private AudioClip errorClip;
    private AudioClip successClip;

    private Text statusText;
    private Text sequenceText;

    private void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        errorClip = PuzzleAudioSynth.CreateErrorTone(0.22f, 0.18f);
        successClip = PuzzleAudioSynth.CreateSuccessFanfare(0.24f);

        CleanupLegacyObstaclesAndFlattenKeys();
        DiscoverAndInitKeys();
        NeonAbyssMirrorRoom.EnsureForCurrentScene(-0.96f);
        BuildUI();
    }

    private void Start()
    {
        PuzzleSessionManager.GetOrCreate();
        GenerateSequence();
        RefreshUI();
    }

    private void Update()
    {
        if (!isCompleted || keyPlates == null)
            return;

        celebrationTimer += Time.deltaTime;
        for (int i = 0; i < keyPlates.Length; i++)
        {
            float hue = Mathf.Repeat(celebrationTimer * 0.45f + i * 0.12f, 1f);
            keyPlates[i].SetCelebrating(true, Color.HSVToRGB(hue, 0.75f, 1f));
        }
    }

    /// <summary>
    /// Ensures compatibility with previously generated scenes by removing solid PianoStep box obstacles
    /// and placing keys flush on the flat floor so the player never gets snagged.
    /// </summary>
    private void CleanupLegacyObstaclesAndFlattenKeys()
    {
        GameObject[] allObjects = FindObjectsByType<GameObject>(FindObjectsSortMode.None);
        bool removedLegacyBoxes = false;

        for (int i = 0; i < allObjects.Length; i++)
        {
            if (allObjects[i] != null && allObjects[i].name.StartsWith("PianoStep_"))
            {
                Destroy(allObjects[i]);
                removedLegacyBoxes = true;
            }
        }

        if (removedLegacyBoxes)
        {
            PianoKeyPlate[] existingKeys = FindObjectsByType<PianoKeyPlate>(FindObjectsSortMode.None);
            for (int i = 0; i < existingKeys.Length; i++)
            {
                Vector3 pos = existingKeys[i].transform.localPosition;
                pos.y = -0.88f;
                existingKeys[i].SetBasePosition(pos);
                existingKeys[i].transform.localScale = new Vector3(1.55f, 0.24f, 1f);
            }
        }
    }

    private void DiscoverAndInitKeys()
    {
        if (keyPlates == null || keyPlates.Length == 0)
            keyPlates = FindObjectsByType<PianoKeyPlate>(FindObjectsSortMode.None);

        System.Array.Sort(keyPlates, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

        for (int i = 0; i < keyPlates.Length; i++)
        {
            string label = i < NoteNames.Length ? NoteNames[i] : $"N{i + 1}";
            float hz = i < NoteFrequencies.Length ? NoteFrequencies[i] : 440f + i * 40f;
            Color accent = NeonColors[i % NeonColors.Length];
            keyPlates[i].Initialize(this, i, label, hz, accent);
        }
    }

    private void GenerateSequence()
    {
        targetSequence.Clear();
        currentStep = 0;

        if (keyPlates == null || keyPlates.Length == 0)
            return;

        int prev = -1;
        for (int i = 0; i < sequenceLength; i++)
        {
            int next = Random.Range(0, keyPlates.Length);
            if (keyPlates.Length > 1)
            {
                while (next == prev)
                    next = Random.Range(0, keyPlates.Length);
            }
            targetSequence.Add(next);
            prev = next;
        }

        HighlightCurrentTargetKey();
    }

    public void OnKeyTouched(PianoKeyPlate key, bool isStomp, bool explicitAction)
    {
        if (isCompleted || key == null || targetSequence.Count == 0)
            return;

        if (Time.time < nextAllowedTriggerTime)
            return;

        int expectedIndex = targetSequence[currentStep];
        if (key.KeyIndex == expectedIndex)
        {
            nextAllowedTriggerTime = Time.time + stepCooldown;

            if (key.NoteClip != null)
                audioSource.PlayOneShot(key.NoteClip);

            key.PressKeyVisual(isCorrect: true);
            currentStep++;

            if (currentStep >= targetSequence.Count)
            {
                HandleWin();
            }
            else
            {
                HighlightCurrentTargetKey();
                RefreshUI($"Tuyệt! Bước {currentStep + 1}/{targetSequence.Count} — Chạy tới phím có cột sáng Neon!");
            }
        }
        else if (isStomp || explicitAction || strictWrongKeyReset)
        {
            // Ignore casual horizontal walk-over across intermediate keys; only penalize intentional stomp/press or strict mode
            nextAllowedTriggerTime = Time.time + stepCooldown;

            if (errorClip != null)
                audioSource.PlayOneShot(errorClip);

            key.PressKeyVisual(isCorrect: false);

            if (strictWrongKeyReset)
            {
                currentStep = 0;
                HighlightCurrentTargetKey();
                RefreshUI("Nhầm phím! Hãy bắt đầu lại từ bước 1.");
            }
            else
            {
                RefreshUI($"Sai phím! Hãy tới phím [{GetExpectedNoteName()}] đang chiếu cột sáng.");
            }
        }
    }

    private string GetExpectedNoteName()
    {
        if (currentStep < 0 || currentStep >= targetSequence.Count)
            return "";
        int idx = targetSequence[currentStep];
        return idx < NoteNames.Length ? NoteNames[idx] : $"#{idx + 1}";
    }

    private void HighlightCurrentTargetKey()
    {
        int expected = currentStep < targetSequence.Count ? targetSequence[currentStep] : -1;
        for (int i = 0; i < keyPlates.Length; i++)
        {
            keyPlates[i].SetTarget(!isCompleted && keyPlates[i].KeyIndex == expected);
        }
    }

    private void HandleWin()
    {
        isCompleted = true;
        celebrationTimer = 0f;

        PuzzleSessionManager session = PuzzleSessionManager.GetOrCreate();
        if (bonusGoldOnWin > 0)
            session.AddCoins(bonusGoldOnWin);
        session.MarkPuzzleCompleted("PZ-02");

        Vector3 spawnPos = rewardSpawnPoint != null
            ? rewardSpawnPoint.position
            : transform.position + new Vector3(0f, 1.0f, 0f);

        string itemName = PuzzleRewardSpawner.SpawnRandomItem(spawnPos, optionalRewardPrefab);

        if (successClip != null)
            audioSource.PlayOneShot(successClip);

        RefreshUI($"HOÀN THÀNH PZ-02 PIANO! +{bonusGoldOnWin} Vàng & rơi {itemName}!");
        PuzzleToastBanner.Show($"PZ-02 Hoàn Thành: +{bonusGoldOnWin} Vàng & {itemName}", new Color(0.45f, 1f, 0.6f), 3f);
    }

    private void RefreshUI(string customMessage = null)
    {
        if (statusText != null)
        {
            statusText.text = customMessage ?? "PZ-02: NEON PIANO — Chạy thẳng trên sàn tới các phím sáng cột đèn lần lượt!";
        }

        if (sequenceText != null)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder("Giai điệu: ");
            for (int i = 0; i < targetSequence.Count; i++)
            {
                int idx = targetSequence[i];
                string note = idx < NoteNames.Length ? NoteNames[idx] : $"#{idx + 1}";
                if (i < currentStep)
                    sb.Append($"[{note} ✓] ");
                else if (i == currentStep && !isCompleted)
                    sb.Append($">>{note}<< ");
                else
                    sb.Append($"{note} ");
            }
            sequenceText.text = sb.ToString();
        }
    }

    private void BuildUI()
    {
        Canvas canvas = PuzzleUIFactory.CreateOverlayCanvas("PianoPuzzleCanvas", 60);

        RectTransform topBar = PuzzleUIFactory.CreatePanel(
            canvas.transform,
            "PianoHudBar",
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -46f),
            new Vector2(980f, 76f),
            new Color(0.06f, 0.06f, 0.14f, 0.84f)
        );

        statusText = PuzzleUIFactory.CreateText(
            topBar,
            "StatusText",
            "",
            22,
            TextAnchor.MiddleCenter,
            new Color(0.4f, 0.95f, 1f),
            new Vector2(0f, 0.5f),
            new Vector2(1f, 1f),
            Vector2.zero,
            new Vector2(-20f, 0f)
        );

        sequenceText = PuzzleUIFactory.CreateText(
            topBar,
            "SequenceText",
            "",
            20,
            TextAnchor.MiddleCenter,
            Color.white,
            new Vector2(0f, 0f),
            new Vector2(1f, 0.5f),
            Vector2.zero,
            new Vector2(-20f, 0f)
        );
    }
}
