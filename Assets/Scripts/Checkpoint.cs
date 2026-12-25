using UnityEngine;

// Чекпоинт-фонарь. Игрок коснулся — фонарь загорается, отсюда возрождение после смерти.
[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    [Header("Вид фонаря")]
    public SpriteRenderer lamp;
    public Sprite offSprite;
    public Sprite onSprite;
    public Color offColor = new Color(0.55f, 0.58f, 0.65f, 1f);
    public Color onColor = new Color(1f, 0.82f, 0.35f, 1f);

    [Header("Порядок")]
    public int order = 0; // чем больше, тем дальше чекпоинт от начала уровня

    // Активный чекпоинт на уровне (сбрасывается GameManager при загрузке сцены)
    public static Checkpoint Current { get; private set; }

    private bool active;

    private void Start()
    {
        // После перезагрузки сцены/домена чекпоинт мог остаться активным
        if (Current == this) Activate();
        else Apply(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        // Назад возвращаться можно, но чекпоинт от этого не станет «старше»:
        // активным остаётся самый дальний от начала уровня.
        if (Current != null && Current != this && order <= Current.order) return;

        if (Current != this)
        {
            if (Current != null) Current.Deactivate();
            Current = this;
            Activate();
        }

        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health != null) health.SetRespawnPoint(transform.position);
    }

    private void Activate()
    {
        active = true;
        Apply(true);
        if (Time.timeScale > 0f) AudioManager.PlayCheckpoint();
        FxBurst.Spawn(transform.position + new Vector3(0.3f, 1.3f, 0f), new Color(1f, 0.86f, 0.42f, 1f), 8, 2.4f, 0.15f);
    }

    private void Deactivate()
    {
        active = false;
        Apply(false);
    }

    private void Apply(bool on)
    {
        if (lamp == null) return;
        lamp.sprite = on ? onSprite : offSprite;
        lamp.color = on ? onColor : offColor;
    }

    private void OnDisable()
    {
        // Если чекпоинт выключили — пусть активным станет другой
        if (Current == this) Current = null;
    }

    public bool IsActive => active;

    // Сбросить активный чекпоинт (вызывает GameManager при загрузке сцены)
    public static void ResetCurrent()
    {
        Current = null;
    }
}
