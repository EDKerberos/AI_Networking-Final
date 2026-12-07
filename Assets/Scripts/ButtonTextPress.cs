using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(Button))]
public class ButtonTextPress : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] RectTransform label;
    [SerializeField] Vector2 pressedOffset = new Vector2(0f, -5f);

    Button button;
    Vector2 restPosition;
    bool pointerDown, pointerInside;

    void Awake()
    {
        button = GetComponent<Button>();
        if (label == null)
        {
            var text = GetComponentInChildren<TMP_Text>();
            if (text != null) label = text.rectTransform;
        }
        if (label != null) restPosition = label.anchoredPosition;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        pointerDown = true;
        Apply();
    }

    public void OnPointerUp(PointerEventData e) { pointerDown = false; Apply(); }
    public void OnPointerEnter(PointerEventData e) { pointerInside = true; Apply(); }
    public void OnPointerExit(PointerEventData e) { pointerInside = false; Apply(); }

    void Apply()
    {
        if (label == null) return;
        bool pressed = pointerDown && pointerInside && button.IsInteractable();
        label.anchoredPosition = restPosition + (pressed ? pressedOffset : Vector2.zero);
    }

    void OnDisable()
    {
        pointerDown = false;
        pointerInside = false;
        if (label != null) label.anchoredPosition = restPosition;
    }
}
