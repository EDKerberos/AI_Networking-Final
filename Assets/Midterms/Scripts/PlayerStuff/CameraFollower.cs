using UnityEngine;
using Unity.Netcode;

public class CameraFollower : MonoBehaviour
{
    private Transform target;
    private PlayerRegistration targetRegistration;

    [Header("Camera Settings")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 12f, -8f);
    [SerializeField] private Vector3 lookOffset = new Vector3(0f, 1f, 0f); // look at chest, not feet

    [Header("Smoothing")]
    [SerializeField] private float followSpeed = 8f;   // higher = snappier position
    [SerializeField] private float rotationSpeed = 10f; // higher = snappier rotation

    private void OnEnable()
    {
        ClearTarget();
    }

    private void LateUpdate()
    {
        // Always validate that our target is still locally owned.
        if (target != null &&
            (targetRegistration == null || !targetRegistration.IsLocallyControlled))
        {
            Debug.Log("CAMERA: Previous target is no longer locally controlled.");
            ClearTarget();
        }

        if (target == null)
            FindLocalPlayer();

        if (target == null)
            return;

        // frame-rate independent lerp factors
        float posT = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        float rotT = 1f - Mathf.Exp(-rotationSpeed * Time.deltaTime);

        // smooth position
        Vector3 desiredPosition = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, desiredPosition, posT);

        // smooth rotation
        Quaternion desiredRotation = GetLookRotation();
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotT);
    }

    private Quaternion GetLookRotation()
    {
        Vector3 dir = (target.position + lookOffset) - transform.position;
        return dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : transform.rotation;
    }

    // jump straight to the player so the camera doesn't fly across the map on spawn
    private void SnapToTarget()
    {
        transform.position = target.position + offset;
        transform.rotation = GetLookRotation();
    }

    private void ClearTarget()
    {
        target = null;
        targetRegistration = null;
    }

    private void FindLocalPlayer()
    {
        if (PlayerRegistry.Instance == null)
            return;

        foreach (Transform player in PlayerRegistry.Instance.Players)
        {
            if (player == null)
                continue;

            PlayerRegistration registration = player.GetComponent<PlayerRegistration>();

            if (registration == null || !registration.IsLocallyControlled)
                continue;

            target = player;
            targetRegistration = registration;
            SnapToTarget();

            NetworkObject netObj = player.GetComponent<NetworkObject>();
            Debug.Log(
                $"CAMERA CONNECTED | " +
                $"Player: {player.name} | " +
                $"Owner: {(netObj != null ? netObj.OwnerClientId.ToString() : "?")}"
            );

            return;
        }
    }
}