using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PromptTrigger : MonoBehaviour
{
    [Header("Prompt")]
    [SerializeField] string action = "Grab candy";
    [SerializeField] KeyCode key = KeyCode.E;
    [Tooltip("Text on the key. Leave empty to use the key's name.")]
    [SerializeField] string keyLabel = "";
    [Tooltip("Where the prompt floats. Leave empty to use this object.")]
    [SerializeField] Transform promptPoint;

    [Header("Hold")]
    [Tooltip("On: the key must be held down while the ring fills.")]
    [SerializeField] bool hold;
    [SerializeField] float holdSeconds = 1f;

    [Header("Who can use it")]
    [Tooltip("Only objects with this tag show the prompt. Leave empty to allow anything.")]
    [SerializeField] string playerTag = "Player";
    [Tooltip("On: works once, then the prompt stops showing.")]
    [SerializeField] bool oneUse = true;

    [Header("What happens")]
    public UnityEvent onInteract;

    int inside;
    float held;
    bool used;
#if ENABLE_INPUT_SYSTEM
    Key inputKey;
    bool hasInputKey;
#endif

    Transform Point => promptPoint ? promptPoint : transform;
    string Label => string.IsNullOrEmpty(keyLabel) ? key.ToString() : keyLabel;
    bool IsMine => InteractPrompt.Instance && InteractPrompt.Instance.IsShowing && InteractPrompt.Instance.Target == Point;

    void Awake()
    {
#if ENABLE_INPUT_SYSTEM
        hasInputKey = System.Enum.TryParse(key.ToString(), out inputKey);
#endif
    }

    void OnTriggerEnter(Collider other) => Enter(other.gameObject, other.attachedRigidbody ? other.attachedRigidbody.gameObject : null);
    void OnTriggerExit(Collider other) => Exit(other.gameObject, other.attachedRigidbody ? other.attachedRigidbody.gameObject : null);
    void OnTriggerEnter2D(Collider2D other) => Enter(other.gameObject, other.attachedRigidbody ? other.attachedRigidbody.gameObject : null);
    void OnTriggerExit2D(Collider2D other) => Exit(other.gameObject, other.attachedRigidbody ? other.attachedRigidbody.gameObject : null);

    bool IsPlayer(GameObject go, GameObject body) =>
        string.IsNullOrEmpty(playerTag) || go.tag == playerTag || (body && body.tag == playerTag);

    void Enter(GameObject go, GameObject body)
    {
        if (!IsPlayer(go, body)) return;
        inside++;
        if (inside == 1) ShowPrompt();
    }

    void Exit(GameObject go, GameObject body)
    {
        if (!IsPlayer(go, body)) return;
        inside = Mathf.Max(0, inside - 1);
        if (inside == 0) { held = 0f; if (InteractPrompt.Instance) InteractPrompt.Instance.Hide(Point); }
    }

    void OnDisable()
    {
        inside = 0; held = 0f;
        CancelInvoke();
        if (InteractPrompt.Instance) InteractPrompt.Instance.Hide(Point);
    }

    void ShowPrompt()
    {
        if (used || inside <= 0 || !isActiveAndEnabled) return;
        held = 0f;
        if (InteractPrompt.Instance) InteractPrompt.Instance.Show(Point, action, Label, hold);
    }

    void Update()
    {
        if (inside <= 0 || used) return;
        var p = InteractPrompt.Instance;
        if (p && !p.IsShowing && !IsInvoking(nameof(ShowPrompt))) ShowPrompt();
        if (p && !IsMine) return;

        if (hold)
        {
            if (KeyHeld())
            {
                held += Time.deltaTime;
                if (InteractPrompt.Instance) InteractPrompt.Instance.SetHold(held / Mathf.Max(0.01f, holdSeconds));
                if (held >= holdSeconds) Fire();
            }
            else if (held > 0f)
            {
                held = 0f;
                if (InteractPrompt.Instance) InteractPrompt.Instance.SetHold(0f);
            }
        }
        else if (KeyDown()) Fire();
    }

    void Fire()
    {
        held = 0f;
        if (oneUse) used = true;
        if (InteractPrompt.Instance) InteractPrompt.Instance.Complete(Point);
        onInteract.Invoke();
        if (!oneUse) Invoke(nameof(ShowPrompt), 0.45f);
    }

    public void ResetUse() { used = false; ShowPrompt(); }

#if ENABLE_INPUT_SYSTEM
    bool KeyDown() => hasInputKey && Keyboard.current != null && Keyboard.current[inputKey].wasPressedThisFrame;
    bool KeyHeld() => hasInputKey && Keyboard.current != null && Keyboard.current[inputKey].isPressed;
#else
    bool KeyDown() => Input.GetKeyDown(key);
    bool KeyHeld() => Input.GetKey(key);
#endif
}
