using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// "Your friend left" popup for a 2-player game. Networking calls FriendLeftPopup.ShowNow() when the other
// player disconnects; the only way out is Main Menu (a 1-player session can't be won).
public class FriendLeftPopup : MonoBehaviour
{
    public static bool IsShowing { get; private set; }

    [Header("Parts")]
    [SerializeField] CanvasGroup dim;
    [SerializeField] RectTransform panel;
    [SerializeField] RectTransform icon;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text messageText;
    [SerializeField] Button menuButton;

    [Header("Words")]
    [SerializeField] string title = "Your friend left";
    [Tooltip("{name} becomes the friend's name if one is given.")]
    [SerializeField] string message = "The party can't escape without them. Head back to the menu and host again!";
    [SerializeField] string hostLeftMessage = "The host closed the party. Head back to the menu and join a new one!";

    [Header("Sound")]
    [SerializeField] AudioClip sfx;
    [SerializeField] bool stopMusic = true;

    [Header("Main Menu")]
    [SerializeField] string mainMenuScene = "StartMenu";
    [Tooltip("Runs before the menu loads (e.g. NetworkManager.Shutdown).")]
    public UnityEvent onMainMenu;

    Vector3 panelScale = Vector3.one;
    float dimAlpha = 1f;
    bool ready, leaving, pendingHost;
    string pendingName;

    void Init()
    {
        if (ready) return;
        ready = true;
        if (panel) panelScale = panel.localScale;
        if (dim) dimAlpha = dim.alpha > 0f ? dim.alpha : 1f;
        if (menuButton) menuButton.onClick.AddListener(MainMenu);
    }

    public static FriendLeftPopup Find()
    {
#if UNITY_2023_1_OR_NEWER
        return FindAnyObjectByType<FriendLeftPopup>(FindObjectsInactive.Include);
#else
        return FindObjectOfType<FriendLeftPopup>(true);
#endif
    }

    /// <summary>Show the popup. hostLeft: true on the client when the host quit.</summary>
    public static void ShowNow(string friendName = null, bool hostLeft = false)
    {
        var p = Find();
        if (!p) { Debug.LogWarning("No FriendLeftPopup in this scene."); return; }
        p.pendingName = friendName; p.pendingHost = hostLeft;
        if (p.gameObject.activeInHierarchy) p.Play(); else p.gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);

    void OnEnable() { Init(); Play(); }
    void OnDisable() { IsShowing = false; DOTween.Kill(this); }

    void Play()
    {
        IsShowing = true;
        leaving = false;
        transform.SetAsLastSibling();

        HauntFeed.Instance?.ClearAll();
        AnnouncementBanner.Instance?.HideNow();
        InteractPrompt.Instance?.Hide();
        if (PauseMenu.Instance && PauseMenu.Instance.IsPaused) PauseMenu.Instance.Resume();
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        if (stopMusic && AudioManager.Instance) AudioManager.Instance.StopBGAudio();
        AudioManager.PlaySfx(sfx);

        if (titleText) titleText.text = title;
        if (messageText)
        {
            string who = string.IsNullOrEmpty(pendingName) ? "your friend" : pendingName;
            messageText.text = (pendingHost ? hostLeftMessage : message).Replace("{name}", who);
        }
        if (menuButton) menuButton.interactable = true;

        var fit = panel ? panel.GetComponent<UIFitToScreen>() : null;
        if (fit) panelScale = fit.FitScale();
        DOTween.Kill(this);
        var seq = DOTween.Sequence().SetId(this).SetUpdate(true).SetLink(gameObject);
        if (dim) { dim.alpha = 0f; seq.Join(dim.DOFade(dimAlpha, 0.3f)); }
        if (panel) { panel.localScale = panelScale * 0.6f; seq.Join(panel.DOScale(panelScale, 0.4f).SetEase(Ease.OutBack, 1.8f)); }
        if (icon)
        {
            icon.localRotation = Quaternion.identity;
            seq.Insert(0.3f, icon.DOPunchRotation(new Vector3(0, 0, 18f), 0.6f, 7, 0.6f));
        }
    }

    public void MainMenu()
    {
        if (leaving) return;
        leaving = true;
        if (menuButton) menuButton.interactable = false;
        onMainMenu?.Invoke();
        Time.timeScale = 1f;
        if (!string.IsNullOrEmpty(mainMenuScene)) SceneManager.LoadScene(mainMenuScene);
    }

    [ContextMenu("Test: friend left")] void TestShow() => ShowNow();
}
