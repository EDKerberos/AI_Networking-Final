using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CandyPopup : MonoBehaviour
{
    public static CandyPopup Instance { get; private set; }

    [Header("Counting")]
    [Tooltip("On: the candy is added to the Candy Counter when it lands there. Off: only the effect plays (use this if another script adds the candy).")]
    [SerializeField] bool addToCounter = true;

    [Header("Flying candy")]
    [SerializeField] bool flyToCounter = true;
    [SerializeField] Sprite candySprite;
    [SerializeField] float candySize = 70f;
    [SerializeField] float flyTime = 0.6f;
    [Tooltip("How high the candy arcs before flying to the counter, in UI pixels.")]
    [SerializeField] float arcHeight = 160f;
    [SerializeField] float stagger = 0.07f;
    [Tooltip("Most candies that fly at once. Bigger amounts still add up correctly.")]
    [SerializeField] int maxFlying = 6;

    [Header("+1 text")]
    [SerializeField] bool showText = true;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] Material fontMaterial;
    [SerializeField] float fontSize = 56f;
    [SerializeField] Color textColor = new Color32(0xFF, 0xC0, 0x4D, 0xFF);
    [SerializeField] string textFormat = "+{0}";
    [SerializeField] float textRise = 90f;
    [SerializeField] float textTime = 0.8f;

    [Header("Camera")]
    [Tooltip("Leave empty to use the Main Camera.")]
    [SerializeField] Camera worldCamera;

    RectTransform area;
    Canvas canvas;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        area = (RectTransform)transform;
        var c = GetComponentInParent<Canvas>();
        canvas = c ? c.rootCanvas : null;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public static void Collect(Vector3 worldPosition, int amount = 1)
    {
        if (Instance) Instance.FromWorld(worldPosition, amount);
        else if (CandyCounter.Instance) CandyCounter.Instance.Add(amount);
    }

    public void FromWorld(Vector3 worldPosition, int amount = 1)
    {
        var cam = worldCamera ? worldCamera : Camera.main;
        if (!cam) { FromScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), amount); return; }
        var sp = cam.WorldToScreenPoint(worldPosition);
        if (sp.z < 0f) { FromScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.3f), amount); return; }
        FromScreen(sp, amount);
    }

    public void FromScreen(Vector2 screenPosition, int amount = 1)
    {
        if (amount <= 0) return;
        var uiCam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPosition, uiCam, out var start);

        if (showText) SpawnText(start, amount);

        var counter = CandyCounter.Instance;
        if (!flyToCounter || !candySprite || !counter)
        {
            if (addToCounter && counter) counter.Add(amount);
            return;
        }

        int icons = Mathf.Clamp(amount, 1, Mathf.Max(1, maxFlying));
        int each = amount / icons;
        int extra = amount - each * icons;
        for (int i = 0; i < icons; i++)
        {
            int value = each + (i == icons - 1 ? extra : 0);
            Fly(start, counter, value, i * stagger);
        }
    }

    void Fly(Vector2 start, CandyCounter counter, int value, float delay)
    {
        var (rt, img) = NewImage();
        rt.localPosition = start + Random.insideUnitCircle * candySize * 0.3f;
        rt.localScale = Vector3.zero;
        rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f));

        Vector3 from = rt.localPosition;
        float side = Random.Range(-1f, 1f) * arcHeight * 0.6f;
        Vector3 control = from + new Vector3(side, arcHeight, 0f);

        var seq = DOTween.Sequence().SetLink(rt.gameObject).SetDelay(delay);
        seq.Append(rt.DOScale(1.2f, 0.14f).SetEase(Ease.OutQuad));
        seq.Append(rt.DOScale(1f, 0.08f));
        seq.Append(DOVirtual.Float(0f, 1f, flyTime, t =>
        {
            Vector3 end = area.InverseTransformPoint(counter ? counter.IconTarget.position : rt.position);
            float u = 1f - t;
            rt.localPosition = u * u * from + 2f * u * t * control + t * t * end;
        }).SetEase(Ease.InQuad));
        seq.Join(rt.DORotate(new Vector3(0f, 0f, Random.value < 0.5f ? 360f : -360f), flyTime, RotateMode.FastBeyond360).SetEase(Ease.InQuad));
        seq.Join(rt.DOScale(0.7f, flyTime).SetEase(Ease.InQuad));
        seq.OnComplete(() => { if (addToCounter && counter) counter.Add(value); });
        seq.OnKill(() => { if (rt) Destroy(rt.gameObject); });
    }

    void SpawnText(Vector2 start, int amount)
    {
        var go = new GameObject("+candy", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(area, false);
        rt.SetAsLastSibling();
        rt.sizeDelta = new Vector2(300f, fontSize * 1.4f);
        rt.localPosition = start + new Vector2(0f, candySize * 0.6f);
        go.AddComponent<LayoutElement>().ignoreLayout = true;

        var t = go.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        if (fontMaterial) t.fontSharedMaterial = fontMaterial;
        t.text = string.Format(textFormat, amount);
        t.fontSize = fontSize;
        t.color = textColor;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;

        rt.localScale = Vector3.zero;
        var seq = DOTween.Sequence().SetLink(go);
        seq.Append(rt.DOScale(1f, 0.25f).SetEase(Ease.OutBack, 2.5f));
        seq.Join(rt.DOLocalMoveY(rt.localPosition.y + textRise, textTime).SetEase(Ease.OutQuad));
        seq.Insert(textTime * 0.5f, DOTween.To(() => t.alpha, a => t.alpha = a, 0f, textTime * 0.5f).SetEase(Ease.InQuad));
        seq.OnKill(() => { if (go) Destroy(go); });
    }

    (RectTransform, Image) NewImage()
    {
        var go = new GameObject("flying candy", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(area, false);
        rt.SetAsLastSibling();
        rt.sizeDelta = new Vector2(candySize, candySize);
        var img = go.GetComponent<Image>();
        img.sprite = candySprite; img.preserveAspect = true; img.raycastTarget = false;
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        return (rt, img);
    }

    [ContextMenu("Test: +1 from screen center")] void TestOne() => FromScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 1);
    [ContextMenu("Test: +5 from screen center")] void TestFive() => FromScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 5);
}
