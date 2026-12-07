using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class SettingsMenu : MonoBehaviour
{
    public static SettingsMenu Current { get; private set; }

    [Header("Panel")]
    [SerializeField] RectTransform panel;
    [Tooltip("Optional dark overlay behind the panel (Image + CanvasGroup).")]
    [SerializeField] CanvasGroup dim;
    [Tooltip("Tick in the Start Menu. Untick in the game scene, where the pause menu already dims the screen.")]
    [SerializeField] bool useDim = true;
    [SerializeField] Button[] openButtons;
    [SerializeField] GameObject[] hideWhileOpen;

    [Header("Controls")]
    [SerializeField] Slider masterSlider;
    [SerializeField] Slider musicSlider;
    [SerializeField] Slider sfxSlider;
    [SerializeField] TMP_Text masterValue;
    [SerializeField] TMP_Text musicValue;
    [SerializeField] TMP_Text sfxValue;
    [SerializeField] Toggle fullscreenToggle;
    [SerializeField] Button resetButton;
    [SerializeField] Button backButton;

    [Header("Audio Mixer (optional, recommended)")]
    [SerializeField] AudioMixer mixer;
    [SerializeField] string masterParam = "MasterVolume";
    [SerializeField] string musicParam = "MusicVolume";
    [SerializeField] string sfxParam = "SFXVolume";

    [Header("Animation")]
    [SerializeField] float openTime = 0.3f;
    [SerializeField] float closeTime = 0.2f;
    [SerializeField] float popBounce = 2f;

    public bool IsOpen { get; private set; }

    Vector3 panelScale = Vector3.one;
    readonly System.Collections.Generic.Dictionary<GameObject, Vector3> hiddenScales =
        new System.Collections.Generic.Dictionary<GameObject, Vector3>();

    void Awake()
    {
        if (panel) panelScale = panel.localScale == Vector3.zero ? Vector3.one : panel.localScale;
        if (mixer) GameSettings.UseMixer(mixer, masterParam, musicParam, sfxParam);

        foreach (var b in openButtons) if (b) b.onClick.AddListener(Open);
        if (backButton) backButton.onClick.AddListener(Close);
        if (resetButton) resetButton.onClick.AddListener(() => { GameSettings.ResetToDefaults(); RefreshControls(); });

        SetupSlider(masterSlider, GameSettings.SetMaster, masterValue);
        SetupSlider(musicSlider, GameSettings.SetMusic, musicValue);
        SetupSlider(sfxSlider, GameSettings.SetSfx, sfxValue);
        if (fullscreenToggle) fullscreenToggle.onValueChanged.AddListener(GameSettings.SetFullscreen);

        if (panel) { panel.localScale = Vector3.zero; panel.gameObject.SetActive(false); }
        HideDim();
    }

    bool DimOn => dim && useDim;

    void HideDim()
    {
        if (!dim) return;
        dim.alpha = 0f;
        dim.blocksRaycasts = false;
        if (dim.gameObject != gameObject) dim.gameObject.SetActive(false);
    }

    void SetupSlider(Slider s, System.Action<float> apply, TMP_Text label)
    {
        if (!s) return;
        s.minValue = 0f; s.maxValue = 1f; s.wholeNumbers = false;
        s.onValueChanged.AddListener(v => { apply(v); SetLabel(label, v); });
    }

    static void SetLabel(TMP_Text label, float v) { if (label) label.text = Mathf.RoundToInt(v * 100f) + "%"; }

    void RefreshControls()
    {
        if (masterSlider) masterSlider.SetValueWithoutNotify(GameSettings.Master);
        if (musicSlider) musicSlider.SetValueWithoutNotify(GameSettings.Music);
        if (sfxSlider) sfxSlider.SetValueWithoutNotify(GameSettings.Sfx);
        if (fullscreenToggle) fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
        SetLabel(masterValue, GameSettings.Master);
        SetLabel(musicValue, GameSettings.Music);
        SetLabel(sfxValue, GameSettings.Sfx);
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        Current = this;
        RefreshControls();
        foreach (var go in hideWhileOpen)
        {
            if (!go) continue;
            if (!hiddenScales.ContainsKey(go)) hiddenScales[go] = go.transform.localScale;
            go.SetActive(false);
        }

        DOTween.Kill(this);
        if (DimOn)
        {
            dim.gameObject.SetActive(true);
            dim.alpha = 0f;
            dim.blocksRaycasts = true;
            dim.DOFade(1f, openTime * 0.7f).SetId(this).SetUpdate(true).SetLink(gameObject);
        }
        panel.gameObject.SetActive(true);
        panel.localScale = Vector3.zero;
        panel.DOScale(panelScale, openTime).SetEase(Ease.OutBack, popBounce).SetId(this).SetUpdate(true).SetLink(gameObject);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (Current == this) Current = null;
        GameSettings.Save();

        DOTween.Kill(this);
        if (DimOn)
        {
            dim.blocksRaycasts = false;
            dim.DOFade(0f, closeTime).SetId(this).SetUpdate(true).SetLink(gameObject);
        }
        panel.DOScale(0f, closeTime).SetEase(Ease.InBack).SetId(this).SetUpdate(true).SetLink(gameObject)
             .OnComplete(() =>
             {
                 panel.gameObject.SetActive(false);
                 HideDim();
                 ShowHidden(pop: true);
             });
    }

    public void CloseInstant()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (Current == this) Current = null;
        GameSettings.Save();
        DOTween.Kill(this);
        panel.localScale = Vector3.zero;
        panel.gameObject.SetActive(false);
        HideDim();
        ShowHidden(pop: false);
    }

    void ShowHidden(bool pop)
    {
        foreach (var go in hideWhileOpen)
        {
            if (!go) continue;
            go.SetActive(true);
            var size = hiddenScales.TryGetValue(go, out var s) ? s : go.transform.localScale;
            var t = go.transform;
            t.DOKill();
            if (pop)
            {
                t.localScale = size * 0.85f;
                t.DOScale(size, 0.25f).SetEase(Ease.OutBack, popBounce).SetUpdate(true).SetLink(go);
            }
            else t.localScale = size;
        }
    }

    void Update()
    {
        if (IsOpen && PauseMenu.Instance == null && EscapePressed()) Close();
    }

    void OnDisable() { if (IsOpen) GameSettings.Save(); }

#if ENABLE_INPUT_SYSTEM
    static bool EscapePressed() =>
        (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
#else
    static bool EscapePressed() => Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1);
#endif
}
