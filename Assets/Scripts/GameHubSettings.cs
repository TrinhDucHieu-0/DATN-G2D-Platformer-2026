using UnityEngine;

[CreateAssetMenu(fileName = "GameHubSettings", menuName = "Platformer/Game Hub Settings")]
public sealed class GameHubSettings : ScriptableObject
{
    [Header("Scene Names")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private string gameplaySceneName = "maptest";

    [Header("HUD Sprites")]
    [SerializeField] private Sprite hudPanelSprite;
    [SerializeField] private Sprite playerPortraitSprite;
    [SerializeField] private Sprite healthIconSprite;
    [SerializeField] private Sprite healthBarBackgroundSprite;
    [SerializeField] private Sprite healthBarFillSprite;
    [SerializeField] private Sprite manaIconSprite;
    [SerializeField] private Sprite manaBarBackgroundSprite;
    [SerializeField] private Sprite manaBarFillSprite;
    [SerializeField] private Sprite pauseButtonSprite;

    [Header("Pause Menu Sprites")]
    [SerializeField] private Sprite pauseMenuPanelSprite;
    [SerializeField] private Sprite resumeButtonSprite;
    [SerializeField] private Sprite returnToMenuButtonSprite;

    [Header("Main Menu Sprites")]
    [SerializeField] private Sprite mainMenuBackgroundSprite;
    [SerializeField] private Sprite mainMenuPanelSprite;
    [SerializeField] private Sprite mainMenuTitleSprite;
    [SerializeField] private Sprite mainMenuPlayButtonSprite;
    [SerializeField] private Sprite mainMenuQuitButtonSprite;

    [Header("Fallback Colors")]
    [SerializeField] private Color hudPanelColor = new Color(0.035f, 0.055f, 0.08f, 0.88f);
    [SerializeField] private Color healthFillColor = new Color(0.25f, 0.82f, 0.42f, 1f);
    [SerializeField] private Color manaFillColor = new Color(0.25f, 0.62f, 1f, 1f);
    [SerializeField] private Color mainMenuBackgroundColor = new Color(0.035f, 0.055f, 0.08f, 1f);

    public string MainMenuSceneName => mainMenuSceneName;
    public string GameplaySceneName => gameplaySceneName;

    public Sprite HudPanelSprite => hudPanelSprite;
    public Sprite PlayerPortraitSprite => playerPortraitSprite;
    public Sprite HealthIconSprite => healthIconSprite;
    public Sprite HealthBarBackgroundSprite => healthBarBackgroundSprite;
    public Sprite HealthBarFillSprite => healthBarFillSprite;
    public Sprite ManaIconSprite => manaIconSprite;
    public Sprite ManaBarBackgroundSprite => manaBarBackgroundSprite;
    public Sprite ManaBarFillSprite => manaBarFillSprite;
    public Sprite PauseButtonSprite => pauseButtonSprite;

    public Sprite PauseMenuPanelSprite => pauseMenuPanelSprite;
    public Sprite ResumeButtonSprite => resumeButtonSprite;
    public Sprite ReturnToMenuButtonSprite => returnToMenuButtonSprite;

    public Sprite MainMenuBackgroundSprite => mainMenuBackgroundSprite;
    public Sprite MainMenuPanelSprite => mainMenuPanelSprite;
    public Sprite MainMenuTitleSprite => mainMenuTitleSprite;
    public Sprite MainMenuPlayButtonSprite => mainMenuPlayButtonSprite;
    public Sprite MainMenuQuitButtonSprite => mainMenuQuitButtonSprite;

    public Color HudPanelColor => hudPanelColor;
    public Color HealthFillColor => healthFillColor;
    public Color ManaFillColor => manaFillColor;
    public Color MainMenuBackgroundColor => mainMenuBackgroundColor;
}
