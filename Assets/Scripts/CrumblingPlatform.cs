using UnityEngine;

// Рушащаяся платформа: игрок встал — трясётся, через delay падает; потом возвращается.
// На объекте два BoxCollider2D: сплошной (по нему ходим) и триггер-датчик сверху.
public class CrumblingPlatform : MonoBehaviour
{
    public float delay = 0.85f;       // сколько трясётся до падения
    public float fallSpeed = 9f;
    public float respawnDelay = 2.6f;

    private BoxCollider2D solid;
    private BoxCollider2D sensor;
    private SpriteRenderer sr;
    private Vector3 basePos;
    private float timer;
    private int state; // 0 стоит, 1 трясётся, 2 падает, 3 ждёт возврата
    private float fallY;
    private float shakeT;

    private void Awake()
    {
        var cols = GetComponents<BoxCollider2D>();
        foreach (var c in cols)
        {
            if (c.isTrigger) sensor = c; else solid = c;
        }
        sr = GetComponent<SpriteRenderer>();
        basePos = transform.position;
    }

    // Если платформа создана из кода (генератор уровня), Awake мог не успеть запомнить позицию
    private void Start()
    {
        if (state == 0) basePos = transform.position;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (state != 0 || !other.CompareTag("Player")) return;
        state = 1;
        timer = delay;
    }

    private void Update()
    {
        switch (state)
        {
            case 1:
                timer -= Time.deltaTime;
                shakeT += Time.deltaTime * 50f;
                // трясём визуал (спрайт), не трогая коллайдеры
                if (sr != null) sr.transform.localPosition = new Vector3(Mathf.Sin(shakeT) * 0.045f, 0f, 0f);
                if (timer <= 0f)
                {
                    state = 2;
                    if (sr != null) sr.transform.localPosition = Vector3.zero;
                    if (solid != null) solid.enabled = false;
                    if (sensor != null) sensor.enabled = false;
                    fallY = 0f;
                }
                break;
            case 2:
                fallY += fallSpeed * Time.deltaTime;
                transform.position = basePos + new Vector3(0f, -fallY, 0f);
                if (fallY > 7f)
                {
                    state = 3;
                    timer = respawnDelay;
                    if (sr != null) sr.enabled = false;
                }
                break;
            case 3:
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    transform.position = basePos;
                    if (solid != null) solid.enabled = true;
                    if (sensor != null) sensor.enabled = true;
                    if (sr != null) sr.enabled = true;
                    state = 0;
                }
                break;
        }
    }
}
