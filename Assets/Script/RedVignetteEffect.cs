
using UnityEngine;
using UnityEngine.UI;

public class RedVignetteEffect : MonoBehaviour
{
    public RawImage vignetteImage;

    [Range(0f, 1f)]
    public float intensity = 0.65f;

    void Start()
    {
        CreateVignette();

        // Efek langsung aktif ketika game di-Play
        vignetteImage.enabled = true;
    }

    void CreateVignette()
    {
        int size = 512;

        Texture2D texture = new Texture2D(size, size);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = (x / (float)size - 0.5f) * 2f;
                float py = (y / (float)size - 0.5f) * 2f;

                float distance = Mathf.Max(
                    Mathf.Abs(px), Mathf.Abs(py)
                );

                float alpha = Mathf.InverseLerp(
                    0.45f, 1f, distance
                );

                alpha = Mathf.SmoothStep(0f, 1f, alpha);
                alpha *= intensity;

                texture.SetPixel(
                    x, y,
                    new Color(1f, 0f, 0f, alpha)
                );
            }
        }

        texture.Apply();

        vignetteImage.texture = texture;
        vignetteImage.enabled = true;
    }
}
