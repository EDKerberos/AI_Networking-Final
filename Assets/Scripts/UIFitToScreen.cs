using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class UIFitToScreen : MonoBehaviour
{
    [Tooltip("How much of the screen this can cover. 0.85 = 85%. It keeps its shape and scales to fit.")]
    [Range(0.3f, 1f)] [SerializeField] float screenSize = 0.85f;
    [Tooltip("Off: only shrinks on small screens. On: also grows on big screens.")]
    [SerializeField] bool allowGrow;

    RectTransform rt;
    Vector2 lastRoom, lastSize;

    void OnEnable() { rt = (RectTransform)transform; Fit(true); }
    void OnValidate() { rt = (RectTransform)transform; Fit(true); }
    void LateUpdate() => Fit(false);

    public Vector3 FitScale()
    {
        if (!rt) rt = (RectTransform)transform;
        if (!(rt.parent is RectTransform area)) return rt.localScale;
        var room = area.rect.size * screenSize;
        var size = rt.rect.size;
        if (size.x <= 0f || size.y <= 0f || room.x <= 0f || room.y <= 0f) return rt.localScale;
        float k = Mathf.Min(room.x / size.x, room.y / size.y);
        if (!allowGrow) k = Mathf.Min(1f, k);
        return new Vector3(k, k, 1f);
    }

    void Fit(bool force)
    {
        if (!rt || !(rt.parent is RectTransform area)) return;
        var room = area.rect.size * screenSize;
        var size = rt.rect.size;
        if (!force && room == lastRoom && size == lastSize) return;
        lastRoom = room; lastSize = size;
        if (size.x <= 0f || size.y <= 0f || room.x <= 0f || room.y <= 0f) return;

        float k = Mathf.Min(room.x / size.x, room.y / size.y);
        if (!allowGrow) k = Mathf.Min(1f, k);
        var scale = new Vector3(k, k, 1f);
        if (rt.localScale != scale) rt.localScale = scale;
    }
}
