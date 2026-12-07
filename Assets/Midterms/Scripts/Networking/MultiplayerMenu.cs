using System;
using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MultiplayerMenu : MonoBehaviour
{
    [SerializeField] private LobbyWaitingRoom lobby;
    [SerializeField] private string gameSceneName = "GameScene";
    [SerializeField] private float startDelay = 1.2f; // time to show "Friend joined!" before loading

    //private const string WebGLConnectionType = "wss";
    private const string ConnectionType = "wss"; // works in browsers (Web) and desktop
    private const int MaxConnections = 1;          // 2-player lobby: host + 1 friend

    private int attempt;          // bumps on cancel so late async results get ignored
    private bool loadingGame;

    private async void Start()
    {
        if (lobby == null) lobby = FindAnyObjectByType<LobbyWaitingRoom>();
        if (lobby == null) return;   // not in the StartMenu

        foreach (var e in new UnityEngine.Events.UnityEventBase[] { lobby.onHost, lobby.onJoin, lobby.onCancel })
            for (int i = 0; i < e.GetPersistentEventCount(); i++)
                e.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);

        lobby.onHost.AddListener(StartHost);
        lobby.onJoin.AddListener(StartClient);
        lobby.onCancel.AddListener(Cancel);

        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;

        try
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
        catch (Exception e)
        {
            Debug.LogError(e);
            lobby.ShowError("Couldn't connect to the internet.");
        }
    }

    private void OnDestroy()
    {
        if (lobby != null)
        {
            lobby.onHost.RemoveListener(StartHost);
            lobby.onJoin.RemoveListener(StartClient);
            lobby.onCancel.RemoveListener(Cancel);
        }

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    // ---------------------------------------------------------------- host

    public async void StartHost()
    {
        int myAttempt = ++attempt;

        try
        {
            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MaxConnections);
            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            if (myAttempt != attempt) return; // player pressed X while we were waiting

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            transport.UseWebSockets = true;
            transport.SetRelayServerData(allocation.ToRelayServerData(ConnectionType));

            if (NetworkManager.Singleton.StartHost())
            {
                lobby.ShowHosting(joinCode); // shows code + "Waiting for a friend... 1/2"
            }
            else
            {
                lobby.ShowError("Couldn't start the party.");
            }
        }
        catch (Exception e)
        {
            Debug.LogError(e);
            if (myAttempt == attempt) lobby.ShowError("Couldn't create the party.");
        }
    }

    // ---------------------------------------------------------------- client

    public async void StartClient(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return;
        int myAttempt = ++attempt;

        try
        {
            JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(code);

            if (myAttempt != attempt) return; // cancelled

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            transport.UseWebSockets = true;
            transport.SetRelayServerData(joinAllocation.ToRelayServerData(ConnectionType));

            if (!NetworkManager.Singleton.StartClient())
                lobby.ShowError("Couldn't join.");
            // ShowJoined() is called in OnClientConnected once we're actually in
        }
        catch (RelayServiceException e)
        {
            Debug.LogError(e);
            if (myAttempt == attempt) lobby.ShowError("Invalid join code.");
        }
        catch (Exception e)
        {
            Debug.LogError(e);
            if (myAttempt == attempt) lobby.ShowError("Couldn't join.");
        }
    }

    // ---------------------------------------------------------------- cancel (X button)

    public void Cancel()
    {
        attempt++; // ignore any Relay call still in progress
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            NetworkManager.Singleton.Shutdown();
    }

    // ---------------------------------------------------------------- network callbacks

    private void OnClientConnected(ulong clientId)
    {
        if (lobby == null) return; 
        var nm = NetworkManager.Singleton;

        if (nm.IsServer)
        {
            // host itself also fires this; only react when the friend arrives
            if (clientId == nm.LocalClientId || loadingGame) return;

            if (nm.ConnectedClientsIds.Count >= 2)
            {
                lobby.FriendJoined(); // 2/2 + sound + ghost wiggle
                StartCoroutine(LoadGameAfterDelay());
            }
        }
        else if (clientId == nm.LocalClientId)
        {
            lobby.ShowJoined(); // "Joined! Waiting for the host..."
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (lobby == null) return;
        var nm = NetworkManager.Singleton;
        if (nm == null || loadingGame) return;

        // we (the client) got kicked / failed to connect
        if (!nm.IsServer && clientId == nm.LocalClientId)
        {
            string reason = nm.DisconnectReason;
            lobby.ShowError(string.IsNullOrEmpty(reason) ? "Lost connection to the host." : reason);
        }
        // the friend left before the game started -> back to waiting 1/2
        else if (nm.IsServer && clientId != nm.LocalClientId && lobby.Current == LobbyWaitingRoom.State.FriendJoined)
        {
            StopAllCoroutines();
            lobby.ShowHosting(lobby.Code);
        }
    }

    private IEnumerator LoadGameAfterDelay()
    {
        loadingGame = true;
        yield return new WaitForSecondsRealtime(startDelay);

        // friend may have left during the delay
        if (NetworkManager.Singleton.ConnectedClientsIds.Count < 2)
        {
            loadingGame = false;
            yield break;
        }

        // host loads the scene; the client is moved automatically
        NetworkManager.Singleton.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
    }
}