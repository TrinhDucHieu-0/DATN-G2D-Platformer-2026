using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controls the closed Mini-boss Arena encounter (supports Golem + any future additional bosses):
/// - Hides EntryPortal_ArrivalOnly visuals cleanly after Player enters without breaking state.
/// - Spawns/activates the exit portal leading to the next scene ONLY when all arena bosses die.
/// </summary>
public class GolemArenaManager : MonoBehaviour
{
    [Header("Bosses & Exit Portal")]
    [SerializeField] private GolemBossAI golemBoss;
    [SerializeField] private EnemyHealth[] extraArenaBosses;
    [SerializeField] private GameObject exitPortalPrefab;
    [SerializeField] private Transform exitPortalSpawnPoint;
    [SerializeField] private string nextSceneName = "Map1";
    [SerializeField] private float portalSpawnDelay = 1.6f;

    [Header("Entry Portal Visual Control")]
    [SerializeField] private GameObject entryPortalObject;
    [SerializeField] private bool hideEntryPortalVisualOnEnter = true;
    [SerializeField] private float hideEntryPortalDelay = 0.25f;

    [Header("Optional Pre-Placed Exit Portal (Auto-Disabled At Start)")]
    [SerializeField] private GameObject prePlacedExitPortal;

    [Header("Arena Banner")]
    [SerializeField] private bool showArenaMessages = true;

    private readonly HashSet<EnemyHealth> trackedBossHealths = new HashSet<EnemyHealth>();
    private int remainingBossesCount;
    private bool portalSpawned;
    private GameObject spawnedPortal;

    private void Awake()
    {
        if (prePlacedExitPortal != null)
            prePlacedExitPortal.SetActive(false);

        if (entryPortalObject == null)
            entryPortalObject = GameObject.Find("EntryPortal_ArrivalOnly");

        if (FindFirstObjectByType<CoinManager>() == null)
        {
            GameObject coinObj = new GameObject("CoinManager");
            coinObj.AddComponent<CoinManager>();
        }
    }

    private void Start()
    {
        RegisterArenaBosses();

        if (hideEntryPortalVisualOnEnter && entryPortalObject != null)
            StartCoroutine(HideEntryPortalVisualRoutine());

        if (showArenaMessages)
            ShowBanner("TRẬN ĐẤU MINI-BOSS!\nTiêu diệt toàn bộ Boss để mở Cổng Dịch Chuyển (S/Ctrl: Ngồi né Laser)", 4.5f);
    }

    private void OnDestroy()
    {
        foreach (EnemyHealth bossHealth in trackedBossHealths)
        {
            if (bossHealth != null)
                bossHealth.OnDied -= HandleBossHealthDied;
        }
        trackedBossHealths.Clear();

        if (golemBoss != null)
            golemBoss.OnBossDefeated -= HandleBossControllerDefeated;
    }

    private void RegisterArenaBosses()
    {
        trackedBossHealths.Clear();

        if (golemBoss == null)
            golemBoss = FindFirstObjectByType<GolemBossAI>();

        if (golemBoss != null)
            TrackBossHealth(golemBoss.GetComponent<EnemyHealth>());

        if (extraArenaBosses != null)
        {
            for (int i = 0; i < extraArenaBosses.Length; i++)
                TrackBossHealth(extraArenaBosses[i]);
        }

        // Fallback auto-discovery for any future IBossController scripts added to the arena
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IBossController bossCtrl)
            {
                EnemyHealth hp = behaviours[i].GetComponent<EnemyHealth>();
                if (hp != null)
                    TrackBossHealth(hp);
            }
        }

        remainingBossesCount = 0;
        foreach (EnemyHealth hp in trackedBossHealths)
        {
            if (hp != null && !hp.IsDead)
                remainingBossesCount++;
        }

        if (trackedBossHealths.Count == 0 && golemBoss != null)
        {
            golemBoss.OnBossDefeated += HandleBossControllerDefeated;
            remainingBossesCount = golemBoss.IsDead ? 0 : 1;
        }

        if (trackedBossHealths.Count == 0 && golemBoss == null)
            Debug.LogWarning("[GolemArenaManager] Không tìm thấy Boss nào trong Arena scene!", this);
    }

    private void TrackBossHealth(EnemyHealth hp)
    {
        if (hp == null || trackedBossHealths.Contains(hp))
            return;

        trackedBossHealths.Add(hp);
        hp.OnDied += HandleBossHealthDied;
    }

    private void HandleBossHealthDied()
    {
        int aliveCount = 0;
        foreach (EnemyHealth hp in trackedBossHealths)
        {
            if (hp != null && !hp.IsDead)
                aliveCount++;
        }

        remainingBossesCount = aliveCount;
        if (remainingBossesCount <= 0 && !portalSpawned)
            StartCoroutine(SpawnExitPortalRoutine());
    }

    private void HandleBossControllerDefeated()
    {
        remainingBossesCount = 0;
        if (!portalSpawned)
            StartCoroutine(SpawnExitPortalRoutine());
    }

    private IEnumerator HideEntryPortalVisualRoutine()
    {
        if (hideEntryPortalDelay > 0f)
            yield return new WaitForSeconds(hideEntryPortalDelay);

        if (entryPortalObject == null)
            yield break;

        // Hide visual renderers/particles cleanly while keeping the GameObject & transform intact
        Renderer[] renderers = entryPortalObject.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = false;
        }

        ParticleSystem[] particles = entryPortalObject.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
        {
            if (particles[i] != null)
                particles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        Collider2D[] cols = entryPortalObject.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null)
                cols[i].enabled = false;
        }
    }

    private IEnumerator SpawnExitPortalRoutine()
    {
        portalSpawned = true;
        yield return new WaitForSeconds(portalSpawnDelay);

        Vector3 spawnPos = exitPortalSpawnPoint != null
            ? exitPortalSpawnPoint.position
            : new Vector3(9.6f, 0.02f, 0f);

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
                exit.SetNextScene(nextSceneName);
        }

        if (showArenaMessages)
            ShowBanner("BOSS ĐÃ BỊ TIÊU DIỆT!\nCổng dịch chuyển sang màn tiếp theo đã xuất hiện!", 5f);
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
        Canvas canvas = PuzzleUIFactory.CreateOverlayCanvas("ArenaBannerCanvas", 45);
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
