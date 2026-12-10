using UnityEngine;

public class SkyboundAnimator : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created

    private const string IS_WALKING = "IsWalking";
    private const string IS_JUMPING = "IsJumping";
     private Animator _animator;
    [SerializeField] private SkyboundPlayerController player;
    private void Awake()
    {
        _animator = GetComponent<Animator>();
    }

    // Update is called once per frame
    void Update()
    {
        _animator.SetBool(IS_WALKING, player.IsWalking());
        _animator.SetBool(IS_JUMPING, player.IsJumping());
    }

    
}
