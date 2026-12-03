using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class FinishLineTrigger : NetworkBehaviour
{
    [SerializeField] RacingGameManager gameManager;
    [SerializeField] SessionManager sessionManager;
    [SerializeField] TextMeshProUGUI finishLineText;
    [SerializeField] AudioSource finishLineSound;
    public bool DidSomeoneFinish => someoneFinished.Value;
    public int PlayerFinished => playerFinished.Value;
    readonly NetworkVariable<bool> someoneFinished = new();
    readonly NetworkVariable<int> playerFinished = new();

    void OnTriggerEnter(Collider other)
    {
        if (!IsServer) return;
        
        if (other.gameObject.CompareTag("Plane"))
        {
            // Debug.Log("Player: " + other.gameObject.GetComponent<NetworkObject>().OwnerClientId + " crossed finish line.");
            // Debug.Log(typeof(other.gameObject.GetComponent<NetworkObject>().OwnerClientId));
            finishLineSound.Play();
            finishLineText.gameObject.SetActive(true);
            someoneFinished.Value = true;
            // Debug.Log("Did someone finish? " + someoneFinished.Value);
            // playerFinished.Value = other.gameObject.GetComponent<NetworkObject>().OwnerClientId;
            // finishLineText.enabled = true;
            finishLineText.text = "Player: " + other.gameObject.GetComponent<NetworkObject>().OwnerClientId +
                                  " crossed finish line.";
            gameManager.OnFinishLineReached();
            // finishLineSound.Stop();
        }
    }
}
