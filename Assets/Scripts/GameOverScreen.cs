using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Shows itself with an animation whenever its GameObject is turned on,
// so GameStateManager.gameOverUI / winUI .SetActive(true) works without any extra code.
// Used for both the lose screen (Game Over) and the win screen (Is Win ticked: candy rain).
public class GameOverScreen : MonoBehaviour
{
    public static bool IsShowing { get; private set; }

    [Tooltip("Ticked on the Win screen: candy rain, and ShowWin() finds this one.")]
    [SerializeField] bool isWin;

    [Header("Parts")]
    [SerializeField] CanvasGroup dim;
    [SerializeField] RectTransform panel;
    [SerializeField] RectTransform ghost;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text subtitleText;
    [SerializeField] TMP_Text candyText;
    [SerializeField] TMP_Text timeText;
    [Tooltip("Shows 'Waiting for other players...'. Drag this into GameStateManager's Vote Text.")]
    [SerializeField] TMP_Text statusText;
    [SerializeField] Button retryButton;
    [SerializeField] Button menuButton;
    [Tooltip("Optional: copies this text into Status every frame (e.g. the Game Over status that GameStateManager writes votes to).")]
    [SerializeField] TMP_Text copyStatusFrom;

    [Header("Win: candy rain")]
    [SerializeField] Sprite[] confetti;
    [SerializeField] int confettiCount = 36;

    [Header("Words")]
    [Tooltip("One is picked at random each time.")]
    [SerializeField] string[] subtitles =
    {
        "The ghosts got you...",
        "Prom is cancelled. Forever.",
        "Nobody escapes the manor... yet.",
    };
    [Tooltip("{count} and {goal} are filled in from the Candy Counter.")]
    [SerializeField] string candyFormat = "{count} / {goal}";

    [Header("Sound (this screen only)")]
    [Tooltip("Plays once when this screen appears. Each screen (Game Over / Win) has its own.")]
    [FormerlySerializedAs("gameOverSfx")] [SerializeField] AudioClip sfx;
    [Tooltip("Plays instead of the level music while this screen is up. Leave empty for silence.")]
    [FormerlySerializedAs("gameOverMusic")] [SerializeField] AudioClip music;
    [SerializeField] bool stopMusic = true;

    [Header("Buttons")]
    [Tooltip("Single player / testing: Try Again reloads this scene. Turn off when networking handles retry (e.g. GameStateManager.RequestRetry in On Retry).")]
    [SerializeField] bool reloadSceneOnRetry = true;
    public UnityEvent onRetry;
    [SerializeField] string mainMenuScene = "StartMenu";
    [Tooltip("Runs before going to the main menu (e.g. NetworkManager.Shutdown).")]
    public UnityEvent onMainMenu;
    [SerializeField] bool unlockCursor = true;

    readonly List<GameObject> rain = new List<GameObject>();
    public bool IsWin => isWin;
    Vector3 panelScale = Vector3.one, ghostScale = Vector3.one;
    Vector2 ghostHome;
    float dimAlpha = 1f;
    bool ready, leaving;

    void Init()
    {
        if (ready) return;
        ready = true;
        if (panel) panelScale = panel.localScale;
        if (ghost) { ghostHome = ghost.anchoredPosition; ghostScale = ghost.localScale; }
        if (dim) dimAlpha = dim.alpha > 0f ? dim.alpha : 1f;
        if (retryButton) retryButton.onClick.AddListener(Retry);
        if (menuButton) menuButton.onClick.AddListener(MainMenu);
    }

    public static GameOverScreen Find(bool win = false)
    {
#if UNITY_2023_1_OR_NEWER
        var all = FindObjectsByType<GameOverScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        var all = FindObjectsOfType<GameOverScreen>(true);
#endif
        foreach (var s in all) if (s.isWin == win) return s;
        return null;
    }

    /// <summary>Shows the lose screen (same as turning its GameObject on).</summary>
    public static void ShowNow(bool win = false)
    {
        var s = Find(win);
        if (!s) { Debug.LogWarning(win ? "No Win screen in this scene." : "No Game Over screen in this scene."); return; }
        if (s.gameObject.activeInHierarchy) s.Play(); else s.gameObject.SetActive(true);
    }

    public static void ShowWin() => ShowNow(true);

    public static void HideAll()
    {
        foreach (var w in new[] { false, true }) { var s = Find(w); if (s) s.Hide(); }
    }

    void LateUpdate()
    {
        if (copyStatusFrom && statusText && statusText.text != copyStatusFrom.text) statusText.text = copyStatusFrom.text;
    }

    public void Hide() => gameObject.SetActive(false);

    void OnEnable()
    {
        Init();
        Play();
    }

    void OnDisable()
    {
        IsShowing = false;
        DOTween.Kill(this);
        foreach (var go in rain) if (go) Destroy(go);
        rain.Clear();
    }

    void Play()
    {
        IsShowing = true;
        leaving = false;
        transform.SetAsLastSibling();

        HauntFeed.Instance?.ClearAll();
        AnnouncementBanner.Instance?.HideNow();
        InteractPrompt.Instance?.Hide();
        if (PauseMenu.Instance && PauseMenu.Instance.IsPaused) PauseMenu.Instance.Resume();
        if (unlockCursor) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

        var am = AudioManager.Instance;
        if (am)
        {
            if (music) am.BGAudio(music);
            else if (stopMusic) am.StopBGAudio();
        }
        AudioManager.PlaySfx(sfx);

        if (subtitleText && subtitles != null && subtitles.Length > 0)
            subtitleText.text = subtitles[Random.Range(0, subtitles.Length)];
        if (statusText) statusText.text = "";
        if (retryButton) retryButton.interactable = true;
        if (menuButton) menuButton.interactable = true;

        var counter = CandyCounter.Instance;
        int count = counter ? counter.Count : 0, goal = counter ? counter.Goal : 0;
        float seconds = Time.timeSinceLevelLoad;
        if (timeText) timeText.text = $"{(int)(seconds / 60f)}:{(int)(seconds % 60f):00}";
        SetCandy(0, goal);

        DOTween.Kill(this);
        var seq = DOTween.Sequence().SetId(this).SetUpdate(true).SetLink(gameObject);
        if (dim) { dim.alpha = 0f; seq.Insert(0f, dim.DOFade(dimAlpha, 0.5f)); }
        if (panel) { panel.localScale = panelScale * 0.6f; seq.Insert(0.1f, panel.DOScale(panelScale, 0.45f).SetEase(Ease.OutBack, 1.8f)); }
        if (ghost)
        {
            ghost.anchoredPosition = ghostHome + new Vector2(0f, 420f);
            ghost.localScale = ghostScale * 0.4f;
            ghost.localRotation = Quaternion.identity;
            seq.Insert(0.15f, ghost.DOAnchorPos(ghostHome, 0.6f).SetEase(Ease.OutBack, 1.4f));
            seq.Insert(0.15f, ghost.DOScale(ghostScale, 0.6f).SetEase(Ease.OutBack, 2f));
        }
        if (titleText)
        {
            var t = titleText.rectTransform;
            t.localScale = Vector3.zero;
            seq.Insert(0.4f, t.DOScale(1f, 0.4f).SetEase(Ease.OutBack, 3f));
            seq.Insert(0.75f, t.DOShakeRotation(0.5f, new Vector3(0, 0, 8f), 14, 90, true));
        }
        if (subtitleText)
        {
            subtitleText.alpha = 0f;
            seq.Insert(0.7f, DOTween.To(() => subtitleText.alpha, a => subtitleText.alpha = a, 1f, 0.4f));
        }
        int shown = 0;
        seq.Insert(0.85f, DOTween.To(() => shown, v => { shown = v; SetCandy(v, goal); }, count, Mathf.Clamp(count * 0.03f, 0.3f, 1f)));

        float at = 1.1f;
        foreach (var b in new[] { retryButton, menuButton })
        {
            if (!b) continue;
            var rt = (RectTransform)b.transform;
            rt.localScale = Vector3.zero;
            seq.Insert(at, rt.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2.5f));
            at += 0.12f;
        }
        if (isWin) seq.InsertCallback(0.35f, CandyRain);
        seq.OnComplete(() =>
        {
            if (!ghost) return;
            ghost.DOAnchorPosY(ghostHome.y + 16f, 1.3f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)
                 .SetId(this).SetUpdate(true).SetLink(gameObject);
            ghost.DOLocalRotate(new Vector3(0, 0, 4f), 1.7f).From(new Vector3(0, 0, -4f)).SetEase(Ease.InOutSine)
                 .SetLoops(-1, LoopType.Yoyo).SetId(this).SetUpdate(true).SetLink(gameObject);
        });
    }

    void CandyRain()
    {
        if (confetti == null || confetti.Length == 0 || confettiCount <= 0) return;
        var size = ((RectTransform)transform).rect.size;
        int behindPanel = dim ? dim.transform.GetSiblingIndex() + 1 : 0;
        for (int i = 0; i < confettiCount; i++)
        {
            var sprite = confetti[Random.Range(0, confetti.Length)];
            if (!sprite) continue;
            var go = new GameObject("Candy", typeof(RectTransform), typeof(Image));
            rain.Add(go);
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.SetSiblingIndex(behindPanel);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false;
            float s = Random.Range(45f, 85f);
            rt.sizeDelta = new Vector2(s, s);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            float x = Random.Range(-size.x * 0.5f, size.x * 0.5f);
            rt.anchoredPosition = new Vector2(x, size.y * 0.5f + s + Random.Range(0f, size.y * 0.8f));
            rt.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            float dur = Random.Range(2.4f, 4f);
            var fall = DOTween.Sequence().SetId(this).SetUpdate(true).SetLink(go);
            fall.Join(rt.DOAnchorPosY(-size.y * 0.5f - s, dur).SetEase(Ease.InQuad));
            fall.Join(rt.DOAnchorPosX(x + Random.Range(-90f, 90f), dur).SetEase(Ease.InOutSine));
            fall.Join(rt.DOLocalRotate(new Vector3(0, 0, Random.Range(-400f, 400f)), dur, RotateMode.FastBeyond360).SetRelative());
            fall.OnComplete(() => { rain.Remove(go); Destroy(go); });
        }
    }

    void SetCandy(int count, int goal)
    {
        if (candyText) candyText.text = candyFormat.Replace("{count}", count.ToString()).Replace("{goal}", goal.ToString());
    }

    /// <summary>For the vote text, e.g. "Waiting for other players... 1/2".</summary>
    public void SetStatus(string text) { if (statusText) statusText.text = text; }

    public void Retry()
    {
        if (leaving) return;
        if (retryButton) retryButton.interactable = false;
        onRetry?.Invoke();
        if (!reloadSceneOnRetry) return;
        leaving = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void MainMenu()
    {
        if (leaving) return;
        leaving = true;
        onMainMenu?.Invoke();
        Time.timeScale = 1f;
        if (!string.IsNullOrEmpty(mainMenuScene)) SceneManager.LoadScene(mainMenuScene);
    }
}
