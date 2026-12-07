using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Small "boop" for icon buttons: grows and tilts on hover, squishes on press.
public class HoverPop : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] float hoverScale = 1.12f;
    [SerializeField] float pressScale = 0.92f;
    [SerializeField] float tilt = 6f;
    [SerializeField] float time = 0.15f;

    Vector3 baseScale = Vector3.one;
    Quaternion baseRot;
    Selectable selectable;
    bool over, ready;

    void Init()
    {
        if (ready) return;
        ready = true;
        baseScale = transform.localScale;
        baseRot = transform.localRotation;
        selectable = GetComponent<Selectable>();
    }

    void Awake() => Init();

    bool Usable => !selectable || selectable.IsInteractable();

    public void OnPointerEnter(PointerEventData e) { over = true; if (Usable) To(hoverScale, tilt); }
    public void OnPointerExit(PointerEventData e) { over = false; To(1f, 0f); }
    public void OnPointerDown(PointerEventData e) { if (Usable) To(pressScale, 0f); }
    public void OnPointerUp(PointerEventData e) { if (over && Usable) To(hoverScale, tilt); else To(1f, 0f); }

    void To(float scale, float angle)
    {
        Init();
        DOTween.Kill(this);
        transform.DOScale(baseScale * scale, time).SetEase(Ease.OutBack, 2.5f).SetUpdate(true).SetId(this).SetLink(gameObject);
        transform.DOLocalRotateQuaternion(baseRot * Quaternion.Euler(0f, 0f, angle), time).SetEase(Ease.OutQuad).SetUpdate(true).SetId(this).SetLink(gameObject);
    }

    void OnDisable()
    {
        if (!ready) return;
        DOTween.Kill(this);
        over = false;
        transform.localScale = baseScale;
        transform.localRotation = baseRot;
    }
}
