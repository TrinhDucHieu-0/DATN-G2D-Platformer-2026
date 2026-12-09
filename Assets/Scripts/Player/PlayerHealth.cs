
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private bool returnToSkillTreeOnDeath = true;
    [SerializeField] private float deathReturnDelay = 1.6f;

    private int baseMaxHealth;
    private int currentHealth;
    private bool isDead;
    private float invulnerableUntil;

    private PlayerKnightController playerController;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsDead => isDead;
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    public void GrantInvulnerability(float duration)
    {
        if (duration > 0f)
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + duration);
    }

    private void Awake()
    {
        baseMaxHealth = maxHealth;
        currentHealth = maxHealth;

        playerController =
            GetComponent<PlayerKnightController>();
    }

    public void ApplySkillTreeMaxHpBonus(int bonusMaxHp)
    {
        if (baseMaxHealth <= 0)
            baseMaxHealth = maxHealth;

        int previousMax = maxHealth;
        int newMax = Mathf.Max(1, baseMaxHealth + Mathf.Max(0, bonusMaxHp));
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
        TakeDamage(damage, bypassInvulnerability: false);
    }

    public void TakeDamage(int damage, bool bypassInvulnerability)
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
        else
        {
            if (playerController != null)
            {
                playerController.TakeHit();
            }
        }
    }

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;

        if (playerController != null)
        {
            playerController.Die();
        }

        if (returnToSkillTreeOnDeath)
        {
            SkillTreeManager.GetOrCreate().TriggerDefeatReturnToHub(deathReturnDelay);
        }
    }

    public void Heal(int amount)
    {
        if (isDead || amount <= 0)
            return;

        currentHealth += amount;

        currentHealth = Mathf.Min(
            currentHealth,
            maxHealth
        );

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

        maxHealth += bonus;
        currentHealth = Mathf.Min(currentHealth + bonus, maxHealth);
    }
}
