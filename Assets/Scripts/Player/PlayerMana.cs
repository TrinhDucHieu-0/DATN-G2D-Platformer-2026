using UnityEngine;

public sealed class PlayerMana : MonoBehaviour
{
    [Header("Mana")]
    [SerializeField, Min(1f)] private float maxMana = 100f;
    [SerializeField, Min(0f)] private float regenerationPerSecond = 8f;

    private float currentMana;

    public float CurrentMana => currentMana;
    public float MaxMana => maxMana;

    private void Awake()
    {
        maxMana = Mathf.Max(1f, maxMana);
        currentMana = maxMana;
    }

    private void Update()
    {
        if (regenerationPerSecond <= 0f || currentMana >= maxMana)
            return;

        currentMana = Mathf.Min(
            maxMana,
            currentMana + regenerationPerSecond * Time.deltaTime
        );
    }

    public bool TrySpendMana(float amount)
    {
        if (amount <= 0f || currentMana < amount)
            return false;

        currentMana = Mathf.Max(0f, currentMana - amount);
        return true;
    }

    private void OnValidate()
    {
        maxMana = Mathf.Max(1f, maxMana);
        regenerationPerSecond = Mathf.Max(0f, regenerationPerSecond);
    }
}
