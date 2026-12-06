using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class AutoDoor : NetworkBehaviour
{
    #region Variables
    private NetworkVariable<bool> DoorOpen = new NetworkVariable<bool>();
    public Renderer doorRenderer;
    public Collider doorCollider;
    public NavMeshObstacle doorNavMeshObstacle;
    [Space]
    [Header("Player Detection Sphere")]
    public Vector3 center;
    public float radius = 5f;
    #endregion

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
        if (!IsServer) return;
        var playerHit = false;
        var hits = Physics.OverlapSphere(transform.position + center, radius);
        foreach (var hit in hits)
        {
            if (!hit.CompareTag("Player")) continue;
            DoorOpen.Value = true;
            playerHit = true;
        }

        if (!playerHit)
            DoorOpen.Value = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + center, radius);
    }
}
