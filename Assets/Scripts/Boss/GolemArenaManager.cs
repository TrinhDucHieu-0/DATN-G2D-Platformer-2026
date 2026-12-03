using System.Collections;
using UnityEngine;

/// <summary>
/// Controls the closed Mini-boss Golem Arena encounter:
/// - No exit portal exists at the start (only arrival portal / entry spawn).
/// - Spawns/activates the exit portal leading to the next scene ONLY when Mini-boss Golem dies.
/// </summary>
public class GolemArenaManager : MonoBehaviour
{
    [Header("Boss & Exit Portal")]
    [SerializeField] private GolemBossAI golemBoss;
    [SerializeField] private GameObject exitPortalPrefab;
    [SerializeField] private Transform exitPortalSpawnPoint;
    [SerializeField] private string nextSceneName = "Map1";
    [SerializeField] private float portalSpawnDelay = 1.6f;

    [Header("Optional Pre-Placed Exit Portal (Auto-Disabled At Start)")]
    [SerializeField] private GameObject prePlacedExitPortal;

    [Header("Arena Banner")]
    [SerializeField] private bool showArenaMessages = true;

    private EnemyHealth bossHealth;
    private bool portalSpawned;
    private GameObject spawnedPortal;

    private void Awake()
    {
        if (prePlacedExitPortal != null)
            prePlacedExitPortal.SetActive(false);
    }

    private void Start()
    {
        if (golemBoss == null)
            golemBoss = FindFirstObjectByType<GolemBossAI>();

        if (golemBoss != null)
        {
            bossHealth = golemBoss.GetComponent<EnemyHealth>();
            golemBoss.OnBossDefeated += HandleBossDefeated;
        }
        else
        {
            Debug.LogWarning("[GolemArenaManager] Không tìm thấy GolemBossAI trong scene!", this);
        }

        if (showArenaMessages)
            ShowBanner("TRẬN ĐẤU MINI-BOSS GOLEM!\nTiêu diệt Golem để mở Cổng Dịch Chuyển (S/Ctrl: Ngồi né Laser)", 4.5f);
    }

    private void OnDestroy()
    {
        if (golemBoss != null)
            golemBoss.OnBossDefeated -= HandleBossDefeated;
    }

    private void HandleBossDefeated()
    {
        if (portalSpawned)
            return;

        StartCoroutine(SpawnExitPortalRoutine());
    }

    private IEnumerator SpawnExitPortalRoutine()
    {
        portalSpawned = true;
        yield return new WaitForSeconds(portalSpawnDelay);

        Vector3 spawnPos = exitPortalSpawnPoint != null
            ? exitPortalSpawnPoint.position
            : new Vector3(8.5f, -1.6f, 0f);

        if (prePlacedExitPortal != null)
        {
            prePlacedExitPortal.transform.position = spawnPos;
            prePlacedExitPortal.SetActive(true);
            spawnedPortal = prePlacedExitPortal;
        }
        else if (exitPortalPrefab != null)
        {
            spawnedPortal = Instantiate(exitPortalPrefab, spawnPos, Quaternion.identity);
        }
        else
        {
            spawnedPortal = CreateFallbackExitPortal(spawnPos);
        }

        if (spawnedPortal != null)
        {
            PortalExit exit = spawnedPortal.GetComponent<PortalExit>() ?? spawnedPortal.GetComponentInChildren<PortalExit>();
            if (exit != null)
            {
                exit.SetNextScene(nextSceneName);
            }
        }

        if (showArenaMessages)
            ShowBanner("GOLEM ĐÃ BỊ TIÊU DIỆT!\nCổng dịch chuyển sang màn tiếp theo đã xuất hiện!", 5f);
    }

    private GameObject CreateFallbackExitPortal(Vector3 pos)
    {
        GameObject portal = new GameObject("ExitPortal_ToNextLevel");
        portal.transform.position = pos;

        BoxCollider2D col = portal.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(1.4f, 2.2f);

        PortalExit exit = portal.AddComponent<PortalExit>();
        exit.SetNextScene(nextSceneName);

        SpriteRenderer sr = portal.AddComponent<SpriteRenderer>();
        sr.color = new Color(0.25f, 0.9f, 1f, 0.9f);
        sr.sortingLayerName = "Player";
        return portal;
    }

    private void ShowBanner(string message, float duration)
    {
        StartCoroutine(BannerRoutine(message, duration));
    }

    private IEnumerator BannerRoutine(string message, float duration)
    {
        UnityEngine.Canvas canvas = PuzzleUIFactory.CreateOverlayCanvas("ArenaBannerCanvas", 45);
        RectTransform panel = PuzzleUIFactory.CreatePanel(
            canvas.transform,
            "ArenaBannerBg",
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -108f),
            new Vector2(680f, 64f),
            new Color(0.06f, 0.08f, 0.14f, 0.82f)
        );

        PuzzleUIFactory.CreateText(
            panel,
            "ArenaBannerText",
            message,
            18,
            TextAnchor.MiddleCenter,
            new Color(0.96f, 0.92f, 0.68f, 1f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(650f, 56f)
        );

        yield return new WaitForSeconds(duration);

        if (canvas != null)
            Destroy(canvas.gameObject);
    }
}
