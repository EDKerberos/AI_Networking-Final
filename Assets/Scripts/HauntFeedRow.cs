using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(CanvasGroup))]
public class HauntFeedRow : MonoBehaviour
{
    [Header("Parts of the row")]
    [SerializeField] Image faceImage;
    [SerializeField] Image ringFill;
    [SerializeField] TMP_Text nameText;
    [SerializeField] Image ghostImage;
    [SerializeField] RectTransform content;

    [Header("Timer colours")]
    [SerializeField] Color calmColor = new Color32(0xF2, 0x80, 0x1C, 0xFF);
    [SerializeField] Color urgentColor = new Color32(0x88, 0x58, 0x98, 0xFF);
    [SerializeField] Color glowColor = new Color32(0xFF, 0xE3, 0xA3, 0xFF);
    [SerializeField] float urgentAt = 5f;

    [Header("Effects")]
    [SerializeField] Sprite sparkleSprite;
    [SerializeField] Sprite poofSprite;
    [SerializeField] int sparkleCount = 8;
    [SerializeField] float effectScale = 1f;

    [Header("Sounds")]
    [SerializeField] AudioClip hauntSfx;
    [Tooltip("Plays once when the timer turns urgent.")]
    [SerializeField] AudioClip urgentSfx;
    [SerializeField] AudioClip savedSfx;
    [SerializeField] AudioClip spookedSfx;

    [Header("Animation")]
    [Tooltip("On: rows pop in with a bounce. Off: rows slide in from the side (needs Content).")]
    [SerializeField] bool popIn = true;
    [SerializeField] float popTime = 0.35f;
    [Tooltip("Springiness of the pop (DOTween OutBack overshoot). 1.7 = gentle, 3 = very bouncy.")]
    [SerializeField] float popBounce = 2f;
    [SerializeField] float slideDistance = 80f;
    [SerializeField] float slideTime = 0.25f;
    [SerializeField] float lingerAfterEnd = 1.0f;

    public int PlayerId { get; private set; }
    public event Action<HauntFeedRow> TimeUp;
    public event Action<HauntFeedRow> Finished;

    enum State { Haunted, Saved, TooLate, Leaving }
    State state = State.Haunted;
    float duration, remaining;
    bool urgent, shown;
    CanvasGroup group;
    RectTransform animTarget, faceRect, ghostRect;
    Vector2 contentHome, faceHome;
    Color ghostBase = Color.white, faceBase = Color.white;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        animTarget = content ? content : (RectTransform)transform;
        if (content) contentHome = content.anchoredPosition;
        if (faceImage) { faceRect = faceImage.rectTransform; faceHome = faceRect.anchoredPosition; faceBase = faceImage.color; }
        if (ghostImage) { ghostRect = ghostImage.rectTransform; ghostBase = ghostImage.color; }
    }

    void OnDestroy() => DOTween.Kill(this);

    T Own<T>(T t) where T : Tween => t.SetId(this).SetUpdate(true).SetLink(gameObject);

    public void Setup(int playerId, string displayName, Sprite face, float seconds)
    {
        DOTween.Kill(this);
        PlayerId = playerId;
        duration = Mathf.Max(0.1f, seconds);
        remaining = duration;
        state = State.Haunted;
        urgent = false;
        if (nameText) nameText.text = displayName;
        if (faceImage) { if (face) faceImage.sprite = face; faceImage.color = faceBase; faceRect.anchoredPosition = faceHome; faceRect.localScale = Vector3.one; }
        if (ghostImage) { ghostImage.color = ghostBase; ghostRect.localScale = Vector3.one; }
        ringFill.fillAmount = 1f;
        ringFill.color = calmColor;
        AudioManager.PlaySfx(hauntSfx);

        if (!shown) { shown = true; PlayIn(); }
        else { animTarget.localScale = Vector3.one; group.alpha = 1f; Own(animTarget.DOPunchScale(Vector3.one * 0.08f, 0.25f, 6, 0.8f)); }
        StartGhostPulse(0.04f, 0.35f);
    }

    [ContextMenu("Replay pop")]
    public void ReplayPop() => PlayIn();

    public void Rescue()
    {
        if (state != State.Haunted) return;
        state = State.Saved;
        KillPartTweens();
        AudioManager.PlaySfx(savedSfx);
        ringFill.fillAmount = 1f;
        if (ghostRect && poofSprite) UIFx.Poof(ghostRect, animTarget, poofSprite, ghostRect.rect.height * 1.1f * effectScale, Color.white);
        if (faceRect && sparkleSprite)
            UIFx.Burst(faceRect, animTarget, sparkleSprite, sparkleCount, faceRect.rect.height * 0.32f * effectScale, faceRect.rect.height * 1.2f * effectScale);

        var seq = Own(DOTween.Sequence());
        ringFill.color = glowColor;
        seq.Join(ringFill.DOColor(calmColor, 0.4f));
        if (ghostImage) seq.Join(ghostRect.DOScale(1.4f, 0.3f).SetEase(Ease.OutQuad))
                           .Join(ghostImage.DOFade(0f, 0.3f));
        if (faceRect) seq.Join(faceRect.DOPunchScale(Vector3.one * 0.18f, 0.45f, 4, 0.6f));
        seq.AppendInterval(Mathf.Max(0f, lingerAfterEnd - 0.45f)).OnComplete(PlayOut);
    }

    public void Cancel()
    {
        if (state == State.Leaving) return;
        PlayOut();
    }

    void Update()
    {
        if (state != State.Haunted) return;
        remaining = Mathf.Max(0f, remaining - Time.deltaTime);
        ringFill.fillAmount = remaining / duration;
        ringFill.color = remaining <= urgentAt ? Color.Lerp(urgentColor, calmColor, remaining / urgentAt) : calmColor;
        if (!urgent && remaining <= urgentAt) { urgent = true; StartGhostPulse(0.14f, 0.12f); AudioManager.PlaySfx(urgentSfx); }
        if (remaining <= 0f) Spooked();
    }

    void Spooked()
    {
        state = State.TooLate;
        KillPartTweens();
        AudioManager.PlaySfx(spookedSfx);
        ringFill.fillAmount = 0f;
        if (faceRect && poofSprite) UIFx.Poof(faceRect, animTarget, poofSprite, faceRect.rect.height * 1.35f * effectScale, Color.white);

        var seq = Own(DOTween.Sequence());
        ringFill.color = Color.white;
        seq.Join(ringFill.DOColor(urgentColor, 0.3f));
        if (faceRect) seq.Join(faceRect.DOShakeAnchorPos(0.5f, new Vector2(7f, 3.5f), 30, 0f, false, true));
        if (faceImage) seq.Join(faceImage.DOColor(faceBase * new Color(0.55f, 0.5f, 0.62f, 1f), 0.25f));
        if (ghostRect) seq.Join(ghostRect.DOPunchScale(Vector3.one * 0.35f, 0.35f, 4, 0.5f));
        seq.AppendInterval(Mathf.Max(0f, lingerAfterEnd - 0.5f)).OnComplete(PlayOut);
        TimeUp?.Invoke(this);
    }

    void PlayIn()
    {
        DOTween.Kill(animTarget);
        DOTween.Kill(group);
        if (popIn)
        {
            animTarget.localScale = Vector3.zero;
            group.alpha = 0f;
            Own(animTarget.DOScale(1f, popTime).SetEase(Ease.OutBack, popBounce));
            Own(group.DOFade(1f, popTime * 0.3f));
        }
        else
        {
            animTarget.localScale = Vector3.one;
            if (content) content.anchoredPosition = contentHome + new Vector2(slideDistance, 0f);
            group.alpha = 0f;
            if (content) Own(content.DOAnchorPos(contentHome, slideTime).SetEase(Ease.OutQuad));
            Own(group.DOFade(1f, slideTime));
        }
    }

    void PlayOut()
    {
        state = State.Leaving;
        DOTween.Kill(this);
        var seq = Own(DOTween.Sequence());
        if (popIn)
        {
            seq.Append(animTarget.DOScale(1.08f, slideTime * 0.3f).SetEase(Ease.OutQuad))
               .Append(animTarget.DOScale(0f, slideTime * 0.7f).SetEase(Ease.InBack))
               .Insert(0f, group.DOFade(0f, slideTime).SetEase(Ease.InQuad));
        }
        else
        {
            if (content) seq.Join(content.DOAnchorPos(contentHome + new Vector2(slideDistance, 0f), slideTime).SetEase(Ease.InQuad));
            seq.Join(group.DOFade(0f, slideTime));
        }
        seq.OnComplete(() => { Finished?.Invoke(this); Destroy(gameObject); });
    }

    void StartGhostPulse(float amount, float halfPeriod)
    {
        if (!ghostRect) return;
        DOTween.Kill(ghostRect);
        ghostRect.localScale = Vector3.one;
        Own(ghostRect.DOScale(1f + amount, halfPeriod).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)).SetTarget(ghostRect);
    }

    void KillPartTweens()
    {
        if (ghostRect) { DOTween.Kill(ghostRect); ghostRect.localScale = Vector3.one; }
        if (faceRect) { DOTween.Kill(faceRect); faceRect.anchoredPosition = faceHome; faceRect.localScale = Vector3.one; }
        DOTween.Kill(ringFill);
        animTarget.localScale = Vector3.one; group.alpha = 1f;
    }
}
