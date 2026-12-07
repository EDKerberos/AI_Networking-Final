using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;

public class GameStateManager : NetworkBehaviour
{
    public static GameStateManager Instance { get; private set; }

    [SerializeField] private GameObject gameOverUI;
    [SerializeField] private GameObject winUI;

    private bool gameEnded;   // win / lose only once
    private bool leaving;     // I pressed Main Menu: don't show "friend left"

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (gameOverUI) gameOverUI.SetActive(false);
        if (winUI) winUI.SetActive(false);
    }

    private void Start()
    {
        // Play Again + Main Menu buttons on both end screens
        foreach (var ui in new[] { gameOverUI, winUI })
        {
            var screen = ui ? ui.GetComponent<GameOverScreen>() : null;
            if (!screen) continue;

            screen.onPlayAgainAsk.AddListener(PlayAgainAskRpc);
            screen.onPlayAgainCancel.AddListener(PlayAgainCancelRpc);
            screen.onPlayAgainAnswer.AddListener(PlayAgainAnswerRpc);
            screen.onPlayAgainStart.AddListener(RestartLevel);
            screen.onMainMenu.AddListener(LeaveSession);
        }

        // "Your friend left" popup's Main Menu button
        var friendLeft = FriendLeftPopup.Find();
        if (friendLeft) friendLeft.onMainMenu.AddListener(LeaveSession);

        // Pause menu ¨ Quit / Main Menu
        if (PauseMenu.Instance != null) PauseMenu.Instance.OnQuitPressed += LeaveSession;

        if (NetworkManager.Singleton != null)
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
    }

    public override void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;

        if (Instance == this) Instance = null;

        base.OnDestroy();
    }

    /*
    =================
    WIN / LOSE
    =================
    */

    public void ShowGameOver()
    {
        if (gameEnded) return;
        gameEnded = true;

        HauntFeed.Instance?.ClearAll();
        AnnouncementBanner.Instance?.HideNow();
        gameOverUI.SetActive(true);
    }

    public void ShowWin()
    {
        if (gameEnded) return;
        gameEnded = true;

        HauntFeed.Instance?.ClearAll();
        AnnouncementBanner.Instance?.HideNow();
        winUI.SetActive(true);
    }


    public void TriggerWin()
    {
        if (!IsServer) return;
        WinRpc();
    }

    public void TriggerGameOver()
    {
        if (!IsServer) return;
        GameOverRpc();
    }

    [Rpc(SendTo.Everyone)]
    private void WinRpc() => ShowWin();

    [Rpc(SendTo.Everyone)]
    private void GameOverRpc() => ShowGameOver();

    /*
    =================
    FRIEND LEFT
    =================
    */

    private bool hadFriend;          
    private bool friendLeftShown;

    private void OnClientDisconnected(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || nm.IsServer && clientId == nm.LocalClientId) return;
        ShowFriendLeft(nm.IsServer ? false : true);
    }

    // Backup check every frame, in case the disconnect event is missed
    private void Update()
    {
        if (leaving || friendLeftShown) return;

        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            if (hadFriend) ShowFriendLeft(true);
            return;
        }

        if (nm.IsServer)
        {
            if (nm.ConnectedClientsIds.Count >= 2) hadFriend = true;
            else if (hadFriend) ShowFriendLeft(false);        // friend left
        }
        else
        {
            if (nm.IsConnectedClient) hadFriend = true;
            else if (hadFriend) ShowFriendLeft(true);         // host left / connection lost
        }
    }

    private void ShowFriendLeft(bool hostLeft)
    {
        if (leaving || friendLeftShown) return;
        friendLeftShown = true;
        FriendLeftPopup.ShowNow(hostLeft: hostLeft);
    }

    // Main Menu (end screens + friend left popup)
    public void LeaveSession()
    {
        leaving = true;

        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        nm.OnClientDisconnectCallback -= OnClientDisconnected;
        nm.Shutdown();

        // StartMenu has its own NETWORK MANAGER. Remove this one so there aren't two.
        Destroy(nm.gameObject);
    }

    /*
    =================
    PLAY AGAIN
    =================
    */

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    public void PlayAgainAskRpc() => GameOverScreen.Current?.FriendAskedPlayAgain();

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    public void PlayAgainCancelRpc() => GameOverScreen.Current?.FriendCancelledPlayAgain();

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    public void PlayAgainAnswerRpc(bool yes) => GameOverScreen.Current?.FriendAnsweredPlayAgain(yes);

    private void RestartLevel()
    {
        if (!IsServer) return;

        foreach (var client in NetworkManager.ConnectedClientsList)
        {
            if (client.PlayerObject != null && client.PlayerObject.IsSpawned)
                client.PlayerObject.Despawn(true);
        }

        NetworkManager.SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
    }

    /*
    =================
    BANNER
    =================
    */

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    public void BannerRpc(string text, float seconds = -1f)
    {
        AnnouncementBanner.Instance?.Show(text, seconds);
    }
}