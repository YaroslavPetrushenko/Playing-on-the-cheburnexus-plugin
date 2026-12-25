using UnityEngine;

// Фоновый слой с параллаксом: по горизонтали двигается медленнее камеры,
// по вертикали держится на одном месте экрана (baseY — смещение от центра камеры).
public class ParallaxLayer : MonoBehaviour
{
    public Transform cameraTransform;
    public float factorX = 0.4f;  // 0 — прилип к экрану, 1 — как мир
    public float baseY = -1.5f;   // смещение по вертикали от центра камеры

    private void LateUpdate()
    {
        if (cameraTransform == null) return;
        Vector3 p = transform.position;
        p.x = cameraTransform.position.x * factorX;
        p.y = cameraTransform.position.y + baseY;
        transform.position = p;
    }
}
