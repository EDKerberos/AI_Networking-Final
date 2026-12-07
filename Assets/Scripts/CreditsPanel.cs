using System;
using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CreditsPanel : MonoBehaviour
{
    [Serializable]
    public class Credit
    {
        public string role;
        [TextArea(1, 4)] [Tooltip("One name per line.")] public string names;
        public Credit() { }
        public Credit(string role, string names) { this.role = role; this.names = names; }
    }

    [Header("Who made the game")]
    [SerializeField] List<Credit> credits = new List<Credit>
    {
        new Credit("UI & Sound", "Your Name"),
        new Credit("Programming", "Programmer Name"),
        new Credit("Art", "Artist Name"),
        new Credit("Game Design", "Designer Name"),
    };
    [SerializeField] string thanks = "Thanks for playing!";

    [Header("Parts")]
    [SerializeField] CanvasGroup dim;
    [SerializeField] RectTransform panel;
    [SerializeField] TMP_Text creditsText;
    [SerializeField] TMP_Text thanksText;
    [SerializeField] Button closeButton;
    [Tooltip("Optional: bobs gently while the credits are open.")]
    [SerializeField] RectTransform ghost;
    [Tooltip("Optional: lets long credits scroll (mouse wheel, drag or scrollbar).")]
    [SerializeField] ScrollRect scroll;

    [Header("Look")]
    [SerializeField] Color roleColor = new Color32(0xB0, 0x4A, 0x0E, 0xFF);
    [Tooltip("Role size compared to the names. 0.6 = 60%.")]
    [SerializeField] float roleSize = 0.6f;
    [SerializeField] float openTime = 0.35f;
    [SerializeField] bool escapeCloses = true;

    public bool IsOpen { get; private set; }
    Vector3 panelScale = Vector3.one;
    Vector2 ghostHome;
    float dimAlpha = 1f;

    bool ready;

    void Awake()
    {
        Init();
        if (!IsOpen) gameObject.SetActive(false);
    }

    void Init()
    {
        if (ready) return;
        ready = true;
        if (panel) panelScale = panel.localScale;
        if (ghost) ghostHome = ghost.anchoredPosition;
        if (dim) dimAlpha = dim.alpha > 0f ? dim.alpha : 1f;
        if (closeButton) closeButton.onClick.AddListener(Close);
        Fill();
    }

    void Fill()
    {
        if (creditsText)
        {
            var sb = new StringBuilder();
            string hex = ColorUtility.ToHtmlStringRGB(roleColor);
            int pct = Mathf.RoundToInt(roleSize * 100f);
            for (int i = 0; i < credits.Count; i++)
            {
                var c = credits[i];
                if (c == null || (string.IsNullOrWhiteSpace(c.role) && string.IsNullOrWhiteSpace(c.names))) continue;
                if (sb.Length > 0) sb.Append("\n\n");
                if (!string.IsNullOrWhiteSpace(c.role)) sb.Append($"<size={pct}%><color=#{hex}>{c.role.ToUpperInvariant()}</color></size>\n");
                sb.Append((c.names ?? "").Trim());
            }
            creditsText.text = sb.ToString();
        }
        if (thanksText) thanksText.text = thanks;
    }

    public void Open()
    {
        if (IsOpen) return;
        Init();
        IsOpen = true;
        Fill();
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        if (scroll)
        {
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;   // start at the top
        }
        var fit = panel ? panel.GetComponent<UIFitToScreen>() : null;
        if (fit) panelScale = fit.FitScale();
        DOTween.Kill(this);
        var seq = DOTween.Sequence().SetId(this).SetUpdate(true).SetLink(gameObject);
        if (dim) { dim.alpha = 0f; seq.Join(dim.DOFade(dimAlpha, 0.25f)); }
        if (panel) { panel.localScale = panelScale * 0.6f; seq.Join(panel.DOScale(panelScale, openTime).SetEase(Ease.OutBack, 1.8f)); }
        if (ghost)
        {
            ghost.anchoredPosition = ghostHome + new Vector2(0f, -60f);
            seq.Insert(0.15f, ghost.DOAnchorPos(ghostHome, 0.5f).SetEase(Ease.OutBack));
            seq.OnComplete(() => ghost.DOAnchorPosY(ghostHome.y + 14f, 1.2f).SetEase(Ease.InOutSine)
                                      .SetLoops(-1, LoopType.Yoyo).SetId(this).SetUpdate(true).SetLink(gameObject));
        }
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        DOTween.Kill(this);
        var seq = DOTween.Sequence().SetId(this).SetUpdate(true).SetLink(gameObject);
        if (panel) seq.Join(panel.DOScale(panelScale * 0.7f, 0.2f).SetEase(Ease.InBack));
        if (dim) seq.Join(dim.DOFade(0f, 0.2f));
        seq.OnComplete(() =>
        {
            if (panel) panel.localScale = panelScale;
            if (ghost) ghost.anchoredPosition = ghostHome;
            gameObject.SetActive(false);
        });
    }

    [ContextMenu("Refresh credits text")] void RefreshText() => Fill();

    void Update()
    {
        if (!IsOpen || !escapeCloses) return;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
#else
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
#endif
    }
}
