using UnityEngine;
public class StarterBouncePad : MonoBehaviour
{
    [SerializeField] float bounceForce = 12f;
    [SerializeField] float verticalMultiplier = 1.2f;
    [SerializeField] float horizontalMultiplier = 2.0f;
    [Header("Bounce Sound")]
    [SerializeField] AudioClip bounceSound;
    [SerializeField] AudioClip rareSound;


    private void OnTriggerEnter(Collider other)
    {
        SkyboundPlayerController player = other.GetComponent<SkyboundPlayerController>();
        
        if (player != null)
        {
            // Pass the force, direction, and specific multipliers into the player

            int random = Random.Range(1, 51);
            if (random == 1 && rareSound != null)
            {
                SkyboundSoundManager.instance.PlaySoundClip(rareSound, transform, 80f, 0f);
                SkyboundSoundManager.instance.PlaySoundClip(bounceSound, transform, 80f, 0.1f);
            }
            SkyboundSoundManager.instance.PlaySoundClip(bounceSound, transform, 80f, 0.1f);

            player.Bounce(bounceForce, transform.up, verticalMultiplier, horizontalMultiplier);
        }
    }
}