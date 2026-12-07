using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CandyCounter : MonoBehaviour
{
    public static CandyCounter Instance { get; private set; }

    [Header("Parts")]
    [SerializeField] TMP_Text countText;
    [SerializeField] TMP_Text goalText;
    [SerializeField] RectTransform candyIcon;
    [SerializeField] Image panel;
    [SerializeField] Sprite fullPanelSprite;

    [Header("Numbers")]
    [SerializeField] int goal = 10;
    [SerializeField] int startCount = 0;
    [Tooltip("If goalText is empty, countText shows e.g. '6/10' using this format.")]
    [SerializeField] string combinedFormat = "{0}/{1}";

    [Header("Effects")]
    [SerializeField] Sprite sparkleSprite;
    [SerializeField] int sparkleCount = 10;
    [SerializeField] float pulseAmount = 0.04f;

    [Header("Sounds")]
    [Tooltip("One is picked at random each time candy is added.")]
    [SerializeField] AudioClip[] candySfx;
    [SerializeField] AudioClip goalReachedSfx;
    [Range(0f, 1f)] [SerializeField] float candyVolume = 0.8f;

    public int Count { get; private set; }
    public int Goal => goal;
    public bool GoalReached => Count >= goal;
    public RectTransform IconTarget => candyIcon ? candyIcon : (RectTransform)transform;
    public event Action OnGoalReached;

    Sprite normalPanelSprite;
    Vector3 numberScale, iconScale, panelScale;
    Quaternion iconRot;
    Tween pulse;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (panel) { normalPanelSprite = panel.sprite; panelScale = panel.rectTransform.localScale; }
        if (countText) numberScale = countText.rectTransform.localScale;
        if (candyIcon) { iconScale = candyIcon.localScale; iconRot = candyIcon.localRotation; }
        SetCount(startCount, false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public void Add(int amount = 1) => SetCount(Count + amount, true);

    public void SetCount(int value, bool animate = true)
    {
        bool wasFull = GoalReached;
        int old = Count;
        Count = Mathf.Max(0, value);
        RefreshText();
        if (panel && normalPanelSprite) panel.sprite = GoalReached && fullPanelSprite ? fullPanelSprite : normalPanelSprite;

        if (!GoalReached) StopPulse();
        if (!animate || Count == old) { if (GoalReached && pulse == null) StartPulse(); return; }

        if (GoalReached && !wasFull && goalReachedSfx) AudioManager.PlaySfx(goalReachedSfx);
        else if (Count > old) AudioManager.PlaySfx(candySfx, candyVolume);

        if (countText)
        {
            var t = countText.rectTransform;
            t.DOKill(); t.localScale = numberScale;
            t.DOPunchScale(numberScale * (Count > old ? 0.35f : 0.15f), 0.3f, 6, 0.8f).SetUpdate(true).SetLink(gameObject);
        }

        if (candyIcon && Count > old)
        {
            candyIcon.DOKill(); candyIcon.localScale = iconScale; candyIcon.localRotation = iconRot;
            candyIcon.DOPunchRotation(new Vector3(0f, 0f, 18f), 0.45f, 8, 0.6f).SetUpdate(true).SetLink(gameObject);
            candyIcon.DOPunchScale(iconScale * 0.2f, 0.3f, 6, 0.8f).SetUpdate(true).SetLink(gameObject);
        }

        if (GoalReached && !wasFull)
        {
            if (candyIcon && sparkleSprite)
                UIFx.Burst(candyIcon, transform, sparkleSprite, sparkleCount, candyIcon.rect.height * 0.35f, candyIcon.rect.height * 1.6f, 0.7f);
            if (panel)
            {
                var p = panel.rectTransform;
                StopPulse();
                p.DOPunchScale(panelScale * 0.12f, 0.4f, 6, 0.8f).SetUpdate(true).SetLink(gameObject).OnComplete(StartPulse);
            }
            OnGoalReached?.Invoke();
        }
    }

    void StartPulse()
    {
        if (!panel || pulseAmount <= 0f || !GoalReached) return;
        StopPulse();
        pulse = panel.rectTransform.DOScale(panelScale * (1f + pulseAmount), 0.6f)
            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
    }

    void StopPulse()
    {
        if (pulse != null) { pulse.Kill(); pulse = null; }
        if (panel) panel.rectTransform.localScale = panelScale;
    }

    void RefreshText()
    {
        if (goalText)
        {
            if (countText) countText.text = Count.ToString();
            goalText.text = goal.ToString();
        }
        else if (countText) countText.text = string.Format(combinedFormat, Count, goal);
    }

    [ContextMenu("Test: +1 candy")] void TestAdd() => Add(1);
    [ContextMenu("Test: reset")] void TestReset() => SetCount(0, false);
}
