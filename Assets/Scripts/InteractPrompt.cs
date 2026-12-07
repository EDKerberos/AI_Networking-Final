using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InteractPrompt : MonoBehaviour
{
    public static InteractPrompt Instance { get; private set; }

    [Header("Parts")]
    [SerializeField] RectTransform prompt;
    [SerializeField] RectTransform keycap;
    [SerializeField] TMP_Text keyText;
    [SerializeField] TMP_Text actionText;
    [Tooltip("Image Type: Filled, Radial 360. Fills up while the key is held.")]
    [SerializeField] Image holdRing;
    [Tooltip("Optional. Shown only for hold prompts (e.g. the ring and its track).")]
    [SerializeField] GameObject holdGroup;

    [Header("Follow")]
    [Tooltip("Leave empty to use the Main Camera.")]
    [SerializeField] Camera worldCamera;
    [Tooltip("How far above the object the prompt floats, in world units.")]
    [SerializeField] Vector3 worldOffset = new Vector3(0f, 1.5f, 0f);
    [Tooltip("Extra nudge on screen, in UI pixels.")]
    [SerializeField] Vector2 screenOffset = new Vector2(0f, 20f);
    [SerializeField] bool keepOnScreen = true;
    [SerializeField] float edgePadding = 30f;

    [Header("Sounds")]
    [SerializeField] AudioClip showSfx;
    [SerializeField] AudioClip doneSfx;

    [Header("Effects")]
    [SerializeField] Sprite sparkleSprite;
    [SerializeField] int sparkleCount = 8;

    public Transform Target { get; private set; }
    public bool IsShowing { get; private set; }

    CanvasGroup group, rootGroup;
    RectTransform area;
    Canvas canvas;
    Vector3 promptScale = Vector3.one, keyScale = Vector3.one;
    bool follow;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (!prompt) { Debug.LogWarning($"{name}: drag the prompt object into Prompt.", this); return; }

        area = (RectTransform)prompt.parent;
        var c = GetComponentInParent<Canvas>();
        canvas = c ? c.rootCanvas : null;
        group = prompt.GetComponent<CanvasGroup>();
        if (!group) group = prompt.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false; group.interactable = false;
        rootGroup = GetComponent<CanvasGroup>();
        if (!rootGroup) rootGroup = gameObject.AddComponent<CanvasGroup>();
        rootGroup.blocksRaycasts = false; rootGroup.interactable = false;

        promptScale = prompt.localScale;
        if (keycap) keyScale = keycap.localScale;
        SetHoldVisible(false);
        prompt.gameObject.SetActive(false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    T Own<T>(T t) where T : Tween => t.SetId(this).SetUpdate(true).SetLink(gameObject);

    public void Show(Transform target, string action, string key = "E", bool hold = false)
    {
        if (!prompt) return;
        bool wasShowing = IsShowing;
        bool sameTarget = Target == target;

        Target = target;
        follow = target != null;
        if (keyText) keyText.text = key;
        if (actionText) actionText.text = action;
        SetHoldVisible(hold);
        if (keycap) keycap.localScale = keyScale;

        if (wasShowing && sameTarget) return;

        IsShowing = true;
        DOTween.Kill(this);
        prompt.gameObject.SetActive(true);
        UpdatePosition();

        if (!wasShowing)
        {
            prompt.localScale = Vector3.zero;
            group.alpha = 0f;
            Own(prompt.DOScale(promptScale, 0.3f).SetEase(Ease.OutBack, 2.2f));
            Own(group.DOFade(1f, 0.12f));
            AudioManager.PlaySfx(showSfx);
        }
        else
        {
            prompt.localScale = promptScale;
            group.alpha = 1f;
            Own(prompt.DOPunchScale(promptScale * 0.12f, 0.25f, 6, 0.8f));
        }
    }

    public void Hide(Transform target = null)
    {
        if (!IsShowing || !prompt) return;
        if (target != null && target != Target) return;
        PlayOut(false);
    }

    void SetHoldVisible(bool on)
    {
        if (holdRing) { holdRing.fillAmount = 0f; holdRing.enabled = on; }
        if (holdGroup) holdGroup.SetActive(on);
    }

    public void SetHold(float progress)
    {
        progress = Mathf.Clamp01(progress);
        if (holdRing) holdRing.fillAmount = progress;
        if (keycap) keycap.localScale = keyScale * (1f - 0.12f * progress);
    }

    public void Complete(Transform target = null)
    {
        if (!IsShowing || !prompt) return;
        if (target != null && target != Target) return;
        AudioManager.PlaySfx(doneSfx);
        if (holdRing) holdRing.fillAmount = 1f;
        if (sparkleSprite && keycap)
            UIFx.Burst(keycap, transform, sparkleSprite, sparkleCount, keycap.rect.height * 0.35f, keycap.rect.height * 1.3f, 0.5f);
        PlayOut(true);
    }

    void PlayOut(bool celebrate)
    {
        IsShowing = false;
        DOTween.Kill(this);
        if (keycap) keycap.localScale = keyScale;
        var seq = Own(DOTween.Sequence());
        if (celebrate) seq.Append(prompt.DOScale(promptScale * 1.18f, 0.12f).SetEase(Ease.OutQuad));
        else seq.Append(prompt.DOScale(promptScale * 1.05f, 0.06f));
        seq.Append(prompt.DOScale(Vector3.zero, 0.18f).SetEase(Ease.InBack));
        seq.Insert(celebrate ? 0.12f : 0.06f, group.DOFade(0f, 0.18f));
        seq.OnComplete(() => { prompt.gameObject.SetActive(false); Target = null; follow = false; });
    }

    void LateUpdate()
    {
        if (!prompt || !prompt.gameObject.activeSelf) return;
        if (follow && Target == null) { follow = false; if (IsShowing) PlayOut(false); return; }
        UpdatePosition();
    }

    void UpdatePosition()
    {
        if (!follow || Target == null || canvas == null) { rootGroup.alpha = 1f; return; }
        var cam = worldCamera ? worldCamera : Camera.main;
        if (!cam) return;

        Vector3 sp = cam.WorldToScreenPoint(Target.position + worldOffset);
        bool behind = sp.z < 0f;
        rootGroup.alpha = behind ? 0f : 1f;
        if (behind) return;

        var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, sp, uiCam, out var local)) return;
        local += screenOffset;

        if (keepOnScreen)
        {
            var r = area.rect;
            var size = Vector2.Scale(prompt.rect.size, promptScale);
            var pivot = prompt.pivot;
            local.x = Mathf.Clamp(local.x, r.xMin + edgePadding + size.x * pivot.x, r.xMax - edgePadding - size.x * (1f - pivot.x));
            local.y = Mathf.Clamp(local.y, r.yMin + edgePadding + size.y * pivot.y, r.yMax - edgePadding - size.y * (1f - pivot.y));
        }
        prompt.localPosition = local;
    }

    [ContextMenu("Test: show (no target)")] void TestShow() => Show(null, "Scare ghost", "E", true);
    [ContextMenu("Test: hold 50%")] void TestHold() => SetHold(0.5f);
    [ContextMenu("Test: complete")] void TestComplete() => Complete();
    [ContextMenu("Test: hide")] void TestHide() => Hide();
}
