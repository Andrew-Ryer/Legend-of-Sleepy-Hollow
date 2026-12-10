using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using Unity.Cinemachine;

public class SkyboundPlayerCameraController : NetworkBehaviour
{
    [SerializeField] private CinemachineCamera cam;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (cam == null)
        {
            cam = GetComponent<CinemachineCamera>();
        }
        if (!IsOwner)
        {
            if (cam != null)
            {
                cam.gameObject.SetActive(false);
            }
            enabled = false;
            return;
        }
        if (cam != null)
        {
            cam.Follow = transform;
            cam.LookAt = transform;
        }
        SetCursorLocked(true);
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            SetCursorLocked(false);
        }
        base.OnNetworkDespawn();
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SetCursorLocked(false);
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            SetCursorLocked(true);
        }
    }

    private void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}