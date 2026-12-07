using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class MenuBackgroundScroll : MonoBehaviour
{
    [Tooltip("How big one tile looks on screen, in UI pixels. Smaller = more, smaller candies.")]
    [SerializeField] float tileSize = 256f;
    [Tooltip("Scroll direction and speed, in tiles per second. (0.05, 0.05) drifts diagonally.")]
    [SerializeField] Vector2 scrollSpeed = new Vector2(0.04f, 0.04f);

    RawImage image;
    RectTransform rect;
    Vector2 offset;

    void Awake()
    {
        image = GetComponent<RawImage>();
        rect = (RectTransform)transform;
        if (image.texture != null && image.texture.wrapMode != TextureWrapMode.Repeat)
            Debug.LogWarning($"{name}: set the pattern texture's Wrap Mode to Repeat, or it will stretch instead of tiling.", this);
    }

    void Update()
    {
        offset += scrollSpeed * Time.unscaledDeltaTime;
        offset.x %= 1f; offset.y %= 1f;

        var size = rect.rect.size;
        float w = Mathf.Max(1f, size.x) / Mathf.Max(1f, tileSize);
        float h = Mathf.Max(1f, size.y) / Mathf.Max(1f, tileSize);
        image.uvRect = new Rect(offset.x, offset.y, w, h);
    }
}
