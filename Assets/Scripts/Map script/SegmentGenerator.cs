using System.Collections.Generic;
using UnityEngine;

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

    private readonly List<MapSegment> spawnedSegments =
        new List<MapSegment>();

    private Transform currentExitPoint;

    private void Start()
    {
        GenerateMap();
    }

    private void Update()
    {
        if (GameHub.IsPaused)
            return;

        // Nhấn R để tạo lại map
        if (Input.GetKeyDown(KeyCode.R))
        {
            GenerateMap();
        }
    }

    public void GenerateMap()
    {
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

        if (cameraFollow != null && end.exitPoint != null)
        {
            cameraFollow.SetMaxX(
                end.exitPoint.position.x
            );
        }

        Debug.Log(
            "Map generated successfully! Total segments: "
            + spawnedSegments.Count
        );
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

        // Cập nhật ExitPoint mới
        currentExitPoint = segment.exitPoint;
    }

    // =========================================
    // ĐƯA PLAYER VỀ PLAYERSPAWNPOINT
    // =========================================

    private void SpawnPlayer(MapSegment start)
    {
        if (player == null)
        {
            Debug.LogError(
                "SegmentGenerator: Chưa gán Player!"
            );

            return;
        }

        if (start.playerSpawnPoint == null)
        {
            Debug.LogError(
                "Segment_Start: Chưa gán PlayerSpawnPoint!"
            );

            return;
        }

        Vector3 spawnPosition =
            start.playerSpawnPoint.position;

        // Đặt vị trí Transform
        player.position = spawnPosition;

        // Lấy Rigidbody2D nếu chưa gán
        if (playerRb == null)
        {
            playerRb = player.GetComponent<Rigidbody2D>();
        }

        // Đồng bộ Rigidbody2D
        if (playerRb != null)
        {
            playerRb.position = spawnPosition;

            playerRb.linearVelocity = Vector2.zero;

            playerRb.angularVelocity = 0f;
        }

        // Đồng bộ physics
        Physics2D.SyncTransforms();

        Debug.Log(
            "Player spawned at: " + spawnPosition
        );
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
}