using UnityEngine;

// Движущаяся платформа: ездит между точками A и B туда-обратно.
// Игрок переносится вместе с ней (PlayerController прибавляет Velocity платформы).
[RequireComponent(typeof(Rigidbody2D))]
public class MovingPlatform : MonoBehaviour
{
    public Vector2 pointA;
    public Vector2 pointB;
    public float speed = 1.6f;

    public Vector2 Velocity { get; private set; }

    private Rigidbody2D rb;
    private float t;
    private int dir = 1;
    private float length;
    private bool initialized;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    private void FixedUpdate()
    {
        // Длину маршрута считаем при первом шаге: pointA/pointB задаются после AddComponent
        if (!initialized)
        {
            initialized = true;
            length = Vector2.Distance(pointA, pointB);
        }

        Vector2 pos;
        if (length < 0.01f)
        {
            pos = pointA;
            Velocity = Vector2.zero;
        }
        else
        {
            t += dir * speed / length * Time.fixedDeltaTime;
            if (t >= 1f) { t = 1f; dir = -1; }
            else if (t <= 0f) { t = 0f; dir = 1; }
            pos = Vector2.Lerp(pointA, pointB, t);
            Velocity = (pos - rb.position) / Time.fixedDeltaTime;
        }
        rb.MovePosition(pos);
    }
}
