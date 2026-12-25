using UnityEngine;

// Стамина (выносливость) Нокса. Тратится на рывок, восстанавливается со временем.
public class Stamina : MonoBehaviour
{
    public float maxStamina = 100f;
    public float regenPerSecond = 30f;
    public float regenDelay = 0.45f; // пауза перед началом восстановления после траты

    public float Current { get; private set; }
    public float Normalized => maxStamina > 0f ? Mathf.Clamp01(Current / maxStamina) : 0f;

    private float regenTimer;

    private void Awake()
    {
        Current = maxStamina;
    }

    private void Update()
    {
        if (regenTimer > 0f)
        {
            regenTimer -= Time.deltaTime;
        }
        else if (Current < maxStamina)
        {
            Current = Mathf.Min(maxStamina, Current + regenPerSecond * Time.deltaTime);
        }
    }

    // Хватает ли стамины на трату (без списания)
    public bool Has(float amount)
    {
        return Current >= amount;
    }

    // Списать стамину; false — если не хватает
    public bool TrySpend(float amount)
    {
        if (Current < amount) return false;
        Current -= amount;
        regenTimer = regenDelay;
        return true;
    }

    // Мгновенно восполнить (например, после возрождения)
    public void Refill()
    {
        Current = maxStamina;
        regenTimer = 0f;
    }
}
