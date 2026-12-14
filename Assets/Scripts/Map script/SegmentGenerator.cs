using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SegmentGenerator : MonoBehaviour
{
    [Header("Fixed Segments")]
    [SerializeField] private MapSegment startSegment;
    [SerializeField] private MapSegment endSegment;

    [Header("Normal Segments - No Repetition")]
    [SerializeField] private MapSegment[] normalSegments;

    [Header("Generation Settings")]
    [SerializeField] private Vector3 startPosition = Vector3.zero;

    [Header("Player")]
    [SerializeField] private Transform player;
    [SerializeField] private Rigidbody2D playerRb;

    [Header("Camera")]
    [SerializeField] private CameraFollow cameraFollow;

    [Header("Debug")]
    [SerializeField] private bool allowRegenerateWithR = false;

    private readonly List<MapSegment> spawnedSegments =
        new List<MapSegment>();

    private Transform currentExitPoint;
    private static SegmentGenerator preservedInstance;
    private bool isDuplicate;
    private GameObject playerPrefabSource;
    private float lowestGlobalFloorY = -12f;
    private float nextVoidFailsafeTime;

    private void Awake()
    {
        if (player != null && !player.gameObject.scene.IsValid())
        {
            playerPrefabSource = player.gameObject;
        }

        if (preservedInstance != null && preservedInstance != this)
        {
            if (preservedInstance.playerPrefabSource == null && playerPrefabSource != null)
                preservedInstance.playerPrefabSource = playerPrefabSource;

            isDuplicate = true;
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (isDuplicate || (preservedInstance != null && preservedInstance != this))
            return;

        GenerateMap();
    }

    public void PreserveForPuzzle()
    {
        if (transform.parent != null)
            transform.SetParent(null, true);

        preservedInstance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void SetPreservedMapActive(bool active)
    {
        if (gameObject.activeSelf != active)
            gameObject.SetActive(active);
    }

    public void RestoreAfterPuzzle(Scene returnScene, Vector3 playerPosition, bool restorePlayerPosition)
    {
        SetPreservedMapActive(true);

        if (gameObject.scene != returnScene)
            SceneManager.MoveGameObjectToScene(gameObject, returnScene);

        preservedInstance = null;

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject == null && playerPrefabSource != null)
        {
            Vector3 initialPos = restorePlayerPosition ? playerPosition : ResolveFallbackSpawnPosition();
            playerObject = Instantiate(playerPrefabSource, initialPos, Quaternion.identity);
            playerObject.name = "Player";
            SceneManager.MoveGameObjectToScene(playerObject, returnScene);
        }

        if (playerObject != null)
        {
            player = playerObject.transform;
            playerRb = playerObject.GetComponent<Rigidbody2D>();

            PlayerKnightController playerController = playerObject.GetComponent<PlayerKnightController>();
            if (playerController != null)
                playerController.SetControlLocked(false);

            if (restorePlayerPosition)
            {
                if (playerController != null)
                {
                    playerController.TeleportToSafePosition(playerPosition);
                }
                else
                {
                    player.position = playerPosition;
                    if (playerRb != null)
                    {
                        playerRb.position = (Vector2)playerPosition;
                        playerRb.linearVelocity = Vector2.zero;
                        playerRb.angularVelocity = 0f;
                    }
                }
            }
        }
        else
        {
            Debug.LogError("[SegmentGenerator] RestoreAfterPuzzle không tìm thấy Player hoặc PlayerPrefab để hồi sinh!", this);
        }

        cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (cameraFollow != null)
        {
            cameraFollow.SetTarget(player);
            if (spawnedSegments.Count >= 2)
                ConfigureCameraBounds(spawnedSegments[0], spawnedSegments[spawnedSegments.Count - 1]);
            cameraFollow.SnapToTarget();
        }

        PuzzlePortal[] puzzlePortals = GetComponentsInChildren<PuzzlePortal>(true);
        for (int i = 0; i < puzzlePortals.Length; i++)
        {
            if (puzzlePortals[i] != null)
                puzzlePortals[i].ResetAfterPuzzleReturn();
        }

        Physics2D.SyncTransforms();
    }

    private void Update()
    {
        if (isDuplicate)
            return;

        if (allowRegenerateWithR && Input.GetKeyDown(KeyCode.R))
        {
            GenerateMap();
        }
    }

    private void LateUpdate()
    {
        if (isDuplicate || !gameObject.activeInHierarchy || player == null)
            return;

        if (Time.time < nextVoidFailsafeTime)
            return;

        // Global failsafe: if Player ever falls below the deepest segment floor without hitting a pit trigger, rescue them cleanly.
        if (player.position.y < lowestGlobalFloorY - 5.5f)
        {
            nextVoidFailsafeTime = Time.time + 0.75f;
            RescuePlayerFromVoidFall();
        }
    }

    public void GenerateMap()
    {
        if (isDuplicate)
            return;

        ClearMap();

        if (!ValidateSegments())
        {
            return;
        }

        // =========================
        // 1. TẠO SEGMENT START
        // =========================

        MapSegment start = Instantiate(
            startSegment,
            startPosition,
            Quaternion.identity,
            transform
        );

        spawnedSegments.Add(start);
        RefreshSegmentEnemyAnchors(start);

        currentExitPoint = start.exitPoint;

        // =========================
        // 2. XÁO TRỘN NORMAL
        // =========================

        List<MapSegment> shuffledSegments = ShuffleSegments();

        // =========================
        // 3. TẠO NORMAL SEGMENTS
        // =========================

        foreach (MapSegment prefab in shuffledSegments)
        {
            MapSegment segment = Instantiate(
                prefab,
                Vector3.zero,
                Quaternion.identity,
                transform
            );

            ConnectSegment(segment);

            spawnedSegments.Add(segment);
        }

        // =========================
        // 4. TẠO SEGMENT END
        // =========================

        MapSegment end = Instantiate(
            endSegment,
            Vector3.zero,
            Quaternion.identity,
            transform
        );

        ConnectSegment(end);

        spawnedSegments.Add(end);

        // =========================
        // 5. SPAWN PLAYER SAU KHI
        // TẤT CẢ SEGMENT ĐÃ NỐI
        // =========================

        SpawnPlayer(start);

        // =========================
        // 6. CẬP NHẬT CAMERA
        // =========================

        if (cameraFollow == null && Camera.main != null)
        {
            cameraFollow = Camera.main.GetComponent<CameraFollow>();
        }

        if (cameraFollow != null)
        {
            ConfigureCameraBounds(start, end);
        }

        Debug.Log(
            "Map generated successfully! Total segments: "
            + spawnedSegments.Count
        );
    }

    private void ConfigureCameraBounds(MapSegment start, MapSegment end)
    {
        float globalMinX = start != null && start.entryPoint != null ? start.entryPoint.position.x : transform.position.x;
        float globalMaxX = end != null && end.exitPoint != null ? end.exitPoint.position.x : 240f;

        cameraFollow.SetMinX(globalMinX);
        cameraFollow.SetMaxX(globalMaxX);
        cameraFollow.ClearSegmentZones();

        float lowestFloorY = float.MaxValue;
        float highestTopY = float.MinValue;

        for (int i = 0; i < spawnedSegments.Count; i++)
        {
            MapSegment seg = spawnedSegments[i];
            if (seg == null)
                continue;

            float segMinX = seg.entryPoint != null ? seg.entryPoint.position.x : seg.transform.position.x;
            float segMaxX = seg.exitPoint != null ? seg.exitPoint.position.x : segMinX + 20f;
            float segFloorMinY = float.MaxValue;
            float segTopMaxY = float.MinValue;

            Collider2D[] cols = seg.GetComponentsInChildren<Collider2D>(false);
            for (int c = 0; c < cols.Length; c++)
            {
                if (cols[c] == null || cols[c].isTrigger)
                    continue;

                float top = cols[c].bounds.max.y;
                if (top < segFloorMinY)
                    segFloorMinY = top;
                if (top > segTopMaxY)
                    segTopMaxY = top;

                segMinX = Mathf.Min(segMinX, cols[c].bounds.min.x);
                segMaxX = Mathf.Max(segMaxX, cols[c].bounds.max.x);
            }

            if (segFloorMinY == float.MaxValue)
                segFloorMinY = seg.entryPoint != null ? seg.entryPoint.position.y : 0f;
            if (segTopMaxY == float.MinValue)
                segTopMaxY = segFloorMinY + 6f;

            lowestFloorY = Mathf.Min(lowestFloorY, segFloorMinY);
            highestTopY = Mathf.Max(highestTopY, segTopMaxY);

            cameraFollow.AddSegmentZone(segMinX, segMaxX, segFloorMinY - 2.3f, segTopMaxY + 14f);
        }

        if (lowestFloorY == float.MaxValue)
            lowestFloorY = -2f;
        if (highestTopY == float.MinValue)
            highestTopY = 8f;

        lowestGlobalFloorY = lowestFloorY;
        cameraFollow.SetBoundsY(lowestFloorY - 2.3f, Mathf.Max(highestTopY + 14f, 18f));
    }

    // =========================================
    // XÁO TRỘN NORMAL SEGMENTS KHÔNG LẶP
    // =========================================

    private List<MapSegment> ShuffleSegments()
    {
        List<MapSegment> shuffled =
            new List<MapSegment>(normalSegments);

        // Fisher-Yates Shuffle
        for (int i = shuffled.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);

            MapSegment temp = shuffled[i];

            shuffled[i] = shuffled[randomIndex];

            shuffled[randomIndex] = temp;
        }

        return shuffled;
    }

    // =========================================
    // NỐI ENTRYPOINT VỚI EXITPOINT TRƯỚC ĐÓ
    // =========================================

    private void ConnectSegment(MapSegment segment)
    {
        if (segment.entryPoint == null ||
            segment.exitPoint == null)
        {
            Debug.LogError(
                segment.name +
                " chưa gán EntryPoint hoặc ExitPoint!"
            );

            return;
        }

        // Vị trí ExitPoint của segment trước
        Vector3 targetPosition =
            currentExitPoint.position;

        // Vị trí EntryPoint của segment hiện tại
        Vector3 entryPosition =
            segment.entryPoint.position;

        // Khoảng cách cần dịch chuyển
        Vector3 offset =
            targetPosition - entryPosition;

        // Dịch chuyển segment
        segment.transform.position += offset;
        Physics2D.SyncTransforms();

        // Cập nhật lại neo tuần tra cho toàn bộ Enemy sau khi segment đã được dời tới vị trí mới
        RefreshSegmentEnemyAnchors(segment);
        EnsureSegmentPitProtection(segment);

        // Cập nhật ExitPoint mới
        currentExitPoint = segment.exitPoint;
    }

    private static void EnsureSegmentPitProtection(MapSegment segment)
    {
        if (segment == null)
            return;

        string segName = segment.name;
        if (segName.StartsWith("Segment_01", System.StringComparison.OrdinalIgnoreCase) ||
            segName.StartsWith("Segment_06", System.StringComparison.OrdinalIgnoreCase) ||
            segName.StartsWith("Segment_07", System.StringComparison.OrdinalIgnoreCase))
        {
            AttachPitZoneFromWorldBoundsIfMissing(segment);
        }
    }

    private static void AttachPitZoneFromWorldBoundsIfMissing(MapSegment segment)
    {
        if (segment.GetComponentInChildren<PitHazardRespawn>(true) != null)
            return;

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minY = float.MaxValue;

        Collider2D[] cols = segment.GetComponentsInChildren<Collider2D>(false);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] == null || cols[i].isTrigger)
                continue;

            Bounds b = cols[i].bounds;
            minX = Mathf.Min(minX, b.min.x);
            maxX = Mathf.Max(maxX, b.max.x);
            minY = Mathf.Min(minY, b.min.y);
        }

        if (minX == float.MaxValue)
            return;

        float centerX = (minX + maxX) * 0.5f;
        float width = Mathf.Max(8f, (maxX - minX) + 2.0f);

        GameObject pitObj = new GameObject("PitHazardZone");
        pitObj.layer = 0;
        pitObj.transform.SetParent(segment.transform, false);
        pitObj.transform.position = new Vector3(centerX, minY - 2.60f, 0f);

        BoxCollider2D col = pitObj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(width, 3.2f);

        Transform[] anchors = segment.entryPoint != null
            ? new[] { segment.entryPoint }
            : System.Array.Empty<Transform>();

        PitHazardRespawn pit = pitObj.AddComponent<PitHazardRespawn>();
        pit.Configure(0.20f, anchors);
    }

    private void RescuePlayerFromVoidFall()
    {
        PlayerHealth hp = player.GetComponentInParent<PlayerHealth>();
        if (hp == null || hp.IsDead)
            return;

        int dmg = Mathf.Max(1, Mathf.RoundToInt(hp.MaxHealth * 0.20f));
        hp.TakeDamage(dmg, bypassInvulnerability: true);
        if (hp.IsDead)
            return;

        hp.GrantInvulnerability(0.85f);
        PlayerKnightController ctrl = hp.GetComponent<PlayerKnightController>();
        Vector2 safePos = ResolveVoidRescuePosition(player.position, ctrl);

        if (ctrl != null)
        {
            ctrl.TeleportToSafePosition(safePos);
        }
        else
        {
            player.position = safePos;
            if (playerRb != null)
                playerRb.linearVelocity = Vector2.zero;
        }
    }

    private Vector2 ResolveVoidRescuePosition(Vector3 fallPos, PlayerKnightController ctrl)
    {
        if (ctrl != null && ctrl.HasSafeGroundedPosition && ctrl.LastSafeGroundedPosition.y > lowestGlobalFloorY - 2f)
            return ctrl.LastSafeGroundedPosition + new Vector2(0f, 0.75f);

        float bestDist = float.MaxValue;
        Vector2 bestEntry = ResolveFallbackSpawnPosition();
        for (int i = 0; i < spawnedSegments.Count; i++)
        {
            MapSegment seg = spawnedSegments[i];
            if (seg == null || seg.entryPoint == null)
                continue;

            float d = Mathf.Abs(seg.entryPoint.position.x - fallPos.x);
            if (d < bestDist)
            {
                bestDist = d;
                bestEntry = (Vector2)seg.entryPoint.position + new Vector2(0.8f, 0.9f);
            }
        }
        return bestEntry;
    }

    private static void RefreshSegmentEnemyAnchors(MapSegment segment)
    {
        if (segment == null)
            return;

        IEnemyAIController[] enemies = segment.GetComponentsInChildren<IEnemyAIController>(true);
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i]?.RefreshSpawnAnchor();
        }
    }

    // =========================================
    // ĐƯA PLAYER VỀ PLAYERSPAWNPOINT
    // =========================================

    private void SpawnPlayer(MapSegment start)
    {
        Transform spawnTarget = start.playerSpawnPoint;
        if (spawnTarget == null || !spawnTarget.gameObject.scene.IsValid())
        {
            Transform childSpawn = start.transform.Find("PlayerSpawn");
            spawnTarget = childSpawn != null ? childSpawn : start.entryPoint;
        }

        if (spawnTarget == null)
        {
            Debug.LogError("Segment_Start: Chưa gán PlayerSpawnPoint!", start);
            return;
        }

        Vector3 spawnPosition = spawnTarget.position;

        // Nếu player chưa gán hoặc đang trỏ vào Prefab Asset, tìm trong Scene trước hoặc Instantiate mới
        GameObject[] existingPlayers = GameObject.FindGameObjectsWithTag("Player");
        if (existingPlayers != null && existingPlayers.Length > 0)
        {
            // Giữ lại đúng 1 Player trong scene, tránh sinh trùng 2 Player
            GameObject primaryPlayer = existingPlayers[0];
            for (int i = 1; i < existingPlayers.Length; i++)
            {
                if (existingPlayers[i] != null)
                    Destroy(existingPlayers[i]);
            }

            player = primaryPlayer.transform;
            playerRb = primaryPlayer.GetComponent<Rigidbody2D>();
        }
        else if (player != null && !player.gameObject.scene.IsValid())
        {
            playerPrefabSource = player.gameObject;
            GameObject spawned = Instantiate(player.gameObject, spawnPosition, Quaternion.identity);
            spawned.name = "Player";
            player = spawned.transform;
            playerRb = spawned.GetComponent<Rigidbody2D>();
        }

        if (player == null)
        {
            Debug.LogError("SegmentGenerator: Chưa gán Player và không tìm thấy Player trong Scene!");
            return;
        }

        player.position = spawnPosition;

        if (playerRb == null)
            playerRb = player.GetComponent<Rigidbody2D>();

        if (playerRb != null)
        {
            playerRb.position = spawnPosition;
            playerRb.linearVelocity = Vector2.zero;
            playerRb.angularVelocity = 0f;
        }

        if (cameraFollow != null)
        {
            cameraFollow.SetTarget(player);
            cameraFollow.SnapToTarget();
        }

        Physics2D.SyncTransforms();
    }

    private Vector3 ResolveFallbackSpawnPosition()
    {
        if (spawnedSegments.Count > 0 && spawnedSegments[0] != null)
        {
            MapSegment first = spawnedSegments[0];
            if (first.playerSpawnPoint != null)
                return first.playerSpawnPoint.position;
            if (first.entryPoint != null)
                return first.entryPoint.position;
            return first.transform.position;
        }

        return startPosition;
    }

    // =========================================
    // KIỂM TRA CÁC SEGMENT
    // =========================================

    private bool ValidateSegments()
    {
        if (startSegment == null)
        {
            Debug.LogError(
                "Chưa gán Start Segment!"
            );

            return false;
        }

        if (endSegment == null)
        {
            Debug.LogError(
                "Chưa gán End Segment!"
            );

            return false;
        }

        if (normalSegments == null ||
            normalSegments.Length == 0)
        {
            Debug.LogError(
                "Chưa gán Normal Segments!"
            );

            return false;
        }

        if (startSegment.entryPoint == null ||
            startSegment.exitPoint == null)
        {
            Debug.LogError(
                "Start Segment thiếu EntryPoint hoặc ExitPoint!"
            );

            return false;
        }

        if (startSegment.playerSpawnPoint == null)
        {
            Debug.LogError(
                "Start Segment thiếu PlayerSpawnPoint!"
            );

            return false;
        }

        if (endSegment.entryPoint == null ||
            endSegment.exitPoint == null)
        {
            Debug.LogError(
                "End Segment thiếu EntryPoint hoặc ExitPoint!"
            );

            return false;
        }

        foreach (MapSegment segment in normalSegments)
        {
            if (segment == null)
            {
                Debug.LogError(
                    "Normal Segments có phần tử chưa gán!"
                );

                return false;
            }

            if (segment.entryPoint == null ||
                segment.exitPoint == null)
            {
                Debug.LogError(
                    segment.name +
                    " thiếu EntryPoint hoặc ExitPoint!"
                );

                return false;
            }
        }

        return true;
    }

    // =========================================
    // XÓA MAP CŨ
    // =========================================

    private void ClearMap()
    {
        for (int i = spawnedSegments.Count - 1; i >= 0; i--)
        {
            if (spawnedSegments[i] != null)
            {
                Destroy(spawnedSegments[i].gameObject);
            }
        }

        spawnedSegments.Clear();

        currentExitPoint = null;
    }

    private void OnDestroy()
    {
        if (preservedInstance == this)
            preservedInstance = null;
    }
}