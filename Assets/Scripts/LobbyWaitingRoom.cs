using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// UI states for the 2-player lobby: idle -> creating -> hosting (show code, wait 1/2) -> friend joined (2/2) -> game.
// No networking in here. The lobby script calls ShowHosting / FriendJoined / ShowJoining / ShowJoined / ShowError,
// and listens to On Host / On Join / On Cancel. Parts are found by name inside the Lobby.
public class LobbyWaitingRoom : MonoBehaviour
{
    public enum State { Idle, Creating, Hosting, FriendJoined, Joining, Joined }

    [Header("Testing")]
    [Tooltip("No networking yet: Host shows a fake code, a fake friend joins after a few seconds, then the game loads. Turn OFF once the lobby script calls this.")]
    [SerializeField] bool testWithoutNetworking = true;
    [SerializeField] float fakeFriendSeconds = 3f;

    [Header("Words")]
    [SerializeField] string idleStatus = "Ready to connect!";
    [SerializeField] string creatingStatus = "Creating your party...";
    [SerializeField] string hostingStatus = "Send this code to your friend!";
    [SerializeField] string waitingText = "Waiting for a friend";
    [SerializeField] string friendJoinedText = "Friend joined!";
    [SerializeField] string startingStatus = "Get ready...";
    [SerializeField] string joiningStatus = "Joining your friend's party...";
    [SerializeField] string joinedStatus = "Joined! Waiting for the host...";
    [SerializeField] string emptyCodeError = "Type your friend's code first!";
    [SerializeField] Color errorColor = new Color32(0xFF, 0x8A, 0x8A, 0xFF);
    [SerializeField] int maxPlayers = 2;

    [Header("Sound")]
    [SerializeField] AudioClip friendJoinedSfx;
    [SerializeField] AudioClip copySfx;
    [SerializeField] AudioClip errorSfx;

    [Header("Events (for the lobby script)")]
    [Tooltip("Host was pressed. Start hosting, then call ShowHosting(code).")]
    public UnityEvent onHost;
    [Tooltip("Join was pressed with a code. Join, then call ShowJoined() (or ShowError).")]
    public UnityEvent<string> onJoin;
    [Tooltip("Player backed out (X button) while creating, hosting or joining. Shut the connection down.")]
    public UnityEvent onCancel;

    public State Current { get; private set; } = State.Idle;
    public string Code { get; private set; } = "";

    // parts (found by name)
    RectTransform panel, hostCard, joinCard, hostCodeGroup, waitingGroup, waitingGhost;
    GameObject description, hostButtonGo;
    TMP_Text status, codeText, waitingLabel, playersLabel, joinLabel, copyLabel;
    Button hostButton, joinButton, copyButton, closeButton;
    TMP_InputField codeInput;
    CanvasGroup hostGroup, joinGroup;
    Color statusColor = Color.white;
    string joinLabelIdle = "Join", copyLabelIdle = "Copy";
    Coroutine dots, fake;
    Vector2 ghostHome;
    bool ready;

    void Awake() => Init();

    void Init()
    {
        if (ready) return;
        ready = true;
        panel = Find<RectTransform>("Panel");
        status = Find<TMP_Text>("Status");
        hostCard = Find<RectTransform>("HostCard");
        joinCard = Find<RectTransform>("JoinCard");
        if (hostCard)
        {
            description = Child(hostCard, "Description")?.gameObject;
            hostCodeGroup = Child(hostCard, "HostCode");
            waitingGroup = Child(hostCard, "Waiting");
            hostButton = Child(hostCard, "HostButton")?.GetComponent<Button>();
        }
        if (hostCodeGroup)
        {
            codeText = Child(hostCodeGroup, "Code")?.GetComponent<TMP_Text>();
            copyButton = Child(hostCodeGroup, "CopyButton")?.GetComponent<Button>();
        }
        if (waitingGroup)
        {
            waitingGhost = Child(waitingGroup, "Ghost");
            if (waitingGhost) ghostHome = waitingGhost.anchoredPosition;
            waitingLabel = Child(waitingGroup, "Label")?.GetComponent<TMP_Text>();
            playersLabel = Child(waitingGroup, "Players")?.GetComponent<TMP_Text>();
        }
        if (joinCard)
        {
            joinButton = Child(joinCard, "JoinButton")?.GetComponent<Button>();
            codeInput = Child(joinCard, "CodeInput")?.GetComponent<TMP_InputField>();
        }
        closeButton = Find<Button>("CloseButton");
        hostButtonGo = hostButton ? hostButton.gameObject : null;
        if (status) statusColor = status.color;
        joinLabel = joinButton ? joinButton.GetComponentInChildren<TMP_Text>(true) : null;
        if (joinLabel) joinLabelIdle = joinLabel.text;
        copyLabel = copyButton ? copyButton.GetComponentInChildren<TMP_Text>(true) : null;
        if (copyLabel) copyLabelIdle = copyLabel.text;
        hostGroup = Group(hostCard);
        joinGroup = Group(joinCard);

        if (hostButton) hostButton.onClick.AddListener(HostPressed);
        if (joinButton) joinButton.onClick.AddListener(JoinPressed);
        if (copyButton) copyButton.onClick.AddListener(CopyCode);
        if (closeButton) closeButton.onClick.AddListener(CancelIfBusy);
        if (codeInput)
        {
            codeInput.onValidateInput += (text, i, c) => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '\0';
            codeInput.onSubmit.AddListener(_ => JoinPressed());
        }
        if (!waitingGroup) Debug.LogWarning("LobbyWaitingRoom: no 'Waiting' row in the HostCard. Run Tools > Prom Fright > 9b.", this);
        ResetToIdle();
    }

    void OnDisable()
    {
        if (!ready) return;
        if (Current == State.Creating || Current == State.Hosting || Current == State.Joining) onCancel?.Invoke();
        ResetToIdle();
    }

    // ---------------------------------------------------------------- buttons

    void HostPressed()
    {
        if (Current != State.Idle) return;
        Set(State.Creating);
        SetStatus(creatingStatus);
        if (testWithoutNetworking) { if (isActiveAndEnabled) fake = StartCoroutine(FakeHost()); }
        else onHost?.Invoke();
    }

    void JoinPressed()
    {
        if (Current != State.Idle) return;
        string code = codeInput ? codeInput.text.Trim().ToUpperInvariant() : "";
        if (string.IsNullOrEmpty(code)) { ShowError(emptyCodeError); if (codeInput) codeInput.ActivateInputField(); return; }
        ShowJoining();
        if (testWithoutNetworking) { if (isActiveAndEnabled) fake = StartCoroutine(FakeJoin()); }
        else onJoin?.Invoke(code);
    }

    void CopyCode()
    {
        if (string.IsNullOrEmpty(Code)) return;
        GUIUtility.systemCopyBuffer = Code;
        AudioManager.PlaySfx(copySfx);
        if (!copyLabel) return;
        copyLabel.text = "Copied!";
        DOTween.Kill(copyLabel);
        DOVirtual.DelayedCall(1.2f, () => { if (copyLabel) copyLabel.text = copyLabelIdle; }, true).SetId(copyLabel).SetLink(gameObject);
        copyButton.transform.DOKill(true);
        copyButton.transform.DOPunchScale(Vector3.one * 0.15f, 0.3f, 6, 0.7f).SetUpdate(true).SetLink(gameObject);
    }

    void CancelIfBusy()
    {
        if (Current == State.Idle || Current == State.FriendJoined) return;
        onCancel?.Invoke();
        ResetToIdle();
    }

    // ---------------------------------------------------------------- called by the lobby script

    /// <summary>Host is ready: show the code and wait for the friend (1/2).</summary>
    public void ShowHosting(string joinCode)
    {
        Init();
        Code = (joinCode ?? "").Trim().ToUpperInvariant();
        Set(State.Hosting);
        SetStatus(hostingStatus);
        if (codeText) codeText.text = Code;
        if (hostCodeGroup)
        {
            hostCodeGroup.localScale = Vector3.one * 0.6f;
            hostCodeGroup.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2.5f).SetUpdate(true).SetLink(gameObject);
        }
        SetPlayers(1);
        StopDots();
        if (waitingLabel && isActiveAndEnabled) dots = StartCoroutine(Dots());
        if (waitingGhost)
        {
            waitingGhost.DOKill();
            waitingGhost.localRotation = Quaternion.identity;
            waitingGhost.localScale = Vector3.one;
            waitingGhost.anchoredPosition = ghostHome;
            waitingGhost.DOAnchorPosY(ghostHome.y + 8f, 0.6f).SetEase(Ease.InOutSine)
                        .SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
        }
    }

    /// <summary>The second player connected (2/2). Load the game after this.</summary>
    public void FriendJoined()
    {
        Init();
        StopDots();
        Set(State.FriendJoined);
        SetPlayers(maxPlayers);
        if (waitingLabel) waitingLabel.text = friendJoinedText;
        SetStatus(startingStatus);
        AudioManager.PlaySfx(friendJoinedSfx);
        if (waitingGhost)
        {
            waitingGhost.DOKill();
            waitingGhost.DOPunchScale(Vector3.one * 0.4f, 0.5f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
            waitingGhost.DOPunchRotation(new Vector3(0, 0, 20f), 0.6f, 8, 0.6f).SetUpdate(true).SetLink(gameObject);
        }
        if (playersLabel) playersLabel.transform.DOPunchScale(Vector3.one * 0.35f, 0.4f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
    }

    /// <summary>Client is trying to join.</summary>
    public void ShowJoining()
    {
        Init();
        Set(State.Joining);
        SetStatus(joiningStatus);
        if (joinLabel) joinLabel.text = "...";
    }

    /// <summary>Client connected; the host will start the game.</summary>
    public void ShowJoined()
    {
        Init();
        Set(State.Joined);
        SetStatus(joinedStatus);
        if (joinLabel) joinLabel.text = "Joined!";
        AudioManager.PlaySfx(friendJoinedSfx);
    }

    /// <summary>Something failed (bad code, no internet...). Goes back to the start and shows the message.</summary>
    public void ShowError(string message)
    {
        Init();
        ResetToIdle();
        if (status)
        {
            status.text = message;
            status.color = errorColor;
            status.transform.DOKill(true);
            status.transform.DOShakePosition(0.4f, new Vector3(12f, 0, 0), 20, 0, false, true).SetUpdate(true).SetLink(gameObject);
        }
        AudioManager.PlaySfx(errorSfx);
    }

    public void ResetToIdle()
    {
        Init();
        if (fake != null) { StopCoroutine(fake); fake = null; }
        StopDots();
        Code = "";
        Set(State.Idle);
        SetStatus(idleStatus);
        if (joinLabel) joinLabel.text = joinLabelIdle;
        if (copyLabel) copyLabel.text = copyLabelIdle;
        if (waitingGhost)
        {
            waitingGhost.DOKill();
            waitingGhost.anchoredPosition = ghostHome;
            waitingGhost.localRotation = Quaternion.identity;
            waitingGhost.localScale = Vector3.one;
        }
    }

    // ---------------------------------------------------------------- looks

    void Set(State s)
    {
        Current = s;
        bool hostSide = s == State.Creating || s == State.Hosting || s == State.FriendJoined;
        bool joinSide = s == State.Joining || s == State.Joined;
        bool showCode = s == State.Hosting || s == State.FriendJoined;

        if (description) description.SetActive(!showCode);
        if (hostCodeGroup) hostCodeGroup.gameObject.SetActive(showCode);
        if (waitingGroup) waitingGroup.gameObject.SetActive(showCode);
        if (hostButtonGo) hostButtonGo.SetActive(!showCode);
        if (hostButton) hostButton.interactable = s == State.Idle;
        if (joinButton) joinButton.interactable = s == State.Idle;
        if (codeInput) codeInput.interactable = s == State.Idle;

        Fade(hostGroup, joinSide ? 0.45f : 1f);
        Fade(joinGroup, hostSide ? 0.45f : 1f);
    }

    void Fade(CanvasGroup g, float a)
    {
        if (!g) return;
        g.DOKill();
        if (!isActiveAndEnabled) { g.alpha = a; return; }
        g.DOFade(a, 0.2f).SetUpdate(true).SetLink(gameObject);
    }

    void SetStatus(string text)
    {
        if (!status) return;
        status.text = text;
        status.color = statusColor;
    }

    void SetPlayers(int n)
    {
        if (playersLabel) playersLabel.text = $"{Mathf.Clamp(n, 0, maxPlayers)}/{maxPlayers}";
    }

    IEnumerator Dots()
    {
        int n = 0;
        while (true)
        {
            if (waitingLabel) waitingLabel.text = waitingText + new string('.', n) + "<color=#00000000>" + new string('.', 3 - n) + "</color>";
            n = (n + 1) % 4;
            yield return new WaitForSecondsRealtime(0.4f);
        }
    }

    void StopDots()
    {
        if (dots != null) { StopCoroutine(dots); dots = null; }
        if (waitingLabel) waitingLabel.text = waitingText;
    }

    // ---------------------------------------------------------------- testing without networking

    IEnumerator FakeHost()
    {
        yield return new WaitForSecondsRealtime(0.8f);
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var code = new char[6];
        for (int i = 0; i < code.Length; i++) code[i] = chars[Random.Range(0, chars.Length)];
        ShowHosting(new string(code));
        yield return new WaitForSecondsRealtime(fakeFriendSeconds);
        FriendJoined();
        yield return new WaitForSecondsRealtime(1.2f);
        fake = null;
        LoadGame();
    }

    IEnumerator FakeJoin()
    {
        yield return new WaitForSecondsRealtime(1f);
        ShowJoined();
        yield return new WaitForSecondsRealtime(1.2f);
        fake = null;
        LoadGame();
    }

    static void LoadGame()
    {
#if UNITY_2023_1_OR_NEWER
        var menu = FindAnyObjectByType<StartMenu>();
#else
        var menu = FindObjectOfType<StartMenu>();
#endif
        if (menu) menu.LoadGame();
    }

    // ---------------------------------------------------------------- helpers

    T Find<T>(string name) where T : Component
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == name && t.GetComponent<T>()) return t.GetComponent<T>();
        return null;
    }

    static RectTransform Child(Transform parent, string name)
    {
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t as RectTransform;
        return null;
    }

    static CanvasGroup Group(RectTransform rt)
    {
        if (!rt) return null;
        var g = rt.GetComponent<CanvasGroup>();
        return g ? g : rt.gameObject.AddComponent<CanvasGroup>();
    }

    [ContextMenu("Test: hosting")] void TestHosting() => ShowHosting("K7Q2XP");
    [ContextMenu("Test: friend joined")] void TestFriend() => FriendJoined();
    [ContextMenu("Test: error")] void TestError() => ShowError("Invalid join code.");
    [ContextMenu("Test: back to start")] void TestIdle() => ResetToIdle();
}
