using UnityEngine;

// Управление Ноксом: бег, прыжок, двойной прыжок, присест, coyote time и буфер прыжка.
// Плюс процедурная «живость»: наклон при беге, растяжение в прыжке, сплюскивание при приземлении,
// покачивание в покое и выбор скина.
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [System.Serializable]
    public class SkinSet
    {
        public string name;
        public Sprite[] idle;
        public Sprite[] run;
        public Sprite[] dash;
        public Sprite jump;
        public Sprite fall;
        public Sprite hurt;
        public Sprite death;
    }

    [Header("Движение")]
    public float moveSpeed = 7f;
    public float groundAccel = 70f;
    public float airAccel = 40f;
    public float crouchSpeed = 3f;      // скорость в присесте

    [Header("Прыжок")]
    public float jumpForce = 13f;     // высота прыжка всегда одинаковая, от удержания не зависит
    public int maxJumps = 2;          // двойной прыжок
    public float coyoteTime = 0.1f;   // можно прыгнуть через 0.1с после схода с края
    public float jumpBuffer = 0.1f;   // нажатие прыжка запоминается на 0.1с

    [Header("Присест")]
    public float crouchHeight = 0.9f; // высота коллайдера в присесте (стоя 1.5)
    public float crouchScale = 0.62f; // визуальное сжатие спрайта

    [Header("Земля")]
    public LayerMask groundMask;
    public Vector2 groundCheckSize = new Vector2(0.5f, 0.12f);
    public float groundCheckOffset = 0.06f;

    [Header("Спрайты")]
    public Transform visual;              // дочерний объект со спрайтом
    public SpriteRenderer spriteRenderer;
    public Sprite[] idleFrames;
    public Sprite[] runFrames;
    public Sprite[] dashFrames;
    public Sprite jumpSprite;
    public Sprite fallSprite;
    public Sprite hurtSprite;
    public Sprite deathSprite;
    public float idleFps = 6f;
    public float runFps = 12f;
    public float dashFps = 18f;

    [Header("Скины")]
    public SkinSet[] skins;

    // Тестовый ввод: нужен только для автопроверки без клавиатуры, в игре всегда false
    [System.NonSerialized] public bool TestInput;
    [System.NonSerialized] public float TestHorizontal;
    [System.NonSerialized] public bool TestJumpDown;
    [System.NonSerialized] public bool TestCrouch;

    public bool Grounded { get; private set; }
    public bool IsLocked { get; private set; }  // управление выключено (смерть/респавн)
    public bool IsCrouching { get; private set; }
    public int Facing { get; private set; } = 1;
    public float HorizontalInput { get; private set; }
    public float LastJumpPressedTime { get; private set; } = -10f;

    private Rigidbody2D rb;
    private CapsuleCollider2D capsule;
    private Dash dash;
    private float standHeight = 1.5f;
    private MovingPlatform groundPlatform;
    private Vector3 visualBasePos;
    private float coyoteTimer;
    private float bufferTimer;
    private int jumpsLeft;
    private float animTimer;
    private float stretchTimer;
    private float landTimer;
    private float hurtTimer;
    private float deathTimer;
    private float tilt;
    private float lastAirVy;
    private bool wasGroundedPrev;
    private bool groundedInit;
    private Vector3 visualBaseScale = Vector3.one;
    private readonly Collider2D[] groundHits = new Collider2D[4];

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        capsule = GetComponent<CapsuleCollider2D>();
        if (capsule != null) standHeight = capsule.size.y;
        dash = GetComponent<Dash>();
        if (visual != null)
        {
            visualBaseScale = visual.localScale;
            visualBasePos = visual.localPosition;
        }
        ApplyCrouchCollider();
        // Применяем выбранный скин
        if (skins != null && skins.Length > 0) ApplySkin(SaveSystem.SkinIndex);
    }

    // Надеть скин по номеру (0 — классика, 1 — Пепел, 2 — Закат, 3 — Хаки)
    public void ApplySkin(int index)
    {
        if (skins == null || skins.Length == 0) return;
        SkinSet s = skins[Mathf.Clamp(index, 0, skins.Length - 1)];
        if (s == null) return;
        if (s.idle != null && s.idle.Length > 0) idleFrames = s.idle;
        if (s.run != null && s.run.Length > 0) runFrames = s.run;
        if (s.dash != null && s.dash.Length > 0) dashFrames = s.dash;
        if (s.jump != null) jumpSprite = s.jump;
        if (s.fall != null) fallSprite = s.fall;
        if (s.hurt != null) hurtSprite = s.hurt;
        if (s.death != null) deathSprite = s.death;
    }

    private void Update()
    {
        if (hurtTimer > 0f) hurtTimer -= Time.deltaTime;
        if (deathTimer > 0f) deathTimer -= Time.deltaTime;

        if (IsLocked)
        {
            HorizontalInput = 0f;
            UpdateSprite();
            return;
        }

        // Ввод читаем в Update, чтобы не потерять короткое нажатие
        HorizontalInput = TestInput ? TestHorizontal : Input.GetAxisRaw("Horizontal");

        if (JumpDown())
        {
            bufferTimer = jumpBuffer;
            LastJumpPressedTime = Time.time;
        }
        else
        {
            bufferTimer -= Time.deltaTime;
        }

        // Присест: сидим, пока держим вниз; встаём, только если сверху есть место
        bool wantCrouch = Grounded && (dash == null || !dash.IsDashing) &&
                          (TestCrouch || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || Input.GetAxisRaw("Vertical") < -0.5f);
        if (wantCrouch && !IsCrouching)
        {
            IsCrouching = true;
            ApplyCrouchCollider();
        }
        else if (!wantCrouch && IsCrouching && CanStandUp())
        {
            IsCrouching = false;
            ApplyCrouchCollider();
        }

        // Во время рывка направление задаёт рывок
        if ((dash == null || !dash.IsDashing) && HorizontalInput != 0f)
            SetFacing(HorizontalInput > 0f ? 1 : -1);

        UpdateSprite();
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        bool wasGrounded = Grounded;
        bool firstCheck = !groundedInit;
        groundedInit = true;
        Grounded = CheckGround();

        // Приземление: запоминаем скорость падения, чтобы сплюснуть спрайт и поднять пыль
        if (Grounded && !wasGrounded && !firstCheck && lastAirVy < -4.5f)
        {
            landTimer = 0.14f;
            FxBurst.Spawn((Vector2)transform.position + new Vector2(0f, 0.05f), new Color(0.62f, 0.68f, 0.8f, 0.85f), 4, 1.3f, 0.12f, 6f);
        }
        if (!Grounded) lastAirVy = rb.linearVelocity.y;

        // Во время рывка физикой управляет Dash
        if (dash != null && dash.IsDashing)
        {
            coyoteTimer = 0f;
            return;
        }

        if (IsLocked) return;

        if (Grounded)
        {
            coyoteTimer = coyoteTime;
            jumpsLeft = maxJumps;
        }
        else
        {
            coyoteTimer -= dt;
        }

        // Прыжок, если есть запас coyote time или остались прыжки.
        // Импульс всегда полный — удержание кнопки не влияет на высоту.
        if (bufferTimer > 0f && !IsCrouching && (coyoteTimer > 0f || jumpsLeft > 0))
        {
            DoJump();
        }

        // Горизонтальное движение с плавным разгоном (в присесте медленнее).
        // На движущейся платформе цель по скорости включает её скорость — тогда едем вместе с ней.
        float speed = IsCrouching ? crouchSpeed : moveSpeed;
        float targetX = HorizontalInput * speed;
        float accel = Grounded ? groundAccel : airAccel;
        bool onMover = Grounded && groundPlatform != null;
        if (onMover) targetX += groundPlatform.Velocity.x;
        float vx = Mathf.MoveTowards(rb.linearVelocity.x, targetX, accel * dt);
        float vy = rb.linearVelocity.y;
        if (onMover && Mathf.Abs(vy) < 0.3f) vy = groundPlatform.Velocity.y;
        rb.linearVelocity = new Vector2(vx, vy);
    }

    private void DoJump()
    {
        bool firstJump = Grounded || coyoteTimer > 0f;
        jumpsLeft = firstJump ? maxJumps - 1 : jumpsLeft - 1;
        coyoteTimer = 0f;
        bufferTimer = 0f;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        stretchTimer = 0.12f; // лёгкое растяжение при прыжке
        AudioManager.PlayJump();
        if (firstJump)
            FxBurst.Spawn((Vector2)transform.position + new Vector2(0f, 0.05f), new Color(0.62f, 0.68f, 0.8f, 0.8f), 3, 1.0f, 0.1f, 4f);
    }

    private bool CheckGround()
    {
        Vector2 point = (Vector2)transform.position + new Vector2(0f, -groundCheckOffset);
        int count = Physics2D.OverlapBoxNonAlloc(point, groundCheckSize, 0f, groundHits, groundMask);
        groundPlatform = null;
        for (int i = 0; i < count; i++)
        {
            if (groundHits[i] != null && !groundHits[i].isTrigger)
            {
                groundPlatform = groundHits[i].GetComponent<MovingPlatform>();
                return true;
            }
        }
        return false;
    }

    // Присесть: коллайдер становится ниже, спрайт приседает
    private void ApplyCrouchCollider()
    {
        if (capsule == null) return;
        float h = IsCrouching ? crouchHeight : standHeight;
        capsule.size = new Vector2(capsule.size.x, h);
        capsule.offset = new Vector2(capsule.offset.x, h * 0.5f);
    }

    // Можно ли встать: над головой не должно быть земли/потолка
    private bool CanStandUp()
    {
        Vector2 center = (Vector2)transform.position + new Vector2(0f, standHeight * 0.5f + 0.05f);
        int count = Physics2D.OverlapBoxNonAlloc(center, new Vector2(0.52f, standHeight), 0f, groundHits, groundMask);
        for (int i = 0; i < count; i++)
        {
            if (groundHits[i] != null && !groundHits[i].isTrigger) return false;
        }
        return true;
    }

    // Повернуть спрайт по направлению (вызывает и рывок)
    public void SetFacing(int dir)
    {
        if (dir == Facing) return;
        Facing = dir;
        if (visual != null)
            visual.localScale = new Vector3(Mathf.Abs(visualBaseScale.x) * dir, visualBaseScale.y, visualBaseScale.z);
    }

    // Коротко показать кадр урона
    public void PlayHurt()
    {
        hurtTimer = 0.25f;
    }

    // Смерть: управление выключено, кадр смерти
    public void Die()
    {
        IsLocked = true;
        deathTimer = 999f;
        HorizontalInput = 0f;
        bufferTimer = 0f;
    }

    // Возрождение на чекпоинте
    public void Revive()
    {
        IsLocked = false;
        deathTimer = 0f;
        hurtTimer = 0f;
        coyoteTimer = 0f;
        bufferTimer = 0f;
        landTimer = 0f;
        tilt = 0f;
        jumpsLeft = maxJumps;
    }

    // Кадры по состоянию + процедурные эффекты (наклон, растяжение, сплюскивание, покачивание)
    private void UpdateSprite()
    {
        float dt = Time.deltaTime;
        if (spriteRenderer != null)
        {
            if (deathTimer > 0f && deathSprite != null)
            {
                spriteRenderer.sprite = deathSprite;
            }
            else if (hurtTimer > 0f && hurtSprite != null)
            {
                spriteRenderer.sprite = hurtSprite;
            }
            else if (dash != null && dash.IsDashing && dashFrames != null && dashFrames.Length > 0)
            {
                animTimer += dt * dashFps;
                spriteRenderer.sprite = dashFrames[(int)animTimer % dashFrames.Length];
            }
            else if (!Grounded)
            {
                spriteRenderer.sprite = rb.linearVelocity.y > 0.2f ? jumpSprite : fallSprite;
            }
            else if (Mathf.Abs(rb.linearVelocity.x) > 0.5f && !IsCrouching && runFrames != null && runFrames.Length > 0)
            {
                animTimer += dt * runFps;
                spriteRenderer.sprite = runFrames[(int)animTimer % runFrames.Length];
            }
            else if (idleFrames != null && idleFrames.Length > 0)
            {
                animTimer += dt * idleFps;
                spriteRenderer.sprite = idleFrames[(int)animTimer % idleFrames.Length];
            }
        }

        if (visual != null)
        {
            float sx = 1f, sy = 1f;

            // Приземление — на секунду сплюснулся
            if (landTimer > 0f)
            {
                landTimer -= dt;
                sy *= 0.80f;
                sx *= 1.14f;
            }
            // Прыжок — вытянулся
            if (stretchTimer > 0f)
            {
                stretchTimer -= dt;
                sy *= 1.08f;
                sx *= 0.94f;
            }
            // Присест — низкий и широкий
            if (IsCrouching)
            {
                sy *= crouchScale;
                sx *= 1.08f;
            }

            // Наклон корпуса: вперёд на бегу, сильнее в рывке, лёгкий в прыжке
            float targetTilt = 0f;
            if (deathTimer <= 0f)
            {
                if (dash != null && dash.IsDashing) targetTilt = -Facing * 17f;
                else if (!Grounded) targetTilt = rb.linearVelocity.y > 0.5f ? -Facing * 7f : Facing * 5f;
                else if (Mathf.Abs(rb.linearVelocity.x) > 0.5f) targetTilt = -Facing * 8f;
            }
            tilt = Mathf.MoveTowards(tilt, targetTilt, 240f * dt);

            // Покачивание в покое (дыхание)
            float bob = 0f;
            if (Grounded && !IsCrouching && landTimer <= 0f && deathTimer <= 0f && Mathf.Abs(rb.linearVelocity.x) < 0.5f && Mathf.Abs(HorizontalInput) < 0.1f)
                bob = Mathf.Sin(Time.time * 3.0f) * 0.025f;

            visual.localScale = new Vector3(Mathf.Abs(visualBaseScale.x) * Facing * sx, visualBaseScale.y * sy, visualBaseScale.z);
            visual.localRotation = Quaternion.Euler(0f, 0f, tilt);
            visual.localPosition = new Vector3(visualBasePos.x, visualBasePos.y * sy / Mathf.Max(0.01f, visualBaseScale.y) + bob, visualBasePos.z);
        }
    }

    private bool JumpDown()
    {
        if (TestInput) { bool down = TestJumpDown; TestJumpDown = false; return down; } // нажатие на один кадр
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) ||
               Input.GetKeyDown(KeyCode.UpArrow) || Input.GetButtonDown("Jump");
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube((Vector2)transform.position + new Vector2(0f, -groundCheckOffset), groundCheckSize);
    }
}
