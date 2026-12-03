using UnityEngine;
using Unity.Netcode;

//Alyssa contribution 

public class Flame_KF : InteractFire_KF
{
    [SerializeField] ObjectType_KF _objectType;
    // [SerializeField] AudioClip[] fireSounds;
    // [SerializeField] AudioSource fireAudioSource;
    // [SerializeField] float pitchVariation = 0.2f;
    
    public override bool CanExtinguish(ObjectType_KF _objectType)
    {
        //Debug.Log("Hit");
        return true;
    }

    // public override void OnNetworkDespawn()
    // {
    //     PlayFireAudio();
    //     Debug.Log("fire audio");
    // }
    
    // void PlayFireAudio()
    // {
    //     fireAudioSource.clip = fireSounds[Random.Range(0, fireSounds.Length)];
    //     fireAudioSource.pitch = Random.Range(1 - pitchVariation, 1 + pitchVariation);
    //     fireAudioSource.PlayOneShot(fireAudioSource.clip);
    //     Debug.Log("water audio");
    // }
    
}

