using Unity.Netcode;
using UnityEngine;

public class SkyboundSpinnerBar : NetworkBehaviour
{
    [SerializeField] bool spinRight = true;
    [SerializeField] float spinSpeed = 90f;
    [SerializeField] float bounceForce = 10f;
    [SerializeField] float verticalMultiplier = 0.25f;
    [SerializeField] float horizontalMultiplier = 5f;
    [Header("Spinner Sounds")]
    [SerializeField] private AudioClip spinnerSound;
    [SerializeField] private AudioClip rareSound;

    void FixedUpdate()
    {
        if (!IsServer) return;

        float direction = spinRight ? -1f : -1f;
        transform.Rotate(Vector3.right * spinSpeed * direction * Time.fixedDeltaTime);
    }

    void OnTriggerEnter(Collider other)
    {        
        SkyboundPlayerController player = other.GetComponent<SkyboundPlayerController>();

        if (player != null)
        {
            Vector3 pushDir = (other.transform.position - transform.position);
            pushDir.y = 0f;
            pushDir.Normalize();
            int random = Random.Range(1, 51);
            if(random == 1 && rareSound != null)
            {
                SkyboundSoundManager.instance.PlaySoundClip(rareSound, transform, 90f, 0f);
                SkyboundSoundManager.instance.PlaySoundClip(spinnerSound, transform, 80f, 0.1f);
            }
            SkyboundSoundManager.instance.PlaySoundClip(spinnerSound, transform, 80f, 0.1f);
            player.Bounce(bounceForce, pushDir, verticalMultiplier, horizontalMultiplier);
        }
    }
}