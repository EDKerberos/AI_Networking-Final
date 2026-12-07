using System.Linq;
using DG.Tweening;
using TMPro;
using UnityEngine;

// Exit door marker for a 2-player escape:
//  - door visible on screen: a bobbing door marker floats over it (only after the doors open, or while someone is on the pad)
//    plus a bubble: "Waiting for your friend... 1/2" / "Your friend is waiting at the exit!"
//  - door off screen (or behind the camera): an arrow at the screen edge points toward it (if Edge Arrow is on).
// Networking calls SetPlayersOnExit(count, iAmOnIt). Everything else is automatic.
public class ExitIndicator : MonoBehaviour
{
    public static ExitIndicator Instance { get; private set; }

    [Header("Target")]
    [Tooltip("The exit / win pad. Found automatically (an object with a 'WinPad' script, or named 'WinPad' / 'Exit').")]
    [SerializeField] Transform exit;
    [Tooltip("How far above the exit's pivot the marker floats (world units).")]
    [SerializeField] Vector3 worldOffset = new Vector3(0f, 2.5f, 0f);

    [Header("Parts")]
    [SerializeField] RectTransform marker;
    [SerializeField] RectTransform markerIcon;
    [SerializeField] RectTransform bubble;
    [SerializeField] TMP_Text bubbleText;
    [SerializeField] RectTransform edgeArrow;
    [SerializeField] RectTransform pointer;

    [Header("Behaviour")]
    [Tooltip("Off: no arrow at the screen edge, only the marker over the door when it's visible.")]
    [SerializeField] bool useEdgeArrow = true;
    [Tooltip("Show the door marker/arrow by itself once the Candy Counter reaches its goal.")]
    [SerializeField] bool showWhenGoalReached = true;
    [SerializeField] float edgeMargin = 80f;
    [SerializeField] int maxPlayers = 2;

    [Header("Words")]
    [SerializeField] string waitingForFriend = "Waiting for your friend... {n}/{max}";
    [SerializeField] string friendIsWaiting = "Your friend is waiting at the exit!";
    [SerializeField] string bothHere = "Escaping!";

    [Header("Sound")]
    [SerializeField] AudioClip friendArrivedSfx;

    public bool Guiding { get; private set; }
    public int PlayersOnExit { get; private set; }
    public bool IAmOnExit { get; private set; }

    RectTransform area;
    Canvas canvas;
    CandyCounter counter;
    float nextSearch;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        area = (RectTransform)transform;
        canvas = GetComponentInParent<Canvas>();
        Show(marker, false); Show(bubble, false); Show(edgeArrow, false);
        if (markerIcon)
            markerIcon.DOAnchorPosY(markerIcon.anchoredPosition.y + 10f, 0.7f).SetEase(Ease.InOutSine)
                      .SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
    }

    void Start()
    {
        counter = CandyCounter.Instance;
        if (counter && showWhenGoalReached)
        {
            counter.OnGoalReached += OnGoal;
            if (counter.GoalReached) Guiding = true;
        }
    }

    void OnDestroy()
    {
        if (counter) counter.OnGoalReached -= OnGoal;
        if (Instance == this) Instance = null;
    }

    void OnGoal() => Guide(true);

    // ---------------------------------------------------------------- API

    public void SetTarget(Transform exitTransform) => exit = exitTransform;

    /// <summary>Show/hide the door marker and edge arrow (it turns on by itself when the candy goal is reached).</summary>
    public void Guide(bool on)
    {
        bool was = Guiding;
        Guiding = on;
        if (on && !was && edgeArrow) edgeArrow.DOPunchScale(Vector3.one * 0.35f, 0.5f, 6, 0.6f).SetLink(gameObject);
    }

    /// <summary>How many players stand on the exit pad, and whether the local player is one of them.</summary>
    public void SetPlayersOnExit(int count, bool iAmOnIt)
    {
        count = Mathf.Clamp(count, 0, maxPlayers);
        bool friendJustArrived = count > PlayersOnExit && !iAmOnIt;
        bool changed = count != PlayersOnExit || iAmOnIt != IAmOnExit;
        PlayersOnExit = count; IAmOnExit = iAmOnIt;
        if (!changed) return;

        if (bubbleText)
        {
            if (count >= maxPlayers) bubbleText.text = bothHere;
            else if (iAmOnIt) bubbleText.text = waitingForFriend.Replace("{n}", count.ToString()).Replace("{max}", maxPlayers.ToString());
            else bubbleText.text = friendIsWaiting;
        }
        if (bubble && count > 0)
        {
            bubble.DOKill(true);
            bubble.localScale = Vector3.one * 0.7f;
            bubble.DOScale(1f, 0.3f).SetEase(Ease.OutBack, 2.5f).SetLink(gameObject);
        }
        if (friendJustArrived)
        {
            AudioManager.PlaySfx(friendArrivedSfx);
            if (edgeArrow) edgeArrow.DOPunchScale(Vector3.one * 0.35f, 0.5f, 6, 0.6f).SetLink(gameObject);
        }
    }

    // ---------------------------------------------------------------- per frame

    void LateUpdate()
    {
        if (!exit && Time.unscaledTime >= nextSearch) { nextSearch = Time.unscaledTime + 1f; exit = FindExit(); }
        var cam = Camera.main;
        bool active = exit && cam && (Guiding || PlayersOnExit > 0) && !GameOverScreen.IsShowing && !FriendLeftPopup.IsShowing;
        if (!active) { Show(marker, false); Show(bubble, false); Show(edgeArrow, false); return; }

        Vector3 sp = cam.WorldToScreenPoint(exit.position + worldOffset);
        bool behind = sp.z < 0f;
        bool onScreen = !behind && sp.x >= 0 && sp.x <= Screen.width && sp.y >= 0 && sp.y <= Screen.height;
        var uiCam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        Show(marker, onScreen);
        Show(bubble, onScreen && PlayersOnExit > 0);
        Show(edgeArrow, !onScreen && useEdgeArrow);

        if (onScreen)
        {
            if (marker && RectTransformUtility.ScreenPointToLocalPointInRectangle(area, sp, uiCam, out var local))
                marker.anchoredPosition = local;
            return;
        }
        if (!edgeArrow || !useEdgeArrow) return;

        // Direction from the screen centre toward the exit (flipped when it's behind the camera).
        var centre = new Vector2(Screen.width, Screen.height) * 0.5f;
        var dir = new Vector2(sp.x, sp.y) - centre;
        if (behind) dir = -dir;
        if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;

        float scale = canvas ? canvas.scaleFactor : 1f;
        float m = edgeMargin * scale;
        var half = centre - new Vector2(m, m);
        float k = Mathf.Min(Mathf.Abs(half.x / (dir.x == 0 ? 0.0001f : dir.x)), Mathf.Abs(half.y / (dir.y == 0 ? 0.0001f : dir.y)));
        var edge = centre + dir * k;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, edge, uiCam, out var arrowLocal))
            edgeArrow.anchoredPosition = arrowLocal;
        if (pointer) pointer.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
    }

    static Transform FindExit()
    {
#if UNITY_2023_1_OR_NEWER
        var all = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
#else
        var all = FindObjectsOfType<MonoBehaviour>();
#endif
        var pad = all.FirstOrDefault(b => b && b.GetType().Name == "WinPad");
        if (pad) return pad.transform;
        var go = GameObject.Find("WinPad") ?? GameObject.Find("Exit");
        return go ? go.transform : null;
    }

    static void Show(RectTransform rt, bool on)
    {
        if (rt && rt.gameObject.activeSelf != on) rt.gameObject.SetActive(on);
    }

    [ContextMenu("Test: guide on")] void TestGuide() => Guide(true);
    [ContextMenu("Test: me on exit (1/2)")] void TestMe() => SetPlayersOnExit(1, true);
    [ContextMenu("Test: friend on exit (1/2)")] void TestFriend() => SetPlayersOnExit(1, false);
    [ContextMenu("Test: both (2/2)")] void TestBoth() => SetPlayersOnExit(2, true);
}
