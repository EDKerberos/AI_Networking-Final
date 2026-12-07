using DG.Tweening;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    static AudioManager instance;
    static bool quitting;

    public static AudioManager Instance
    {
        get
        {
            if (instance != null || quitting || !Application.isPlaying) return instance;
#if UNITY_2023_1_OR_NEWER
            instance = FindAnyObjectByType<AudioManager>();
#else
            instance = FindObjectOfType<AudioManager>();
#endif
            if (instance == null) instance = new GameObject("AudioManager").AddComponent<AudioManager>();
            return instance;
        }
    }

    [Header("Sources")]
    [SerializeField] AudioSource bgSource;
    [SerializeField] AudioSource sfxSource;

    [Header("Mixer Groups (optional)")]
    [SerializeField] AudioMixerGroup bgGroup;
    [SerializeField] AudioMixerGroup sfxGroup;

    [Header("Music")]
    [SerializeField] AudioClip startingBG;
    [SerializeField] float fadeTime = 0.6f;
    [SerializeField] bool playThroughPause = true;

    public float BGVolume => GameSettings.Music;
    public float SFXVolume => GameSettings.Sfx;
    public AudioClip CurrentBG => bgSource ? bgSource.clip : null;
    public bool IsBGPlaying => bgSource && bgSource.isPlaying;

    float bgFade = 1f;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);

        if (!bgSource) bgSource = CreateSource("BG");
        if (!sfxSource) sfxSource = CreateSource("SFX");
        bgSource.loop = true;
        bgSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
        if (bgGroup) bgSource.outputAudioMixerGroup = bgGroup;
        if (sfxGroup) sfxSource.outputAudioMixerGroup = sfxGroup;
        bgSource.ignoreListenerPause = playThroughPause;
        sfxSource.ignoreListenerPause = playThroughPause;

        GameSettings.Changed += ApplyVolumes;
        ApplyVolumes();

        if (startingBG) BGAudio(startingBG);
    }

    void OnDestroy()
    {
        if (instance != this) return;
        GameSettings.Changed -= ApplyVolumes;
        instance = null;
    }

    void OnApplicationQuit() => quitting = true;

    AudioSource CreateSource(string sourceName)
    {
        var go = new GameObject(sourceName);
        go.transform.SetParent(transform, false);
        return go.AddComponent<AudioSource>();
    }

    public void BGAudio(AudioClip clip)
    {
        if (clip == null) { StopBGAudio(); return; }
        if (bgSource.clip == clip && bgSource.isPlaying) return;

        DOTween.Kill(bgSource);
        if (bgSource.isPlaying && fadeTime > 0f)
            FadeBG(0f, fadeTime * 0.5f).OnComplete(() => StartBG(clip));
        else
            StartBG(clip);
    }

    public void StopBGAudio()
    {
        DOTween.Kill(bgSource);
        if (!bgSource.isPlaying) return;
        if (fadeTime > 0f) FadeBG(0f, fadeTime * 0.5f).OnComplete(() => bgSource.Stop());
        else bgSource.Stop();
    }

    public void SFXAudio(AudioClip clip) => SFXAudio(clip, 1f);

    public void SFXAudio(AudioClip clip, float volumeScale)
    {
        if (clip) sfxSource.PlayOneShot(clip, volumeScale);
    }

    public void SFXAudio(AudioClip[] clips, float volumeScale = 1f)
    {
        if (clips != null && clips.Length > 0) SFXAudio(clips[Random.Range(0, clips.Length)], volumeScale);
    }

    public static void PlaySfx(AudioClip clip, float volumeScale = 1f)
    {
        if (clip && Instance) Instance.SFXAudio(clip, volumeScale);
    }

    public static void PlaySfx(AudioClip[] clips, float volumeScale = 1f)
    {
        if (clips != null && clips.Length > 0 && Instance) Instance.SFXAudio(clips, volumeScale);
    }

    public void SetBGVolume(float value)
    {
        GameSettings.SetMusic(value);
        GameSettings.Save();
    }

    public void SetSFXVolume(float value)
    {
        GameSettings.SetSfx(value);
        GameSettings.Save();
    }

    void StartBG(AudioClip clip)
    {
        bgSource.clip = clip;
        bgSource.Play();
        bgFade = fadeTime > 0f ? 0f : 1f;
        ApplyVolumes();
        if (fadeTime > 0f) FadeBG(1f, fadeTime * 0.5f);
    }

    Tween FadeBG(float to, float time) =>
        DOTween.To(() => bgFade, v => { bgFade = v; ApplyVolumes(); }, to, time)
            .SetTarget(bgSource).SetUpdate(true).SetLink(gameObject);

    void ApplyVolumes()
    {
        if (!bgSource || !sfxSource) return;
        float bg = GameSettings.HasMixer ? 1f : GameSettings.Music;
        float sfx = GameSettings.HasMixer ? 1f : GameSettings.Sfx;
        bgSource.volume = bg * bgFade;
        sfxSource.volume = sfx;
    }
}
