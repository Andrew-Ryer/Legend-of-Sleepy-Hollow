using Unity.Netcode;
using UnityEngine;

public class MazePlayerIdentity : NetworkBehaviour
{
    static readonly int Speed = Animator.StringToHash("Speed");

    [SerializeField] Transform _humanVisual;
    [SerializeField] Transform _ghostVisual;

    Animator _humanAnimator;
    Vector3 _previousPosition;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        _humanAnimator = _humanVisual != null ? _humanVisual.GetComponent<Animator>() : null;
        _previousPosition = transform.position;
        PlayerRoster.PlayerRosterUpdated += HandlePlayerRosterUpdated;
        UpdateTeamVisual();
    }

    public override void OnNetworkDespawn()
    {
        PlayerRoster.PlayerRosterUpdated -= HandlePlayerRosterUpdated;
        base.OnNetworkDespawn();
    }

    void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;

        Vector3 position = transform.position;
        Vector3 delta = position - _previousPosition;
        _previousPosition = position;
        delta.y = 0f;

        if (_humanAnimator == null || !_humanAnimator.isActiveAndEnabled) return;

        float speed = Mathf.Min(delta.magnitude / Time.deltaTime, 4f);
        _humanAnimator.SetFloat(Speed, speed, 0.1f, Time.deltaTime);
    }

    void HandlePlayerRosterUpdated(object sender, PlayerRoster.PlayerRosterUpdatedArgs args) =>
        UpdateTeamVisual();

    void UpdateTeamVisual()
    {
        if (_humanVisual == null || _ghostVisual == null) return;

        PlayerRosterEntry? entry = PlayerRoster.Local?.FindByClientId(OwnerClientId);
        if (!entry.HasValue) return;

        bool isGhost = entry.Value.Team == GameTeam.Ghost;
        _humanVisual.gameObject.SetActive(!isGhost);
        _ghostVisual.gameObject.SetActive(isGhost);
    }
}
