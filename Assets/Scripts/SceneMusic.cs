using UnityEngine;

public class SceneMusic : MonoBehaviour
{
    [SerializeField] AudioClip music;
    [Tooltip("If Music is empty: on = stop the music in this scene, off = keep whatever is playing.")]
    [SerializeField] bool stopIfEmpty;

    void Start()
    {
        if (music) AudioManager.Instance.BGAudio(music);
        else if (stopIfEmpty) AudioManager.Instance.StopBGAudio();
    }
}
