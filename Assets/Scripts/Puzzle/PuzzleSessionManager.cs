using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manages persistent state across transitions between main levels and random puzzle scenes.
/// </summary>
public class PuzzleSessionManager : MonoBehaviour
{
    private static PuzzleSessionManager instance;
    public static PuzzleSessionManager Instance => instance;

    public string ReturnSceneName { get; private set; } = "maptest";
    public string LastPuzzleScene { get; private set; } = string.Empty;
    public bool HasReturnPosition { get; private set; }
    public Vector3 ReturnPosition { get; private set; }

    public int PersistentCoins { get; set; }
    public bool HasSyncedCoins { get; private set; }

    public int PersistentHealth { get; private set; } = -1;
    public bool HasSyncedHealth { get; private set; }

    private readonly HashSet<string> completedPuzzles = new HashSet<string>();

    public static PuzzleSessionManager GetOrCreate()
    {
        if (instance != null)
            return instance;

        instance = FindFirstObjectByType<PuzzleSessionManager>();
        if (instance != null)
            return instance;

        GameObject go = new GameObject(nameof(PuzzleSessionManager));
        instance = go.AddComponent<PuzzleSessionManager>();
        return instance;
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
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }
    }

    public void SaveStateBeforeTransition(string returnScene, Vector3 returnPos, bool savePosition)
    {
        if (!string.IsNullOrEmpty(returnScene))
            ReturnSceneName = returnScene;

        HasReturnPosition = savePosition;
        ReturnPosition = returnPos;

        if (CoinManager.Instance != null)
        {
            PersistentCoins = CoinManager.Instance.CoinCount;
            HasSyncedCoins = true;
        }

        PlayerHealth playerHealth = FindPlayerHealth();
        if (playerHealth != null)
        {
            PersistentHealth = playerHealth.CurrentHealth;
            HasSyncedHealth = true;
        }
    }

    public void RecordEnteredPuzzle(string puzzleSceneName)
    {
        LastPuzzleScene = puzzleSceneName;
    }

    public void MarkPuzzleCompleted(string puzzleId)
    {
        if (!string.IsNullOrEmpty(puzzleId))
            completedPuzzles.Add(puzzleId);
    }

    public bool IsPuzzleCompleted(string puzzleId)
    {
        return !string.IsNullOrEmpty(puzzleId) && completedPuzzles.Contains(puzzleId);
    }

    public void AddCoins(int amount)
    {
        if (amount <= 0)
            return;

        if (CoinManager.Instance != null)
        {
            CoinManager.Instance.AddCoin(amount);
            PersistentCoins = CoinManager.Instance.CoinCount;
            HasSyncedCoins = true;
        }
        else
        {
            PersistentCoins += amount;
            HasSyncedCoins = true;
        }
    }

    public void SaveCurrentPlayerHealth()
    {
        PlayerHealth playerHealth = FindPlayerHealth();
        if (playerHealth != null)
        {
            PersistentHealth = playerHealth.CurrentHealth;
            HasSyncedHealth = true;
        }
    }

    public void ClearReturnPosition()
    {
        HasReturnPosition = false;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (HasSyncedCoins && CoinManager.Instance != null)
        {
            CoinManager.Instance.SetCoins(PersistentCoins);
        }

        if (HasSyncedHealth)
        {
            PlayerHealth playerHealth = FindPlayerHealth();
            if (playerHealth != null && PersistentHealth > 0)
            {
                playerHealth.SetHealth(PersistentHealth);
            }
        }

        if (HasReturnPosition && scene.name == ReturnSceneName)
        {
            HasReturnPosition = false;
            PlayerKnightController player = FindFirstObjectByType<PlayerKnightController>();
            if (player != null)
            {
                player.transform.position = ReturnPosition;
                Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.position = ReturnPosition;
                    rb.linearVelocity = Vector2.zero;
                }
                Physics2D.SyncTransforms();
            }
        }
    }

    private static PlayerHealth FindPlayerHealth()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        return playerObj != null ? playerObj.GetComponent<PlayerHealth>() : FindFirstObjectByType<PlayerHealth>();
    }
}
