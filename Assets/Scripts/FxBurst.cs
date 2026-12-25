using UnityEngine;

// Лёгкие частицы-квадратики: вспышка при сборе шестерёнки, взрыве дрона, чекпоинте, приземлении.
// Один спрайт из Resources, объекты живут меньше полсекунды и удаляются.
public class FxBurst : MonoBehaviour
{
    private static Sprite square;

    private Vector2 velocity;
    private float life;
    private float age;
    private float gravity;
    private float startSize;
    private Color color;
    private SpriteRenderer sr;

    public static void Spawn(Vector3 position, Color color, int count, float speed, float size = 0.16f, float gravity = 9f)
    {
        if (count <= 0) return;
        if (square == null) square = Resources.Load<Sprite>("fx_square");
        if (square == null) return;

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Fx");
            go.transform.position = position + new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(-0.1f, 0.1f), 0f);
            go.transform.localScale = Vector3.one * size * Random.Range(0.7f, 1.2f);
            var s = go.AddComponent<SpriteRenderer>();
            s.sprite = square; s.color = color; s.sortingOrder = 12;

            var f = go.AddComponent<FxBurst>();
            float a = Random.Range(0f, Mathf.PI * 2f);
            f.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.9f + 0.35f) * speed * Random.Range(0.45f, 1.1f);
            f.life = Random.Range(0.26f, 0.48f);
            f.gravity = gravity;
            f.sr = s;
            f.color = color;
            f.startSize = go.transform.localScale.x;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= life)
        {
            Destroy(gameObject);
            return;
        }
        velocity.y -= gravity * dt;
        transform.position += (Vector3)(velocity * dt);
        float k = age / life;
        if (sr != null)
        {
            sr.color = new Color(color.r, color.g, color.b, 1f - k);
            float s = startSize * (1f - 0.55f * k);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
