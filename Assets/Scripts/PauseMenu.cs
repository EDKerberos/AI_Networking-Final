using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }

    [Header("Parts")]
    [SerializeField] CanvasGroup dim;
    [SerializeField] RectTransform panel;
    [SerializeField] Button pauseButton;
    [SerializeField] Button resumeButton;
    [SerializeField] Button settingsButton;
    [SerializeField] Button quitButton;

    [Header("Behaviour")]
    [Tooltip("Freeze the game while paused (Time.timeScale = 0). Untick for online co-op.")]
    [SerializeField] bool freezeTime = true;
    [Tooltip("Also pause all game audio while paused.")]
    [SerializeField] bool pauseAudio = true;
    [Tooltip("Scene to load when Quit is pressed. Leave empty to close the game instead.")]
    [SerializeField] string mainMenuScene = "";
    [SerializeField] bool escapeToggles = true;

    [Header("Animation")]
    [SerializeField] float openTime = 0.3f;
    [SerializeField] float closeTime = 0.2f;
    [SerializeField] float popBounce = 2f;

    public bool IsPaused { get; private set; }
    public event Action<bool> OnPauseChanged;
    public event Action OnSettingsPressed;
    public event Action OnQuitPressed;

    float timeScaleBefore = 1f;
    Vector3 panelScale = Vector3.one;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (panel && panel.localScale != Vector3.zero) panelScale = panel.localScale;
        if (pauseButton) pauseButton.onClick.AddListener(Toggle);
        if (resumeButton) resumeButton.onClick.AddListener(Resume);
        if (settingsButton) settingsButton.onClick.AddListener(() => OnSettingsPressed?.Invoke());
        if (quitButton) quitButton.onClick.AddListener(Quit);
        HideInstantly();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (IsPaused) RestoreTime();
    }

    void Update()
    {
        if (!escapeToggles || !EscapePressed()) return;
        if (SettingsMenu.Current != null && SettingsMenu.Current.IsOpen) SettingsMenu.Current.Close();
        else Toggle();
    }

    public void Toggle() { if (IsPaused) Resume(); else Pause(); }

    public void Pause()
    {
        if (IsPaused || GameOverScreen.IsShowing || FriendLeftPopup.IsShowing) return;
        IsPaused = true;
        if (freezeTime) { timeScaleBefore = Time.timeScale; Time.timeScale = 0f; }
        if (pauseAudio) AudioListener.pause = true;

        SetVisible(true);
        DOTween.Kill(this);
        if (dim) { dim.alpha = 0f; dim.blocksRaycasts = true; Own(dim.DOFade(1f, openTime * 0.7f)); }
        if (panel) { panel.localScale = Vector3.zero; Own(panel.DOScale(panelScale, openTime).SetEase(Ease.OutBack, popBounce)); }
        if (pauseButton) pauseButton.interactable = false;
        OnPauseChanged?.Invoke(true);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        if (SettingsMenu.Current != null) SettingsMenu.Current.CloseInstant();
        DOTween.Kill(this);
        var seq = Own(DOTween.Sequence());
        if (panel) seq.Join(panel.DOScale(0f, closeTime).SetEase(Ease.InBack));
        if (dim) { dim.blocksRaycasts = false; seq.Join(dim.DOFade(0f, closeTime)); }
        seq.OnComplete(HideInstantly);

        RestoreTime();
        if (pauseButton) pauseButton.interactable = true;
        OnPauseChanged?.Invoke(false);
    }

    public void Quit()
    {
        OnQuitPressed?.Invoke();
        RestoreTime();
        IsPaused = false;
        if (!string.IsNullOrEmpty(mainMenuScene)) SceneManager.LoadScene(mainMenuScene);
        else
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    void RestoreTime()
    {
        if (freezeTime) Time.timeScale = timeScaleBefore <= 0f ? 1f : timeScaleBefore;
        if (pauseAudio) AudioListener.pause = false;
    }

    void HideInstantly()
    {
        if (dim) { dim.alpha = 0f; dim.blocksRaycasts = false; }
        if (panel) panel.localScale = Vector3.zero;
        SetVisible(false);
    }

    void SetVisible(bool visible)
    {
        if (dim && dim.gameObject != gameObject) dim.gameObject.SetActive(visible);
        if (panel && panel.gameObject != gameObject) panel.gameObject.SetActive(visible);
    }

    T Own<T>(T t) where T : Tween => t.SetId(this).SetUpdate(true).SetLink(gameObject);

#if ENABLE_INPUT_SYSTEM
    static bool EscapePressed() =>
        (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
#else
    static bool EscapePressed() => Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7);
#endif
}
