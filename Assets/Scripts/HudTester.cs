using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class HudTester : MonoBehaviour
{
    [SerializeField] float holdSeconds = 1.2f;
    [SerializeField] bool showHelp = true;

    bool promptHold;
    float held;
    int exitStep;
    Transform fakeExit;

    void Update()
    {
        var candy = CandyCounter.Instance;
        var shakelight = ShakelightCounter.Instance;
        var banner = AnnouncementBanner.Instance;
        var prompt = InteractPrompt.Instance;

        if (Pressed("space") && candy) candy.Add(1);
        if (Pressed("backspace") && candy) candy.Add(-1);
        if (Pressed("g") && candy) candy.SetCount(0, false);
        if (Pressed("f") && shakelight) shakelight.TryUse();
        if (Pressed("r") && shakelight) shakelight.Recharge(1);

        if (Pressed("c") && CandyPopup.Instance) CandyPopup.Instance.FromScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 1);
        if (Pressed("v") && CandyPopup.Instance) CandyPopup.Instance.FromScreen(MousePosition(), 1);

        if (Pressed("b") && banner) banner.Show("The doors are open! Get out!");
        if (Pressed("n") && banner) banner.Show("Shakelight recharged!", 2f);

        if (Pressed("1") && prompt) { promptHold = false; held = 0f; prompt.Show(null, "Grab candy", "E"); }
        if (Pressed("2") && prompt) { promptHold = true; held = 0f; prompt.Show(null, "Scare ghost", "E", true); }
        if (Pressed("3") && prompt) prompt.Hide();

        if (Pressed("o") || Pressed("y"))
        {
            if (GameOverScreen.IsShowing) GameOverScreen.HideAll();
            else GameOverScreen.ShowNow(win: Pressed("y"));
        }

        if (Pressed("x")) StepExit();
        if (Pressed("l"))
        {
            var popup = FriendLeftPopup.Find();
            if (FriendLeftPopup.IsShowing && popup) popup.Hide(); else FriendLeftPopup.ShowNow();
        }

        if (prompt && prompt.IsShowing && prompt.Target == null)
        {
            if (!promptHold)
            {
                if (Pressed("e")) prompt.Complete();
            }
            else if (Held("e"))
            {
                held += Time.unscaledDeltaTime;
                prompt.SetHold(held / holdSeconds);
                if (held >= holdSeconds) { held = 0f; prompt.Complete(); }
            }
            else if (held > 0f) { held = 0f; prompt.SetHold(0f); }
        }
    }

    // X: off-screen arrow -> door on screen, me waiting 1/2 -> friend waiting -> 2/2 -> off
    void StepExit()
    {
        var ind = ExitIndicator.Instance;
        var cam = Camera.main;
        if (!ind) { Debug.Log("HudTester: no ExitIndicator in this scene (Tools > Prom Fright > 13)."); return; }
        if (!cam) { Debug.Log("HudTester: the exit test needs a camera tagged MainCamera."); return; }
        if (!fakeExit) fakeExit = new GameObject("FakeExit (HudTester)").transform;
        var t = cam.transform;
        exitStep = (exitStep + 1) % 5;
        switch (exitStep)
        {
            case 1: fakeExit.position = t.position + t.right * 40f + t.forward * 5f - Vector3.up * 2.5f; ind.SetTarget(fakeExit); ind.Guide(true); break;
            case 2: fakeExit.position = t.position + t.forward * 12f - Vector3.up * 2.5f; ind.SetPlayersOnExit(1, true); break;
            case 3: ind.SetPlayersOnExit(1, false); break;
            case 4: ind.SetPlayersOnExit(2, true); break;
            default: ind.SetPlayersOnExit(0, false); ind.Guide(false); Destroy(fakeExit.gameObject); break;
        }
    }

    void OnGUI()
    {
        if (!showHelp) return;
        GUI.Label(new Rect(10, 10, 460, 240),
            "HUD TESTER\n" +
            "Space / Backspace: candy +1 / -1   G: reset candy\n" +
            "C: candy popup (center)   V: candy popup at mouse\n" +
            "F: use shakelight   R: recharge\n" +
            "B: exit banner   N: other banner\n" +
            "1: tap prompt   2: hold prompt   3: hide prompt   E: press / hold\n" +
            "O: game over screen   Y: win screen (press again to hide)\n" +
            "X: exit indicator (press repeatedly)   L: friend left");
    }

#if ENABLE_INPUT_SYSTEM
    static UnityEngine.InputSystem.Controls.KeyControl Key(string key)
    {
        var kb = Keyboard.current; if (kb == null) return null;
        switch (key)
        {
            case "space": return kb.spaceKey;
            case "backspace": return kb.backspaceKey;
            case "g": return kb.gKey;
            case "f": return kb.fKey;
            case "r": return kb.rKey;
            case "c": return kb.cKey;
            case "v": return kb.vKey;
            case "b": return kb.bKey;
            case "n": return kb.nKey;
            case "e": return kb.eKey;
            case "o": return kb.oKey;
            case "y": return kb.yKey;
            case "x": return kb.xKey;
            case "l": return kb.lKey;
            case "1": return kb.digit1Key;
            case "2": return kb.digit2Key;
            case "3": return kb.digit3Key;
        }
        return null;
    }

    static bool Pressed(string key) { var k = Key(key); return k != null && k.wasPressedThisFrame; }
    static bool Held(string key) { var k = Key(key); return k != null && k.isPressed; }
    static Vector2 MousePosition() => Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
#else
    static KeyCode Key(string key)
    {
        switch (key)
        {
            case "space": return KeyCode.Space;
            case "backspace": return KeyCode.Backspace;
            case "g": return KeyCode.G;
            case "f": return KeyCode.F;
            case "r": return KeyCode.R;
            case "c": return KeyCode.C;
            case "v": return KeyCode.V;
            case "b": return KeyCode.B;
            case "n": return KeyCode.N;
            case "e": return KeyCode.E;
            case "o": return KeyCode.O;
            case "y": return KeyCode.Y;
            case "x": return KeyCode.X;
            case "l": return KeyCode.L;
            case "1": return KeyCode.Alpha1;
            case "2": return KeyCode.Alpha2;
            case "3": return KeyCode.Alpha3;
        }
        return KeyCode.None;
    }

    static bool Pressed(string key) => Input.GetKeyDown(Key(key));
    static bool Held(string key) => Input.GetKey(Key(key));
    static Vector2 MousePosition() => Input.mousePosition;
#endif
}
