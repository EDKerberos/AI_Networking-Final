using UnityEngine;
using Unity.Netcode;
using TMPro;

public class ItemManager : NetworkBehaviour
{
    public static ItemManager Instance { get; private set; }

    private NetworkVariable<int> candyCount = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    [Header("UI")]
    [Tooltip("Optional. Leave empty to use CandyCounter.Instance.")]
    [SerializeField] private CandyCounter candyCounter;
    [Tooltip("Optional. Leave empty to use ShakelightCounter.Instance.")]
    [SerializeField] private ShakelightCounter shakelightCounter;
    [Tooltip("Optional fallback if there's no CandyCounter in the scene.")]
    [SerializeField] private TMP_Text candyCountText;
    [Tooltip("Optional fallback if there's no ShakelightCounter in the scene.")]
    [SerializeField] private TMP_Text lightChargeText;

    public int CandyCount => candyCount.Value;

    private CandyCounter Counter => candyCounter != null ? candyCounter : CandyCounter.Instance;
    private ShakelightCounter Shakelight => shakelightCounter != null ? shakelightCounter : ShakelightCounter.Instance;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void AddCandy()
    {
        if (IsServer)
        {
            candyCount.Value++;
        }
        else
        {
            AddCandyServerRpc();
        }
    }

    private void OnCandyCountChanged(int previousValue, int newValue)
    {
        UpdateCandyUI(newValue, animate: true);
    }

    private void UpdateCandyUI(int amount, bool animate)
    {
        if (Counter != null)
        {
            Counter.SetCount(amount, animate);
        }
        else if (candyCountText != null)
        {
            candyCountText.text = "Candies: " + amount;
        }
    }

    public void UpdateLightUI(int amount, bool animate = true)
    {
        if (Shakelight != null)
        {
            // going down plays the "use" pop + flash, going up plays the recharge pop
            Shakelight.SetUses(amount, animate);
        }
        else if (lightChargeText != null)
        {
            lightChargeText.text = "Shakelight Uses: " + amount;
        }
    }

    // pressing E with no charges -> shake + empty sound
    public void PlayLightEmpty()
    {
        if (Shakelight != null && Shakelight.Uses <= 0)
            Shakelight.TryUse();
    }

    /*
    =================
    NETWORKING STUFF
    =================
    */

    public override void OnNetworkSpawn()
    {
        candyCount.OnValueChanged += OnCandyCountChanged;

        // no pop/sound on join, just show the current number
        UpdateCandyUI(candyCount.Value, animate: false);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void AddCandyServerRpc()
    {
        candyCount.Value++;
    }

    public override void OnNetworkDespawn()
    {
        candyCount.OnValueChanged -= OnCandyCountChanged;
    }
}