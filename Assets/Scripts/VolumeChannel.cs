using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class VolumeChannel : MonoBehaviour
{
    public enum Channel { Music, SFX }

    [SerializeField] Channel channel = Channel.SFX;
    [Tooltip("This source's own volume at 100%. The setting scales it down from here.")]
    [Range(0f, 1f)] [SerializeField] float baseVolume = 1f;

    AudioSource source;

    void Awake() => source = GetComponent<AudioSource>();
    void OnEnable() { GameSettings.Changed += Apply; Apply(); }
    void OnDisable() => GameSettings.Changed -= Apply;

    void Apply()
    {
        if (!source) return;
        if (GameSettings.HasMixer) { source.volume = baseVolume; return; }
        source.volume = baseVolume * (channel == Channel.Music ? GameSettings.Music : GameSettings.Sfx);
    }
}
