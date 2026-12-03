using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PortalExit : MonoBehaviour
{
    [Header("Portal Settings")]
    [SerializeField] private string nextSceneName = "Map2";
    [SerializeField] private float loadDelay = 1f;

    private bool isActivated;

    public void SetNextScene(string sceneName)
    {
        if (!string.IsNullOrEmpty(sceneName))
            nextSceneName = sceneName;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Chỉ cho Player kích hoạt cổng
        if (!other.CompareTag("Player"))
            return;

        if (isActivated)
            return;

        isActivated = true;

        Debug.Log("Player đã vào cổng! Chuyển sang " + nextSceneName);

        StartCoroutine(LoadNextScene());
    }

    private IEnumerator LoadNextScene()
    {
        // Chờ một chút trước khi chuyển map
        yield return new WaitForSeconds(loadDelay);

        // Chuyển sang Scene tiếp theo
        SceneManager.LoadScene(nextSceneName);
    }
}
