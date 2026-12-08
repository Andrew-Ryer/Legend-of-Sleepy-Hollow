using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class ArcadeMachineSpringButton : MonoBehaviour
{
    [Header("ArcadeMachine Button Prefab Properties")]
    [SerializeField] private Transform buttonRoot;
    [SerializeField] private Transform buttonCap;

    [Header("Pressing Button Properties")]
    public float downHeight = -0.001f;
    public float upHeight;

    public Vector3 downScale = Vector3.one;
    public Vector3 upScale = Vector3.one;

    [Header("Spring Properties")]
    public FloatSpring arcadeMachineButtonSpring = new()
    {
        frequencyHz = 5f, dampingRatio = 0.6f
    };

    [Header("Audio")]
    [SerializeField] private AudioSource buttonPress;

    public float nudgeAmount = 5f;

    [Header("Interaction Properties")]
    [SerializeField] private float interactionRange = 2f;

    private bool isButtonPressed;

    private void Update()
    {
        isButtonPressed = false;
        
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null)
        {
            NetworkObject arcadePlayer = NetworkManager.Singleton.LocalClient.PlayerObject;

            if (arcadePlayer != null && Keyboard.current != null)
            {
                float interactionDistance = Vector3.Distance(arcadePlayer.transform.position, transform.position);

                if (interactionDistance <= interactionRange && Keyboard.current.eKey.isPressed)
                {
                    if (Keyboard.current.eKey.wasPressedThisFrame)
                    {
                        buttonPress.Play();
                    }
                    isButtonPressed = true;
                }
            }
        }

        if (isButtonPressed)
        {
            arcadeMachineButtonSpring.equilibrium = 1f;
        }
        else
        {
            arcadeMachineButtonSpring.equilibrium = 0f;
        }

        arcadeMachineButtonSpring.Advance(Time.deltaTime);
        
        UpdateButtonVisual();
    }

    private void UpdateButtonVisual()
    {
        Vector3 newCapPosition = buttonCap.localPosition;

        newCapPosition.y = Mathf.LerpUnclamped(upHeight, downHeight, arcadeMachineButtonSpring.Value);

        buttonCap.localPosition = newCapPosition;

        buttonRoot.localScale = Vector3.LerpUnclamped(upScale, downScale, arcadeMachineButtonSpring.Value);
    }

    public void Nudge(float amount)
    {
        arcadeMachineButtonSpring.AddVelocity(amount);
    }
}