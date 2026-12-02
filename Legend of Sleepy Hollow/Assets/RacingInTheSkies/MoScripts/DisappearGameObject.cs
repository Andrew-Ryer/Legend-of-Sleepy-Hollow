using System;
using UnityEngine;

public class DisappearGameObject : MonoBehaviour
{
    public GameObject disappearObject;
    bool _isDisappear =  false;
    float secondsSinceDisappear = 0.0f;
    bool timerIsRunning = false;

    private void FixedUpdate()
    {
        /*if (_isDisappear)
        {
            secondsSinceDisappear += Time.deltaTime;
            Debug.Log((int) secondsSinceDisappear + " seconds since disappear.");
        }*/
        UpdateTimer();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Plane"))
        {
            Debug.Log(collision.gameObject + " hits the object!");
            Debug.Log(gameObject.GetComponentInChildren(typeof(Rigidbody)) + " object is active!");
            // disappearObject.gameObject.SetActive(false);
            // _isDisappear = true;
            // Debug.Log("Did it disappear? " + _isDisappear);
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
        // Debug.Log("Hi!");
        // Debug.Log(timerIsRunning);
        if (timerIsRunning)
        {
            secondsSinceDisappear += Time.deltaTime;
            // Debug.Log(secondsSinceDisappear + "seconds since disappear!");
        }

        if ((int) secondsSinceDisappear >= 3)
        {
            StopTimer();
            // Debug.Log(secondsSinceDisappear + "seconds since disappear!");
        }
        return secondsSinceDisappear;
    }
}
