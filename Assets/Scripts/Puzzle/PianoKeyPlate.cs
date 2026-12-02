using UnityEngine;

/// <summary>
/// Neon Abyss-style flat floor piano key pad (trigger-only, zero movement obstruction).
/// Glows with a vertical neon beam when targeted and depresses smoothly when activated.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class PianoKeyPlate : MonoBehaviour
{
    [SerializeField] private int keyIndex;
    [SerializeField] private string noteName = "DO";
    [SerializeField] private float frequencyHz = 261.63f;

    [Header("Neon Colors")]
    [SerializeField] private Color idleColor = new Color(0.84f, 0.88f, 0.96f, 1f);
    [SerializeField] private Color neonAccentColor = new Color(0.25f, 0.92f, 1f, 1f);
    [SerializeField] private Color successColor = new Color(0.3f, 1f, 0.55f, 1f);
    [SerializeField] private Color errorColor = new Color(1f, 0.28f, 0.35f, 1f);

    private PianoPuzzleController controller;
    private SpriteRenderer spriteRenderer;
    private SpriteRenderer beamRenderer;
    private GameObject arrowIndicator;
    private GameObject neonBeamObj;
    private TextMesh noteTextMesh;
    private AudioClip noteClip;

    private Vector3 baseLocalPos;
    private float currentPressOffset;
    private float targetPressOffset;
    private bool isTarget;
    private bool isCelebrating;
    private float flashTimer;

    public int KeyIndex => keyIndex;
    public string NoteName => noteName;
    public AudioClip NoteClip => noteClip;
    public Color NeonAccentColor => neonAccentColor;

    public void Initialize(PianoPuzzleController owner, int index, string label, float hz, Color accent)
    {
        controller = owner;
        keyIndex = index;
        noteName = label;
        frequencyHz = hz;
        neonAccentColor = accent;
        EnsureVisuals();
    }

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;

        spriteRenderer = GetComponent<SpriteRenderer>();
        baseLocalPos = transform.localPosition;
        EnsureVisuals();
    }

    public void SetBasePosition(Vector3 localPos)
    {
        transform.localPosition = localPos;
        baseLocalPos = localPos;
    }

    private void Update()
    {
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f)
                ApplyStateColor();
        }

        // Smooth key sink / spring back animation
        currentPressOffset = Mathf.Lerp(currentPressOffset, targetPressOffset, Time.deltaTime * 16f);
        if (Mathf.Abs(currentPressOffset - targetPressOffset) < 0.002f && targetPressOffset < 0f)
            targetPressOffset = 0f;

        transform.localPosition = baseLocalPos + new Vector3(0f, currentPressOffset, 0f);

        // Pulse Neon Light Beam & arrow when targeted
        if (neonBeamObj != null && neonBeamObj.activeSelf && beamRenderer != null)
        {
            float pulse = 0.32f + 0.16f * Mathf.Sin(Time.time * 6.5f);
            Color c = neonAccentColor;
            c.a = pulse;
            beamRenderer.color = c;
        }

        if (arrowIndicator != null && arrowIndicator.activeSelf)
        {
            float bob = Mathf.Sin(Time.time * 7f) * 0.16f;
            arrowIndicator.transform.localPosition = new Vector3(0f, 3.2f + bob, 0f);
        }
    }

    public void SetTarget(bool target)
    {
        isTarget = target;
        isCelebrating = false;

        if (arrowIndicator != null)
            arrowIndicator.SetActive(target);

        if (neonBeamObj != null)
            neonBeamObj.SetActive(target);

        if (flashTimer <= 0f)
            ApplyStateColor();
    }

    public void SetCelebrating(bool celebrating, Color color)
    {
        isCelebrating = celebrating;
        if (arrowIndicator != null)
            arrowIndicator.SetActive(false);

        if (neonBeamObj != null)
            neonBeamObj.SetActive(celebrating);

        if (beamRenderer != null && celebrating)
        {
            Color bc = color;
            bc.a = 0.28f;
            beamRenderer.color = bc;
        }

        if (spriteRenderer != null && celebrating)
            spriteRenderer.color = color;
    }

    public void PressKeyVisual(bool isCorrect)
    {
        targetPressOffset = -0.09f;
        flashTimer = isCorrect ? 0.35f : 0.4f;
        if (spriteRenderer != null)
            spriteRenderer.color = isCorrect ? successColor : errorColor;

        if (isCorrect)
            SpawnFloatingNote();
    }

    private void ApplyStateColor()
    {
        if (spriteRenderer == null || isCelebrating)
            return;

        spriteRenderer.color = isTarget ? neonAccentColor : idleColor;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        Rigidbody2D playerRb = other.GetComponentInParent<Rigidbody2D>();
        bool isStomp = playerRb != null && playerRb.linearVelocity.y < -1.8f;

        if (controller != null)
            controller.OnKeyTouched(this, isStomp, explicitAction: false);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.J))
        {
            if (controller != null)
                controller.OnKeyTouched(this, isStomp: false, explicitAction: true);
        }
    }

    private void SpawnFloatingNote()
    {
        GameObject noteObj = new GameObject("FloatingNote");
        noteObj.transform.position = transform.position + new Vector3(0f, 0.6f, 0f);
        noteObj.AddComponent<FloatingMusicNoteVisual>().Initialize(noteName, neonAccentColor);
    }

    private void EnsureVisuals()
    {
        if (noteClip == null)
            noteClip = PuzzleAudioSynth.CreateTone(frequencyHz, 0.42f, 0.25f);

        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (neonBeamObj == null)
        {
            Transform existingBeam = transform.Find("NeonBeam");
            if (existingBeam != null)
            {
                neonBeamObj = existingBeam.gameObject;
                beamRenderer = neonBeamObj.GetComponent<SpriteRenderer>();
            }
            else
            {
                neonBeamObj = new GameObject("NeonBeam");
                neonBeamObj.transform.SetParent(transform, false);
                neonBeamObj.transform.localPosition = new Vector3(0f, 5.5f, 0f);
                neonBeamObj.transform.localScale = new Vector3(0.85f, 11f, 1f);

                beamRenderer = neonBeamObj.AddComponent<SpriteRenderer>();
                beamRenderer.sprite = PuzzleUIFactory.GetWhiteSprite();
                beamRenderer.sortingOrder = 4;
            }
        }

        if (arrowIndicator == null)
        {
            Transform existingArrow = transform.Find("TargetArrow");
            if (existingArrow != null)
            {
                arrowIndicator = existingArrow.gameObject;
            }
            else
            {
                arrowIndicator = new GameObject("TargetArrow");
                arrowIndicator.transform.SetParent(transform, false);
                arrowIndicator.transform.localPosition = new Vector3(0f, 3.2f, 0f);
                arrowIndicator.transform.localScale = Vector3.one * 0.16f;

                TextMesh tm = arrowIndicator.AddComponent<TextMesh>();
                tm.text = "♪ ▼ ♪";
                tm.fontSize = 44;
                tm.characterSize = 0.8f;
                tm.alignment = TextAlignment.Center;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.color = new Color(1f, 0.94f, 0.3f, 1f);

                MeshRenderer mr = arrowIndicator.GetComponent<MeshRenderer>();
                if (mr != null)
                    mr.sortingOrder = 25;
            }
        }

        if (noteTextMesh == null)
        {
            Transform existingLabel = transform.Find("NoteLabel");
            if (existingLabel != null)
            {
                noteTextMesh = existingLabel.GetComponent<TextMesh>();
            }
            else
            {
                GameObject labelObj = new GameObject("NoteLabel");
                labelObj.transform.SetParent(transform, false);
                labelObj.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                labelObj.transform.localScale = Vector3.one * 0.11f;

                noteTextMesh = labelObj.AddComponent<TextMesh>();
                noteTextMesh.fontSize = 38;
                noteTextMesh.characterSize = 0.7f;
                noteTextMesh.alignment = TextAlignment.Center;
                noteTextMesh.anchor = TextAnchor.MiddleCenter;
                noteTextMesh.color = Color.white;

                MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
                if (mr != null)
                    mr.sortingOrder = 22;
            }
        }

        if (noteTextMesh != null)
            noteTextMesh.text = noteName;

        neonBeamObj.SetActive(isTarget);
        arrowIndicator.SetActive(isTarget);
        ApplyStateColor();
    }
}

public class FloatingMusicNoteVisual : MonoBehaviour
{
    private TextMesh textMesh;
    private float elapsed;
    private const float Lifetime = 0.75f;

    public void Initialize(string noteLabel, Color color)
    {
        transform.localScale = Vector3.one * 0.14f;
        textMesh = gameObject.AddComponent<TextMesh>();
        textMesh.text = $"♫ {noteLabel}";
        textMesh.fontSize = 42;
        textMesh.characterSize = 0.75f;
        textMesh.alignment = TextAlignment.Center;
        textMesh.anchor = TextAnchor.MiddleCenter;
        textMesh.color = color;

        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr != null)
            mr.sortingOrder = 26;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        transform.position += Vector3.up * (1.8f * Time.deltaTime);

        if (textMesh != null)
        {
            Color c = textMesh.color;
            c.a = Mathf.Clamp01(1f - elapsed / Lifetime);
            textMesh.color = c;
        }

        if (elapsed >= Lifetime)
            Destroy(gameObject);
    }
}
