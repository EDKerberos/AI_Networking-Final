using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class HauntFeedTester : MonoBehaviour
{
    [Tooltip("Face sprites for players 1-4, e.g. face_jock_border, face_nerd_border, ...")]
    [SerializeField] Sprite[] faces = new Sprite[4];
    [SerializeField] string[] names = { "Player 1", "Player 2", "Player 3", "Player 4" };
    [SerializeField] float hauntSeconds = 15f;

    void Start()
    {
        if (HauntFeed.Instance == null)
            Debug.LogWarning("HauntFeedTester: no HauntFeed in the scene. Add the HauntFeed script to your side feed container.");
        else
            HauntFeed.Instance.PlayerSpooked += id => Debug.Log($"HauntFeedTester: player {id} got spooked (not saved in time).");
    }

    void Update()
    {
        for (int i = 0; i < 4; i++)
        {
            if (!NumberPressed(i + 1)) continue;
            if (ShiftHeld()) Rescue(i);
            else Haunt(i);
        }
        if (KeyPressedC()) Clear();
    }

    void Haunt(int i)
    {
        if (HauntFeed.Instance == null) return;
        HauntFeed.Instance.ShowHaunt(i + 1, Name(i), i < faces.Length ? faces[i] : null, hauntSeconds);
        Debug.Log($"HauntFeedTester: haunting {Name(i)}");
    }

    void Rescue(int i)
    {
        if (HauntFeed.Instance == null) return;
        HauntFeed.Instance.Rescue(i + 1);
        Debug.Log($"HauntFeedTester: rescued {Name(i)}");
    }

    void Clear() { if (HauntFeed.Instance != null) HauntFeed.Instance.ClearAll(); }

    string Name(int i) => i < names.Length ? names[i] : $"Player {i + 1}";

    [ContextMenu("Test: haunt player 1")] void H1() => Haunt(0);
    [ContextMenu("Test: haunt player 2")] void H2() => Haunt(1);
    [ContextMenu("Test: rescue player 1")] void R1() => Rescue(0);
    [ContextMenu("Test: clear feed")] void C() => Clear();

#if ENABLE_INPUT_SYSTEM
    static bool NumberPressed(int n)
    {
        var kb = Keyboard.current; if (kb == null) return false;
        Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
        Key[] pad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4 };
        return kb[keys[n - 1]].wasPressedThisFrame || kb[pad[n - 1]].wasPressedThisFrame;
    }
    static bool ShiftHeld() { var kb = Keyboard.current; return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed); }
    static bool KeyPressedC() { var kb = Keyboard.current; return kb != null && kb.cKey.wasPressedThisFrame; }
#else
    static bool NumberPressed(int n) => Input.GetKeyDown(KeyCode.Alpha0 + n) || Input.GetKeyDown(KeyCode.Keypad0 + n);
    static bool ShiftHeld() => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    static bool KeyPressedC() => Input.GetKeyDown(KeyCode.C);
#endif
}
