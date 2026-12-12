using System;
using UnityEngine;

/// <summary>
/// Lee Sin / Akali style Energy ("Nội năng") resource for the Player:
/// - Base cap: 100 (Yellow bar), fast passive regeneration per second + bonus energy on melee hits.
/// - Skill Tree Limit Break ("L2_FastCharge"): raises cap to 200 and turns bar Purple whenever energy > 100.
/// </summary>
public class PlayerEnergy : MonoBehaviour
{
    public const int BaseMaxEnergy = 100;
    public const int LimitBreakMaxEnergy = 200;

    [Header("Energy Settings")]
    [SerializeField] private int baseMaxEnergy = BaseMaxEnergy;
    [SerializeField] private int limitBreakMaxEnergy = LimitBreakMaxEnergy;
    [SerializeField] private float baseRegenPerSecond = 12f;
    [SerializeField] private float limitBreakBonusRegen = 4f;

    private int maxEnergy = BaseMaxEnergy;
    private float currentEnergy = BaseMaxEnergy;
    private float regenPerSecond = 12f;
    private bool isLimitBroken;
    private bool regenPaused;

    public int MaxEnergy => maxEnergy;
    public float CurrentEnergy => currentEnergy;
    public int CurrentEnergyInt => Mathf.FloorToInt(currentEnergy + 0.0001f);
    public bool IsLimitBroken => isLimitBroken;
    public bool IsOverchargedPurple => isLimitBroken && currentEnergy > BaseMaxEnergy + 0.01f;
    public float RegenPerSecond => regenPerSecond;

    public event Action<float, int> OnEnergyChanged;

    private void Awake()
    {
        baseMaxEnergy = Mathf.Max(1, baseMaxEnergy);
        limitBreakMaxEnergy = Mathf.Max(baseMaxEnergy, limitBreakMaxEnergy);
        maxEnergy = isLimitBroken ? limitBreakMaxEnergy : baseMaxEnergy;
        regenPerSecond = Mathf.Max(0f, baseRegenPerSecond);
        currentEnergy = maxEnergy;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || regenPaused)
            return;

        PlayerHealth health = GetComponent<PlayerHealth>();
        if (health != null && health.IsDead)
            return;

        if (currentEnergy < maxEnergy && regenPerSecond > 0f)
        {
            currentEnergy = Mathf.Min(maxEnergy, currentEnergy + regenPerSecond * Time.deltaTime);
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        }
    }

    public void ApplySkillTreeEnergyBonus(bool enableLimitBreak, float extraRegenPerSecond)
    {
        bool wasLimitBroken = isLimitBroken;
        int previousMax = maxEnergy;

        isLimitBroken = enableLimitBreak;
        maxEnergy = isLimitBroken ? limitBreakMaxEnergy : baseMaxEnergy;
        regenPerSecond = Mathf.Max(0f, baseRegenPerSecond + (isLimitBroken ? limitBreakBonusRegen : 0f) + Mathf.Max(0f, extraRegenPerSecond));

        if (isLimitBroken && !wasLimitBroken && maxEnergy > previousMax)
        {
            currentEnergy = Mathf.Min(maxEnergy, currentEnergy + (maxEnergy - previousMax) * 0.5f);
        }
        else
        {
            currentEnergy = Mathf.Clamp(currentEnergy, 0f, maxEnergy);
        }

        OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
    }

    public void SetRegenPaused(bool paused)
    {
        regenPaused = paused;
    }

    public bool CanAfford(int cost)
    {
        return cost <= 0 || currentEnergy + 0.001f >= cost;
    }

    public bool TryConsume(int cost)
    {
        if (cost <= 0)
            return true;

        if (!CanAfford(cost))
            return false;

        currentEnergy = Mathf.Max(0f, currentEnergy - cost);
        OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        return true;
    }

    public int ConsumeUpTo(int desiredCost)
    {
        if (desiredCost <= 0)
            return 0;

        int spent = Mathf.Min(desiredCost, CurrentEnergyInt);
        if (spent > 0)
        {
            currentEnergy = Mathf.Max(0f, currentEnergy - spent);
            OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
        }
        return spent;
    }

    public void RestoreEnergy(float amount)
    {
        if (amount <= 0f)
            return;

        currentEnergy = Mathf.Min(maxEnergy, currentEnergy + amount);
        OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
    }

    public void SetEnergy(float value)
    {
        currentEnergy = Mathf.Clamp(value, 0f, maxEnergy);
        OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
    }

    public void RefillFull()
    {
        currentEnergy = maxEnergy;
        OnEnergyChanged?.Invoke(currentEnergy, maxEnergy);
    }
}
