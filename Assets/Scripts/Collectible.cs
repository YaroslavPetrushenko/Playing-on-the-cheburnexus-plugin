using UnityEngine;

// Шестерёнка-собиралка. Крутится, покачивается, исчезает при касании игрока.
[RequireComponent(typeof(Collider2D))]
public class Collectible : MonoBehaviour
{
    public int value = 1;
    public float rotateSpeed = 90f;   // градусов в секунду
    public float bobAmplitude = 0.12f;
    public float bobSpeed = 2.5f;

    private Vector3 startPos;
    private bool taken;

    private void Start()
    {
        startPos = transform.position;
    }

    private void Update()
    {
        transform.Rotate(0f, 0f, rotateSpeed * Time.deltaTime);
        float bob = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        transform.position = startPos + new Vector3(0f, bob, 0f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (taken || !other.CompareTag("Player")) return;
        taken = true;

        if (GameManager.Instance != null) GameManager.Instance.AddGear(value);
        AudioManager.PlayGear();
        FxBurst.Spawn(transform.position, new Color(1f, 0.62f, 0.22f, 1f), 6, 2.2f, 0.13f);
        Destroy(gameObject);
    }
}
