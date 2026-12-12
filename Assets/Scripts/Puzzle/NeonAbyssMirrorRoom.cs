using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Neon Abyss-inspired pitch-black room environment with real-time 2D planar floor reflections
/// and hidden ground/platform visuals. Applied to mini-game scenes (except Puzzle_Fishing).
/// </summary>
public class NeonAbyssMirrorRoom : MonoBehaviour
{
    private const string FishingSceneName = "Puzzle_Fishing";

    [Header("Mirror Plane")]
    [SerializeField] private float floorY = -0.96f;
    [SerializeField] private float roomCenterX = 2f;
    [SerializeField] private float floorSpanWidth = 140f;

    [Header("Reflection Appearance")]
    [SerializeField, Range(0.05f, 0.85f)] private float reflectionAlpha = 0.42f;
    [SerializeField, Range(0.3f, 1.0f)] private float reflectionTint = 0.88f;
    [SerializeField] private float maxReflectionHeight = 5.5f;
    [SerializeField] private float fadeDepth = 4.4f;

    [Header("Horizon Line")]
    [SerializeField] private Color horizonColor = new Color(0.28f, 0.72f, 0.98f, 0.30f);

    private readonly Dictionary<SpriteRenderer, SpriteRenderer> reflections =
        new Dictionary<SpriteRenderer, SpriteRenderer>();
    private readonly HashSet<SpriteRenderer> internalRenderers =
        new HashSet<SpriteRenderer>();
    private readonly List<SpriteRenderer> staleSources =
        new List<SpriteRenderer>();

    private Transform reflectionsRoot;
    private Texture2D fadeTexture;
    private Sprite fadeSprite;
    private float nextDiscoveryTime;
    private bool initialized;

    public static NeonAbyssMirrorRoom EnsureForCurrentScene(float targetFloorY = -0.96f)
    {
        if (SceneManager.GetActiveScene().name == FishingSceneName ||
            FindFirstObjectByType<FishingPuzzleController>() != null)
        {
            return null;
        }

        NeonAbyssMirrorRoom existing = FindFirstObjectByType<NeonAbyssMirrorRoom>();
        if (existing != null)
        {
            existing.floorY = targetFloorY;
            existing.InitializeIfNeeded();
            return existing;
        }

        GameObject go = new GameObject(nameof(NeonAbyssMirrorRoom));
        NeonAbyssMirrorRoom room = go.AddComponent<NeonAbyssMirrorRoom>();
        room.floorY = targetFloorY;
        room.InitializeIfNeeded();
        return room;
    }

    private void Awake()
    {
        if (SceneManager.GetActiveScene().name == FishingSceneName)
        {
            Destroy(gameObject);
            return;
        }

        InitializeIfNeeded();
    }

    private void Start()
    {
        DiscoverReflectiveSprites();
        SyncAllReflections();
    }

    private void LateUpdate()
    {
        if (!initialized)
            return;

        if (Time.time >= nextDiscoveryTime)
        {
            DiscoverReflectiveSprites();
            nextDiscoveryTime = Time.time + 0.25f;
        }

        SyncAllReflections();
    }

    private void OnDestroy()
    {
        if (fadeSprite != null)
            Destroy(fadeSprite);
        if (fadeTexture != null)
            Destroy(fadeTexture);
    }

    public void InitializeIfNeeded()
    {
        if (initialized)
            return;

        initialized = true;
        SetupBlackEnvironment();
        CreateMirrorSurface();
    }

    private void SetupBlackEnvironment()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }

        // Remove/hide medieval sky & mountain backdrop layers
        GameObject bg = GameObject.Find("Background");
        if (bg != null)
            bg.SetActive(false);

        GameObject hubBg = GameObject.Find("HubBackdrop");
        if (hubBg != null)
            hubBg.SetActive(false);

        // Keep floor BoxCollider2D active, hide tiled platform visual ("no visible platform")
        HideGroundVisual("MainGround");
        HideGroundVisual("HubFloor");

        // Hide bulky piano deck slab if present in scene so keys sit cleanly on black mirror floor
        GameObject pianoDeck = GameObject.Find("NeonPianoStageDeck");
        if (pianoDeck != null)
        {
            SpriteRenderer deckSr = pianoDeck.GetComponent<SpriteRenderer>();
            if (deckSr != null)
                deckSr.enabled = false;
        }

        // Hide stone pillar platform in Music puzzle and place a sleek glowing neon pad on the mirror floor
        GameObject musicAltar = GameObject.Find("MusicAltarBase");
        if (musicAltar != null)
        {
            SpriteRenderer altarSr = musicAltar.GetComponent<SpriteRenderer>();
            if (altarSr != null)
                altarSr.enabled = false;

            Collider2D altarCol = musicAltar.GetComponent<Collider2D>();
            if (altarCol != null)
                altarCol.enabled = false;

            CreateNeonMusicAltarPad(musicAltar.transform.position.x);
        }
    }

    private void HideGroundVisual(string objectName)
    {
        GameObject ground = GameObject.Find(objectName);
        if (ground == null)
            return;

        roomCenterX = ground.transform.position.x;
        SpriteRenderer groundSr = ground.GetComponent<SpriteRenderer>();
        if (groundSr != null)
            groundSr.enabled = false;
    }

    private void CreateNeonMusicAltarPad(float xPos)
    {
        if (GameObject.Find("NeonMusicAltarPad") != null)
            return;

        GameObject pad = new GameObject("NeonMusicAltarPad");
        pad.transform.SetParent(transform, false);
        pad.transform.position = new Vector3(xPos, floorY + 0.04f, 0f);
        pad.transform.localScale = new Vector3(2.8f, 0.08f, 1f);

        SpriteRenderer sr = pad.AddComponent<SpriteRenderer>();
        sr.sprite = PuzzleUIFactory.GetWhiteSprite();
        sr.color = new Color(0.76f, 0.36f, 1f, 0.92f);
        sr.sortingOrder = 6;
    }

    private void CreateMirrorSurface()
    {
        reflectionsRoot = new GameObject("ReflectionsContainer").transform;
        reflectionsRoot.SetParent(transform, false);

        // 1. SpriteMask strictly below floorY so reflections never leak above the horizon
        GameObject maskObj = new GameObject("MirrorClipMask");
        maskObj.transform.SetParent(transform, false);
        float maskHeight = 50f;
        maskObj.transform.position = new Vector3(roomCenterX, floorY - maskHeight * 0.5f, 0f);
        maskObj.transform.localScale = new Vector3(floorSpanWidth, maskHeight, 1f);

        SpriteMask mask = maskObj.AddComponent<SpriteMask>();
        mask.sprite = PuzzleUIFactory.GetWhiteSprite();
        mask.isCustomRangeActive = true;
        mask.frontSortingLayerID = 0;
        mask.frontSortingOrder = -1;
        mask.backSortingLayerID = 0;
        mask.backSortingOrder = -100;

        // 2. Crisp razor-thin neon horizon line marking the floor plane
        GameObject horizonObj = new GameObject("MirrorHorizonLine");
        horizonObj.transform.SetParent(transform, false);
        horizonObj.transform.position = new Vector3(roomCenterX, floorY, 0f);
        horizonObj.transform.localScale = new Vector3(floorSpanWidth, 0.024f, 1f);

        SpriteRenderer horizonSr = horizonObj.AddComponent<SpriteRenderer>();
        horizonSr.sprite = PuzzleUIFactory.GetWhiteSprite();
        horizonSr.color = horizonColor;
        horizonSr.sortingLayerID = 0;
        horizonSr.sortingOrder = 1;
        internalRenderers.Add(horizonSr);

        // 3. Smooth vertical gradient black veil fading reflections into pitch-black abyss depth
        fadeTexture = CreateBlackFadeTexture(64);
        fadeSprite = Sprite.Create(
            fadeTexture,
            new Rect(0f, 0f, 1f, 64f),
            new Vector2(0.5f, 1.0f),
            64f
        );

        GameObject veilObj = new GameObject("MirrorFadeVeil");
        veilObj.transform.SetParent(transform, false);
        veilObj.transform.position = new Vector3(roomCenterX, floorY, 0f);
        veilObj.transform.localScale = new Vector3(floorSpanWidth, fadeDepth, 1f);

        SpriteRenderer veilSr = veilObj.AddComponent<SpriteRenderer>();
        veilSr.sprite = fadeSprite;
        veilSr.color = Color.white;
        veilSr.sortingLayerID = 0;
        veilSr.sortingOrder = -2;
        internalRenderers.Add(veilSr);
    }

    private static Texture2D CreateBlackFadeTexture(int height)
    {
        Texture2D tex = new Texture2D(1, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        // Unity Texture2D y=0 is bottom (deep floor), y=height-1 is top (horizon edge)
        for (int y = 0; y < height; y++)
        {
            float distFromHorizon = 1f - (float)y / (height - 1);
            float alpha = Mathf.Lerp(0.06f, 0.98f, Mathf.Pow(distFromHorizon, 0.78f));
            tex.SetPixel(0, y, new Color(0f, 0f, 0f, alpha));
        }

        tex.Apply();
        return tex;
    }

    private void DiscoverReflectiveSprites()
    {
        SpriteRenderer[] allRenderers = FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allRenderers.Length; i++)
        {
            SpriteRenderer src = allRenderers[i];
            if (!ShouldReflect(src) || reflections.ContainsKey(src))
                continue;

            GameObject ghostObj = new GameObject($"Reflect_{src.gameObject.name}");
            ghostObj.transform.SetParent(reflectionsRoot, false);

            SpriteRenderer ghostSr = ghostObj.AddComponent<SpriteRenderer>();
            ghostSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            ghostSr.sortingLayerID = 0;

            internalRenderers.Add(ghostSr);
            reflections.Add(src, ghostSr);
        }
    }

    private bool ShouldReflect(SpriteRenderer src)
    {
        if (src == null || internalRenderers.Contains(src))
            return false;

        if (src.sprite == null)
            return false;

        string n = src.gameObject.name;
        if (n == "MainGround" || n == "HubFloor" || n.StartsWith("BG_Layer_") ||
            n == "Background" || n == "HubBackdrop" ||
            n.StartsWith("Branch_") || n.StartsWith("TrunkBridge_") ||
            n == "NeonPianoStageDeck" || n == "MusicAltarBase")
        {
            return false;
        }

        return true;
    }

    private void SyncAllReflections()
    {
        staleSources.Clear();

        foreach (KeyValuePair<SpriteRenderer, SpriteRenderer> pair in reflections)
        {
            SpriteRenderer src = pair.Key;
            SpriteRenderer ghost = pair.Value;

            if (src == null || ghost == null)
            {
                staleSources.Add(src);
                continue;
            }

            if (!src.enabled || !src.gameObject.activeInHierarchy || src.sprite == null)
            {
                ghost.enabled = false;
                continue;
            }

            float srcBottomY = src.bounds.min.y;
            float heightAboveFloor = Mathf.Max(0f, srcBottomY - floorY);
            if (heightAboveFloor >= maxReflectionHeight)
            {
                ghost.enabled = false;
                continue;
            }

            Vector3 srcPos = src.transform.position;
            Vector3 lossy = src.transform.lossyScale;

            ghost.enabled = true;
            ghost.transform.position = new Vector3(srcPos.x, 2f * floorY - srcPos.y, srcPos.z);
            ghost.transform.rotation = Quaternion.Euler(0f, 0f, -src.transform.eulerAngles.z);
            ghost.transform.localScale = new Vector3(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y), 1f);

            ghost.sprite = src.sprite;
            ghost.drawMode = src.drawMode;
            if (src.drawMode != SpriteDrawMode.Simple)
                ghost.size = src.size;

            ghost.flipX = src.flipX ^ (lossy.x < 0f);
            ghost.flipY = !(src.flipY ^ (lossy.y < 0f));

            float heightFade = Mathf.Clamp01(1f - heightAboveFloor / maxReflectionHeight);
            Color c = src.color;
            c.r *= reflectionTint;
            c.g *= reflectionTint;
            c.b *= reflectionTint;
            c.a *= reflectionAlpha * heightFade;
            ghost.color = c;

            ghost.sortingLayerID = 0;
            ghost.sortingOrder = src.sortingLayerID == 0
                ? Mathf.Clamp(-40 + src.sortingOrder, -95, -5)
                : -6;
        }

        for (int i = 0; i < staleSources.Count; i++)
        {
            SpriteRenderer dead = staleSources[i];
            if (reflections.TryGetValue(dead, out SpriteRenderer ghost))
            {
                if (ghost != null)
                {
                    internalRenderers.Remove(ghost);
                    Destroy(ghost.gameObject);
                }
            }
            reflections.Remove(dead);
        }
    }
}
