using Unity.Netcode;
using UnityEngine;

// Assign a player's material if they're a mortal or a ghost
public class SpringPlayerAssignMaterial : NetworkBehaviour
{
    [SerializeField] Renderer[] _bodyRenderers;
    [SerializeField] Material _mortalMaterial;
    [SerializeField] Material _ghostMaterial;

    public override void OnNetworkSpawn()
    {
        PlayerRoster.PlayerRosterUpdated += HandleRosterUpdated;
        ApplyFactionMaterial();
    }

    public override void OnNetworkDespawn()
    {
        PlayerRoster.PlayerRosterUpdated -= HandleRosterUpdated;
    }

    void HandleRosterUpdated(
        object sender,
        PlayerRoster.PlayerRosterUpdatedArgs args)
    {
        ApplyFactionMaterial();
    }

    void ApplyFactionMaterial()
    {
        if (_bodyRenderers == null || _bodyRenderers.Length == 0)
        {
            Debug.LogWarning("SpringPlayerFactionAppearance needs at least one body Renderer assigned.", this);
            return;
        }

        PlayerRoster roster = PlayerRoster.Local;
        if (roster == null)
            return;

        PlayerRosterEntry? entry = roster.FindByClientId(OwnerClientId);
        if (!entry.HasValue)
            return;

        Material factionMaterial = entry.Value.Team switch
        {
            GameTeam.Mortal => _mortalMaterial,
            GameTeam.Ghost => _ghostMaterial,
            _ => null
        };

        if (factionMaterial == null)
        {
            Debug.LogWarning($"No material is assigned for team {entry.Value.Team}.", this);
            return;
        }

        foreach (Renderer bodyRenderer in _bodyRenderers)
        {
            if (bodyRenderer != null)
                bodyRenderer.sharedMaterial = factionMaterial;
        }
    }
}