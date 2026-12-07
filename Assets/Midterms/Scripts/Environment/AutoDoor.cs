using DG.Tweening;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

public class AutoDoor : NetworkBehaviour
{
    public enum DoorMotion { Slide, Swing }

    #region Variables
    private NetworkVariable<bool> DoorOpen = new NetworkVariable<bool>();

    [Header("Door Parts")]
    public Transform doorTransform;
    public Collider doorCollider;
    public NavMeshObstacle doorNavMeshObstacle;

    [Header("Animation")]
    public DoorMotion motion = DoorMotion.Slide;
    public Vector3 slideOffset = new Vector3(2f, 0f, 0f);
    public Vector3 swingAngle = new Vector3(0f, 90f, 0f);
    public float openDuration = 0.4f;
    public float closeDuration = 0.5f;
    public Ease openEase = Ease.OutBack;
    public Ease closeEase = Ease.InOutQuad;

    [Header("Sounds")]
    public AudioClip openSfx;
    public AudioClip closeSfx;

    [Space]
    [Header("Player Detection Sphere")]
    public Vector3 center;
    public float radius = 5f;
    public float closeDelay = 0.5f;

    private Vector3 closedLocalPos;
    private Quaternion closedLocalRot;
    private Sequence doorSequence;
    private float lastSeenTime;
    #endregion

    private void Awake()
    {
        if (doorTransform == null)
            doorTransform = transform;

        closedLocalPos = doorTransform.localPosition;
        closedLocalRot = doorTransform.localRotation;
    }

    public override void OnNetworkSpawn()
    {
        DoorOpen.OnValueChanged += OnStateChanged;
        SnapToState(DoorOpen.Value);
    }

    public override void OnNetworkDespawn()
    {
        DoorOpen.OnValueChanged -= OnStateChanged;
        doorSequence?.Kill();
    }

    private void OnStateChanged(bool previous, bool current)
    {
        if (current) OpenDoor();
        else CloseDoor();
    }

    private void OpenDoor()
    {
        doorSequence?.Kill();

        doorSequence = DOTween.Sequence()
            .AppendCallback(() =>
            {
                SetBlocking(false);
                AudioManager.PlaySfx(openSfx);
            })
            .Append(MoveTween(true, openDuration, openEase))
            .SetLink(gameObject);
    }

    private void CloseDoor()
    {
        doorSequence?.Kill();

        doorSequence = DOTween.Sequence()
            .AppendCallback(() =>
            {
                if (doorNavMeshObstacle != null) doorNavMeshObstacle.enabled = true;
                AudioManager.PlaySfx(closeSfx);
            })
            .Append(MoveTween(false, closeDuration, closeEase))
            .AppendCallback(() => SetBlocking(true))
            .SetLink(gameObject);
    }

    private Tween MoveTween(bool open, float duration, Ease ease)
    {
        if (motion == DoorMotion.Slide)
        {
            Vector3 target = open ? closedLocalPos + slideOffset : closedLocalPos;
            return doorTransform.DOLocalMove(target, duration).SetEase(ease);
        }
        else
        {
            Quaternion target = open ? closedLocalRot * Quaternion.Euler(swingAngle) : closedLocalRot;
            return doorTransform.DOLocalRotateQuaternion(target, duration).SetEase(ease);
        }
    }

    // late joiners: no animation, no sound
    private void SnapToState(bool open)
    {
        if (motion == DoorMotion.Slide)
            doorTransform.localPosition = open ? closedLocalPos + slideOffset : closedLocalPos;
        else
            doorTransform.localRotation = open ? closedLocalRot * Quaternion.Euler(swingAngle) : closedLocalRot;

        SetBlocking(!open);
    }

    private void SetBlocking(bool blocking)
    {
        if (doorCollider != null) doorCollider.enabled = blocking;
        if (doorNavMeshObstacle != null) doorNavMeshObstacle.enabled = blocking;
    }

    void Update()
    {
        if (!IsServer) return;

        bool playerNearby = false;
        var hits = Physics.OverlapSphere(transform.position + center, radius);
        foreach (var hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                playerNearby = true;
                break;
            }
        }

        if (playerNearby)
        {
            lastSeenTime = Time.time;
            if (!DoorOpen.Value) DoorOpen.Value = true;
        }
        else if (DoorOpen.Value && Time.time - lastSeenTime >= closeDelay)
        {
            DoorOpen.Value = false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + center, radius);
    }
}