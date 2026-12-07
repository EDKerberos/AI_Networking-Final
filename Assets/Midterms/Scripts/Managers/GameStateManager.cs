using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using TMPro;

public class GameStateManager : NetworkBehaviour
{
    public enum GameResult { Playing, Lost, Won }

    public static GameStateManager Instance { get; private set; }

    [Header("Screens")]
    [SerializeField] private GameObject gameOverUI;
    [SerializeField] private GameObject winUI;
    [Tooltip("Optional. Leave empty to show votes on the Game Over / Win screen's Status text.")]
    [SerializeField] private TMP_Text voteText;

    [Header("Config")]
    [SerializeField] private int playersNeeded = 2;
    [SerializeField] private string mainMenuScene = "StartMenu";

    private NetworkList<ulong> retryVotes = new NetworkList<ulong>();

    private NetworkVariable<GameResult> result = new NetworkVariable<GameResult>(
        GameResult.Playing,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public GameResult Result => result.Value;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // just to make sure
        if (gameOverUI) gameOverUI.SetActive(false);
        if (winUI) winUI.SetActive(false);

        HookScreen(gameOverUI);
        HookScreen(winUI);
    }

    public override void OnDestroy()
    {
        if (Instance == this) Instance = null;
        base.OnDestroy();
    }

    // connects the screen's Try Again / Main Menu buttons to the network
    private void HookScreen(GameObject ui)
    {
        if (!ui) return;

        var screen = ui.GetComponentInChildren<GameOverScreen>(true);
        if (!screen) return;

        screen.onRetry.AddListener(RequestRetry);
        screen.onMainMenu.AddListener(LeaveSession);
    }

    /*
    =================
    TRIGGERS (server)
    =================
    */

    public void TriggerGameOver()
    {
        if (!IsServer || result.Value != GameResult.Playing)
            return;

        result.Value = GameResult.Lost;
    }

    public void TriggerWin()
    {
        if (!IsServer || result.Value != GameResult.Playing)
            return;

        result.Value = GameResult.Won;
    }

    // kept so old calls still work (e.g. the enemy's GameOverClientRpc)
    public void ShowGameOver() => TriggerGameOver();
    public void ShowWin() => TriggerWin();

    /*
    =================
    UI
    =================
    */

    private void ApplyResult(GameResult r)
    {
        if (gameOverUI) gameOverUI.SetActive(r == GameResult.Lost);
        if (winUI) winUI.SetActive(r == GameResult.Won);

        UpdateVoteUI();
    }

    private void UpdateVoteUI()
    {
        string text = retryVotes.Count > 0
            ? $"Waiting for other players... {retryVotes.Count}/{playersNeeded}"
            : "";

        SetStatus(text);
    }

    private void SetStatus(string text)
    {
        if (voteText != null)
        {
            voteText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            voteText.text = text;
            return;
        }

        GameObject ui = result.Value == GameResult.Won ? winUI : gameOverUI;
        if (ui == null || !ui.activeInHierarchy) return;

        var screen = ui.GetComponentInChildren<GameOverScreen>(true);
        if (screen) screen.SetStatus(text);
    }

    /*
    =================
    BUTTONS
    =================
    */

    // Try Again button
    public void RequestRetry()
    {
        if (!IsSpawned)
            return;

        RetryServerRpc();
    }

    // Main Menu button (GameOverScreen loads the menu scene right after this)
    public void LeaveSession()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            NetworkManager.Singleton.Shutdown();
    }

    private void RestartLevel()
    {
        if (!IsServer)
            return;

        retryVotes.Clear();

        string currentScene = SceneManager.GetActiveScene().name;
        NetworkManager.SceneManager.LoadScene(currentScene, LoadSceneMode.Single);
    }

    /*
    =================
    NETWORKING STUFF
    =================
    */

    public override void OnNetworkSpawn()
    {
        retryVotes.OnListChanged += OnRetryVotesChanged;
        result.OnValueChanged += OnResultChanged;
        NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;

        ApplyResult(result.Value);
    }

    public override void OnNetworkDespawn()
    {
        retryVotes.OnListChanged -= OnRetryVotesChanged;
        result.OnValueChanged -= OnResultChanged;

        if (NetworkManager != null)
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
    }

    private void OnResultChanged(GameResult previous, GameResult current)
    {
        ApplyResult(current);
    }

    private void OnRetryVotesChanged(NetworkListEvent<ulong> change)
    {
        UpdateVoteUI();
    }

    private void OnClientDisconnected(ulong clientId)
    {
        // host left -> client goes back to the menu
        if (!IsServer && clientId == NetworkManager.LocalClientId)
        {
            LeaveSession();
            SceneManager.LoadScene(mainMenuScene);
            return;
        }

        // friend left -> remove their vote and let the host know
        if (IsServer && clientId != NetworkManager.LocalClientId)
        {
            if (retryVotes.Contains(clientId))
                retryVotes.Remove(clientId);

            if (result.Value != GameResult.Playing)
                SetStatus("Your friend left the game.");
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RetryServerRpc(RpcParams rpcParams = default)
    {
        if (result.Value == GameResult.Playing)
            return;

        ulong senderId = rpcParams.Receive.SenderClientId;

        if (!NetworkManager.ConnectedClients.ContainsKey(senderId))
            return;

        if (NetworkManager.ConnectedClientsIds.Count < playersNeeded)
            return;

        // stops players from voting more than once
        if (retryVotes.Contains(senderId))
            return;

        retryVotes.Add(senderId);

        Debug.Log($"Player {senderId} voted to retry!");

        // everyone voted
        if (retryVotes.Count >= playersNeeded)
            RestartLevel();
    }
}