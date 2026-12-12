using UnityEngine;

/// <summary>
/// Gentle multi-harmonic wind sway for Skill Tree canopy clusters.
/// Works seamlessly with NeonAbyssMirrorRoom because mirror reflections negate Z rotation automatically.
/// </summary>
public class FoliageWindSway : MonoBehaviour
{
    [SerializeField] private float swayAngleDegrees = 2.8f;
    [SerializeField] private float swaySpeed = 1.35f;
    [SerializeField] private float horizontalShift = 0.05f;
    [SerializeField] private float phaseOffset = 0f;

    private Quaternion baseRotation;
    private Vector3 baseLocalPos;

    public void Configure(float angleDeg, float speed, float shiftX, float phase)
    {
        swayAngleDegrees = angleDeg;
        swaySpeed = speed;
        horizontalShift = shiftX;
        phaseOffset = phase;
    }

    private void Awake()
    {
        baseRotation = transform.localRotation;
        baseLocalPos = transform.localPosition;
    }

    private void Update()
    {
        float t = Time.time * swaySpeed + phaseOffset;
        float wave = Mathf.Sin(t) * 0.72f + Mathf.Sin(t * 2.13f + 0.8f) * 0.28f;

        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, wave * swayAngleDegrees);
        transform.localPosition = baseLocalPos + new Vector3(wave * horizontalShift, Mathf.Abs(wave) * -0.012f, 0f);
    }
}
