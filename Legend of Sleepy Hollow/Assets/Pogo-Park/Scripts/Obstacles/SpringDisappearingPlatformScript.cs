using System;
using UnityEngine;

public class SpringDisappearingPlatformScript : MonoBehaviour
{
    public GameObject disappearObject;
    bool _isDisappear =  false;
    float secondsSinceDisappear = 0.0f;
    bool timerIsRunning = false;

    private void FixedUpdate()
    {
        UpdateTimer();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("SpringPlayer"))
        {
            disappearObject.GetComponent<Renderer>().enabled = false;
            disappearObject.GetComponent<Collider>().enabled = false;
            _isDisappear = true;
            Debug.Log("Did it disappear? " + _isDisappear);
            StartTimer();
        }
    }

    public void StartTimer()
    {
        timerIsRunning = true;
    }

    public void StopTimer()
    {
        timerIsRunning = false;
    }

    public float UpdateTimer()
    {
        // Debug.Log(timerIsRunning);
        if (timerIsRunning)
        {
            secondsSinceDisappear += Time.deltaTime;
            Debug.Log((int) secondsSinceDisappear + " seconds since disappear!");
        }

        if ((int) secondsSinceDisappear >= 3)
        {
            StopTimer();
            Debug.Log((int) secondsSinceDisappear + " seconds since disappear!");
            disappearObject.GetComponent<Renderer>().enabled = true;
            disappearObject.GetComponent<Collider>().enabled = true;
        }
        return secondsSinceDisappear;
    }
}
