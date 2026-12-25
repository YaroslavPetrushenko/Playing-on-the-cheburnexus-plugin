using UnityEngine;

// Большой дрон-босс: 5 HP.
// Атаки по кругу: пролёт через экран, сброс малых дронов, зависание и выстрел.
// После каждой атаки зависает низко и становится уязвимым для рывка (один удар за окно).
[RequireComponent(typeof(Rigidbody2D))]
public class BossDrone : MonoBehaviour
{
    public enum State { Idle, FlyPrepare, Fly, DropDrones, Shoot, Vulnerable, Rise, Dead }

    [Header("Бой")]
    public int maxHp = 5;
    public float arenaLeft = 19.5f;
    public float arenaRight = 47.5f;
    public float floorY = 5.4f;
    public float hoverHighY = 10.4f;   // патрульная высота (неуязвим)
    public float vulnerableY = 7.6f;   // низкое зависание (можно достать рывком)
    public float flyY = 7.0f;          // высота пролёта через экран
    public float moveSpeed = 5f;
    public float flySpeed = 12f;
    public float vulnerableTime = 1.6f;
    public float telegraphTime = 0.5f;
    public int shotsPerVolley = 3;
    public float shotInterval = 0.45f;
    public float shotSpeed = 7f;

    [Header("Ссылки")]
    public SpriteRenderer spriteRenderer; // дочерний объект Visual (масштаб x3)
    public Sprite[] frames;
    public float fps = 8f;
    public GameObject smallDronePrefab;
    public Sprite shotSprite;

    public int Hp { get; private set; }
    public float Hp01 => maxHp > 0 ? Mathf.Clamp01((float)Hp / maxHp) : 0f;
    public bool IsDead => dead;
    // Бой начался (дрон уже не в режиме ожидания) — для показа полосы HP
    public bool FightStarted => state != State.Idle;
    // Уязвим только в окне низкого зависания и только один удар за окно
    public bool IsVulnerable => state == State.Vulnerable && !hitThisVulnerable && !dead;
    public string StateName => state.ToString();

    public System.Action OnDefeated;

    private Rigidbody2D rb;
    private Collider2D body;
    private Transform player;
    private State state = State.Idle;
    private Vector2 homePos;
    private Vector2 target;
    private Vector2 vulnPos;
    private float stateTimer;
    private float animTimer;
    private float shotTimer;
    private int shotsLeft;
    private int attackIndex;
    private bool hitThisVulnerable;
    private bool dead;
    private float deathTimer;
    private float hitFlash;
    private float flyEndX;
    private float armorMsgCooldown;
    private Vector3 visualBaseScale;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        body = GetComponent<Collider2D>();
        Hp = maxHp;
        homePos = transform.position;
        target = homePos;
        if (spriteRenderer != null) visualBaseScale = spriteRenderer.transform.localScale;
        var pc = Object.FindFirstObjectByType<PlayerController>();
        if (pc != null) player = pc.transform;
    }

    private void Update()
    {
        // Анимация кадров
        if (spriteRenderer != null && frames != null && frames.Length > 0)
        {
            animTimer += Time.deltaTime * fps;
            spriteRenderer.sprite = frames[(int)animTimer % frames.Length];
        }

        if (hitFlash > 0f) hitFlash -= Time.deltaTime;
        if (armorMsgCooldown > 0f) armorMsgCooldown -= Time.deltaTime;

        // Цвет: мигает красным при попадании, тёплый в уязвимом окне, гаснет при смерти
        if (spriteRenderer != null)
        {
            if (dead)
            {
                deathTimer -= Time.deltaTime;
                Color c = spriteRenderer.color;
                c.a = Mathf.Clamp01(deathTimer / 0.7f);
                spriteRenderer.color = c;
                if (deathTimer <= 0f) Destroy(gameObject);
            }
            else if (hitFlash > 0f) spriteRenderer.color = new Color(1f, 0.35f, 0.3f, 1f);
            else if (IsVulnerable)
            {
                // В уязвимом окне дрон мигает тёплым светом — видно, что пора бить рывком
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
                spriteRenderer.color = Color.Lerp(new Color(1f, 0.62f, 0.25f, 1f), new Color(1f, 0.97f, 0.8f, 1f), pulse);
            }
            else spriteRenderer.color = Color.white;
        }
    }

    private void FixedUpdate()
    {
        if (dead) return;
        float dt = Time.fixedDeltaTime;

        switch (state)
        {
            case State.Idle:
                // Ждём, пока игрок войдёт на арену
                if (player != null && player.position.x > arenaLeft + 1.0f) StartFight();
                break;

            case State.FlyPrepare:
                MoveTo(target, 18f, dt);
                stateTimer -= dt;
                if (stateTimer <= 0f || Vector2.Distance(rb.position, target) < 0.5f)
                {
                    state = State.Fly;
                    stateTimer = 4f;
                }
                break;

            case State.Fly:
                MoveTo(new Vector2(flyEndX, flyY), flySpeed, dt);
                stateTimer -= dt;
                if (Mathf.Abs(rb.position.x - flyEndX) < 0.4f || stateTimer <= 0f)
                    BeginVulnerable(new Vector2(flyEndX, vulnerableY));
                break;

            case State.DropDrones:
                MoveTo(target, moveSpeed, dt);
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    SpawnSmallDrones();
                    BeginVulnerable(new Vector2((arenaLeft + arenaRight) * 0.5f, vulnerableY));
                }
                break;

            case State.Shoot:
                MoveTo(target, moveSpeed, dt);
                stateTimer -= dt;
                shotTimer -= dt;
                if (shotsLeft > 0 && shotTimer <= 0f)
                {
                    FireShot();
                    shotsLeft--;
                    shotTimer = shotInterval;
                }
                if (stateTimer <= 0f)
                    BeginVulnerable(new Vector2((arenaLeft + arenaRight) * 0.5f, vulnerableY));
                break;

            case State.Vulnerable:
                // Немного покачивается на низкой высоте
                target = new Vector2(vulnPos.x, vulnPos.y + Mathf.Sin(Time.time * 4f) * 0.10f);
                MoveTo(target, 12f, dt); // быстро опускается в зону досягаемости
                stateTimer -= dt;
                if (stateTimer <= 0f || hitThisVulnerable) BeginRise();
                break;

            case State.Rise:
                MoveTo(target, 8f, dt);
                stateTimer -= dt;
                if (rb.position.y >= target.y - 0.35f || stateTimer <= 0f) NextAttack();
                break;
        }
    }

    private void MoveTo(Vector2 t, float speed, float dt)
    {
        Vector2 np = Vector2.MoveTowards(rb.position, t, speed * dt);
        rb.MovePosition(np);
    }

    private void StartFight()
    {
        Debug.Log("BOSS fight started hp=" + Hp);
        if (UIManager.Instance != null)
            UIManager.Instance.ShowMessage("Большой дрон активирован! Бей его рывком, когда он зависнет низко.", 3.5f);
        attackIndex = 0;
        state = State.FlyPrepare;
        NextAttack();
    }

    // Выбор следующей атаки по кругу: пролёт -> сброс дронов -> выстрел
    private void NextAttack()
    {
        if (dead) return;
        attackIndex++;
        int a = attackIndex % 3;
        Vector2 center = new Vector2((arenaLeft + arenaRight) * 0.5f, hoverHighY);
        if (a == 1)
        {
            // Пролёт через экран: заходим с противоположной от игрока стороны
            bool playerRight = player != null && player.position.x > center.x;
            float startX = playerRight ? arenaLeft - 1.5f : arenaRight + 1.5f;
            flyEndX = playerRight ? arenaRight + 1.5f : arenaLeft - 1.5f;
            target = new Vector2(startX, flyY);
            state = State.FlyPrepare;
            stateTimer = telegraphTime + 0.4f;
        }
        else if (a == 2)
        {
            target = center;
            state = State.DropDrones;
            stateTimer = 0.55f;
        }
        else
        {
            target = center;
            state = State.Shoot;
            shotsLeft = shotsPerVolley;
            shotTimer = 0.35f;
            stateTimer = shotsPerVolley * shotInterval + 0.15f;
        }
    }

    private void BeginVulnerable(Vector2 pos)
    {
        vulnPos = new Vector2(Mathf.Clamp(pos.x, arenaLeft + 2.5f, arenaRight - 2.5f), vulnerableY);
        target = vulnPos;
        hitThisVulnerable = false;
        state = State.Vulnerable;
        stateTimer = vulnerableTime;
    }

    private void BeginRise()
    {
        hitThisVulnerable = false;
        target = new Vector2(Mathf.Clamp(rb.position.x, arenaLeft + 2.5f, arenaRight - 2.5f), hoverHighY);
        state = State.Rise;
        stateTimer = 0.9f;
    }

    private void SpawnSmallDrones()
    {
        // Старых малых дронов убираем, чтобы не копились
        foreach (var d in FindObjectsByType<Drone>(FindObjectsSortMode.None))
            if (d != null) Destroy(d.gameObject);
        if (smallDronePrefab == null) return;

        float px = player != null ? player.position.x : (arenaLeft + arenaRight) * 0.5f;
        for (int i = -1; i <= 1; i += 2)
        {
            float sx = Mathf.Clamp(px + i * 3f, arenaLeft + 2f, arenaRight - 2f);
            var go = Instantiate(smallDronePrefab, new Vector3(sx, floorY + 1.7f, 0f), Quaternion.identity);
            var dr = go.GetComponent<Drone>();
            if (dr != null)
            {
                dr.pointA = new Vector2(sx - 1.2f, floorY + 1.7f);
                dr.pointB = new Vector2(sx + 1.2f, floorY + 1.7f);
                dr.speed = 2.2f;
                dr.hoverAmplitude = 0.1f;
            }
        }
        Debug.Log("BOSS dropped small drones");
    }

    private void FireShot()
    {
        if (shotSprite == null || player == null) return;
        Vector2 origin = rb.position;
        Vector2 dir = ((Vector2)player.position + new Vector2(0f, 0.75f) - origin).normalized;
        // лёгкий разброс для 2-го и 3-го выстрела
        float ang = (shotsLeft == 2) ? 8f : (shotsLeft == 1 ? -8f : 0f);
        dir = Quaternion.Euler(0f, 0f, ang) * dir;

        var go = new GameObject("BossShot");
        go.transform.position = origin + dir * 1.4f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shotSprite; sr.sortingOrder = 9;
        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true; col.radius = 0.2f;
        var shot = go.AddComponent<BossShot>();
        shot.direction = dir; shot.speed = shotSpeed; shot.lifetime = 4f;
        AudioManager.PlayShoot();
        Debug.Log("BOSS shot fired dir=" + dir.x.ToString("F2") + "," + dir.y.ToString("F2"));
    }

    private void OnTriggerEnter2D(Collider2D other) { HandlePlayer(other); }
    private void OnTriggerStay2D(Collider2D other) { HandlePlayer(other); }

    private void HandlePlayer(Collider2D other)
    {
        if (dead || !other.CompareTag("Player")) return;
        Dash dash = other.GetComponent<Dash>();
        if (dash != null && dash.IsDashing)
        {
            // Рывок бьёт босса только в уязвимом окне
            if (IsVulnerable) TakeHit();
            else if (!dead && armorMsgCooldown <= 0f)
            {
                // Броня: подсказываем игроку, когда бить
                armorMsgCooldown = 3f;
                if (UIManager.Instance != null)
                    UIManager.Instance.ShowMessage("Броня дрона! Бей рывком, когда он зависнет низко и подсветится.", 2.2f);
            }
            return;
        }

        // Прыжок сверху по уязвимому боссу тоже наносит урон и отбрасывает игрока
        Rigidbody2D playerRb = other.attachedRigidbody;
        if (playerRb != null && IsVulnerable && playerRb.linearVelocity.y < -1f &&
            other.transform.position.y > transform.position.y + 0.5f)
        {
            playerRb.linearVelocity = new Vector2(playerRb.linearVelocity.x, 9f);
            TakeHit();
            return;
        }
        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health != null) health.TakeDamage(1);
    }

    private void TakeHit()
    {
        if (dead) return;
        Hp--;
        hitThisVulnerable = true;
        hitFlash = 0.25f;
        AudioManager.PlayBossHit();
        FxBurst.Spawn(transform.position, new Color(1f, 0.7f, 0.25f, 1f), 9, 3.4f, 0.2f);
        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (camFollow != null) camFollow.Shake(0.14f, 0.16f);
        Debug.Log("BOSS hit hp=" + Hp + "/" + maxHp);
        if (Hp <= 0) Die();
        else BeginRise();
    }

    private void Die()
    {
        if (dead) return;
        dead = true;
        state = State.Dead;
        deathTimer = 0.7f;
        if (body != null) body.enabled = false;
        rb.linearVelocity = Vector2.zero;
        AudioManager.PlayExplosion();
        FxBurst.Spawn(transform.position, new Color(1f, 0.6f, 0.2f, 1f), 14, 4.5f, 0.26f);
        FxBurst.Spawn(transform.position, new Color(0.85f, 0.22f, 0.12f, 1f), 10, 3.2f, 0.2f);
        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (camFollow != null) camFollow.Shake(0.32f, 0.42f);
        // убираем малых дронов и снаряды вместе с боссом
        foreach (var d in FindObjectsByType<Drone>(FindObjectsSortMode.None))
            if (d != null) Destroy(d.gameObject);
        foreach (var s in FindObjectsByType<BossShot>(FindObjectsSortMode.None))
            if (s != null) Destroy(s.gameObject);
        Debug.Log("BOSS defeated");
        if (UIManager.Instance != null)
            UIManager.Instance.ShowMessage("Большой дрон уничтожен! Дверь доставки открыта.", 4f);
        if (OnDefeated != null) OnDefeated();
    }
}
