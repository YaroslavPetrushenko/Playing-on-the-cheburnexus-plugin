using UnityEngine;

// Дрон корпорации: чёрный куб с красным глазом.
// Летает между точками A и B (или висит на месте). Убивается рывком, при касании бьёт игрока.
[RequireComponent(typeof(Rigidbody2D))]
public class Drone : MonoBehaviour
{
    [Header("Полёт")]
    public Vector2 pointA;              // начало маршрута
    public Vector2 pointB;              // конец маршрута (если совпадает с A — дрон висит)
    public float speed = 2f;            // скорость полёта по маршруту
    public float hoverAmplitude = 0.15f;
    public float hoverSpeed = 2.5f;

    [Header("Спрайт")]
    public SpriteRenderer spriteRenderer;
    public Sprite[] frames;
    public float fps = 8f;

    private Rigidbody2D rb;
    private float routeT;               // 0..1 положение на маршруте
    private int routeDir = 1;
    private float animTimer;
    private bool dead;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        // Если маршрут не задан — висим где стоим
        if (pointA == pointB && pointA == Vector2.zero)
        {
            pointA = transform.position;
            pointB = transform.position;
        }
    }

    private void FixedUpdate()
    {
        if (dead) return;

        Vector2 pos;
        if (pointA == pointB)
        {
            pos = pointA; // висит на месте
        }
        else
        {
            float dist = Vector2.Distance(pointA, pointB);
            routeT += routeDir * speed / Mathf.Max(0.01f, dist) * Time.fixedDeltaTime;
            if (routeT >= 1f) { routeT = 1f; routeDir = -1; }
            else if (routeT <= 0f) { routeT = 0f; routeDir = 1; }
            pos = Vector2.Lerp(pointA, pointB, routeT);
        }

        // Лёгкое покачивание вверх-вниз
        pos.y += Mathf.Sin(Time.time * hoverSpeed) * hoverAmplitude;
        rb.MovePosition(pos);
    }

    private void Update()
    {
        if (spriteRenderer != null && frames != null && frames.Length > 0)
        {
            animTimer += Time.deltaTime * fps;
            spriteRenderer.sprite = frames[(int)animTimer % frames.Length];
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandlePlayer(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        HandlePlayer(other);
    }

    private void HandlePlayer(Collider2D other)
    {
        if (dead || !other.CompareTag("Player")) return;

        // Рывок игрока убивает дрона
        Dash dash = other.GetComponent<Dash>();
        if (dash != null && dash.IsDashing)
        {
            Die();
            return;
        }

        // Прыжок сверху (на голову) тоже наносит урон: дрон ломается, игрок отскакивает
        Rigidbody2D playerRb = other.attachedRigidbody;
        if (playerRb != null && playerRb.linearVelocity.y < -1f &&
            other.transform.position.y > transform.position.y + 0.25f)
        {
            playerRb.linearVelocity = new Vector2(playerRb.linearVelocity.x, 9f);
            Die();
            return;
        }

        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health != null) health.TakeDamage(1);
    }

    // Дрон уничтожен (рывком)
    public void Die()
    {
        if (dead) return;
        dead = true;
        AudioManager.PlayExplosion();
        FxBurst.Spawn(transform.position, new Color(1f, 0.55f, 0.2f, 1f), 8, 2.8f, 0.15f);
        FxBurst.Spawn(transform.position, new Color(0.85f, 0.2f, 0.12f, 1f), 4, 2.0f, 0.12f);
        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (camFollow != null) camFollow.Shake(0.07f, 0.12f);
        Destroy(gameObject);
    }
}
