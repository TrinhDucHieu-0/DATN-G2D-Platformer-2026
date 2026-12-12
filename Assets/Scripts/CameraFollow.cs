using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Smooth 2D camera follower with global bounds and optional per-segment floor clamps
/// so pits (such as Segment_01) never pull the camera down into empty space.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    public struct SegmentCameraZone
    {
        public float minX;
        public float maxX;
        public float minY;
        public float maxY;
    }

    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Camera Settings")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 2f, -10f);
    [SerializeField] private float smoothSpeed = 5f;
    [SerializeField] private float zoneBlendSpeed = 6f;

    [Header("Camera Bounds")]
    [SerializeField] private bool useBounds = false;
    [SerializeField] private float minX = 0f;
    [SerializeField] private float maxX = 100f;
    [SerializeField] private float minY = -3.5f;
    [SerializeField] private float maxY = 18f;

    private Camera cam;
    private readonly List<SegmentCameraZone> segmentZones = new List<SegmentCameraZone>();
    private float smoothedMinY;
    private float smoothedMaxY;
    private bool zoneBoundsInitialized;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        smoothedMinY = minY;
        smoothedMaxY = maxY;
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
                target = player.transform;
        }

        if (target == null)
            return;

        Vector3 targetPosition = target.position + offset;

        if (useBounds && cam != null)
        {
            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;

            float effectiveMinY = minY;
            float effectiveMaxY = maxY;

            if (TryGetZoneBoundsAtX(target.position.x, out float zoneMinY, out float zoneMaxY))
            {
                if (!zoneBoundsInitialized)
                {
                    smoothedMinY = zoneMinY;
                    smoothedMaxY = zoneMaxY;
                    zoneBoundsInitialized = true;
                }
                else
                {
                    smoothedMinY = Mathf.Lerp(smoothedMinY, zoneMinY, zoneBlendSpeed * Time.deltaTime);
                    smoothedMaxY = Mathf.Lerp(smoothedMaxY, zoneMaxY, zoneBlendSpeed * Time.deltaTime);
                }

                effectiveMinY = smoothedMinY;
                effectiveMaxY = smoothedMaxY;
            }

            float minClampX = minX + halfWidth;
            float maxClampX = maxX - halfWidth;
            if (minClampX > maxClampX)
            {
                float midX = (minX + maxX) * 0.5f;
                minClampX = midX;
                maxClampX = midX;
            }

            float minClampY = effectiveMinY + halfHeight;
            float maxClampY = effectiveMaxY - halfHeight;
            if (minClampY > maxClampY)
            {
                maxClampY = minClampY;
            }

            targetPosition.x = Mathf.Clamp(targetPosition.x, minClampX, maxClampX);
            targetPosition.y = Mathf.Clamp(targetPosition.y, minClampY, maxClampY);
        }

        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            smoothSpeed * Time.deltaTime
        );
    }

    private bool TryGetZoneBoundsAtX(float x, out float zoneMinY, out float zoneMaxY)
    {
        for (int i = 0; i < segmentZones.Count; i++)
        {
            SegmentCameraZone zone = segmentZones[i];
            if (x >= zone.minX - 0.5f && x <= zone.maxX + 0.5f)
            {
                zoneMinY = zone.minY;
                zoneMaxY = zone.maxY;
                return true;
            }
        }

        zoneMinY = minY;
        zoneMaxY = maxY;
        return false;
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    public void SnapToTarget()
    {
        if (target == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                target = playerObj.transform;
        }

        if (target == null)
            return;

        if (cam == null)
            cam = GetComponent<Camera>();

        Vector3 targetPosition = target.position + offset;

        if (useBounds && cam != null)
        {
            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;

            float effectiveMinY = minY;
            float effectiveMaxY = maxY;
            if (TryGetZoneBoundsAtX(target.position.x, out float zoneMinY, out float zoneMaxY))
            {
                smoothedMinY = zoneMinY;
                smoothedMaxY = zoneMaxY;
                zoneBoundsInitialized = true;
                effectiveMinY = zoneMinY;
                effectiveMaxY = zoneMaxY;
            }

            float minClampX = minX + halfWidth;
            float maxClampX = maxX - halfWidth;
            if (minClampX > maxClampX)
            {
                float midX = (minX + maxX) * 0.5f;
                minClampX = midX;
                maxClampX = midX;
            }

            float minClampY = effectiveMinY + halfHeight;
            float maxClampY = effectiveMaxY - halfHeight;
            if (minClampY > maxClampY)
                maxClampY = minClampY;

            targetPosition.x = Mathf.Clamp(targetPosition.x, minClampX, maxClampX);
            targetPosition.y = Mathf.Clamp(targetPosition.y, minClampY, maxClampY);
        }

        transform.position = targetPosition;
    }

    public void SetMinX(float value)
    {
        minX = value;
    }

    public void SetMaxX(float value)
    {
        maxX = value;
    }

    public void SetBoundsY(float newMinY, float newMaxY)
    {
        useBounds = true;
        minY = newMinY;
        maxY = Mathf.Max(newMinY + 12f, newMaxY);
        smoothedMinY = minY;
        smoothedMaxY = maxY;
    }

    public void ClearSegmentZones()
    {
        segmentZones.Clear();
        zoneBoundsInitialized = false;
    }

    public void AddSegmentZone(float zoneMinX, float zoneMaxX, float zoneMinY, float zoneMaxY)
    {
        useBounds = true;
        segmentZones.Add(new SegmentCameraZone
        {
            minX = Mathf.Min(zoneMinX, zoneMaxX),
            maxX = Mathf.Max(zoneMinX, zoneMaxX),
            minY = zoneMinY,
            maxY = Mathf.Max(zoneMinY + 12f, zoneMaxY)
        });
    }
}
