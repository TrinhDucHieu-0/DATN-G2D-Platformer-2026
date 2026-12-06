using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene transition portal (used by Segment_End Gate -> GolemArena and GolemArena exit Gate).
/// Preserves player coins & HP through PuzzleSessionManager before loading the next scene.
/// </summary>
public class PortalExit : MonoBehaviour
{
    [Header("Portal Settings")]
    [SerializeField] private string nextSceneName = "Map2";
    [SerializeField] private float loadDelay = 1f;
    [SerializeField] private bool lockPlayerDuringTransition = true;

    private bool isActivated;

    public string NextSceneName => nextSceneName;

    public void SetNextScene(string sceneName)
    {
        if (!string.IsNullOrEmpty(sceneName))
            nextSceneName = sceneName;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isActivated || other == null)
            return;

        bool isPlayer = other.CompareTag("Player") || other.GetComponentInParent<PlayerHealth>() != null;
        if (!isPlayer)
            return;

        if (string.IsNullOrEmpty(nextSceneName))
        {
            Debug.LogWarning("[PortalExit] nextSceneName chưa được thiết lập!", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError($"[PortalExit] Scene '{nextSceneName}' chưa có trong Build Settings!", this);
            return;
        }

        isActivated = true;

        if (lockPlayerDuringTransition)
        {
            PlayerKnightController controller = other.GetComponent<PlayerKnightController>() ?? other.GetComponentInParent<PlayerKnightController>();
            if (controller != null)
                controller.SetControlLocked(true);
        }

        PuzzleSessionManager session = PuzzleSessionManager.GetOrCreate();
        session.SaveStateBeforeTransition(SceneManager.GetActiveScene().name, other.transform.position, savePosition: false);

        Debug.Log("Player đã vào cổng! Chuyển sang " + nextSceneName);
        StartCoroutine(LoadNextScene());
    }

    private IEnumerator LoadNextScene()
    {
        yield return new WaitForSeconds(loadDelay);
        SceneManager.LoadScene(nextSceneName);
    }
}
