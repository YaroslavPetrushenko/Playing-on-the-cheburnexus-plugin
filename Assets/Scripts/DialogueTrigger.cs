using UnityEngine;

// Диалог Рин: при подходе игрока показывает одну фразу внизу экрана.
// Повторно срабатывает только после того, как игрок отошёл и подошёл снова.
[RequireComponent(typeof(Collider2D))]
public class DialogueTrigger : MonoBehaviour
{
    [TextArea] public string[] phrases;
    public float showTime = 3.5f;

    private int nextIndex;
    private bool armed = true;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!armed || !other.CompareTag("Player")) return;
        if (phrases == null || phrases.Length == 0) return;
        armed = false;

        string phrase = phrases[nextIndex % phrases.Length];
        nextIndex++;
        if (UIManager.Instance != null) UIManager.Instance.ShowMessage(phrase, showTime);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player")) armed = true;
    }
}
