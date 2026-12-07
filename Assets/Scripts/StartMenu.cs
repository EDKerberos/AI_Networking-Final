using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StartMenu : MonoBehaviour
{
    [SerializeField] Button playButton;
    [SerializeField] Button quitButton;
    [Tooltip("Scene to load when Play is pressed (must be in File > Build Profiles / Build Settings).")]
    [SerializeField] string gameScene = "GameUI";
    [Tooltip("Optional full-screen black Image + CanvasGroup that fades in before the game loads.")]
    [SerializeField] CanvasGroup fader;
    [SerializeField] float fadeTime = 0.4f;

    [Header("Lobby")]
    [Tooltip("Shown when Play is pressed. Found automatically if an object named 'Lobby' is in the Canvas. Leave empty to load the game straight away.")]
    [SerializeField] GameObject lobby;
    [Tooltip("Closes the lobby. Found automatically (Lobby/Panel/CloseButton).")]
    [SerializeField] Button lobbyCloseButton;
    [Tooltip("Hidden while the lobby is open. Uses 'MenuButtons' automatically if empty.")]
    [SerializeField] GameObject[] hideWhileLobbyOpen;
    [Tooltip("For testing without networking: Host and Join load the game. Turn off once the lobby script handles them.")]
    [SerializeField] bool hostJoinLoadGame = true;

    [Header("Tutorial")]
    [Tooltip("Opened by the lobby's How to Play button. Found automatically.")]
    [SerializeField] TutorialPanel tutorial;
    [Tooltip("Also opens the tutorial the first time the lobby is opened.")]
    [SerializeField] bool tutorialFirstTime = true;

    bool loading;
    RectTransform lobbyPanel;
    Image lobbyDim;
    float dimAlpha = 0.6f;

    void Awake()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (playButton) playButton.onClick.AddListener(Play);
        if (quitButton) quitButton.onClick.AddListener(Quit);
        if (fader) { fader.alpha = 0f; fader.blocksRaycasts = false; }
        SetUpLobby();
    }

    void SetUpLobby()
    {
        var canvas = GetComponentInParent<Canvas>();
#if UNITY_2023_1_OR_NEWER
        if (!canvas) canvas = FindAnyObjectByType<Canvas>();
#else
        if (!canvas) canvas = FindObjectOfType<Canvas>();
#endif
        var root = canvas ? canvas.rootCanvas.transform : null;
        if (!lobby && root) { var t = root.Find("Lobby"); if (t) lobby = t.gameObject; }
        if (!lobby) return;

        lobbyPanel = lobby.transform.Find("Panel") as RectTransform;
        var dimT = lobby.transform.Find("Dim");
        if (dimT) { lobbyDim = dimT.GetComponent<Image>(); if (lobbyDim) dimAlpha = lobbyDim.color.a; }
        Button howToPlay = null;
        foreach (var b in lobby.GetComponentsInChildren<Button>(true))
        {
            if (b.name == "CloseButton" && !lobbyCloseButton) lobbyCloseButton = b;
            else if (b.name == "HowToPlayButton") howToPlay = b;
            else if (hostJoinLoadGame && !lobby.GetComponent<LobbyWaitingRoom>()
                     && (b.name == "HostButton" || b.name == "JoinButton")) b.onClick.AddListener(LoadGame);
        }
        if (lobbyCloseButton) lobbyCloseButton.onClick.AddListener(CloseLobby);
        else Debug.LogWarning("StartMenu: no 'CloseButton' found inside the Lobby.", this);

        if (!tutorial)
        {
#if UNITY_2023_1_OR_NEWER
            tutorial = FindAnyObjectByType<TutorialPanel>(FindObjectsInactive.Include);
#else
            tutorial = FindObjectOfType<TutorialPanel>(true);
#endif
        }
        if (howToPlay && tutorial) howToPlay.onClick.AddListener(OpenTutorial);

        if (hideWhileLobbyOpen == null || hideWhileLobbyOpen.Length == 0)
        {
            var mb = root ? root.Find("MenuButtons") : null;
            if (mb) hideWhileLobbyOpen = new[] { mb.gameObject };
            else
            {
                var list = new System.Collections.Generic.List<GameObject>();
                if (playButton) list.Add(playButton.gameObject);
                if (quitButton) list.Add(quitButton.gameObject);
                if (root)
                    foreach (var b in root.GetComponentsInChildren<Button>(true))
                        if ((b.name.ToLower().Contains("setting") || b.name.ToLower().Contains("credit")) &&!b.transform.IsChildOf(lobby.transform)
                            && !b.GetComponentInParent<SettingsMenu>(true)) list.Add(b.gameObject);
                hideWhileLobbyOpen = list.ToArray();
            }
        }
        lobby.SetActive(false);
    }

    public void Play()
    {
        if (lobby) { OpenLobby(); return; }
        LoadGame();
    }

    public void OpenLobby()
    {
        if (!lobby || lobby.activeSelf) return;
        SetMenuVisible(false);
        lobby.SetActive(true);
        if (lobbyDim)
        {
            DOTween.Kill(lobbyDim);
            var c = lobbyDim.color; c.a = 0f; lobbyDim.color = c;
            lobbyDim.DOFade(dimAlpha, 0.25f).SetUpdate(true).SetLink(lobby);
        }
        if (lobbyPanel)
        {
            DOTween.Kill(lobbyPanel);
            var size = lobbyPanel.localScale;
            lobbyPanel.localScale = size * 0.6f;
            lobbyPanel.DOScale(size, 0.35f).SetEase(Ease.OutBack, 1.8f).SetUpdate(true).SetLink(lobby);
        }
        if (tutorial && tutorialFirstTime && !TutorialPanel.Seen) OpenTutorial();
    }

    public void OpenTutorial()
    {
        if (!tutorial) return;
        tutorial.transform.SetAsLastSibling();
        if (fader) fader.transform.SetAsLastSibling();
        tutorial.Open();
    }

    public void CloseLobby()
    {
        if (!lobby || !lobby.activeSelf) return;
        if (!lobbyPanel) { lobby.SetActive(false); SetMenuVisible(true); return; }
        DOTween.Kill(lobbyPanel);
        var size = lobbyPanel.localScale;
        var seq = DOTween.Sequence().SetUpdate(true).SetLink(lobby);
        seq.Join(lobbyPanel.DOScale(size * 0.7f, 0.2f).SetEase(Ease.InBack));
        if (lobbyDim) seq.Join(lobbyDim.DOFade(0f, 0.2f));
        seq.OnComplete(() =>
        {
            lobbyPanel.localScale = size;
            if (lobbyDim) { var c = lobbyDim.color; c.a = dimAlpha; lobbyDim.color = c; }
            lobby.SetActive(false);
            SetMenuVisible(true);
        });
    }

    void SetMenuVisible(bool on)
    {
        if (hideWhileLobbyOpen == null) return;
        foreach (var go in hideWhileLobbyOpen) if (go) go.SetActive(on);
    }

    public void LoadGame()
    {
        if (loading) return;
        loading = true;
        if (fader)
        {
            fader.blocksRaycasts = true;
            fader.DOFade(1f, fadeTime).SetUpdate(true).SetLink(gameObject).OnComplete(Load);
        }
        else Load();
    }

    void Load() => SceneManager.LoadScene(gameScene);

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
