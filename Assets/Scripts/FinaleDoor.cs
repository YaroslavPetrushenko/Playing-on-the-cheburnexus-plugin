using UnityEngine;

// Финишная дверь доставки в башне: открывается только после победы над боссом.
public class FinaleDoor : MonoBehaviour
{
    public BossDrone boss;
    public SpriteRenderer doorSprite;
    public Color lockedColor = new Color(0.42f, 0.46f, 0.56f, 1f);
    public Color unlockedColor = Color.white;

    private bool done;
    private bool unlocked;
    private float msgCooldown;

    private void Update()
    {
        bool open = boss == null || boss.IsDead;
        if (open && !unlocked)
        {
            unlocked = true;
            if (doorSprite != null) doorSprite.color = unlockedColor;
        }
        if (!open)
        {
            unlocked = false;
            if (doorSprite != null) doorSprite.color = lockedColor;
        }
        if (msgCooldown > 0f) msgCooldown -= Time.deltaTime;
    }

    private void OnTriggerEnter2D(Collider2D other) { Handle(other); }
    private void OnTriggerStay2D(Collider2D other) { Handle(other); }

    private void Handle(Collider2D other)
    {
        if (done || !other.CompareTag("Player")) return;

        if (!unlocked)
        {
            if (msgCooldown <= 0f)
            {
                msgCooldown = 2.5f;
                if (UIManager.Instance != null)
                    UIManager.Instance.ShowMessage("Дверь доставки заблокирована. Сначала отключите большого дрона!", 2.5f);
            }
            return;
        }

        done = true;
        // Финал: посылка доставлена
        Debug.Log("FINALE: package delivered");
        AudioManager.PlayFinish();
        if (GameManager.Instance != null) GameManager.Instance.OnLevelComplete(true);
    }
}
