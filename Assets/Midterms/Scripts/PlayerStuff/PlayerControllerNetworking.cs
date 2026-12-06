using UnityEngine;
using Unity.Netcode;
using System.Collections;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerRegistration))]
public class PlayerControllerNetworking : NetworkBehaviour
{
    [Header("Movement Config")]
    [SerializeField] private float baseSpeed;
    [SerializeField] private Transform mainCamera;

    [Header("Gravity")]
    [SerializeField] private float gravity;
    private float verticalVelocity;

    [Header("Stealth Config")]
    [SerializeField] private float stealthMultiplier;
    [SerializeField] private KeyCode stealthKey = KeyCode.LeftControl; // default is lctrl

    [Header("Stealth Camera Zoom")]
    [SerializeField] private float stealthFOV = 45f;      // FOV while sneaking (lower = more zoomed in)
    [SerializeField] private float zoomSmoothTime = 0.15f; // how fast it eases in/out

    private Camera cam;
    private float defaultFOV;
    private float fovVelocity;

    private NetworkVariable<bool> stealthMode = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner
    );

    public bool IsStealthMode => stealthMode.Value;

    [Header("Light Powerup")]
    [SerializeField] private KeyCode lightKey = KeyCode.E; // default is e
    [SerializeField] private float lightRange;

    private NetworkVariable<int> lightCharges = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public int LightCharges => lightCharges.Value;

    [Header("Sounds Config")]
    [SerializeField] private float soundRadius;
    [SerializeField] private float footstepInterval;
    [SerializeField] private LayerMask enemyLayers;

    private float footstepTimer;

    private NetworkVariable<bool> isTrapped = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public bool IsTrapped => isTrapped.Value;

    private CharacterController controller;


    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        cam = Camera.main;
        mainCamera = cam.transform;
        defaultFOV = cam.fieldOfView;
    }

    private IEnumerator InitializeController()
    {
        yield return null;

        if (!IsSpawned || !IsOwner)
            yield break;

        controller.enabled = true;
    }

    public override void OnGainedOwnership()
    {
        controller.enabled = true;
    }

    public override void OnLostOwnership()
    {
        controller.enabled = false;
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner || !controller.enabled)
            return;

        // stop movement when being haunted
        if (isTrapped.Value)
        {
            footstepTimer = 0f;
            return;
        }

        if (Input.GetKeyDown(lightKey) && lightCharges.Value > 0)
        {
            UseLightServerRpc();
        }

        // go to stealth mode mama
        stealthMode.Value = Input.GetKey(stealthKey);

        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector3 input = new Vector3(horizontal, 0f, vertical);
        input = Vector3.ClampMagnitude(input, 1f);

        Vector3 moveDirection;

        if (mainCamera != null)
        {
            Vector3 forward = mainCamera.forward;
            Vector3 right = mainCamera.right;

            forward.y = 0f;
            right.y = 0f;

            forward.Normalize();
            right.Normalize();

            moveDirection = forward * input.z + right * input.x;
            moveDirection = Vector3.ClampMagnitude(moveDirection, 1f);
        }
        else
        {
            // fallback
            moveDirection = input;
        }

        float speed = stealthMode.Value ? baseSpeed * stealthMultiplier : baseSpeed;

        Vector3 horizontalMovement = moveDirection * speed;

        // grav
        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalMovement = horizontalMovement;
        finalMovement.y = verticalVelocity;

        controller.Move(finalMovement * Time.deltaTime);

        footstepTimer += Time.deltaTime;

        bool isMoving = input.sqrMagnitude > 0.01f;

        if (!isMoving)
        {
            footstepTimer = 0f;
            return;
        }

        if (!stealthMode.Value)
        {
            if (footstepTimer >= footstepInterval)
            {
                MakeFootstepSounds();
            }
        }
    }

    // camera stuff runs after movement so it doesn't jitter
    private void LateUpdate()
    {
        // only the local player's instance touches the camera
        if (!IsSpawned || !IsOwner || cam == null)
            return;

        // zoom back out if trapped, even if ctrl is still held
        bool sneaking = stealthMode.Value && !isTrapped.Value;
        float targetFOV = sneaking ? stealthFOV : defaultFOV;

        cam.fieldOfView = Mathf.SmoothDamp(cam.fieldOfView, targetFOV, ref fovVelocity, zoomSmoothTime);
    }

    private void OnLightChargesChanged(int previous, int current)
    {
        if (IsOwner)
            ItemManager.Instance?.UpdateLightUI(current);
    }

    private void MakeFootstepSounds()
    {
        footstepTimer = 0f;
        EmitFootstepServerRpc();

        // dont forget to remove
        Debug.Log("sound made auhh.");
    }

    // server side stuff
    public void SetTrappedServer(bool trapped)
    {
        if (!IsServer)
            return;

        isTrapped.Value = trapped;
    }

    public void AddLightChargeServer()
    {
        if (!IsServer)
            return;

        lightCharges.Value++;
    }

    /*
    =================
    NETWORKING STUFF
    =================
    */

    public override void OnNetworkSpawn()
    {
        controller.enabled = false;

        lightCharges.OnValueChanged += OnLightChargesChanged;

        if (IsOwner)
        {
            ItemManager.Instance?.UpdateLightUI(lightCharges.Value);
            StartCoroutine(InitializeController());
        }
    }

    // likely a temporary way to kill the ghosts;
    // in the case that this game gets developed further
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void UseLightServerRpc()
    {
        // if no charges cant use
        if (!IsSpawned || lightCharges.Value <= 0)
            return;

        Collider[] nearbyColliders = Physics.OverlapSphere(transform.position, lightRange, enemyLayers);

        EnemyAINetworking closestEnemy = null;
        float closestDistance = float.MaxValue;

        // in case there are multiple enemies
        foreach (Collider col in nearbyColliders)
        {
            EnemyAINetworking enemy = col.GetComponentInParent<EnemyAINetworking>();

            if (enemy == null || !enemy.IsSpawned)
                continue;

            float distance = Vector3.Distance(transform.position, enemy.transform.position);

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestEnemy = enemy;
            }
        }

        // in case we want the player to keep the charge
        // if there's no nearby ghost... but the player can
        // miss.. not my fault..
        if (closestEnemy == null)
            return;

        lightCharges.Value--;

        closestEnemy.TakeDamageServer(OwnerClientId);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void EmitFootstepServerRpc()
    {
        SoundManagerNetworking.EmitSound(transform.position, soundRadius, enemyLayers);
    }

    public override void OnNetworkDespawn()
    {
        lightCharges.OnValueChanged -= OnLightChargesChanged;

        if (IsOwner && cam != null)
            cam.fieldOfView = defaultFOV;
    }
}