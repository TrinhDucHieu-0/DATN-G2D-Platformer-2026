
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;

    [Header("Camera Settings")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 2f, -10f);
    [SerializeField] private float smoothSpeed = 5f;

    [Header("Camera Bounds")]
    [SerializeField] private bool useBounds = false;
    [SerializeField] private float minX = 0f;
    [SerializeField] private float maxX = 100f;
    [SerializeField] private float minY = -10f;
    [SerializeField] private float maxY = 10f;

    private Camera cam;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void LateUpdate()
    {
        // Nếu chưa gán Target thì tìm Player
        if (target == null)
        {
            GameObject player =
                GameObject.FindGameObjectWithTag("Player");

            if (player != null)
            {
                target = player.transform;
            }
        }

        if (target == null)
            return;

        // Vị trí camera mong muốn
        Vector3 targetPosition = target.position + offset;

        // Giới hạn camera nếu bật Bounds
        if (useBounds && cam != null)
        {
            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;

            targetPosition.x = Mathf.Clamp(
                targetPosition.x,
                minX + halfWidth,
                maxX - halfWidth
            );

            targetPosition.y = Mathf.Clamp(
                targetPosition.y,
                minY + halfHeight,
                maxY - halfHeight
            );
        }

        // Camera di chuyển mượt
        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            smoothSpeed * Time.deltaTime
        );
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    public void SetMaxX(float value)
    {
        maxX = value;
    }
}
