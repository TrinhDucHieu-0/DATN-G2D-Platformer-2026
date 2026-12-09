using UnityEngine;

/// <summary>
/// World-space interactive skill node placed along the branches of the Skill Tree in SkillTreeHub.
/// Displays crisp glowing emerald-square state and lets Player press [E] right at the branch to unlock.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class SkillTreeNodeInteractable : MonoBehaviour
{
    [SerializeField] private string nodeId;
    [SerializeField] private KeyCode interactKey = KeyCode.E;

    private SpriteRenderer boxRenderer;
    private SpriteRenderer fillRenderer;
    private TextMesh statusText;
    private TextMesh detailText;
    private AudioSource audioSource;
    private AudioClip unlockClip;
    private AudioClip denyClip;
    private bool playerInside;
    private float pulseTimer;

    public string NodeId => nodeId;

    public void SetNodeId(string id)
    {
        nodeId = id;
    }

    private void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(1.45f, 1.45f);

        boxRenderer = GetComponent<SpriteRenderer>();
        Transform fillChild = transform.Find("InnerFill");
        if (fillChild != null)
            fillRenderer = fillChild.GetComponent<SpriteRenderer>();

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        unlockClip = PuzzleAudioSynth.CreateSuccessFanfare(0.24f);
        denyClip = PuzzleAudioSynth.CreateTone(185f, 0.14f, 0.16f);

        CreateWorldLabels();
    }

    private void OnEnable()
    {
        if (SkillTreeManager.Instance != null)
            SkillTreeManager.Instance.OnSkillTreeChanged += RefreshVisuals;
    }

    private void Start()
    {
        if (SkillTreeManager.Instance != null)
        {
            SkillTreeManager.Instance.OnSkillTreeChanged -= RefreshVisuals;
            SkillTreeManager.Instance.OnSkillTreeChanged += RefreshVisuals;
        }
        RefreshVisuals();
    }

    private void OnDisable()
    {
        if (SkillTreeManager.Instance != null)
            SkillTreeManager.Instance.OnSkillTreeChanged -= RefreshVisuals;
    }

    private void Update()
    {
        pulseTimer += Time.deltaTime;
        if (boxRenderer != null && SkillTreeManager.Instance != null)
        {
            bool canBuy = SkillTreeManager.Instance.CanUnlock(nodeId, out _);
            if (canBuy)
            {
                float s = 1f + Mathf.Sin(pulseTimer * 4.5f) * 0.06f;
                transform.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                transform.localScale = Vector3.one;
            }
        }

        if (!playerInside || SkillTreeManager.Instance == null || SkillTreeManager.Instance.IsTreeUiOpen)
            return;

        if (Input.GetKeyDown(interactKey))
        {
            if (SkillTreeManager.Instance.TryUnlockNode(nodeId))
            {
                if (audioSource != null && unlockClip != null)
                    audioSource.PlayOneShot(unlockClip);
                RefreshVisuals();
            }
            else
            {
                if (audioSource != null && denyClip != null)
                    audioSource.PlayOneShot(denyClip);
                RefreshVisuals();
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInside = true;
        RefreshVisuals();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInside = false;
        RefreshVisuals();
    }

    public void RefreshVisuals()
    {
        SkillTreeManager mgr = SkillTreeManager.GetOrCreate();
        SkillTreeManager.SkillNodeDef node = mgr.GetNode(nodeId);
        if (node == null)
            return;

        bool unlocked = mgr.IsUnlocked(nodeId);
        bool canBuy = mgr.CanUnlock(nodeId, out string reason);
        bool prereqMet = mgr.ArePrerequisitesMet(node);

        if (boxRenderer != null)
        {
            if (unlocked)
                boxRenderer.color = new Color(0.28f, 1f, 0.56f, 1f);
            else if (canBuy)
                boxRenderer.color = new Color(0.22f, 0.90f, 0.42f, 1f);
            else if (prereqMet)
                boxRenderer.color = new Color(0.16f, 0.60f, 0.34f, 0.92f);
            else
                boxRenderer.color = new Color(0.28f, 0.36f, 0.34f, 0.65f);
        }

        if (fillRenderer != null)
        {
            fillRenderer.color = unlocked
                ? new Color(0.32f, 0.96f, 0.72f, 0.88f)
                : (canBuy ? new Color(0.14f, 0.52f, 0.28f, 0.45f) : new Color(0.06f, 0.12f, 0.10f, 0.55f));
        }

        if (statusText != null)
        {
            if (unlocked)
            {
                statusText.text = $"{node.title}\n[ĐÃ MỞ]";
                statusText.color = new Color(0.60f, 1f, 0.78f);
            }
            else if (playerInside)
            {
                statusText.text = $"{node.title}\n{reason}";
                statusText.color = canBuy ? new Color(0.75f, 1f, 0.65f) : new Color(1f, 0.78f, 0.55f);
            }
            else
            {
                statusText.text = $"{node.cost}V";
                statusText.color = prereqMet ? new Color(0.85f, 1f, 0.85f) : new Color(0.65f, 0.68f, 0.72f);
            }
        }

        if (detailText != null)
        {
            detailText.gameObject.SetActive(playerInside);
            if (playerInside)
                detailText.text = node.description;
        }
    }

    private void CreateWorldLabels()
    {
        GameObject topObj = new GameObject("NodeStatusLabel");
        topObj.transform.SetParent(transform, false);
        topObj.transform.localPosition = new Vector3(0f, 0.72f, 0f);
        topObj.transform.localScale = Vector3.one * 0.1f;

        statusText = topObj.AddComponent<TextMesh>();
        statusText.anchor = TextAnchor.LowerCenter;
        statusText.alignment = TextAlignment.Center;
        statusText.fontSize = 30;
        statusText.characterSize = 0.8f;
        statusText.font = PuzzleUIFactory.GetDefaultFont();

        MeshRenderer topMr = topObj.GetComponent<MeshRenderer>();
        if (topMr != null)
        {
            topMr.sortingOrder = 25;
            if (statusText.font != null)
                topMr.sharedMaterial = statusText.font.material;
        }

        GameObject botObj = new GameObject("NodeDetailLabel");
        botObj.transform.SetParent(transform, false);
        botObj.transform.localPosition = new Vector3(0f, -0.68f, 0f);
        botObj.transform.localScale = Vector3.one * 0.1f;

        detailText = botObj.AddComponent<TextMesh>();
        detailText.anchor = TextAnchor.UpperCenter;
        detailText.alignment = TextAlignment.Center;
        detailText.fontSize = 26;
        detailText.characterSize = 0.78f;
        detailText.color = new Color(0.85f, 0.95f, 1f);
        detailText.font = PuzzleUIFactory.GetDefaultFont();

        MeshRenderer botMr = botObj.GetComponent<MeshRenderer>();
        if (botMr != null)
        {
            botMr.sortingOrder = 25;
            if (detailText.font != null)
                botMr.sharedMaterial = detailText.font.material;
        }
        botObj.SetActive(false);
    }
}
