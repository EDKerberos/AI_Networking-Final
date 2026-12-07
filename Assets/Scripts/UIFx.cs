using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public static class UIFx
{
    public static void Burst(RectTransform from, Transform parent, Sprite sprite, int count, float size, float distance, float time = 0.6f)
    {
        if (sprite == null || from == null) return;
        for (int i = 0; i < count; i++)
        {
            var (rt, img) = Spawn(sprite, from, parent, size * Random.Range(0.6f, 1.1f));
            float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
            var target = rt.anchoredPosition + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * distance * Random.Range(0.7f, 1.2f);

            DOTween.Sequence()
                .Join(rt.DOAnchorPos(target, time).SetEase(Ease.OutQuad))
                .Join(rt.DORotate(new Vector3(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 240f), time, RotateMode.FastBeyond360))
                .Join(rt.DOScale(0.4f, time).SetEase(Ease.InQuad))
                .Join(img.DOFade(0f, time).SetEase(Ease.InQuad))
                .SetUpdate(true).SetLink(rt.gameObject)
                .OnComplete(() => Object.Destroy(rt.gameObject));
        }
    }

    public static void Poof(RectTransform at, Transform parent, Sprite sprite, float size, Color tint, float time = 0.45f)
    {
        if (sprite == null || at == null) return;
        var (main, mainImg) = Spawn(sprite, at, parent, size);
        mainImg.color = tint;
        main.localScale = Vector3.one * 0.6f;
        DOTween.Sequence()
            .Join(main.DOScale(1.6f, time).SetEase(Ease.OutCubic))
            .Join(mainImg.DOFade(0f, time).SetEase(Ease.InQuad))
            .SetUpdate(true).SetLink(main.gameObject)
            .OnComplete(() => Object.Destroy(main.gameObject));

        for (int i = 0; i < 4; i++)
        {
            var (rt, img) = Spawn(sprite, at, parent, size * 0.4f);
            img.color = tint;
            float a = i * Mathf.PI * 0.5f + 0.6f;
            var target = rt.anchoredPosition + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * 0.9f;
            DOTween.Sequence()
                .Join(rt.DOAnchorPos(target, time * 1.1f).SetEase(Ease.OutQuad))
                .Join(rt.DORotate(new Vector3(0f, 0f, Random.Range(-90f, 90f)), time * 1.1f))
                .Join(img.DOFade(0f, time * 1.1f).SetEase(Ease.InQuad))
                .SetUpdate(true).SetLink(rt.gameObject)
                .OnComplete(() => Object.Destroy(rt.gameObject));
        }
    }

    static (RectTransform, Image) Spawn(Sprite sprite, RectTransform at, Transform parent, float size)
    {
        var go = new GameObject("fx", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.SetAsLastSibling();
        rt.position = at.position;
        rt.sizeDelta = new Vector2(size, size);
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.raycastTarget = false; img.preserveAspect = true;
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        return (rt, img);
    }
}
