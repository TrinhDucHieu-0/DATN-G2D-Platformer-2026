using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public const int DefaultStartingReservePotions = 1;
    public const int DefaultMaxReservePotions = 1;

    [Header("Health")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private bool returnToSkillTreeOnDeath = true;
    [SerializeField] private float deathReturnDelay = 1.6f;

    [Header("Reserve Health Potions")]
    [SerializeField] private int startingReservePotions = DefaultStartingReservePotions;
    [SerializeField] private int maxReservePotions = DefaultMaxReservePotions;
    [SerializeField, Range(0.15f, 1.0f)] private float potionMaxHpPercent = 1.0f;
    [SerializeField] private float potionUseCooldown = 0.5f;
    [SerializeField] private KeyCode usePotionKey = KeyCode.H;

    private int baseMaxHealth;
    private int extraMaxHealth;
    private int currentHealth;
    private bool isDead;
    private float invulnerableUntil;

    private int reservePotions;
    private float nextPotionAllowedTime;

    private PlayerKnightController playerController;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsDead => isDead;
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    public int ReservePotions => reservePotions;
    public int MaxReservePotions => maxReservePotions;
    public int StartingReservePotions => startingReservePotions;
    public KeyCode UsePotionKey => usePotionKey;
    public bool CanAddReservePotion => reservePotions < maxReservePotions;
    public float PotionCooldownRemaining => Mathf.Max(0f, nextPotionAllowedTime - Time.time);

    public event Action<int, int> OnReservePotionsChanged;

    public void GrantInvulnerability(float duration)
    {
        if (duration > 0f)
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + duration);
    }

    private void Awake()
    {
        baseMaxHealth = maxHealth;
        currentHealth = maxHealth;
        maxReservePotions = Mathf.Max(1, maxReservePotions);
        reservePotions = Mathf.Clamp(startingReservePotions, 0, maxReservePotions);

        playerController = GetComponent<PlayerKnightController>();
    }

    private void Start()
    {
        if (PuzzleSessionManager.Instance != null && PuzzleSessionManager.Instance.HasSyncedPotions)
        {
            SetReservePotions(PuzzleSessionManager.Instance.PersistentPotions);
        }

        EnsureStatusHudExists();
    }

    private void Update()
    {
        if (isDead || Time.timeScale <= 0f)
            return;

        if (playerController != null && playerController.IsControlLocked)
            return;

        if (SkillTreeManager.Instance != null && SkillTreeManager.Instance.IsTreeUiOpen)
            return;

        if (Input.GetKeyDown(usePotionKey))
        {
            TryUseReservePotion();
        }
    }

    private static void EnsureStatusHudExists()
    {
        if (FindFirstObjectByType<PuzzleHudDisplay>() == null)
        {
            GameObject hudObj = new GameObject("PuzzleHudDisplay");
            hudObj.AddComponent<PuzzleHudDisplay>();
        }
    }

    public int GetPotionHealAmount()
    {
        return Mathf.Max(1, Mathf.RoundToInt(maxHealth * potionMaxHpPercent));
    }

    public int TryAddReservePotion(int amount = 1)
    {
        if (amount <= 0 || reservePotions >= maxReservePotions)
            return 0;

        int previous = reservePotions;
        reservePotions = Mathf.Clamp(reservePotions + amount, 0, maxReservePotions);
        int added = reservePotions - previous;

        if (added > 0)
        {
            SyncPotionsToSession();
            OnReservePotionsChanged?.Invoke(reservePotions, maxReservePotions);
        }

        return added;
    }

    public void SetReservePotions(int count)
    {
        int clamped = Mathf.Clamp(count, 0, maxReservePotions);
        if (reservePotions == clamped)
            return;

        reservePotions = clamped;
        OnReservePotionsChanged?.Invoke(reservePotions, maxReservePotions);
    }

    public void ResetReservePotionsToStart()
    {
        reservePotions = Mathf.Clamp(startingReservePotions, 0, maxReservePotions);
        nextPotionAllowedTime = 0f;
        SyncPotionsToSession();
        OnReservePotionsChanged?.Invoke(reservePotions, maxReservePotions);
    }

    public bool TryUseReservePotion()
    {
        if (isDead)
            return false;

        if (reservePotions <= 0)
        {
            PuzzleToastBanner.Show("Không còn Bình Máu dự trữ!", new Color(1f, 0.5f, 0.45f), 1.4f);
            return false;
        }

        if (Time.time < nextPotionAllowedTime)
        {
            return false;
        }

        if (currentHealth >= maxHealth)
        {
            PuzzleToastBanner.Show("HP đang đầy!", new Color(0.8f, 0.92f, 1f), 1.2f);
            return false;
        }

        reservePotions--;
        nextPotionAllowedTime = Time.time + potionUseCooldown;

        int healAmount = GetPotionHealAmount();
        int before = currentHealth;
        Heal(healAmount);
        int actualHealed = currentHealth - before;

        if (PuzzleSessionManager.Instance != null)
            PuzzleSessionManager.Instance.SaveCurrentPlayerHealth();
        else
            SyncPotionsToSession();

        OnReservePotionsChanged?.Invoke(reservePotions, maxReservePotions);
        PuzzleToastBanner.Show(
            $"Dùng Bình Máu: +{actualHealed} HP (Còn {reservePotions}/{maxReservePotions})",
            new Color(0.45f, 1f, 0.65f),
            1.6f
        );

        return true;
    }

    private void SyncPotionsToSession()
    {
        if (PuzzleSessionManager.Instance != null)
            PuzzleSessionManager.Instance.SyncPlayerPotions(reservePotions);
    }

    public void ApplySkillTreeMaxHpBonus(int bonusMaxHp)
    {
        if (baseMaxHealth <= 0)
            baseMaxHealth = maxHealth;

        int previousMax = maxHealth;
        int newMax = Mathf.Max(1, baseMaxHealth + extraMaxHealth + Mathf.Max(0, bonusMaxHp));
        maxHealth = newMax;

        if (!isDead)
        {
            if (newMax > previousMax)
                currentHealth = Mathf.Min(currentHealth + (newMax - previousMax), maxHealth);
            else
                currentHealth = Mathf.Clamp(currentHealth, 1, maxHealth);
        }
    }

    public void TakeDamage(int damage)
    {
        TakeDamage(damage, bypassInvulnerability: false, playHitStun: true);
    }

    public void TakeDamage(int damage, bool bypassInvulnerability)
    {
        TakeDamage(damage, bypassInvulnerability, playHitStun: true);
    }

    public void TakeDamage(int damage, bool bypassInvulnerability, bool playHitStun)
    {
        if (isDead || damage <= 0)
            return;

        if (!bypassInvulnerability && IsInvulnerable)
            return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);

        Debug.Log("Player HP: " + currentHealth);

        if (currentHealth <= 0)
        {
            Die();
        }
        else if (playHitStun && playerController != null)
        {
            playerController.TakeHit();
        }
    }

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;

        if (playerController != null)
            playerController.Die();

        if (returnToSkillTreeOnDeath)
            SkillTreeManager.GetOrCreate().TriggerDefeatReturnToHub(deathReturnDelay);
    }

    public void Heal(int amount)
    {
        if (isDead || amount <= 0)
            return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        Debug.Log("Player HP: " + currentHealth);
    }

    public void SetHealth(int health)
    {
        if (isDead)
            return;

        currentHealth = Mathf.Clamp(health, 1, maxHealth);
    }

    public void IncreaseMaxHealth(int bonus)
    {
        if (isDead || bonus <= 0)
            return;

        extraMaxHealth += bonus;
        maxHealth += bonus;
        currentHealth = Mathf.Min(currentHealth + bonus, maxHealth);
    }
}
