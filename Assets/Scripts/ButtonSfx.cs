using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ButtonSfx : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISubmitHandler
{
    [Header("Sounds")]
    [SerializeField] AudioClip hoverClip;
    [SerializeField] AudioClip clickClip;
    [Tooltip("Plays when the button is clicked while it can't be pressed. Optional.")]
    [SerializeField] AudioClip disabledClip;

    [Header("Volume")]
    [Range(0f, 1f)] [SerializeField] float hoverVolume = 0.6f;
    [Range(0f, 1f)] [SerializeField] float clickVolume = 1f;

    [Tooltip("Put this on a parent (like the Canvas) to give every button, toggle and slider inside it these sounds.")]
    [SerializeField] bool includeChildren;

    Selectable selectable;

    void Awake()
    {
        selectable = GetComponent<Selectable>();
        if (includeChildren) SetUpChildren();
    }

    void SetUpChildren()
    {
        foreach (var s in GetComponentsInChildren<Selectable>(true))
        {
            if (s.gameObject == gameObject || s.GetComponent<ButtonSfx>()) continue;
            var sfx = s.gameObject.AddComponent<ButtonSfx>();
            sfx.hoverClip = hoverClip;
            sfx.clickClip = clickClip;
            sfx.disabledClip = disabledClip;
            sfx.hoverVolume = hoverVolume;
            sfx.clickVolume = clickVolume;
        }
    }

    bool CanPress => selectable && selectable.IsInteractable();

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (CanPress) Play(hoverClip, hoverVolume);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        Press();
    }

    public void OnSubmit(BaseEventData eventData) => Press();

    void Press()
    {
        if (!selectable) return;
        if (CanPress) Play(clickClip, clickVolume);
        else Play(disabledClip, clickVolume);
    }

    static void Play(AudioClip clip, float volume) => AudioManager.PlaySfx(clip, volume);
}
