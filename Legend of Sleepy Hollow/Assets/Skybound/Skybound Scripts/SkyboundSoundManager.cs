using UnityEngine;

public class SkyboundSoundManager : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    public static SkyboundSoundManager instance;
    [SerializeField] private AudioSource audioSourceObject;

    private void Awake()
    {
        if (instance == null) { 
            instance = this;
        }
    }

    public void PlaySoundClip(AudioClip audioClip, Transform gameTransform, float volume, float time)
    {
        AudioSource audioSource = Instantiate(audioSourceObject, gameTransform.position, Quaternion.identity);
        audioSource.clip = audioClip;
        audioSource.volume = volume;
        audioSource.pitch = Random.Range(0.8f, 1.2f);
        float clipLength = audioSource.clip.length;
        audioSource.time = time;
        audioSource.Play();
        Debug.Log("Finished");
        Destroy(audioSource.gameObject, clipLength);


    }
    
}
