using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ShakelightCounter : MonoBehaviour
{
    public static ShakelightCounter Instance { get; private set; }

    [Header("Parts (found automatically by name if left empty)")]
    [SerializeField] RectTransform panel;
    [SerializeField] RectTransform torch;
    [SerializeField] Image[] bulbs;
    [SerializeField] TMP_Text label;
    [SerializeField] Image flash;

    [Header("Bulb sprites")]
    [SerializeField] Sprite bulbOn;
    [SerializeField] Sprite bulbOff;

    [Header("Label")]
    [Tooltip("Shown when there are no uses left. Leave empty to keep the label as it is.")]
    [SerializeField] string emptyLabel = "No uses!";
    [SerializeField] string torchName = "Shakelight";
    [SerializeField] string usesName = "Uses";

    [Header("Uses")]
    [SerializeField] int maxUses = 3;
    [SerializeField] int startUses = 3;

    [Header("Sounds")]
    [SerializeField] AudioClip useSfx;
    [SerializeField] AudioClip emptySfx;
    [SerializeField] AudioClip rechargeSfx;

    public int Uses { get; private set; }
    public int MaxUses => maxUses;
    public event Action<int> OnUsesChanged;

    Vector2 panelPos;
    Vector3 torchScale;
    Quaternion torchRot;
    Vector3[] bulbScales;
    Color[] bulbColors;
    string normalLabel;

    void Reset() => AutoFind();

    void AutoFind()
    {
        if (!panel) panel = (RectTransform)transform;
        if (!torch)
        {
            var t = transform.Find(torchName);
            if (t) torch = (RectTransform)t;
        }
        if (bulbs == null || bulbs.Length == 0)
        {
            var uses = transform.Find(usesName);
            if (uses)
            {
                var list = new List<Image>();
                foreach (Transform child in uses)
                {
                    var img = child.GetComponent<Image>();
                    if (img) list.Add(img);
                }
                bulbs = list.ToArray();
            }
        }
        if (!label) label = GetComponentInChildren<TMP_Text>(true);
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        AutoFind();
        if (bulbs == null) bulbs = new Image[0];
        if (!torch) Debug.LogWarning($"{name}: no torch found. Name the torch child '{torchName}' or drag it into the Torch slot.", this);
        if (bulbs.Length == 0) Debug.LogWarning($"{name}: no bulbs found. Put the bulb Images inside a child named '{usesName}' or drag them into Bulbs.", this);
        if (label) normalLabel = label.text;
        if (panel) panelPos = panel.anchoredPosition;
        if (torch) { torchScale = torch.localScale; torchRot = torch.localRotation; }
        bulbScales = new Vector3[bulbs.Length];
        bulbColors = new Color[bulbs.Length];
        for (int i = 0; i < bulbs.Length; i++)
        {
            bulbScales[i] = bulbs[i] ? bulbs[i].rectTransform.localScale : Vector3.one;
            bulbColors[i] = bulbs[i] ? bulbs[i].color : Color.white;
        }
        if (flash) { var c = flash.color; c.a = 0f; flash.color = c; }
        SetUses(startUses, false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public bool TryUse()
    {
        if (Uses <= 0) { PlayEmpty(); return false; }
        int spent = Uses - 1;
        Uses--;
        AudioManager.PlaySfx(useSfx);

        if (torch)
        {
            torch.DOKill(); torch.localScale = torchScale; torch.localRotation = torchRot;
            torch.DOPunchRotation(new Vector3(0f, 0f, 16f), 0.4f, 10, 0.5f).SetUpdate(true).SetLink(gameObject);
            torch.DOPunchScale(torchScale * 0.2f, 0.3f, 6, 0.8f).SetUpdate(true).SetLink(gameObject);
        }
        if (flash)
        {
            flash.DOKill();
            var c = flash.color; c.a = 1f; flash.color = c;
            flash.DOFade(0f, 0.45f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
        }
        if (spent >= 0 && spent < bulbs.Length && bulbs[spent]) SpendBulb(spent);

        Changed();
        return true;
    }

    public void Recharge(int amount = 1)
    {
        int old = Uses;
        Uses = Mathf.Clamp(Uses + amount, 0, maxUses);
        for (int i = old; i < Uses && i < bulbs.Length; i++)
        {
            if (!bulbs[i]) continue;
            var rt = bulbs[i].rectTransform;
            rt.DOKill();
            bulbs[i].sprite = bulbOn;
            rt.localScale = Vector3.zero;
            rt.DOScale(bulbScales[i], 0.3f).SetEase(Ease.OutBack, 2.2f).SetDelay((i - old) * 0.08f).SetUpdate(true).SetLink(gameObject);
        }
        if (Uses != old) { AudioManager.PlaySfx(rechargeSfx); Changed(); }
    }

    public void SetUses(int value, bool animate = true)
    {
        value = Mathf.Clamp(value, 0, maxUses);
        if (animate && value < Uses) { while (Uses > value) TryUse(); return; }
        if (animate && value > Uses) { Recharge(value - Uses); return; }
        Uses = value;
        for (int i = 0; i < bulbs.Length; i++)
        {
            if (!bulbs[i]) continue;
            bulbs[i].rectTransform.DOKill();
            bulbs[i].sprite = i < Uses ? bulbOn : bulbOff;
            bulbs[i].rectTransform.localScale = bulbScales[i];
            bulbs[i].color = bulbColors[i];
        }
        Changed();
    }

    void Changed()
    {
        if (label && !string.IsNullOrEmpty(emptyLabel))
        {
            bool wasEmpty = label.text == emptyLabel;
            label.text = Uses == 0 ? emptyLabel : normalLabel;
            if (Uses == 0 && !wasEmpty)
            {
                label.rectTransform.DOKill(true);
                label.rectTransform.DOPunchScale(Vector3.one * 0.2f, 0.3f, 6, 0.8f).SetUpdate(true).SetLink(gameObject);
            }
        }
        OnUsesChanged?.Invoke(Uses);
    }

    void SpendBulb(int i)
    {
        var rt = bulbs[i].rectTransform;
        var img = bulbs[i];
        var baseScale = bulbScales[i];
        rt.DOKill(); rt.localScale = baseScale;
        DOTween.Sequence()
            .Append(rt.DOScale(baseScale * 1.45f, 0.1f).SetEase(Ease.OutQuad))
            .AppendCallback(() => img.sprite = bulbOff)
            .Append(rt.DOScale(baseScale * 0.85f, 0.08f))
            .Append(rt.DOScale(baseScale, 0.1f).SetEase(Ease.OutBack))
            .SetTarget(rt).SetUpdate(true).SetLink(gameObject);
    }

    void PlayEmpty()
    {
        AudioManager.PlaySfx(emptySfx);
        if (panel)
        {
            panel.DOKill(); panel.anchoredPosition = panelPos;
            panel.DOShakeAnchorPos(0.35f, new Vector2(10f, 3f), 30, 0f, false, true).SetUpdate(true).SetLink(gameObject)
                 .OnComplete(() => panel.anchoredPosition = panelPos);
        }
        for (int i = 0; i < bulbs.Length; i++)
        {
            if (!bulbs[i]) continue;
            var img = bulbs[i];
            var baseColor = bulbColors[i];
            img.DOKill();
            img.color = baseColor;
            img.DOColor(baseColor * new Color(1f, 0.55f, 0.55f, 1f), 0.08f)
               .SetLoops(6, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject)
               .OnComplete(() => img.color = baseColor);
        }
    }

    [ContextMenu("Test: use")] void TestUse() => TryUse();
    [ContextMenu("Test: recharge")] void TestRecharge() => Recharge(1);
}
