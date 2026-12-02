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

    private bool isPlayerInside;
    private bool isTeleporting;
    private float spawnCooldownUntil;
    private TextMesh floatingLabel;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.color = portalTint;

        spawnCooldownUntil = Time.time + 1.2f;
        CreateFloatingLabel();
    }

    private void Update()
    {
        if (!requireInteractKey || !isPlayerInside || isTeleporting)
            return;

        if (Input.GetKeyDown(interactKey))
        {
            BeginTeleport();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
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
        if (!other.CompareTag("Player"))
            return;

        isPlayerInside = false;
        UpdateLabelText(portalTitle);
    }

    private void BeginTeleport()
    {
        if (puzzleSceneNames == null || puzzleSceneNames.Length == 0)
        {
            Debug.LogError("PuzzlePortal: Chưa cấu hình danh sách Puzzle Scenes!", this);
            return;
        }

        isTeleporting = true;

        PuzzleSessionManager session = PuzzleSessionManager.GetOrCreate();
        string currentScene = SceneManager.GetActiveScene().name;
        bool hasSegmentGenerator = FindFirstObjectByType<SegmentGenerator>() != null;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        Vector3 returnPos = playerObj != null ? playerObj.transform.position : transform.position;
        // Offset slightly left so static scenes don't re-trigger immediately upon return
        returnPos += Vector3.left * 2f;

        session.SaveStateBeforeTransition(currentScene, returnPos, !hasSegmentGenerator);

        string targetPuzzle = PickRandomPuzzleScene(session.LastPuzzleScene);
        session.RecordEnteredPuzzle(targetPuzzle);

        string displayName = GetFriendlyPuzzleName(targetPuzzle);
        PuzzleToastBanner.Show($"Đang dịch chuyển tới: {displayName}", new Color(0.82f, 0.65f, 1f), 2f);

        if (playerObj != null)
        {
            PlayerKnightController controller = playerObj.GetComponent<PlayerKnightController>();
            if (controller != null)
                controller.SetControlLocked(true);
        }

        StartCoroutine(LoadPuzzleRoutine(targetPuzzle));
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

    private IEnumerator LoadPuzzleRoutine(string sceneName)
    {
        yield return new WaitForSeconds(loadDelay);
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
