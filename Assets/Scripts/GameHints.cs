using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameHints : MonoBehaviour
{
    public static GameHints Instance { get; private set; }

    [Serializable]
    public class TimedHint
    {
        [Tooltip("Seconds after the round starts.")]
        public float afterSeconds;
        [TextArea(1, 3)] public string text;
        public Sprite icon;
        public TimedHint() { }
        public TimedHint(float seconds, string text) { afterSeconds = seconds; this.text = text; }
    }

    [Header("Hints over time")]
    [Tooltip("{goal} becomes the Candy Counter's goal.")]
    [SerializeField] List<TimedHint> timedHints = new List<TimedHint>
    {
        new TimedHint(1.5f, "Collect {goal} candies together!"),
        new TimedHint(30f, "Ghosts hear footsteps. Hold Left Ctrl to sneak!"),
    };

    [Header("Hints when something happens (shown once)")]
    [Tooltip("{name} becomes the haunted friend's name.")]
    [SerializeField] string firstHaunt = "{name} is being haunted! Shine your shakelight at the ghost (E)!";
    [SerializeField] Sprite firstHauntIcon;
    [SerializeField] string noShakelightUses = "No shakelight uses left!";
    [SerializeField] Sprite noShakelightIcon;

    [Header("Look")]
    [SerializeField] float hintSeconds = 2.5f;
    [SerializeField] AudioClip hintSfx;

    [Header("When")]
    [Tooltip("On: each hint shows only once ever on this computer. Off: once per round.")]
    [SerializeField] bool rememberAcrossGames;
    [Tooltip("Turn off to disable all hints (e.g. for a 'Hints' option in Settings).")]
    [SerializeField] bool hintsOn = true;

    const string Prefix = "hint.";
    readonly HashSet<string> shown = new HashSet<string>();
    HauntFeed feed;
    ShakelightCounter shakelight;

    public bool HintsOn { get => hintsOn; set => hintsOn = value; }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start()
    {
        feed = HauntFeed.Instance;
        if (feed) feed.HauntStarted += OnHaunt;
        shakelight = ShakelightCounter.Instance;
        if (shakelight) shakelight.OnUsesChanged += OnUses;
        for (int i = 0; i < timedHints.Count; i++) StartCoroutine(ShowLater(i));
    }

    void OnDestroy()
    {
        if (feed) feed.HauntStarted -= OnHaunt;
        if (shakelight) shakelight.OnUsesChanged -= OnUses;
        if (Instance == this) Instance = null;
    }

    IEnumerator ShowLater(int index)
    {
        var hint = timedHints[index];
        if (hint == null || string.IsNullOrEmpty(hint.text)) yield break;
        yield return new WaitForSeconds(hint.afterSeconds);
        ShowOnce("timed." + index, hint.text, hint.icon);
    }

    void OnHaunt(int playerId, string displayName) =>
        ShowOnce("haunt", firstHaunt.Replace("{name}", string.IsNullOrEmpty(displayName) ? "A friend" : displayName), firstHauntIcon);

    void OnUses(int uses)
    {
        if (uses == 0) ShowOnce("noUses", noShakelightUses, noShakelightIcon);
    }

    public bool ShowOnce(string key, string text, Sprite icon = null)
    {
        if (!hintsOn || string.IsNullOrEmpty(text) || WasShown(key)) return false;
        MarkShown(key);
        Show(text, icon);
        return true;
    }

    public void Show(string text, Sprite icon = null)
    {
        var banner = AnnouncementBanner.Instance;
        if (!banner) { Debug.Log("Hint: " + text, this); return; }
        var counter = CandyCounter.Instance;
        if (counter) text = text.Replace("{goal}", counter.Goal.ToString());
        banner.Show(text, hintSeconds, hintSfx, icon);
    }

    bool WasShown(string key) => shown.Contains(key) || (rememberAcrossGames && PlayerPrefs.GetInt(Prefix + key, 0) == 1);

    void MarkShown(string key)
    {
        shown.Add(key);
        if (rememberAcrossGames) { PlayerPrefs.SetInt(Prefix + key, 1); PlayerPrefs.Save(); }
    }

#if UNITY_EDITOR
    void Reset() => FillDefaultIcons();

    [ContextMenu("Fill default icons")]
    void FillDefaultIcons()
    {
        UnityEditor.Undo.RecordObject(this, "Fill hint icons");
        if (timedHints.Count > 0 && !timedHints[0].icon) timedHints[0].icon = FindSprite("icon_candy_border");
        if (timedHints.Count > 1 && !timedHints[1].icon) timedHints[1].icon = FindSprite("icon_footsteps_quiet_border");
        if (!firstHauntIcon) firstHauntIcon = FindSprite("ghost");
        if (!noShakelightIcon) noShakelightIcon = FindSprite("icon_shakelight_border");
        UnityEditor.EditorUtility.SetDirty(this);
    }

    static Sprite FindSprite(string fileName)
    {
        string best = null;
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets(fileName + " t:Sprite"))
        {
            var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != fileName) continue;
            if (best == null || path.Contains("UI UPDATED")) best = path;
        }
        return best != null ? UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(best) : null;
    }
#endif

    [ContextMenu("Forget shown hints")]
    public void ForgetShown()
    {
        foreach (var k in new[] { "haunt", "noUses" }) PlayerPrefs.DeleteKey(Prefix + k);
        for (int i = 0; i < timedHints.Count; i++) PlayerPrefs.DeleteKey(Prefix + "timed." + i);
        shown.Clear();
    }
}
