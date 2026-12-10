using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class PlayerController : NetworkBehaviour
{
    [SerializeField] CharacterController _characterController;
    [SerializeField] InputActionReference _moveAction;
    [SerializeField] float _movementSpeed = 4f;

    float _verticalSpeed;

    public override void OnNetworkSpawn()
    {
        _characterController.enabled = IsOwner;
        if (IsOwner)
        {
            _moveAction.action.Enable();
            PlayerRoster.Local?.LandLocalPlayer(NetworkObject);
        }
    }

    internal void ResetVerticalSpeed() => _verticalSpeed = 0f;

    void Update()
    {
        if (!IsSpawned || !IsOwner) return;

        // Minigames retain control of the persistent network avatar.
        if (!PlayerRoster.InOverworld)
        {
            _verticalSpeed = -2f;
            return;
        }
        if (PlayerRoster.Local?.IsMatchComplete == true) return;

        GameObject selection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        TMPro.TMP_InputField field = selection != null ? selection.GetComponentInParent<TMPro.TMP_InputField>() : null;
        bool typing = field != null && field.isFocused;
        Vector2 input = typing ? Vector2.zero : _moveAction.action.ReadValue<Vector2>();
        Vector3 motion = Vector3.ClampMagnitude(new Vector3(input.x, 0f, input.y), 1f) * _movementSpeed;
        if (motion.sqrMagnitude > 0f)
            transform.rotation = Quaternion.LookRotation(motion);

        if (_characterController.isGrounded && _verticalSpeed < 0f) _verticalSpeed = -2f;
        _verticalSpeed += Physics.gravity.y * Time.deltaTime;
        motion.y = _verticalSpeed;
        _characterController.Move(motion * Time.deltaTime);
    }
}
