using UnityEngine;

// Треснувший блок: ломается, если игрок проходит сквозь него в рывке.
// На объекте сплошной коллайдер и чуть больший триггер-датчик.
public class CrackedBlock : MonoBehaviour
{
    private bool broken;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (broken || !other.CompareTag("Player")) return;
        Dash dash = other.GetComponent<Dash>();
        if (dash != null && dash.IsDashing) Break();
    }

    private void Update()
    {
        // на всякий случай: если рывок врезался в блок, тоже ломаем
        if (broken) return;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (broken || !collision.gameObject.CompareTag("Player")) return;
        Dash dash = collision.gameObject.GetComponent<Dash>();
        if (dash != null && dash.IsDashing) Break();
    }

    public void Break()
    {
        if (broken) return;
        broken = true;
        AudioManager.PlayExplosion(); // звук разбивания
        Destroy(gameObject);
    }
}
