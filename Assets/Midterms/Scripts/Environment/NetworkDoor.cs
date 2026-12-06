using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class NetworkDoor : NetworkBehaviour
{
    private NetworkVariable<bool> DoorOpen = new NetworkVariable<bool>();
    public NetworkButton[] linkedButtons;
    public Renderer doorRenderer;
    public Collider doorCollider;
    public NavMeshObstacle doorNavMeshObstacle;
    

    public override void OnNetworkSpawn()
    {
        DoorOpen.OnValueChanged += OnStateChanged;
        
        OnStateChanged(DoorOpen.Value, DoorOpen.Value);
    }

    public override void OnNetworkDespawn()
    {
        DoorOpen.OnValueChanged -= OnStateChanged;
    }

    void OnStateChanged(bool _, bool current)
    {
        doorRenderer.enabled = !current;
        doorCollider.enabled = !current;
        doorNavMeshObstacle.enabled = !current;
    }

    // Update is called once per frame
    void Update()
    {
        if (!IsServer || DoorOpen.Value) return;

        var buttonsActivated = 0;
        foreach (var button in linkedButtons)
        {
            buttonsActivated += button.isPowered.Value ? 1 : 0;
        }

        DoorOpen.Value = (buttonsActivated == linkedButtons.Length);
    }
}
