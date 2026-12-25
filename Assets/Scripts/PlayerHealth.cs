using UnityEngine;

// Здоровье Нокса: 3 сердца, урон от шипов и дронов, падение в пропасть — смерть.
// После урона 1 секунда неуязвимости и мигание. Возрождение на последнем чекпоинте.
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerHealth : MonoBehaviour
{
    [Header("Здоровье")]
    public int maxHearts = 3;
    public float invulnerableTime = 1f;  // неуязвимость после урона
    public float blinkInterval = 0.08f;  // скорость мигания
    public float deathY = -6f;           // ниже этой высоты — пропасть, смерть
    public float respawnDelay = 0.65f;   // пауза с кадром смерти перед возрождением

    [Header("Ссылки")]
    public SpriteRenderer visualRenderer; // спрайт для мигания
    public PlayerController controller;
    public Dash dash;

    public int Hearts { get; private set; }
    public int Deaths { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsInvulnerable => IsDead || invulnerableTimer > 0f || (dash != null && dash.IsDashing);

    public System.Action OnHealthChanged;
    public System.Action OnDied;
    public System.Action OnRespawned;

    private Rigidbody2D rb;
    private Stamina stamina;
    private Vector3 respawnPoint;
    private float invulnerableTimer;
    private float deadTimer;
    private float blinkTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        // Не даём телу «заснуть» стоя на шипах — иначе пропадают повторные касания
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        if (controller == null) controller = GetComponent<PlayerController>();
        if (dash == null) dash = GetComponent<Dash>();
        stamina = GetComponent<Stamina>();
        if (visualRenderer == null && controller != null) visualRenderer = controller.spriteRenderer;
        Hearts = maxHearts;
        respawnPoint = transform.position;
    }

    private void Update()
    {
        if (IsDead)
        {
            deadTimer -= Time.deltaTime;
            if (deadTimer <= 0f) Respawn();
            return;
        }

        if (transform.position.y < deathY)
        {
            Die(); // упал в пропасть
            return;
        }

        if (invulnerableTimer > 0f)
        {
            invulnerableTimer -= Time.deltaTime;
            // Мигаем спрайтом, пока действует неуязвимость
            blinkTimer += Time.deltaTime;
            if (visualRenderer != null)
                visualRenderer.enabled = Mathf.FloorToInt(blinkTimer / blinkInterval) % 2 == 0;
        }
        else
        {
            blinkTimer = 0f;
            if (visualRenderer != null) visualRenderer.enabled = true;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Spike")) TakeDamage(1);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Spike")) TakeDamage(1);
    }

    // Получить урон (1 сердце). Возвращает true, если урон прошёл.
    public bool TakeDamage(int amount = 1)
    {
        if (IsDead || IsInvulnerable) return false;

        Hearts = Mathf.Max(0, Hearts - amount);
        invulnerableTimer = invulnerableTime;
        AudioManager.PlayHurt();
        blinkTimer = 0f;
        if (controller != null) controller.PlayHurt();
        FxBurst.Spawn((Vector2)transform.position + new Vector2(0f, 0.8f), new Color(1f, 0.45f, 0.3f, 1f), 6, 2.6f, 0.14f);
        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (camFollow != null) camFollow.Shake(0.16f, 0.18f);
        if (OnHealthChanged != null) OnHealthChanged();

        if (Hearts <= 0) Die();
        return true;
    }

    // Смерть: считаем, показываем кадр, потом возрождаемся на чекпоинте
    public void Die()
    {
        if (IsDead) return;
        IsDead = true;
        deadTimer = respawnDelay;
        Deaths++;
        if (GameManager.Instance != null) GameManager.Instance.RegisterDeath();
        if (visualRenderer != null) visualRenderer.enabled = true;
        if (controller != null) controller.Die();
        rb.linearVelocity = Vector2.zero;
        if (OnHealthChanged != null) OnHealthChanged();
        if (OnDied != null) OnDied();
    }

    private void Respawn()
    {
        IsDead = false;
        Hearts = maxHearts;
        invulnerableTimer = invulnerableTime;
        blinkTimer = 0f;
        rb.linearVelocity = Vector2.zero;
        transform.position = respawnPoint;
        if (stamina != null) stamina.Refill();
        if (controller != null) controller.Revive();
        if (OnHealthChanged != null) OnHealthChanged();
        if (OnRespawned != null) OnRespawned();
    }

    // Точка возрождения (её задаёт чекпоинт)
    public void SetRespawnPoint(Vector3 point)
    {
        // Чуть выше земли, чтобы не застрять в полу
        respawnPoint = point + new Vector3(0f, 0.05f, 0f);
    }

    // Стартовая точка (вызывает генератор уровня)
    public void SetStartPoint(Vector3 point)
    {
        respawnPoint = point;
    }

    public Vector3 GetRespawnPoint()
    {
        return respawnPoint;
    }
}
