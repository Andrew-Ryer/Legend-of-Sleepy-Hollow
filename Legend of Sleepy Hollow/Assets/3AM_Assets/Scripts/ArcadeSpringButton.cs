using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class ArcadeSpringButton : MonoBehaviour
{
    [Header("Scene References")]
    public Transform buttonRoot;
    public Transform buttonCap;

    [Header("Button Shape")]
    public float downHeight = -1f;
    public float upHeight;
    public Vector3 downScale = Vector3.one;
    public Vector3 upScale = Vector3.one;

    [Header("Spring Config")]
    public FloatSpring buttonSpring = new()
    {
        frequencyHz = 5f,
        dampingRatio = 0.6f
    };

    public float nudgeAmount = 5f;

    [Header("Interaction")]
    [SerializeField] private float interactionRange = 3f;

    private bool _isButtonDown;

    private void Update()
    {
        _isButtonDown = false;

        // Find the local player.
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.LocalClient != null)
        {
            NetworkObject player =
                NetworkManager.Singleton.LocalClient.PlayerObject;

            if (player != null && Keyboard.current != null)
            {
                float distance = Vector3.Distance(
                    player.transform.position,
                    transform.position
                );

                // Press the button when the player is nearby.
                if (distance <= interactionRange &&
                    Keyboard.current.eKey.isPressed)
                {
                    _isButtonDown = true;
                }
            }
        }

        if (_isButtonDown)
        {
            buttonSpring.equilibrium = 1f;
        }
        else
        {
            buttonSpring.equilibrium = 0f;
        }

        buttonSpring.Advance(Time.deltaTime);

        UpdateButtonVisuals();
    }

    private void UpdateButtonVisuals()
    {
        Vector3 newCapPosition = buttonCap.localPosition;

        newCapPosition.y = Mathf.LerpUnclamped(
            upHeight,
            downHeight,
            buttonSpring.Value
        );

        buttonCap.localPosition = newCapPosition;

        buttonRoot.localScale = Vector3.LerpUnclamped(
            upScale,
            downScale,
            buttonSpring.Value
        );
    }

    public void Nudge(float amount)
    {
        buttonSpring.AddVelocity(amount);
    }
}