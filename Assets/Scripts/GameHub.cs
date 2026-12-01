using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class GameHub : MonoBehaviour
{
    private const string VolumePreferenceKey = "Platformer.MasterVolume";

    private static GameHub instance;

    private GameHubSettings settings;
    private PlayerHealth playerHealth;
    private PlayerMana playerMana;
    private bool isPaused;
    private bool isMainMenu;
    private bool volumeChanged;
    private float previousTimeScale = 1f;
    private float volume = 1f;

    private GUIStyle labelStyle;
    private GUIStyle valueStyle;
    private GUIStyle titleStyle;
    private GUIStyle buttonTextStyle;
    private GUIStyle hintStyle;
    private int styleFontSize = -1;

    public static bool IsPaused => instance != null && instance.isPaused;

    private string MainMenuSceneName => settings != null &&
        !string.IsNullOrEmpty(settings.MainMenuSceneName)
            ? settings.MainMenuSceneName
            : "MainMenu";

    private string GameplaySceneName => settings != null &&
        !string.IsNullOrEmpty(settings.GameplaySceneName)
            ? settings.GameplaySceneName
            : "maptest";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
            return;

        GameObject hubObject = new GameObject("GameHub");
        instance = hubObject.AddComponent<GameHub>();
        DontDestroyOnLoad(hubObject);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        settings = Resources.Load<GameHubSettings>("GameHubSettings");
        if (settings == null)
            Debug.LogWarning("GameHubSettings chưa được tải; dùng giao diện mặc định.", this);

        volume = Mathf.Clamp01(
            PlayerPrefs.GetFloat(VolumePreferenceKey, AudioListener.volume)
        );
        AudioListener.volume = volume;
        isMainMenu = SceneManager.GetActiveScene().name == MainMenuSceneName;
        FindPlayer();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance != this)
            return;

        if (isPaused)
            Time.timeScale = previousTimeScale;

        SaveVolume();
        instance = null;
    }

    private void OnApplicationQuit()
    {
        SaveVolume();
    }

    private void Update()
    {
        if (isMainMenu)
            return;

        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            SetPaused(!isPaused);

        if (playerHealth == null || playerMana == null)
            FindPlayer();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (isPaused)
            SetPaused(false);

        isMainMenu = scene.name == MainMenuSceneName;

        if (isMainMenu)
        {
            playerHealth = null;
            playerMana = null;
        }
        else
        {
            FindPlayer();
        }
    }

    private void FindPlayer()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player == null)
        {
            playerHealth = null;
            playerMana = null;
            return;
        }

        playerHealth = player.GetComponent<PlayerHealth>();
        playerMana = player.GetComponent<PlayerMana>();
    }

    private void SetPaused(bool pause)
    {
        if (isPaused == pause)
            return;

        if (pause)
        {
            previousTimeScale = Time.timeScale;
            isPaused = true;
            Time.timeScale = 0f;
            return;
        }

        isPaused = false;
        Time.timeScale = previousTimeScale;
        SaveVolume();
    }

    private void SaveVolume()
    {
        if (!volumeChanged)
            return;

        PlayerPrefs.SetFloat(VolumePreferenceKey, volume);
        PlayerPrefs.Save();
        volumeChanged = false;
    }

    private void OnGUI()
    {
        float scale = Mathf.Clamp(Screen.height / 900f, 0.75f, 1.35f);
        EnsureStyles(scale);

        if (isMainMenu)
        {
            DrawMainMenu(scale);
            return;
        }

        DrawHud(scale);

        float padding = 18f * scale;
        float pauseWidth = 116f * scale;
        float pauseHeight = 38f * scale;

        if (!isPaused && DrawButton(
                new Rect(
                    Screen.width - pauseWidth - padding,
                    padding,
                    pauseWidth,
                    pauseHeight
                ),
                "TẠM DỪNG",
                settings != null ? settings.PauseButtonSprite : null,
                new Color(0.12f, 0.24f, 0.38f, 0.96f)))
        {
            SetPaused(true);
        }

        if (isPaused)
            DrawPauseMenu(scale);
    }

    private void DrawHud(float scale)
    {
        float padding = 18f * scale;
        float width = Mathf.Min(330f * scale, Screen.width - padding * 2f);
        float height = 158f * scale;
        Rect panel = new Rect(padding, padding, width, height);

        Sprite panelSprite = settings != null ? settings.HudPanelSprite : null;
        Color panelColor = settings != null
            ? settings.HudPanelColor
            : new Color(0.035f, 0.055f, 0.08f, 0.88f);
        DrawSprite(panel, panelSprite, panelColor);

        if (panelSprite == null)
        {
            DrawRect(
                new Rect(panel.x, panel.y, panel.width, 30f * scale),
                new Color(0.08f, 0.13f, 0.19f, 0.96f)
            );
        }

        Sprite portraitSprite = settings != null
            ? settings.PlayerPortraitSprite
            : null;
        if (portraitSprite != null)
        {
            DrawSprite(
                new Rect(panel.x + 7f * scale, panel.y + 4f * scale, 22f * scale, 22f * scale),
                portraitSprite,
                Color.white
            );
        }

        GUI.Label(
            new Rect(
                panel.x + (portraitSprite != null ? 34f : 14f) * scale,
                panel.y + 2f * scale,
                panel.width - (portraitSprite != null ? 42f : 28f) * scale,
                26f * scale
            ),
            "HERO",
            titleStyle
        );

        float barX = panel.x + 14f * scale;
        float barWidth = panel.width - 28f * scale;
        Sprite healthIcon = settings != null ? settings.HealthIconSprite : null;
        Sprite healthBackground = settings != null
            ? settings.HealthBarBackgroundSprite
            : null;
        Sprite healthFill = settings != null
            ? settings.HealthBarFillSprite
            : null;
        Color healthColor = settings != null
            ? settings.HealthFillColor
            : new Color(0.25f, 0.82f, 0.42f, 1f);
        DrawResourceBar(
            "HP",
            healthIcon,
            playerHealth != null ? playerHealth.CurrentHealth : 0,
            playerHealth != null ? playerHealth.MaxHealth : 0,
            healthBackground,
            healthFill,
            healthColor,
            barX,
            panel.y + 37f * scale,
            barWidth,
            scale
        );

        Sprite manaIcon = settings != null ? settings.ManaIconSprite : null;
        Sprite manaBackground = settings != null
            ? settings.ManaBarBackgroundSprite
            : null;
        Sprite manaFill = settings != null
            ? settings.ManaBarFillSprite
            : null;
        Color manaColor = settings != null
            ? settings.ManaFillColor
            : new Color(0.25f, 0.62f, 1f, 1f);
        DrawResourceBar(
            "MANA",
            manaIcon,
            playerMana != null ? playerMana.CurrentMana : 0f,
            playerMana != null ? playerMana.MaxMana : 0f,
            manaBackground,
            manaFill,
            manaColor,
            barX,
            panel.y + 78f * scale,
            barWidth,
            scale
        );

        if (CoinManager.Instance != null)
        {
            GUI.Label(
                new Rect(barX, panel.y + 123f * scale, barWidth, 22f * scale),
                "Xu: " + CoinManager.Instance.CoinCount,
                labelStyle
            );
        }

        GUI.Label(
            new Rect(padding, Screen.height - 34f * scale, 360f * scale, 24f * scale),
            "K: Bắn đạn phép   |   ESC/P: Tạm dừng",
            hintStyle
        );
    }

    private void DrawResourceBar(
        string label,
        Sprite icon,
        float current,
        float maximum,
        Sprite backgroundSprite,
        Sprite fillSprite,
        Color fillColor,
        float x,
        float y,
        float width,
        float scale)
    {
        if (icon != null)
        {
            DrawSprite(
                new Rect(x, y, 18f * scale, 18f * scale),
                icon,
                Color.white
            );
            GUI.Label(
                new Rect(x + 22f * scale, y, 50f * scale, 18f * scale),
                label,
                labelStyle
            );
        }
        else
        {
            GUI.Label(
                new Rect(x, y, 72f * scale, 18f * scale),
                label,
                labelStyle
            );
        }

        string valueText = maximum > 0f
            ? Mathf.FloorToInt(current) + "/" + Mathf.CeilToInt(maximum)
            : "--";
        GUI.Label(
            new Rect(x + 72f * scale, y, width - 72f * scale, 18f * scale),
            valueText,
            valueStyle
        );

        Rect bar = new Rect(x, y + 20f * scale, width, 11f * scale);
        DrawSprite(
            bar,
            backgroundSprite,
            new Color(0.015f, 0.025f, 0.04f, 1f)
        );

        float fill = maximum > 0f
            ? Mathf.Clamp01(current / maximum)
            : 0f;

        if (fill > 0f)
        {
            DrawSprite(
                new Rect(bar.x, bar.y, bar.width * fill, bar.height),
                fillSprite,
                fillColor
            );
        }
    }

    private void DrawPauseMenu(float scale)
    {
        DrawRect(
            new Rect(0f, 0f, Screen.width, Screen.height),
            new Color(0f, 0f, 0f, 0.68f)
        );

        float padding = 18f * scale;
        float width = Mathf.Min(440f * scale, Screen.width - padding * 2f);
        float height = 300f * scale;
        Rect panel = new Rect(
            (Screen.width - width) * 0.5f,
            (Screen.height - height) * 0.5f,
            width,
            height
        );

        DrawSprite(
            panel,
            settings != null ? settings.PauseMenuPanelSprite : null,
            new Color(0.055f, 0.08f, 0.12f, 0.98f)
        );
        GUI.Label(
            new Rect(panel.x, panel.y + 22f * scale, panel.width, 38f * scale),
            "TẠM DỪNG",
            titleStyle
        );

        GUI.Label(
            new Rect(panel.x + 34f * scale, panel.y + 85f * scale, 150f * scale, 28f * scale),
            "Âm lượng",
            labelStyle
        );
        GUI.Label(
            new Rect(panel.x + panel.width - 88f * scale, panel.y + 85f * scale, 54f * scale, 28f * scale),
            Mathf.RoundToInt(volume * 100f) + "%",
            valueStyle
        );

        float newVolume = GUI.HorizontalSlider(
            new Rect(panel.x + 34f * scale, panel.y + 119f * scale, panel.width - 68f * scale, 24f * scale),
            volume,
            0f,
            1f
        );

        if (!Mathf.Approximately(newVolume, volume))
        {
            volume = Mathf.Clamp01(newVolume);
            AudioListener.volume = volume;
            volumeChanged = true;
        }

        if (DrawButton(
                new Rect(panel.x + 34f * scale, panel.y + 153f * scale, panel.width - 68f * scale, 42f * scale),
                "TIẾP TỤC",
                settings != null ? settings.ResumeButtonSprite : null,
                new Color(0.12f, 0.38f, 0.25f, 0.98f)))
        {
            SetPaused(false);
        }

        if (DrawButton(
                new Rect(panel.x + 34f * scale, panel.y + 202f * scale, panel.width - 68f * scale, 42f * scale),
                "VỀ MENU CHÍNH",
                settings != null ? settings.ReturnToMenuButtonSprite : null,
                new Color(0.42f, 0.16f, 0.18f, 0.98f)))
        {
            LoadConfiguredScene(MainMenuSceneName);
        }

        GUI.Label(
            new Rect(panel.x, panel.y + 257f * scale, panel.width, 24f * scale),
            "Nhấn ESC hoặc P để tiếp tục",
            hintStyle
        );
    }

    private void DrawMainMenu(float scale)
    {
        Sprite backgroundSprite = settings != null
            ? settings.MainMenuBackgroundSprite
            : null;
        Color backgroundColor = settings != null
            ? settings.MainMenuBackgroundColor
            : new Color(0.035f, 0.055f, 0.08f, 1f);
        DrawSprite(
            new Rect(0f, 0f, Screen.width, Screen.height),
            backgroundSprite,
            backgroundColor
        );

        float padding = 18f * scale;
        float width = Mathf.Min(440f * scale, Screen.width - padding * 2f);
        float height = 310f * scale;
        Rect panel = new Rect(
            (Screen.width - width) * 0.5f,
            (Screen.height - height) * 0.5f,
            width,
            height
        );
        DrawSprite(
            panel,
            settings != null ? settings.MainMenuPanelSprite : null,
            new Color(0.055f, 0.08f, 0.12f, 0.96f)
        );

        Sprite titleSprite = settings != null
            ? settings.MainMenuTitleSprite
            : null;
        Rect titleRect = new Rect(
            panel.x + 24f * scale,
            panel.y + 24f * scale,
            panel.width - 48f * scale,
            52f * scale
        );
        if (titleSprite != null)
            DrawSprite(titleRect, titleSprite, Color.white);
        else
            GUI.Label(titleRect, "PLATFORMER", titleStyle);

        float buttonX = panel.x + 36f * scale;
        float buttonWidth = panel.width - 72f * scale;
        float buttonHeight = 46f * scale;
        if (DrawButton(
                new Rect(buttonX, panel.y + 111f * scale, buttonWidth, buttonHeight),
                "BẮT ĐẦU",
                settings != null ? settings.MainMenuPlayButtonSprite : null,
                new Color(0.12f, 0.38f, 0.25f, 0.98f)))
        {
            LoadConfiguredScene(GameplaySceneName);
        }

        if (DrawButton(
                new Rect(buttonX, panel.y + 170f * scale, buttonWidth, buttonHeight),
                "THOÁT GAME",
                settings != null ? settings.MainMenuQuitButtonSprite : null,
                new Color(0.42f, 0.16f, 0.18f, 0.98f)))
        {
            QuitGame();
        }

        GUI.Label(
            new Rect(panel.x, panel.y + 245f * scale, panel.width, 24f * scale),
            "A/D hoặc ←/→ di chuyển  •  Space nhảy  •  J/K tấn công",
            hintStyle
        );
    }

    private void EnsureStyles(float scale)
    {
        int fontSize = Mathf.Clamp(Mathf.RoundToInt(15f * scale), 12, 24);

        if (styleFontSize == fontSize)
            return;

        styleFontSize = fontSize;

        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            alignment = TextAnchor.MiddleLeft
        };
        labelStyle.normal.textColor = Color.white;

        valueStyle = new GUIStyle(labelStyle)
        {
            alignment = TextAnchor.MiddleRight
        };

        titleStyle = new GUIStyle(labelStyle)
        {
            fontSize = fontSize + 4,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        buttonTextStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        buttonTextStyle.normal.textColor = Color.white;
        buttonTextStyle.hover.textColor = Color.white;

        hintStyle = new GUIStyle(labelStyle)
        {
            fontSize = Mathf.Max(11, fontSize - 2)
        };
        hintStyle.normal.textColor = new Color(0.88f, 0.92f, 0.98f, 0.9f);
    }

    private static void DrawRect(Rect rect, Color color)
    {
        Color previousColor = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previousColor;
    }

    private static void DrawSprite(Rect rect, Sprite sprite, Color fallbackColor)
    {
        if (sprite == null)
        {
            DrawRect(rect, fallbackColor);
            return;
        }

        Rect spriteRect = sprite.textureRect;
        Rect uvRect = new Rect(
            spriteRect.x / sprite.texture.width,
            spriteRect.y / sprite.texture.height,
            spriteRect.width / sprite.texture.width,
            spriteRect.height / sprite.texture.height
        );

        Color previousColor = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(rect, sprite.texture, uvRect, true);
        GUI.color = previousColor;
    }

    private bool DrawButton(Rect rect, string label, Sprite sprite, Color fallbackColor)
    {
        DrawSprite(rect, sprite, fallbackColor);
        bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        GUI.Label(rect, label, buttonTextStyle);
        return clicked;
    }

    private void LoadConfiguredScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("GameHub: Tên scene không được để trống.", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                "GameHub: Scene '" + sceneName + "' chưa được thêm vào Build Settings.",
                this
            );
            return;
        }

        if (isPaused)
            SetPaused(false);

        SceneManager.LoadScene(sceneName);
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        Debug.Log("Nút thoát game chỉ đóng ứng dụng trong bản build.", this);
#else
        Application.Quit();
#endif
    }
}
