using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class WinPad : NetworkBehaviour
{
    [Tooltip("0 = use the goal from the Candy Counter.")]
    [SerializeField] private int requiredCandies;
    [SerializeField] private int requiredPlayers = 2;

    private HashSet<ulong> playersOnPad = new HashSet<ulong>();

    private BoxCollider winPadCollider;

    private NetworkVariable<bool> hasWon = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private int RequiredCandies =>
        requiredCandies > 0 ? requiredCandies :
        CandyCounter.Instance != null ? CandyCounter.Instance.Goal : 0;

    private void Awake()
    {
        winPadCollider = GetComponent<BoxCollider>();
    }

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned || hasWon.Value)
            return;

        CheckPlayersOnPad();
    }

    private void CheckPlayersOnPad()
    {
        playersOnPad.Clear();

        Vector3 localCenter = winPadCollider.center;
        Vector3 halfSize = winPadCollider.size * 0.5f;

        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            NetworkObject player =
                NetworkManager.Singleton.ConnectedClients[clientId].PlayerObject;

            if (player == null)
                continue;

            Vector3 localPosition =
                winPadCollider.transform.InverseTransformPoint(player.transform.position);

            bool inside =
                Mathf.Abs(localPosition.x - localCenter.x) <= halfSize.x &&
                Mathf.Abs(localPosition.z - localCenter.z) <= halfSize.z;

            if (inside)
                playersOnPad.Add(clientId);
        }

        CheckWinCondition();
    }

    private void CheckWinCondition()
    {
        if (!IsServer || hasWon.Value)
            return;

        if (playersOnPad.Count < requiredPlayers)
            return;

        if (GameStateManager.Instance == null || ItemManager.Instance == null)
            return;

        if (ItemManager.Instance.CandyCount < RequiredCandies)
            return;

        hasWon.Value = true;

        // server sets the result once; every client shows the Win screen
        GameStateManager.Instance.TriggerWin();
    }
}