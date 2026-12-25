using UnityEngine;

// Рывок Нокса: Shift или правая кнопка мыши.
// Во время рывка герой неуязвим и сносит дронов/треснувшие блоки (они проверяют IsDashing).
[RequireComponent(typeof(Rigidbody2D))]
public class Dash : MonoBehaviour
{
    [Header("Рывок")]
    public float dashSpeed = 22f;
    public float dashDuration = 0.18f;
    public float cooldown = 0.8f;   // от начала рывка
    public float staminaCost = 35f; // сколько стамины тратит рывок

    [Header("Эффект")]
    public TrailRenderer trail;      // оранжевый след
    public Color trailStartColor = new Color(1f, 0.55f, 0.15f, 0.9f);
    public Color trailEndColor = new Color(1f, 0.3f, 0.05f, 0f);

    public bool IsDashing => dashTimer > 0f;
    public bool IsReady => cooldownTimer <= 0f && !IsDashing && (stamina == null || stamina.Has(staminaCost));
    public float CooldownRemaining => Mathf.Max(0f, cooldownTimer);
    // 0 — рывок только что использован, 1 — готов (для полоски на HUD)
    public float Cooldown01 => cooldown > 0f ? Mathf.Clamp01(1f - cooldownTimer / cooldown) : 1f;
    public int DashDirection { get; private set; } = 1;

    private Rigidbody2D rb;
    private PlayerController pc;
    private Stamina stamina;
    private float dashTimer;
    private float cooldownTimer;
    private float baseGravity;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        pc = GetComponent<PlayerController>();
        stamina = GetComponent<Stamina>();
        baseGravity = rb.gravityScale;
        if (trail != null)
        {
            trail.emitting = false;
            trail.startColor = trailStartColor;
            trail.endColor = trailEndColor;
        }
    }

    private void Update()
    {
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;

        if (pc.IsLocked || Time.timeScale == 0f) return;

        if (DashPressed() && IsReady)
        {
            TryDash();
        }
    }

    private void FixedUpdate()
    {
        if (dashTimer <= 0f) return;

        dashTimer -= Time.fixedDeltaTime;
        rb.linearVelocity = new Vector2(DashDirection * dashSpeed, 0f);

        if (dashTimer <= 0f) EndDash();
    }

    // Запустить рывок (вызывается и из ввода, и из тестов)
    public bool TryDash()
    {
        if (!IsReady || pc.IsLocked) return false;
        if (stamina != null && !stamina.TrySpend(staminaCost)) return false; // нет стамины — рывок недоступен
        AudioManager.PlayDash();
        FxBurst.Spawn((Vector2)transform.position + new Vector2(0f, 0.8f), new Color(1f, 0.55f, 0.18f, 0.9f), 5, 2.2f, 0.14f, 2f);

        int dir = pc.Facing;
        if (Mathf.Abs(pc.HorizontalInput) > 0.1f) dir = pc.HorizontalInput > 0f ? 1 : -1;
        if (dir == 0) dir = 1;
        DashDirection = dir;
        pc.SetFacing(dir);

        dashTimer = dashDuration;
        cooldownTimer = cooldown;
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(dir * dashSpeed, 0f);

        if (trail != null)
        {
            trail.Clear();
            trail.emitting = true;
        }
        return true;
    }

    private void EndDash()
    {
        dashTimer = 0f;
        rb.gravityScale = baseGravity;
        rb.linearVelocity = new Vector2(DashDirection * pc.moveSpeed, 0f);
        if (trail != null) trail.emitting = false;
    }

    private void OnDisable()
    {
        // Возвращаем гравитацию, если рывок прервался (смерть, смена сцены)
        if (dashTimer > 0f)
        {
            dashTimer = 0f;
            rb.gravityScale = baseGravity;
        }
        if (trail != null) trail.emitting = false;
    }

    private bool DashPressed()
    {
        return Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) ||
               Input.GetMouseButtonDown(1);
    }
}
