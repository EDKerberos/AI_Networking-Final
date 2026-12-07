using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

public class GameOverScreen : MonoBehaviour
{
    public static bool IsShowing { get; private set; }

    [SerializeField] bool isWin;

    [Header("Parts")]
    [SerializeField] CanvasGroup dim;
    [SerializeField] RectTransform panel;
    [SerializeField] RectTransform ghost;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text subtitleText;
    [SerializeField] TMP_Text candyText;
    [SerializeField] TMP_Text timeText;
    [SerializeField] TMP_Text statusText;
    [SerializeField] Button menuButton;
    [SerializeField] TMP_Text copyStatusFrom;

    [Header("Win: candy rain")]
    [SerializeField] Sprite[] confetti;
    [SerializeField] int confettiCount = 36;

    [Header("Words")]
    [SerializeField]
    string[] subtitles =
    {
        "The ghosts got you...",
        "Prom is cancelled. Forever.",
        "Nobody escapes the manor... yet.",
    };
    [SerializeField] string candyFormat = "{count} / {goal}";

    [Header("Sound")]
    [FormerlySerializedAs("gameOverSfx")][SerializeField] AudioClip sfx;
    [FormerlySerializedAs("gameOverMusic")][SerializeField] AudioClip music;
    [SerializeField] bool stopMusic = true;

    [Header("Play Again")]
    [SerializeField] bool playAgain = true;
    [FormerlySerializedAs("retryButton")][SerializeField] Button playAgainButton;
    [SerializeField] GameObject confirmPopup;
    [SerializeField] TMP_Text confirmText;
    [SerializeField] Button yesButton;
    [SerializeField] Button noButton;
    [SerializeField] bool testWithoutNetworking = true;
    [SerializeField] bool testFriendSaysYes = true;
    [SerializeField] string playAgainLabel = "Play Again";
    [SerializeField] string cancelLabel = "Cancel";
    [SerializeField] string askingText = "Waiting for your friend to say yes...";
    [SerializeField] string friendAskedText = "Your friend wants to play again!";
    [SerializeField] string friendSaidNoText = "Your friend said no.";
    [SerializeField] string friendCancelledText = "Your friend changed their mind.";
    [SerializeField] string startingText = "Here we go again!";
    [SerializeField] AudioClip friendAskedSfx;
    public UnityEvent onPlayAgainAsk;
    public UnityEvent onPlayAgainCancel;
    public UnityEvent<bool> onPlayAgainAnswer;
    public UnityEvent onPlayAgainStart;

    [Header("Main Menu")]
    [SerializeField] string mainMenuScene = "StartMenu";
    public UnityEvent onMainMenu;
    [SerializeField] bool unlockCursor = true;

    public enum PlayAgainState { None, Asking, FriendAsked, Starting }

    readonly List<GameObject> rain = new List<GameObject>();
    public bool IsWin => isWin;
    public PlayAgainState PlayAgainStatus { get; private set; }
    public static GameOverScreen Current { get; private set; }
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
        if (playAgain && (!playAgainButton || !confirmPopup)) BuildPlayAgain();
        if (playAgainButton) { playAgainButton.gameObject.SetActive(playAgain); playAgainButton.onClick.AddListener(PressPlayAgain); }
        if (yesButton) yesButton.onClick.AddListener(() => AnswerFriend(true));
        if (noButton) noButton.onClick.AddListener(() => AnswerFriend(false));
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
        if (Current == this) Current = null;
        CancelInvoke();
        DOTween.Kill(this);
        foreach (var go in rain) if (go) Destroy(go);
        rain.Clear();
    }

    void Play()
    {
        IsShowing = true;
        Current = this;
        leaving = false;
        CancelInvoke();
        SetPlayAgainState(PlayAgainState.None, "");
        if (confirmPopup) confirmPopup.SetActive(false);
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
        if (menuButton) menuButton.interactable = true;

        var counter = CandyCounter.Instance;
        int count = counter ? counter.Count : 0, goal = counter ? counter.Goal : 0;
        float seconds = Time.timeSinceLevelLoad;
        if (timeText) timeText.text = $"{(int)(seconds / 60f)}:{(int)(seconds % 60f):00}";
        SetCandy(0, goal);

        DOTween.Kill(this);
        var fit = panel ? panel.GetComponent<UIFitToScreen>() : null;
        if (fit) panelScale = fit.FitScale();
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
        foreach (var b in new[] { playAgainButton, menuButton })
        {
            if (!b || !b.gameObject.activeSelf) continue;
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

    public void SetStatus(string text) { if (statusText) statusText.text = text; }

    public void PressPlayAgain()
    {
        if (leaving) return;
        switch (PlayAgainStatus)
        {
            case PlayAgainState.None:
                SetPlayAgainState(PlayAgainState.Asking, askingText);
                onPlayAgainAsk?.Invoke();
                if (testWithoutNetworking) Invoke(nameof(TestFriendAnswers), 2f);
                break;
            case PlayAgainState.Asking:
                CancelInvoke(nameof(TestFriendAnswers));
                SetPlayAgainState(PlayAgainState.None, "");
                onPlayAgainCancel?.Invoke();
                break;
            case PlayAgainState.FriendAsked:
                AnswerFriend(true);
                break;
        }
    }

    public void FriendAskedPlayAgain()
    {
        if (leaving || PlayAgainStatus == PlayAgainState.Starting || PlayAgainStatus == PlayAgainState.FriendAsked) return;
        if (PlayAgainStatus == PlayAgainState.Asking) { StartPlayAgain(); return; }
        SetPlayAgainState(PlayAgainState.FriendAsked, "");
        AudioManager.PlaySfx(friendAskedSfx);
        ShowConfirm(true);
    }

    public void FriendAnsweredPlayAgain(bool yes)
    {
        if (leaving || PlayAgainStatus != PlayAgainState.Asking) return;
        if (yes) StartPlayAgain();
        else SetPlayAgainState(PlayAgainState.None, friendSaidNoText);
    }

    public void FriendCancelledPlayAgain()
    {
        if (PlayAgainStatus != PlayAgainState.FriendAsked) return;
        ShowConfirm(false);
        SetPlayAgainState(PlayAgainState.None, friendCancelledText);
    }

    public void AnswerFriend(bool yes)
    {
        if (leaving || PlayAgainStatus != PlayAgainState.FriendAsked) return;
        ShowConfirm(false);
        onPlayAgainAnswer?.Invoke(yes);
        if (yes) StartPlayAgain();
        else SetPlayAgainState(PlayAgainState.None, "");
    }

    void StartPlayAgain()
    {
        CancelInvoke(nameof(TestFriendAnswers));
        ShowConfirm(false);
        SetPlayAgainState(PlayAgainState.Starting, startingText);
        if (menuButton) menuButton.interactable = false;
        Time.timeScale = 1f;
        onPlayAgainStart?.Invoke();
        if (testWithoutNetworking) Invoke(nameof(ReloadLevel), 0.8f);
    }

    void TestFriendAnswers() => FriendAnsweredPlayAgain(testFriendSaysYes);

    void ReloadLevel()
    {
        leaving = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void SetPlayAgainState(PlayAgainState state, string status)
    {
        PlayAgainStatus = state;
        SetStatus(status);
        if (!playAgainButton) return;
        playAgainButton.interactable = state != PlayAgainState.Starting;
        var label = playAgainButton.GetComponentInChildren<TMP_Text>(true);
        if (label) label.text = state == PlayAgainState.Asking ? cancelLabel : playAgainLabel;
        if (statusText && state != PlayAgainState.None)
        {
            var t = statusText.rectTransform;
            DOTween.Kill(t);
            t.localScale = Vector3.one;
            t.DOPunchScale(Vector3.one * 0.12f, 0.3f, 6).SetUpdate(true).SetLink(statusText.gameObject);
        }
    }

    void ShowConfirm(bool show)
    {
        if (!confirmPopup) return;
        if (!show) { confirmPopup.SetActive(false); return; }
        if (confirmText) confirmText.text = friendAskedText;
        confirmPopup.SetActive(true);
        confirmPopup.transform.SetAsLastSibling();
        var box = confirmPopup.transform.childCount > 0 ? confirmPopup.transform.GetChild(0) : confirmPopup.transform;
        DOTween.Kill(box);
        box.localScale = Vector3.one * 0.6f;
        box.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true).SetLink(confirmPopup);
    }

    [ContextMenu("Build Play Again")]
    void BuildPlayAgain()
    {
        if (!menuButton) { Debug.LogWarning("Build Play Again needs the Main Menu button.", this); return; }
        var menuRt = (RectTransform)menuButton.transform;

        if (!playAgainButton)
        {
            var b = Instantiate(menuButton.gameObject, menuRt.parent);
            b.name = "PlayAgainButton";
            b.transform.SetSiblingIndex(menuRt.GetSiblingIndex());
            var rt = (RectTransform)b.transform;
            rt.localScale = Vector3.one;
            float half = menuRt.sizeDelta.x * 0.5f + 20f;
            rt.anchoredPosition = menuRt.anchoredPosition + new Vector2(-half, 0f);
            menuRt.anchoredPosition += new Vector2(half, 0f);
            playAgainButton = b.GetComponent<Button>();
            playAgainButton.onClick = new Button.ButtonClickedEvent();
            var label = b.GetComponentInChildren<TMP_Text>(true);
            if (label) label.text = playAgainLabel;
            Created(b);
        }

        if (!confirmPopup)
        {
            var layer = new GameObject("PlayAgainConfirm", typeof(RectTransform), typeof(Image));
            var lrt = (RectTransform)layer.transform;
            lrt.SetParent(transform, false);
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            layer.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            var box = new GameObject("Box", typeof(RectTransform), typeof(Image));
            var brt = (RectTransform)box.transform;
            brt.SetParent(lrt, false);
            brt.sizeDelta = new Vector2(640f, 320f);
            var boxImg = box.GetComponent<Image>();
            var panelImg = panel ? panel.GetComponent<Image>() : null;
            if (panelImg)
            {
                boxImg.sprite = panelImg.sprite; boxImg.type = panelImg.type; boxImg.color = panelImg.color;
                boxImg.pixelsPerUnitMultiplier = panelImg.pixelsPerUnitMultiplier;
            }
            else boxImg.color = new Color(0.12f, 0.08f, 0.18f, 0.97f);

            if (subtitleText)
            {
                var t = Instantiate(subtitleText.gameObject, brt);
                t.name = "Question";
                var trt = (RectTransform)t.transform;
                trt.localScale = Vector3.one; trt.localRotation = Quaternion.identity;
                trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.sizeDelta = new Vector2(560f, 140f);
                trt.anchoredPosition = new Vector2(0f, 60f);
                confirmText = t.GetComponent<TMP_Text>();
                confirmText.text = friendAskedText;
                confirmText.alignment = TextAlignmentOptions.Center;
                confirmText.alpha = 1f;
            }

            yesButton = MakeSmallButton(brt, "YesButton", "Yes!", -130f);
            noButton = MakeSmallButton(brt, "NoButton", "No", 130f);
            layer.SetActive(false);
            confirmPopup = layer;
            Created(layer);
        }
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif
    }

    Button MakeSmallButton(RectTransform parent, string name, string text, float x)
    {
        var b = Instantiate(menuButton.gameObject, parent);
        b.name = name;
        var rt = (RectTransform)b.transform;
        rt.localScale = Vector3.one;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(230f, 88f);
        rt.anchoredPosition = new Vector2(x, -80f);
        var btn = b.GetComponent<Button>();
        btn.onClick = new Button.ButtonClickedEvent();
        btn.interactable = true;
        var label = b.GetComponentInChildren<TMP_Text>(true);
        if (label) label.text = text;
        return btn;
    }

    static void Created(GameObject go)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Build Play Again");
#endif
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