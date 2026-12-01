using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class FinishLineTrigger : MonoBehaviour
{
    [SerializeField] RacingGameManager gameManager;
    [SerializeField] SessionManager sessionManager;
    [SerializeField] TextMeshProUGUI finishLineText;

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("Plane"))
        {
            Debug.Log("Player: " + other.gameObject.GetComponent<NetworkObject>().OwnerClientId + " crossed finish line.");
            finishLineText.gameObject.SetActive(true);
            // finishLineText.enabled = true;
            finishLineText.text = "Player: " + other.gameObject.GetComponent<NetworkObject>().OwnerClientId +
                                  " crossed finish line.";
            gameManager.OnFinishLineReached();
        }
    }
}
