using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class TutorialPanel : MonoBehaviour
{
    public enum Icon { None, Candy, Ghost, Shakelight, Door, Footsteps, QuietFootsteps }

    [Serializable]
    public class Card
    {
        public Icon icon = Icon.Candy;
        [Range(1, 3)] public int iconCount = 1;
        [TextArea(2, 5)] public string text;
        public Card() { }
        public Card(Icon icon, int count, string text) { this.icon = icon; iconCount = count; this.text = text; }
    }

    [Serializable]
    public class Page
    {
        public Card[] cards;
        public Page() { }
        public Page(params Card[] cards) { this.cards = cards; }
    }

    [Serializable]
    public class CardView
    {
        public RectTransform root;
        public TMP_Text text;
        public Image[] icons;
    }

    const string Hi = "<color=#F2801C>";
    const string End = "</color>";

    [Header("Pages")]
    [SerializeField] List<Page> pages = new List<Page>
    {
        new Page(
            new Card(Icon.Candy, 3, $"Collect at least {Hi}85 candies{End} as a team."),
            new Card(Icon.Ghost, 1, $"Avoid the {Hi}ghosts{End} around the manor."),
            new Card(Icon.Footsteps, 1, $"Your {Hi}footsteps{End} make noise. The ghosts will hear!")),
        new Page(
            new Card(Icon.Candy, 3, $"After collecting all the candy, meet your friend at the {Hi}start platform{End}."),
            new Card(Icon.Shakelight, 1, $"When ghosts catch you, your friend saves you with a {Hi}shakelight (E){End}."),
            new Card(Icon.QuietFootsteps, 1, $"Hold {Hi}Left Ctrl{End} to sneak. You're slower, but your footsteps are silent.")),
        new Page(
            new Card(Icon.Ghost, 1, $"Save your friend from being haunted within {Hi}a minute{End}!"),
            new Card(Icon.Shakelight, 1, $"There are only {Hi}6 shakelights{End} in the manor, and they're not shared!"),
            new Card(Icon.Shakelight, 1, $"Using a shakelight {Hi}exorcises a ghost{End} for good.")),
    };

    [Header("Icon sprites")]
    [SerializeField] Sprite candySprite;
    [SerializeField] Sprite ghostSprite;
    [SerializeField] Sprite shakelightSprite;
    [SerializeField] Sprite doorSprite;
    [SerializeField] Sprite footstepsSprite;
    [SerializeField] Sprite quietFootstepsSprite;

    [Header("Candy variety")]
    [Tooltip("Different candies. Cards with more than one candy show a different one in each spot. Leave empty to use Candy Sprite.")]
    [SerializeField] Sprite[] candyVariants;
    [Tooltip("On: the candies are shuffled each time a page opens.")]
    [SerializeField] bool shuffleCandies = true;
    [Tooltip("Random tilt on each icon, in degrees. 0 = straight.")]
    [Range(0f, 25f)] [SerializeField] float iconTilt = 10f;

    [Header("Parts")]
    [SerializeField] CanvasGroup dim;
    [SerializeField] RectTransform panel;
    [SerializeField] CardView[] cardViews;
    [SerializeField] Button nextButton;
    [SerializeField] TMP_Text nextLabel;
    [SerializeField] Button backButton;
    [SerializeField] Button closeButton;
    [SerializeField] Image[] dots;

    [Header("Size")]
    [Tooltip("How much of the screen the tutorial covers. 0.8 = 80%. Lower = smaller.")]
    [Range(0.3f, 1f)] [SerializeField] float screenSize = 0.8f;

    [Header("Text")]
    [SerializeField] string nextText = "Next";
    [SerializeField] string lastText = "Start";

    [Header("Dots")]
    [SerializeField] Color dotOn = new Color32(0xF2, 0x80, 0x1C, 0xFF);
    [SerializeField] Color dotOff = new Color32(0x88, 0x58, 0x98, 0xFF);

    [Header("When to show")]
    [SerializeField] bool showOnStart = true;
    [Tooltip("On: only shows automatically the first time the game is played on this computer.")]
    [SerializeField] bool onlyFirstTime;
    [Tooltip("Hidden while the tutorial is open (e.g. the Host / Join buttons).")]
    [SerializeField] GameObject[] hideWhileOpen;

    [Header("Sounds")]
    [SerializeField] AudioClip pageSfx;

    [Header("Events")]
    public UnityEvent onFinished;

    const string SeenKey = "tutorial.seen";

    int page;
    Vector3 panelScale = Vector3.one, baseScale = Vector3.one;
    readonly Dictionary<GameObject, bool> hidden = new Dictionary<GameObject, bool>();

    public bool IsOpen { get; private set; }
    public static bool Seen => PlayerPrefs.GetInt(SeenKey, 0) == 1;

    void Awake()
    {
        if (panel) baseScale = panelScale = panel.localScale;
        if (nextButton) nextButton.onClick.AddListener(Next);
        if (backButton) backButton.onClick.AddListener(Back);
        if (closeButton) closeButton.onClick.AddListener(Finish);
        SetVisible(false);
    }

    void Start()
    {
        if (showOnStart && !(onlyFirstTime && Seen)) Open();
    }

    T Own<T>(T t) where T : Tween => t.SetId(this).SetUpdate(true).SetLink(gameObject);

    public void Open()
    {
        if (pages.Count == 0) return;
        IsOpen = true;
        DOTween.Kill(this);
        SetVisible(true);
        hidden.Clear();
        if (hideWhileOpen != null)
            foreach (var go in hideWhileOpen)
                if (go && !hidden.ContainsKey(go)) { hidden[go] = go.activeSelf; go.SetActive(false); }

        FitToScreen();
        if (dim) { dim.alpha = 0f; Own(dim.DOFade(1f, 0.25f)); }
        if (panel)
        {
            panel.localScale = panelScale * 0.6f;
            Own(panel.DOScale(panelScale, 0.35f).SetEase(Ease.OutBack, 1.8f));
        }
        ShowPage(0, false);
    }

    void FitToScreen()
    {
        if (!panel || !(panel.parent is RectTransform area)) return;
        var room = area.rect.size * screenSize;
        var size = panel.rect.size;
        if (size.x <= 0f || size.y <= 0f || room.x <= 0f || room.y <= 0f) return;
        float fit = Mathf.Min(room.x / size.x, room.y / size.y);
        panelScale = baseScale * fit;
        panel.localScale = panelScale;
    }

    void OnRectTransformDimensionsChange()
    {
        if (IsOpen && panel && !DOTween.IsTweening(panel)) FitToScreen();
    }

    public void Next()
    {
        if (page >= pages.Count - 1) { Finish(); return; }
        ShowPage(page + 1, true);
    }

    public void Back()
    {
        if (page > 0) ShowPage(page - 1, true);
    }

    public void Finish()
    {
        if (!IsOpen) return;
        IsOpen = false;
        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
        DOTween.Kill(this);

        var seq = Own(DOTween.Sequence());
        if (panel) seq.Join(panel.DOScale(panelScale * 0.7f, 0.2f).SetEase(Ease.InBack));
        if (dim) seq.Join(dim.DOFade(0f, 0.2f));
        seq.OnComplete(() =>
        {
            SetVisible(false);
            foreach (var kv in hidden) if (kv.Key) kv.Key.SetActive(kv.Value);
            hidden.Clear();
            if (panel) panel.localScale = panelScale;
            onFinished.Invoke();
        });
    }

    public void ResetSeen() => PlayerPrefs.DeleteKey(SeenKey);

    void ShowPage(int index, bool sound)
    {
        page = Mathf.Clamp(index, 0, pages.Count - 1);
        var p = pages[page];
        if (sound) AudioManager.PlaySfx(pageSfx);

        for (int i = 0; i < cardViews.Length; i++)
        {
            var view = cardViews[i];
            if (view == null || !view.root) continue;
            var card = p.cards != null && i < p.cards.Length ? p.cards[i] : null;
            view.root.gameObject.SetActive(card != null);
            if (card == null) continue;

            if (view.text) view.text.text = card.text;
            var candies = card.icon == Icon.Candy ? CandyOrder() : null;
            for (int k = 0; k < view.icons.Length; k++)
            {
                var img = view.icons[k];
                if (!img) continue;
                var sprite = candies != null && candies.Count > 0 ? candies[k % candies.Count] : SpriteFor(card.icon);
                bool on = sprite && k < card.iconCount;
                img.gameObject.SetActive(on);
                if (!on) continue;
                img.sprite = sprite;
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-iconTilt, iconTilt));
            }

            DOTween.Kill(view.root);
            view.root.localScale = Vector3.zero;
            Own(view.root.DOScale(1f, 0.32f).SetEase(Ease.OutBack, 2f).SetDelay(0.05f + i * 0.07f)).SetTarget(view.root);
        }

        if (nextLabel) nextLabel.text = page == pages.Count - 1 ? lastText : nextText;
        if (backButton) backButton.gameObject.SetActive(page > 0);
        if (dots != null)
            for (int i = 0; i < dots.Length; i++)
            {
                if (!dots[i]) continue;
                dots[i].gameObject.SetActive(i < pages.Count);
                dots[i].color = i == page ? dotOn : dotOff;
                dots[i].rectTransform.localScale = Vector3.one * (i == page ? 1.25f : 1f);
            }
    }

    List<Sprite> CandyOrder()
    {
        var list = new List<Sprite>();
        if (candyVariants != null) foreach (var s in candyVariants) if (s) list.Add(s);
        if (list.Count == 0) return null;
        if (shuffleCandies)
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        return list;
    }

    Sprite SpriteFor(Icon icon)
    {
        switch (icon)
        {
            case Icon.Candy: return candySprite;
            case Icon.Ghost: return ghostSprite;
            case Icon.Shakelight: return shakelightSprite;
            case Icon.Door: return doorSprite;
            case Icon.Footsteps: return footstepsSprite;
            case Icon.QuietFootsteps: return quietFootstepsSprite;
        }
        return null;
    }

    void SetVisible(bool on)
    {
        if (dim) { dim.gameObject.SetActive(on); dim.blocksRaycasts = on; }
        if (panel) panel.gameObject.SetActive(on);
    }

    [ContextMenu("Open tutorial")] void TestOpen() => Open();
    [ContextMenu("Forget that the tutorial was seen")] void TestReset() => ResetSeen();
}
