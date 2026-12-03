using System;
using UnityEngine;

public class DisappearGameObject : MonoBehaviour
{
    public GameObject disappearObject;

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Plane"))
        {
            Debug.Log(collision.gameObject.name + " hits the object!");
            disappearObject.SetActive(false);
        }
    }
}
