using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Teleports the player into a randomly selected puzzle map scene and saves return context.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class PuzzlePortal : MonoBehaviour
{
    [Header("Random Puzzle Scenes")]
    [SerializeField] private string[] puzzleSceneNames =
    {
        "Puzzle_Fishing",
        "Puzzle_Piano",
        "Puzzle_Music"
    };

    [SerializeField] private bool avoidImmediateRepeat = true;
    [SerializeField] private float loadDelay = 0.6f;

    [Header("Interaction")]
    [SerializeField] private bool requireInteractKey = false;
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    [Header("Visual Label")]
    [SerializeField] private string portalTitle = "CỔNG PUZZLE\n(Ngẫu nhiên)";
    [SerializeField] private Color portalTint = new Color(0.75f, 0.45f, 1f, 1f);

    private static readonly Color completedPortalTint = new Color(0.35f, 0.35f, 0.4f, 1f);
    private const string completedPortalTitle = "PUZZLE ĐÃ HOÀN THÀNH\n(CỔNG ĐÃ ĐÓNG)";

    private bool isPlayerInside;
    private bool isTeleporting;
    private bool isCompleted;
    private float spawnCooldownUntil;
    private TextMesh floatingLabel;
    private Collider2D portalCollider;
    private SpriteRenderer portalRenderer;

    public bool IsCompleted => isCompleted;

    private void Awake()
    {
        portalCollider = GetComponent<Collider2D>();
        if (portalCollider != null)
            portalCollider.isTrigger = true;

        portalRenderer = GetComponent<SpriteRenderer>();
        if (portalRenderer != null)
            portalRenderer.color = portalTint;

        spawnCooldownUntil = Time.time + 1.2f;
        CreateFloatingLabel();

        if (isCompleted)
            ApplyCompletedState();
    }

    private void Update()
    {
        if (isCompleted || !requireInteractKey || !isPlayerInside || isTeleporting)
            return;

        if (Input.GetKeyDown(interactKey))
        {
            BeginTeleport();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isCompleted || other == null)
            return;

        bool isPlayer = other.CompareTag("Player") || other.GetComponentInParent<PlayerHealth>() != null;
        if (!isPlayer)
            return;

        isPlayerInside = true;

        if (Time.time < spawnCooldownUntil || isTeleporting)
            return;

        if (requireInteractKey)
        {
            UpdateLabelText($"{portalTitle}\n[Nhấn {interactKey}]");
        }
        else
        {
            BeginTeleport();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (isCompleted || other == null)
            return;

        bool isPlayer = other.CompareTag("Player") || other.GetComponentInParent<PlayerHealth>() != null;
        if (!isPlayer)
            return;

        isPlayerInside = false;
        UpdateLabelText(portalTitle);
    }

    private void BeginTeleport()
    {
        if (isCompleted || isTeleporting)
            return;

        if (puzzleSceneNames == null || puzzleSceneNames.Length == 0)
        {
            Debug.LogError("PuzzlePortal: Chưa cấu hình danh sách Puzzle Scenes!", this);
            return;
        }

        isTeleporting = true;

        PuzzleSessionManager session = PuzzleSessionManager.GetOrCreate();
        string currentScene = SceneManager.GetActiveScene().name;
        SegmentGenerator segmentGenerator = FindFirstObjectByType<SegmentGenerator>();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        Vector3 returnPos = transform.position + Vector3.left * 1.6f;
        if (playerObj != null)
        {
            float approachSide = playerObj.transform.position.x >= transform.position.x ? 1f : -1f;
            returnPos = new Vector3(
                transform.position.x + approachSide * 1.6f,
                Mathf.Max(playerObj.transform.position.y, transform.position.y - 0.1f),
                0f
            );
        }

        session.SaveStateBeforeTransition(currentScene, returnPos, playerObj != null);

        string targetPuzzle = PickRandomPuzzleScene(session.LastPuzzleScene);
        session.RecordEnteredPuzzle(targetPuzzle, this);

        string displayName = GetFriendlyPuzzleName(targetPuzzle);
        PuzzleToastBanner.Show($"Đang dịch chuyển tới: {displayName}", new Color(0.82f, 0.65f, 1f), 2f);

        if (playerObj != null)
        {
            PlayerKnightController controller = playerObj.GetComponent<PlayerKnightController>();
            if (controller != null)
                controller.SetControlLocked(true);
        }

        StartCoroutine(LoadPuzzleRoutine(targetPuzzle, segmentGenerator, session));
    }

    public void ResetAfterPuzzleReturn()
    {
        isTeleporting = false;
        isPlayerInside = false;
        spawnCooldownUntil = Time.time + 1.2f;

        if (isCompleted)
            ApplyCompletedState();
        else
            ApplyOpenState();
    }

    public void MarkCompleted()
    {
        isCompleted = true;
        isTeleporting = false;
        isPlayerInside = false;
        ApplyCompletedState();
    }

    private void ApplyCompletedState()
    {
        if (portalCollider == null)
            portalCollider = GetComponent<Collider2D>();
        if (portalCollider != null)
            portalCollider.enabled = false;

        if (portalRenderer == null)
            portalRenderer = GetComponent<SpriteRenderer>();
        if (portalRenderer != null)
            portalRenderer.color = completedPortalTint;

        if (floatingLabel != null)
            floatingLabel.color = completedPortalTint;

        UpdateLabelText(completedPortalTitle);
    }

    private void ApplyOpenState()
    {
        if (portalCollider == null)
            portalCollider = GetComponent<Collider2D>();
        if (portalCollider != null)
        {
            portalCollider.enabled = true;
            portalCollider.isTrigger = true;
        }

        if (portalRenderer == null)
            portalRenderer = GetComponent<SpriteRenderer>();
        if (portalRenderer != null)
            portalRenderer.color = portalTint;

        if (floatingLabel != null)
            floatingLabel.color = new Color(0.9f, 0.78f, 1f, 1f);

        UpdateLabelText(portalTitle);
    }

    private string PickRandomPuzzleScene(string lastPuzzleScene)
    {
        if (puzzleSceneNames.Length == 1)
            return puzzleSceneNames[0];

        if (avoidImmediateRepeat && !string.IsNullOrEmpty(lastPuzzleScene))
        {
            int validCount = 0;
            foreach (string s in puzzleSceneNames)
            {
                if (s != lastPuzzleScene)
                    validCount++;
            }

            if (validCount > 0)
            {
                int pick = Random.Range(0, validCount);
                foreach (string s in puzzleSceneNames)
                {
                    if (s == lastPuzzleScene)
                        continue;
                    if (pick == 0)
                        return s;
                    pick--;
                }
            }
        }

        return puzzleSceneNames[Random.Range(0, puzzleSceneNames.Length)];
    }

    private IEnumerator LoadPuzzleRoutine(string sceneName, SegmentGenerator segmentGenerator, PuzzleSessionManager session)
    {
        yield return new WaitForSeconds(loadDelay);

        if (segmentGenerator != null)
            session.PreserveGeneratedMap(segmentGenerator);

        SceneManager.LoadScene(sceneName);
    }

    private static string GetFriendlyPuzzleName(string sceneName)
    {
        return sceneName switch
        {
            "Puzzle_Fishing" => "PZ-01: Hồ Câu Cá",
            "Puzzle_Piano" => "PZ-02: Sảnh Đàn Piano",
            "Puzzle_Music" => "PZ-03: Đền Âm Nhạc",
            _ => sceneName
        };
    }

    private void CreateFloatingLabel()
    {
        Transform existing = transform.Find("PortalLabel");
        if (existing != null)
        {
            floatingLabel = existing.GetComponent<TextMesh>();
            return;
        }

        GameObject labelObj = new GameObject("PortalLabel");
        labelObj.transform.SetParent(transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 1.8f, 0f);
        labelObj.transform.localScale = Vector3.one * 0.14f;

        floatingLabel = labelObj.AddComponent<TextMesh>();
        floatingLabel.text = portalTitle;
        floatingLabel.alignment = TextAlignment.Center;
        floatingLabel.anchor = TextAnchor.LowerCenter;
        floatingLabel.fontSize = 36;
        floatingLabel.characterSize = 0.8f;
        floatingLabel.color = new Color(0.9f, 0.78f, 1f, 1f);

        MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
        if (mr != null)
            mr.sortingOrder = 25;
    }

    private void UpdateLabelText(string text)
    {
        if (floatingLabel != null)
            floatingLabel.text = text;
    }
}
