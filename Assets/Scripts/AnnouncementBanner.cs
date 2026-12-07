using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AnnouncementBanner : MonoBehaviour
{
    public static AnnouncementBanner Instance { get; private set; }

    [Header("Parts")]
    [SerializeField] RectTransform banner;
    [SerializeField] TMP_Text messageText;
    [SerializeField] RectTransform icon;

    [Header("Timing")]
    [SerializeField] float showSeconds = 3f;
    [SerializeField] float popTime = 0.4f;
    [Tooltip("Springiness of the pop. 1.7 = gentle, 3 = very bouncy.")]
    [SerializeField] float popBounce = 2.2f;
    [Tooltip("On: keeps playing while the game is paused. Off: waits until the game is resumed.")]
    [SerializeField] bool playWhilePaused;

    [Header("Exit open message")]
    [Tooltip("Shows the message below by itself when the Candy Counter reaches its goal.")]
    [SerializeField] bool announceGoal = true;
    [SerializeField] string goalMessage = "The doors are open! Get out!";
    [SerializeField] AudioClip goalSfx;

    [Header("Effects")]
    [SerializeField] Sprite sparkleSprite;
    [SerializeField] int sparkleCount = 12;

    struct Message { public string text; public float seconds; public AudioClip sfx; public Sprite icon; }

    readonly Queue<Message> queue = new Queue<Message>();
    bool busy;
    Vector3 bannerScale = Vector3.one, iconScale = Vector3.one;
    CandyCounter counter;
    Image iconImage;
    Sprite defaultIcon;

    public bool IsShowing => busy;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (!banner) { Debug.LogWarning($"{name}: drag the banner object into Banner.", this); return; }
        bannerScale = banner.localScale;
        if (icon) { iconScale = icon.localScale; iconImage = icon.GetComponent<Image>(); if (iconImage) defaultIcon = iconImage.sprite; }
        banner.gameObject.SetActive(false);
    }

    void Start()
    {
        if (!announceGoal) return;
        counter = CandyCounter.Instance;
        if (counter) counter.OnGoalReached += ShowGoal;
    }

    void OnDestroy()
    {
        if (counter) counter.OnGoalReached -= ShowGoal;
        if (Instance == this) Instance = null;
    }

    void ShowGoal() => Show(goalMessage, -1f, goalSfx);

    public void Show(string text, float seconds = -1f, AudioClip sfx = null, Sprite iconSprite = null)
    {
        if (!banner) return;
        queue.Enqueue(new Message { text = text, seconds = seconds > 0f ? seconds : showSeconds, sfx = sfx, icon = iconSprite });
        if (!busy) Next();
    }

    public void HideNow()
    {
        queue.Clear();
        DOTween.Kill(this);
        busy = false;
        if (banner) banner.gameObject.SetActive(false);
    }

    void Next()
    {
        if (queue.Count == 0) { busy = false; banner.gameObject.SetActive(false); return; }
        busy = true;
        var m = queue.Dequeue();

        if (messageText) messageText.text = m.text;
        if (iconImage) iconImage.sprite = m.icon ? m.icon : defaultIcon;
        AudioManager.PlaySfx(m.sfx);

        banner.gameObject.SetActive(true);
        banner.localScale = Vector3.zero;
        banner.localRotation = Quaternion.identity;
        if (icon) icon.localScale = iconScale;

        var seq = DOTween.Sequence().SetId(this).SetUpdate(playWhilePaused).SetLink(gameObject);
        seq.Append(banner.DOScale(bannerScale, popTime).SetEase(Ease.OutBack, popBounce));
        seq.Insert(popTime * 0.6f, banner.DOPunchRotation(new Vector3(0f, 0f, 5f), 0.5f, 8, 0.6f));
        if (icon) seq.Insert(popTime * 0.8f, icon.DOPunchScale(iconScale * 0.35f, 0.45f, 6, 0.8f));
        seq.InsertCallback(popTime * 0.5f, Sparkle);
        seq.AppendInterval(m.seconds);
        seq.Append(banner.DOScale(bannerScale * 1.06f, 0.08f).SetEase(Ease.OutQuad));
        seq.Append(banner.DOScale(Vector3.zero, 0.22f).SetEase(Ease.InBack));
        seq.OnComplete(Next);
    }

    void Sparkle()
    {
        if (!sparkleSprite || sparkleCount <= 0) return;
        float h = banner.rect.height;
        UIFx.Burst(banner, transform, sparkleSprite, sparkleCount, h * 0.3f, banner.rect.width * 0.45f, 0.8f);
    }

    [ContextMenu("Test: exit open")] void TestGoal() => ShowGoal();
    [ContextMenu("Test: other message")] void TestOther() => Show("Shakelight recharged!", 2f);
}
