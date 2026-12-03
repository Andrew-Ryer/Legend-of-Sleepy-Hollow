using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class CountdownToRace : NetworkBehaviour
{
    [SerializeField] float timeLeft = 5;
    bool timerIsRunning = false;
    [SerializeField] AudioSource countdown;
    [SerializeField] AudioClip goSound;
    bool goSoundPlayed = false;

    public void StartTimer()
    {
        timerIsRunning = true;
        countdown.Play();
    }

    public void StopTimer()
    {
        timerIsRunning = false;
    }

    public float UpdateTimer()
    {
        if (timeLeft < 1)
        {
            countdown.Stop();
            timeLeft -= Time.deltaTime;
        }
        if (timerIsRunning)
        {
            timeLeft -= Time.deltaTime;
            // Debug.Log("Time remaining: " + timeLeft);
        }
        if (timeLeft <= 0 && !goSoundPlayed)
        {
            // Debug.Log("Times Up!");
            goSoundPlayed = true;
            AudioSource.PlayClipAtPoint(goSound, transform.position);
            StopTimer();
        }
        return timeLeft;
    }
}