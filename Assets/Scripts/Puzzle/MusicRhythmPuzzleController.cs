using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PZ-03 Music Rhythm Puzzle:
/// Player presses Up / Down / Left / Right arrow keys in time with scrolling notes.
/// Reward: Random item (+ bonus gold).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class MusicRhythmPuzzleController : MonoBehaviour
{
    private enum ArrowDir
    {
        Left,
        Down,
        Up,
        Right
    }

    private class RhythmNote
    {
        public ArrowDir dir;
        public float hitTime;
        public RectTransform rect;
        public Image image;
        public bool resolved;
    }

    [Header("Rhythm Settings")]
    [SerializeField] private int totalNotes = 12;
    [SerializeField] private int requiredHits = 8;
    [SerializeField] private float noteInterval = 0.72f;
    [SerializeField] private float noteSpeed = 390f;
    [SerializeField] private float hitWindowSeconds = 0.24f;
    [SerializeField] private int bonusGoldOnWin = 15;
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    [Header("Rewards")]
    [SerializeField] private Transform rewardSpawnPoint;
    [SerializeField] private GameObject optionalRewardPrefab;

    private const float HitZoneX = -260f;
    private const float SpawnOffsetLeadTime = 2.0f;

    private static readonly float[] MelodyFreqs = { 261.63f, 293.66f, 329.63f, 392.00f, 440.00f, 523.25f };

    private bool playerInZone;
    private bool isPlaying;
    private bool isCompleted;

    private PlayerKnightController playerController;
    private AudioSource audioSource;
    private AudioClip[] noteClips;
    private AudioClip errorClip;
    private AudioClip successClip;

    private readonly List<RhythmNote> notes = new List<RhythmNote>();
    private float songElapsed;
    private int hitCount;
    private int resolvedCount;

    // UI
    private Canvas hudCanvas;
    private Text promptText;
    private RectTransform gamePanel;
    private RectTransform notesContainer;
    private Text scoreText;
    private Text feedbackText;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        noteClips = new AudioClip[MelodyFreqs.Length];
        for (int i = 0; i < MelodyFreqs.Length; i++)
            noteClips[i] = PuzzleAudioSynth.CreateTone(MelodyFreqs[i], 0.26f, 0.22f);

        errorClip = PuzzleAudioSynth.CreateErrorTone(0.18f, 0.16f);
        successClip = PuzzleAudioSynth.CreateSuccessFanfare(0.24f);

        NeonAbyssMirrorRoom.EnsureForCurrentScene(-0.96f);
        BuildUI();
    }

    private void Start()
    {
        PuzzleSessionManager.GetOrCreate();
        UpdatePrompt("Đi tới Bệ Đá Âm Nhạc và nhấn [E] để bắt đầu (PZ-03)");
    }

    private void Update()
    {
        if (!isPlaying)
        {
            if (playerInZone && !isCompleted && Input.GetKeyDown(interactKey))
                StartRhythmChallenge();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelChallenge();
            return;
        }

        UpdateRhythmGameplay();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInZone = true;
        playerController = other.GetComponentInParent<PlayerKnightController>();

        if (!isCompleted && !isPlaying)
            UpdatePrompt("Nhấn [E] để bắt đầu Thử Thách Âm Nhạc (↑ ↓ ← →)");
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInZone = false;
        if (!isCompleted && !isPlaying)
            UpdatePrompt("Đi tới Bệ Đá Âm Nhạc và nhấn [E] để bắt đầu (PZ-03)");
    }

    private void StartRhythmChallenge()
    {
        ClearExistingNotes();

        isPlaying = true;
        if (playerController != null)
            playerController.SetControlLocked(true);

        songElapsed = 0f;
        hitCount = 0;
        resolvedCount = 0;

        for (int i = 0; i < totalNotes; i++)
        {
            ArrowDir dir = (ArrowDir)Random.Range(0, 4);
            float hitTime = SpawnOffsetLeadTime + i * noteInterval;

            RectTransform badge = PuzzleUIFactory.CreatePanel(
                notesContainer,
                $"Note_{i}",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(HitZoneX + hitTime * noteSpeed, 0f),
                new Vector2(64f, 64f),
                GetDirColor(dir)
            );

            PuzzleUIFactory.CreateText(
                badge,
                "Symbol",
                GetDirSymbol(dir),
                36,
                TextAnchor.MiddleCenter,
                Color.white,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero
            );

            notes.Add(new RhythmNote
            {
                dir = dir,
                hitTime = hitTime,
                rect = badge,
                image = badge.GetComponent<Image>(),
                resolved = false
            });
        }

        gamePanel.gameObject.SetActive(true);
        feedbackText.text = "Bấm đúng phím ↑ ↓ ← → khi mũi tên vào ô TRÒN/VÀNG!";
        feedbackText.color = Color.white;
        RefreshScoreText();
    }

    private void UpdateRhythmGameplay()
    {
        songElapsed += Time.deltaTime;

        // Move active notes & mark missed notes
        for (int i = 0; i < notes.Count; i++)
        {
            RhythmNote note = notes[i];
            if (note.resolved)
                continue;

            float x = HitZoneX + (note.hitTime - songElapsed) * noteSpeed;
            note.rect.anchoredPosition = new Vector2(x, 0f);

            if (songElapsed - note.hitTime > hitWindowSeconds)
            {
                note.resolved = true;
                resolvedCount++;
                note.image.color = new Color(0.35f, 0.35f, 0.38f, 0.45f);
                feedbackText.text = "MISS!";
                feedbackText.color = new Color(1f, 0.45f, 0.45f);
                RefreshScoreText();
            }
        }

        // Check player directional input
        if (TryReadArrowInput(out ArrowDir pressedDir))
        {
            EvaluateHit(pressedDir);
        }

        if (resolvedCount >= notes.Count)
        {
            FinishChallenge();
        }
    }

    private void EvaluateHit(ArrowDir pressedDir)
    {
        RhythmNote target = null;
        float bestDiff = float.MaxValue;

        for (int i = 0; i < notes.Count; i++)
        {
            RhythmNote note = notes[i];
            if (note.resolved)
                continue;

            float diff = Mathf.Abs(note.hitTime - songElapsed);
            if (diff <= hitWindowSeconds && diff < bestDiff)
            {
                bestDiff = diff;
                target = note;
            }
        }

        if (target == null)
            return;

        target.resolved = true;
        resolvedCount++;

        if (target.dir == pressedDir)
        {
            hitCount++;
            target.image.color = new Color(0.25f, 0.95f, 0.45f, 0.85f);
            target.rect.gameObject.SetActive(false);

            AudioClip clip = noteClips[hitCount % noteClips.Length];
            if (clip != null)
                audioSource.PlayOneShot(clip);

            bool perfect = bestDiff <= hitWindowSeconds * 0.45f;
            feedbackText.text = perfect ? "PERFECT!" : "GOOD!";
            feedbackText.color = perfect ? new Color(1f, 0.92f, 0.25f) : new Color(0.4f, 1f, 0.6f);
        }
        else
        {
            target.image.color = new Color(0.95f, 0.25f, 0.25f, 0.6f);
            if (errorClip != null)
                audioSource.PlayOneShot(errorClip);
            feedbackText.text = "SAI PHÍM!";
            feedbackText.color = new Color(1f, 0.45f, 0.45f);
        }

        RefreshScoreText();
    }

    private void FinishChallenge()
    {
        isPlaying = false;

        if (hitCount >= requiredHits)
        {
            isCompleted = true;

            PuzzleSessionManager session = PuzzleSessionManager.GetOrCreate();
            if (bonusGoldOnWin > 0)
                session.AddCoins(bonusGoldOnWin);
            session.MarkPuzzleCompleted("PZ-03");

            Vector3 spawnPos = rewardSpawnPoint != null
                ? rewardSpawnPoint.position
                : transform.position + new Vector3(0f, 1.3f, 0f);

            string itemName = PuzzleRewardSpawner.SpawnRandomItem(spawnPos, optionalRewardPrefab);

            if (successClip != null)
                audioSource.PlayOneShot(successClip);

            feedbackText.text = $"THÀNH CÔNG ({hitCount}/{totalNotes})! +{bonusGoldOnWin} Vàng & rơi {itemName}!";
            feedbackText.color = new Color(0.45f, 1f, 0.6f);
            UpdatePrompt("Đã hoàn thành PZ-03! Nhặt vật phẩm và qua Cổng Trở Về.");
            PuzzleToastBanner.Show($"PZ-03 Hoàn Thành: +{bonusGoldOnWin} Vàng & {itemName}", new Color(0.45f, 1f, 0.6f), 3f);
            StartCoroutine(CloseAfterDelay(1.4f));
        }
        else
        {
            if (errorClip != null)
                audioSource.PlayOneShot(errorClip);

            feedbackText.text = $"Chưa đạt ({hitCount}/{totalNotes}, cần {requiredHits}). Hãy nhấn [E] để thử lại!";
            feedbackText.color = new Color(1f, 0.45f, 0.45f);
            UpdatePrompt("Chưa đạt yêu cầu! Nhấn [E] để thử lại.");
            StartCoroutine(CloseAfterDelay(1.3f));
        }
    }

    private void CancelChallenge()
    {
        isPlaying = false;
        ClearExistingNotes();
        gamePanel.gameObject.SetActive(false);
        if (playerController != null)
            playerController.SetControlLocked(false);
    }

    private IEnumerator CloseAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        ClearExistingNotes();
        gamePanel.gameObject.SetActive(false);
        if (playerController != null)
            playerController.SetControlLocked(false);
    }

    private void ClearExistingNotes()
    {
        for (int i = 0; i < notes.Count; i++)
        {
            if (notes[i].rect != null)
                Destroy(notes[i].rect.gameObject);
        }
        notes.Clear();
    }

    private void RefreshScoreText()
    {
        if (scoreText != null)
            scoreText.text = $"Đạt: {hitCount} / {totalNotes}  (Cần tối thiểu: {requiredHits})";
    }

    private void UpdatePrompt(string message)
    {
        if (promptText != null)
            promptText.text = message;
    }

    private static bool TryReadArrowInput(out ArrowDir dir)
    {
        if (Input.GetKeyDown(KeyCode.LeftArrow))
        {
            dir = ArrowDir.Left;
            return true;
        }
        if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            dir = ArrowDir.Down;
            return true;
        }
        if (Input.GetKeyDown(KeyCode.UpArrow))
        {
            dir = ArrowDir.Up;
            return true;
        }
        if (Input.GetKeyDown(KeyCode.RightArrow))
        {
            dir = ArrowDir.Right;
            return true;
        }

        dir = ArrowDir.Left;
        return false;
    }

    private static string GetDirSymbol(ArrowDir dir)
    {
        return dir switch
        {
            ArrowDir.Left => "←",
            ArrowDir.Down => "↓",
            ArrowDir.Up => "↑",
            ArrowDir.Right => "→",
            _ => "?"
        };
    }

    private static Color GetDirColor(ArrowDir dir)
    {
        return dir switch
        {
            ArrowDir.Left => new Color(0.25f, 0.58f, 0.96f, 1f),
            ArrowDir.Down => new Color(0.25f, 0.8f, 0.55f, 1f),
            ArrowDir.Up => new Color(0.95f, 0.65f, 0.2f, 1f),
            ArrowDir.Right => new Color(0.85f, 0.35f, 0.88f, 1f),
            _ => Color.white
        };
    }

    private void BuildUI()
    {
        hudCanvas = PuzzleUIFactory.CreateOverlayCanvas("MusicPuzzleCanvas", 60);

        RectTransform topBar = PuzzleUIFactory.CreatePanel(
            hudCanvas.transform,
            "TopPromptBar",
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -34f),
            new Vector2(860f, 48f),
            new Color(0.08f, 0.06f, 0.14f, 0.8f)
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
            "MusicPanel",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(920f, 340f),
            new Color(0.09f, 0.07f, 0.16f, 0.95f)
        );

        PuzzleUIFactory.CreateText(
            gamePanel,
            "Header",
            "PZ-03: THỬ THÁCH ÂM NHẠC (Phím ↑ ↓ ← →)",
            28,
            TextAnchor.MiddleCenter,
            new Color(0.9f, 0.72f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -38f),
            new Vector2(860f, 42f)
        );

        scoreText = PuzzleUIFactory.CreateText(
            gamePanel,
            "ScoreText",
            "",
            22,
            TextAnchor.MiddleCenter,
            new Color(1f, 0.9f, 0.45f),
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -80f),
            new Vector2(600f, 36f)
        );

        RectTransform trackBg = PuzzleUIFactory.CreatePanel(
            gamePanel,
            "RhythmTrack",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(820f, 100f),
            new Color(0.14f, 0.12f, 0.24f, 1f)
        );

        // Hit zone marker
        PuzzleUIFactory.CreatePanel(
            trackBg,
            "HitZone",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(HitZoneX, 0f),
            new Vector2(78f, 88f),
            new Color(1f, 0.85f, 0.2f, 0.35f)
        );

        notesContainer = PuzzleUIFactory.CreatePanel(
            trackBg,
            "NotesContainer",
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(820f, 100f),
            new Color(0f, 0f, 0f, 0f)
        );
        notesContainer.gameObject.AddComponent<RectMask2D>();

        feedbackText = PuzzleUIFactory.CreateText(
            gamePanel,
            "FeedbackText",
            "",
            24,
            TextAnchor.MiddleCenter,
            Color.white,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 42f),
            new Vector2(860f, 46f)
        );

        gamePanel.gameObject.SetActive(false);
    }
}
