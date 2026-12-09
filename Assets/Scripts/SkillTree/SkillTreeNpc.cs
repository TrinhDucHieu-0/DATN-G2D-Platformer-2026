using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Wandering Swordsman NPC standing on the right side of the Skill Tree Hub.
/// Lets Player read dialogue, open the quick Skill Tree overlay, claim a one-time starter gift,
/// or refund all skill points for free experimentation.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class SkillTreeNpc : MonoBehaviour
{
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [SerializeField] private bool spriteFacesRightByDefault = true;

    private bool playerInside;
    private bool dialogueOpen;
    private TextMesh promptText;
    private SpriteRenderer spriteRenderer;
    private Transform playerTransform;

    private Canvas dialogueCanvas;
    private Text bodyText;
    private Button giftButton;

    private void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.4f, 2.6f);
        col.offset = new Vector2(0f, 0.85f);

        spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
        CreatePromptLabel();
    }

    private void Update()
    {
        UpdateFacingPlayer();

        if (!playerInside)
            return;

        if (Input.GetKeyDown(interactKey))
        {
            if (dialogueOpen)
                CloseDialogue();
            else
                OpenDialogue();
        }
        else if (dialogueOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseDialogue();
        }
    }

    private void UpdateFacingPlayer()
    {
        if (spriteRenderer == null)
            return;

        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
                playerTransform = playerObj.transform;
        }

        if (playerTransform == null)
            return;

        float dx = playerTransform.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.15f)
        {
            bool playerIsLeft = dx < 0f;
            spriteRenderer.flipX = spriteFacesRightByDefault ? playerIsLeft : !playerIsLeft;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInside = true;
        if (promptText != null)
            promptText.text = "KIẾM SĨ LANG THANG\n[Nhấn E để nói chuyện]";
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInside = false;
        if (promptText != null)
            promptText.text = "KIẾM SĨ LANG THANG";
        CloseDialogue();
    }

    private void OpenDialogue()
    {
        if (dialogueCanvas == null)
            BuildDialogueUi();

        dialogueOpen = true;
        dialogueCanvas.gameObject.SetActive(true);
        RefreshDialogue();

        PlayerKnightController player = FindFirstObjectByType<PlayerKnightController>();
        if (player != null)
            player.SetControlLocked(true);
    }

    private void CloseDialogue()
    {
        if (!dialogueOpen)
            return;

        dialogueOpen = false;
        if (dialogueCanvas != null)
            dialogueCanvas.gameObject.SetActive(false);

        PlayerKnightController player = FindFirstObjectByType<PlayerKnightController>();
        if (player != null && (SkillTreeManager.Instance == null || !SkillTreeManager.Instance.IsTreeUiOpen))
            player.SetControlLocked(false);
    }

    private void BuildDialogueUi()
    {
        dialogueCanvas = PuzzleUIFactory.CreateOverlayCanvas("NpcDialogueCanvas", 90);
        RectTransform panel = PuzzleUIFactory.CreatePanel(
            dialogueCanvas.transform,
            "DialoguePanel",
            new Vector2(0.16f, 0.08f),
            new Vector2(0.84f, 0.36f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.06f, 0.09f, 0.15f, 0.94f)
        );

        PuzzleUIFactory.CreateText(
            panel,
            "SpeakerName",
            "KIẾM SĨ LANG THANG",
            22,
            TextAnchor.MiddleLeft,
            new Color(0.55f, 1f, 0.72f),
            new Vector2(0.04f, 0.74f),
            new Vector2(0.75f, 0.95f),
            Vector2.zero,
            Vector2.zero
        );

        bodyText = PuzzleUIFactory.CreateText(
            panel,
            "DialogueBody",
            string.Empty,
            19,
            TextAnchor.UpperLeft,
            Color.white,
            new Vector2(0.04f, 0.28f),
            new Vector2(0.96f, 0.72f),
            Vector2.zero,
            Vector2.zero
        );

        Button openTreeBtn = PuzzleUIFactory.CreateButton(
            panel,
            "OpenTreeBtn",
            "Mở Cây Kỹ Năng [TAB]",
            new Vector2(0.04f, 0.06f),
            new Vector2(0.32f, 0.24f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.16f, 0.48f, 0.30f, 1f),
            16
        );
        openTreeBtn.onClick.AddListener(() =>
        {
            CloseDialogue();
            SkillTreeManager.GetOrCreate().ToggleTreeOverlay();
        });

        giftButton = PuzzleUIFactory.CreateButton(
            panel,
            "GiftBtn",
            "Nhận quà (+30 Vàng)",
            new Vector2(0.34f, 0.06f),
            new Vector2(0.60f, 0.24f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.55f, 0.44f, 0.12f, 1f),
            16
        );
        giftButton.onClick.AddListener(() =>
        {
            if (SkillTreeManager.GetOrCreate().TryClaimStarterGift(30))
                RefreshDialogue();
        });

        Button refundBtn = PuzzleUIFactory.CreateButton(
            panel,
            "RefundBtn",
            "Tẩy điểm (Hoàn Vàng)",
            new Vector2(0.62f, 0.06f),
            new Vector2(0.84f, 0.24f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.24f, 0.30f, 0.42f, 1f),
            16
        );
        refundBtn.onClick.AddListener(() =>
        {
            SkillTreeManager.GetOrCreate().RefundAllNodes();
            RefreshDialogue();
        });

        Button closeBtn = PuzzleUIFactory.CreateButton(
            panel,
            "CloseBtn",
            "Đóng [E]",
            new Vector2(0.86f, 0.06f),
            new Vector2(0.96f, 0.24f),
            Vector2.zero,
            Vector2.zero,
            new Color(0.42f, 0.18f, 0.20f, 1f),
            16
        );
        closeBtn.onClick.AddListener(CloseDialogue);

        dialogueCanvas.gameObject.SetActive(false);
    }

    private void RefreshDialogue()
    {
        SkillTreeManager mgr = SkillTreeManager.GetOrCreate();
        mgr.SyncGoldFromLiveScene();

        if (bodyText != null)
        {
            bodyText.text =
                "Ta là kiếm sĩ lang thang dừng chân bên Cây Cổ Thụ này. Mỗi lần gục ngã, linh hồn ngươi sẽ quay về đây.\n" +
                "Vàng kiếm được vẫn còn nguyên — hãy rèn lại kiếm thuật (nhánh trái) hoặc thân pháp (nhánh phải),\n" +
                $"rồi bước qua Cổng xanh bên trái để tiếp tục chiến đấu! (Hiện có: {mgr.PersistentGold} Vàng)";
        }

        if (giftButton != null)
            giftButton.gameObject.SetActive(!mgr.StarterGiftClaimed);
    }

    private void CreatePromptLabel()
    {
        GameObject labelObj = new GameObject("NpcPromptLabel");
        labelObj.transform.SetParent(transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 1.95f, 0f);
        labelObj.transform.localScale = Vector3.one * 0.1f;

        promptText = labelObj.AddComponent<TextMesh>();
        promptText.text = "KIẾM SĨ LANG THANG";
        promptText.anchor = TextAnchor.LowerCenter;
        promptText.alignment = TextAlignment.Center;
        promptText.fontSize = 32;
        promptText.characterSize = 0.85f;
        promptText.color = new Color(0.75f, 0.94f, 1f);
        promptText.font = PuzzleUIFactory.GetDefaultFont();

        MeshRenderer mr = labelObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sortingOrder = 25;
            if (promptText.font != null)
                mr.sharedMaterial = promptText.font.material;
        }
    }
}
