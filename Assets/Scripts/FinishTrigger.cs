using UnityEngine;

// Финиш-дверь уровня: при касании игроком уровень считается пройденным.
public class FinishTrigger : MonoBehaviour
{
    public static bool Finished { get; private set; }

    public System.Action OnFinished;

    private bool done;

    private void Awake()
    {
        Finished = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (done || !other.CompareTag("Player")) return;
        done = true;
        Finished = true;

        AudioManager.PlayFinish();
        Debug.Log("FINISH level reached");
        if (GameManager.Instance != null) GameManager.Instance.OnLevelComplete(false);
        if (OnFinished != null) OnFinished();
    }
}
