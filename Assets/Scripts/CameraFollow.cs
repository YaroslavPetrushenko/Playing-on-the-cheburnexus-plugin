using UnityEngine;

// Камера плавно следует за игроком, подстраивает масштаб под любой экран и умеет слегка трястись.
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector2 offset = new Vector2(0f, 1.2f);
    public float smoothTime = 0.12f;

    [Header("Масштаб под разрешение экрана")]
    public float baseSize = 5f;      // орто-размер для 16:9
    public float minWidth = 16f;     // минимальная видимая ширина в юнитах (на узких экранах камера отъезжает)

    private Vector3 velocity;
    private float fixedZ;
    private Camera cam;
    private float shakeAmp;
    private float shakeDuration;
    private float shakeTime;

    private void Awake()
    {
        fixedZ = transform.position.z;
        cam = GetComponent<Camera>();
    }

    // Лёгкая тряска камеры (урон, взрыв дрона, удар по боссу)
    public void Shake(float amplitude, float duration)
    {
        if (amplitude * (duration > 0f ? 1f : 0f) >= shakeAmp * (shakeTime > 0f && shakeDuration > 0f ? shakeTime / shakeDuration : 0f))
        {
            shakeAmp = amplitude;
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeTime = shakeDuration;
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // Подгоняем масштаб под соотношение сторон: на 4:3 и уже видно не меньше minWidth юнитов
        if (cam != null)
        {
            float aspect = Mathf.Max(0.5f, cam.aspect);
            float needed = (minWidth * 0.5f) / aspect; // размер, при котором ширина = minWidth
            cam.orthographicSize = Mathf.Max(baseSize, needed);
        }

        Vector3 goal = new Vector3(target.position.x + offset.x, target.position.y + offset.y, fixedZ);
        Vector3 pos = Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime);

        if (shakeTime > 0f)
        {
            shakeTime -= Mathf.Min(Time.unscaledDeltaTime, Time.deltaTime + 0.0001f);
            float k = shakeDuration > 0f ? Mathf.Clamp01(shakeTime / shakeDuration) : 0f;
            float a = shakeAmp * k;
            pos += new Vector3((Mathf.PerlinNoise(Time.unscaledTime * 40f, 0f) - 0.5f) * 2f * a,
                               (Mathf.PerlinNoise(0f, Time.unscaledTime * 40f) - 0.5f) * 2f * a, 0f);
            if (shakeTime <= 0f) shakeAmp = 0f;
        }
        transform.position = pos;
    }
}
