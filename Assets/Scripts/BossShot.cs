using UnityEngine;

// Снаряд большого дрона: летит по прямой, бьёт игрока на 1 сердце.
public class BossShot : MonoBehaviour
{
    public Vector2 direction = Vector2.right;
    public float speed = 7f;
    public float lifetime = 4f;

    private float age;

    private void Update()
    {
        age += Time.deltaTime;
        transform.position += (Vector3)(direction * speed * Time.deltaTime);
        if (age > lifetime) Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health != null) health.TakeDamage(1);
        Destroy(gameObject);
    }
}
