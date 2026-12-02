using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Exit portal inside a puzzle map that returns the player to the previous level scene.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class PuzzleReturnPortal : MonoBehaviour
{
    [Header("Return Settings")]
    [SerializeField] private string fallbackReturnScene = "maptest";
    [SerializeField] private float loadDelay = 0.5f;
    [SerializeField] private bool requirePuzzleCompleted = false;
    [SerializeField] private string puzzleId = string.Empty;

    [Header("Visual Label")]
    [SerializeField] private string portalTitle = "CỔNG TRỞ VỀ";
    [SerializeField] private Color portalTint = new Color(0.45f, 0.95f, 1f, 1f);

    private bool isTeleporting;
    private TextMesh floatingLabel;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
            sr.color = portalTint;

        CreateFloatingLabel();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isTeleporting || !other.CompareTag("Player"))
            return;

        PuzzleSessionManager session = PuzzleSessionManager.GetOrCreate();
        if (requirePuzzleCompleted && !string.IsNullOrEmpty(puzzleId) && !session.IsPuzzleCompleted(puzzleId))
        {
            PuzzleToastBanner.Show("Hãy hoàn thành thử thách Puzzle trước khi rời đi!", new Color(1f, 0.55f, 0.45f));
            return;
        }

        isTeleporting = true;

        string targetScene = !string.IsNullOrEmpty(session.ReturnSceneName)
            ? session.ReturnSceneName
            : fallbackReturnScene;

        session.SaveStateBeforeTransition(targetScene, session.ReturnPosition, session.HasReturnPosition);

        PlayerKnightController controller = other.GetComponentInParent<PlayerKnightController>();
        if (controller != null)
            controller.SetControlLocked(true);

        PuzzleToastBanner.Show($"Đang quay về {targetScene}...", new Color(0.55f, 0.95f, 1f), 1.8f);
        StartCoroutine(ReturnRoutine(targetScene));
    }

    private IEnumerator ReturnRoutine(string targetScene)
    {
        yield return new WaitForSeconds(loadDelay);
        SceneManager.LoadScene(targetScene);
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
        floatingLabel.color = new Color(0.75f, 0.98f, 1f, 1f);

        MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
        if (mr != null)
            mr.sortingOrder = 25;
    }
}
