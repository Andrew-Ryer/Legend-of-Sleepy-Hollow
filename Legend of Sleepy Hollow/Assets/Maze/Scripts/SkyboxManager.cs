using Unity.Netcode;
using UnityEngine;

public class SkyboxManager : MonoBehaviour
{
    [SerializeField] Material _mortalSkybox;
    [SerializeField] Material _ghostSkybox;

    void OnEnable()
    {
        PlayerRoster.PlayerRosterUpdated += HandlePlayerRosterUpdated;
        UpdateSkybox();
    }

    void Start() => UpdateSkybox();

    void OnDisable()
    {
        PlayerRoster.PlayerRosterUpdated -= HandlePlayerRosterUpdated;
    }

    void HandlePlayerRosterUpdated(
        object sender,
        PlayerRoster.PlayerRosterUpdatedArgs args
    ) => UpdateSkybox();

    void UpdateSkybox()
    {
        PlayerRoster roster = PlayerRoster.Local;
        NetworkManager networkManager = NetworkManager.Singleton;
        if (roster == null || networkManager == null)
            return;

        PlayerRosterEntry? player = roster.FindByClientId(networkManager.LocalClientId);
        if (!player.HasValue)
            return;

        Material skybox = player.Value.Team == GameTeam.Ghost ? _ghostSkybox : _mortalSkybox;
        if (skybox == null)
        {
            Debug.LogError($"Skybox material is not assigned for team {player.Value.Team}.", this);
            return;
        }

        RenderSettings.skybox = skybox;
    }
}
