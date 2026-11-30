
using UnityEngine;

public class ParallaxLayer : MonoBehaviour
{
    [Header("Camera")]
    [SerializeField] private Transform cameraTransform;

    [Header("Parallax Settings")]
    [Range(0f, 1f)]
    [SerializeField] private float parallaxFactor = 0.3f;

    private Vector3 startPosition;
    private Vector3 cameraStartPosition;

    private void Start()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform == null)
        {
            Debug.LogError("ParallaxLayer: Chưa có Camera!");
            enabled = false;
            return;
        }

        startPosition = transform.position;
        cameraStartPosition = cameraTransform.position;
    }

    private void LateUpdate()
    {
        if (cameraTransform == null)
            return;

        Vector3 cameraOffset =
            cameraTransform.position - cameraStartPosition;

        Vector3 targetPosition = startPosition;

        targetPosition.x += cameraOffset.x * parallaxFactor;
        targetPosition.y += cameraOffset.y * parallaxFactor;

        transform.position = targetPosition;
    }
}
