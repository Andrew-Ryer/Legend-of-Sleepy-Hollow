using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class ArcadePlayerCamera : MonoBehaviour
{
    [Header("ArcadePlayer Reference")]
    [SerializeField] private Transform arcadePlayer;

    [Header("ArcadePlayer Camera Properties")]
    private float cameraSensitivity = 1f;
    private float verticalRotation = 0f;

    private bool usingCamera = true;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (Keyboard.current == null || Mouse.current == null)
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            usingCamera = false;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            return;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame && !usingCamera)
        {
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            usingCamera = true;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (!usingCamera)
        {
            return;
        }

        Vector2 mouseMovement = Mouse.current.delta.ReadValue();

        float x = mouseMovement.x * cameraSensitivity;
        float y = mouseMovement.y * cameraSensitivity;

        verticalRotation -= y;
        verticalRotation = Mathf.Clamp(verticalRotation, -90f, 90f);

        transform.localRotation = Quaternion.Euler(verticalRotation, 0f, 0f);

        arcadePlayer.Rotate(Vector3.up * x);
    }

    private void OnDisable()
    {
        usingCamera = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}