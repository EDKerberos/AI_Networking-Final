using System;
using UnityEngine;
using UnityEngine.Audio;

public static class GameSettings
{
    const string KMaster = "settings.master", KMusic = "settings.music", KSfx = "settings.sfx", KFull = "settings.fullscreen";

    public const float DefaultMaster = 1f, DefaultMusic = 0.8f, DefaultSfx = 1f;

    public static float Master { get; private set; } = DefaultMaster;
    public static float Music { get; private set; } = DefaultMusic;
    public static float Sfx { get; private set; } = DefaultSfx;
    public static bool Fullscreen { get; private set; } = true;

    public static event Action Changed;

    static AudioMixer mixer;
    static string masterParam = "MasterVolume", musicParam = "MusicVolume", sfxParam = "SFXVolume";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init() { Load(); Apply(); }

    public static void Load()
    {
        Master = PlayerPrefs.GetFloat(KMaster, DefaultMaster);
        Music = PlayerPrefs.GetFloat(KMusic, DefaultMusic);
        Sfx = PlayerPrefs.GetFloat(KSfx, DefaultSfx);
        Fullscreen = PlayerPrefs.GetInt(KFull, Screen.fullScreen ? 1 : 0) == 1;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat(KMaster, Master);
        PlayerPrefs.SetFloat(KMusic, Music);
        PlayerPrefs.SetFloat(KSfx, Sfx);
        PlayerPrefs.SetInt(KFull, Fullscreen ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void SetMaster(float v) { Master = Mathf.Clamp01(v); Apply(); }
    public static void SetMusic(float v) { Music = Mathf.Clamp01(v); Apply(); }
    public static void SetSfx(float v) { Sfx = Mathf.Clamp01(v); Apply(); }
    public static void SetFullscreen(bool on) { Fullscreen = on; Apply(); }

    public static void ResetToDefaults()
    {
        Master = DefaultMaster; Music = DefaultMusic; Sfx = DefaultSfx; Fullscreen = true;
        Apply();
    }

    public static void UseMixer(AudioMixer m, string master, string music, string sfx)
    {
        mixer = m; masterParam = master; musicParam = music; sfxParam = sfx;
        Apply();
    }

    public static bool HasMixer => mixer != null;

    public static void Apply()
    {
        if (mixer != null)
        {
            SetMixer(masterParam, Master);
            SetMixer(musicParam, Music);
            SetMixer(sfxParam, Sfx);
            AudioListener.volume = 1f;
        }
        else
        {
            AudioListener.volume = Master;
        }
        if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
        Changed?.Invoke();
    }

    static void SetMixer(string param, float v)
    {
        if (string.IsNullOrEmpty(param)) return;
        float db = v <= 0.0001f ? -80f : Mathf.Log10(v) * 20f;
        if (!mixer.SetFloat(param, db))
            Debug.LogWarning($"GameSettings: the Audio Mixer has no exposed parameter called '{param}'.");
    }
}
