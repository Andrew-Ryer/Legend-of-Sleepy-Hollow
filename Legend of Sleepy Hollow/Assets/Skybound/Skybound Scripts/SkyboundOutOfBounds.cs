using UnityEngine;

public class SkyboundOutOfBounds : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        SkyboundPlayerController player = other.GetComponentInParent<SkyboundPlayerController>();
        if (player != null)
        {
            player.Respawn();
        }
    }
}