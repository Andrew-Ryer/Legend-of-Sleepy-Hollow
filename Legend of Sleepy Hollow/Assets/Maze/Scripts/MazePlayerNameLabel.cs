using TMPro;
using Unity.Netcode;
using UnityEngine;

public class MazePlayerNameLabel : MonoBehaviour
{
    [SerializeField] TextMeshProUGUI _label;
    [SerializeField] float _heightAbovePlayer = 5f;

    NetworkObject _playerObject;

    void Start()
    {
        _playerObject = GetComponentInParent<NetworkObject>();
        PlayerRoster.PlayerRosterUpdated += HandleRosterUpdated;
        ApplyText();
    }

    void OnDestroy()
    {
        PlayerRoster.PlayerRosterUpdated -= HandleRosterUpdated;
    }

    void HandleRosterUpdated(object sender, PlayerRoster.PlayerRosterUpdatedArgs e)
    {
        ApplyText();
    }

    void ApplyText()
    {
        if (_playerObject == null || _label == null) return;

        PlayerRosterEntry? entry = PlayerRoster.Local?.FindByClientId(_playerObject.OwnerClientId);
        _label.text = entry.HasValue ? entry.Value.Username : $"Player {_playerObject.OwnerClientId}";
    }

    void LateUpdate()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null || _playerObject == null) return;

        transform.position = _playerObject.transform.position + Vector3.up * _heightAbovePlayer;

        Vector3 awayFromCamera = _label.transform.position - mainCamera.transform.position;
        if (awayFromCamera.sqrMagnitude > 0.0001f)
            _label.transform.rotation = Quaternion.LookRotation(awayFromCamera, mainCamera.transform.up);
    }
}
