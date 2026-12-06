using System;
using Unity.Netcode;
using UnityEngine;

public class NetworkButton : NetworkBehaviour
{
    public NetworkVariable<bool> isPowered = new NetworkVariable<bool>();

    [SerializeField]private float timeToUnpress = .5f;
    public bool IsPressed { get; private set; }
    private float unpressTimer;

    public override void OnNetworkSpawn()
    {
        isPowered.OnValueChanged += OnStateChanged;
    }
    
    public override void OnNetworkDespawn()
    {
        isPowered.OnValueChanged -= OnStateChanged;
    }
    
    private void OnStateChanged(bool previous, bool current)
    {
        // TODO visuals
    }
    private void Update()
    {
        if (!IsServer) return;
        
        if (unpressTimer > 0) 
            HandleButtonTimer();

        isPowered.Value = IsPressed || unpressTimer > 0;
    }

    private void OnTriggerStay(Collider other)
    { 
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
        unpressTimer = timeToUnpress;
        IsPressed = true;

    }

    private void OnTriggerExit(Collider other)
    {
        IsPressed = false;
    }

    void HandleButtonTimer()
    {
        if (IsPressed) return;
        unpressTimer = Mathf.Max(0f, unpressTimer - Time.deltaTime);
        IsPressed = unpressTimer < 0f;
    }
}
