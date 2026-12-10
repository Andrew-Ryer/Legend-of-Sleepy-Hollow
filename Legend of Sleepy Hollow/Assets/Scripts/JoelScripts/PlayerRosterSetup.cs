using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/*
 * PlayerRosterSetup is the small overworld lobby panel: a username field and
 * two team buttons. Availability follows the connected roster and match progress.
 */

public class PlayerRosterSetup : MonoBehaviour
{
    public static string LocalUsername { get; set; } = "";

    [SerializeField] TMP_InputField _usernameInput;
    [SerializeField] Button _saveUsernameButton;
    [SerializeField] Button _mortalTeamButton;
    [SerializeField] Button _ghostTeamButton;

    CanvasGroup _panel;

    void Awake() => _panel = gameObject.AddComponent<CanvasGroup>();

    void OnEnable()
    {
        if (_usernameInput != null && string.IsNullOrEmpty(_usernameInput.text))
            _usernameInput.text = LocalUsername;

        _saveUsernameButton.onClick.AddListener(SaveUsername);
        _mortalTeamButton.onClick.AddListener(HandleMortalClicked);
        _ghostTeamButton.onClick.AddListener(HandleGhostClicked);
        PlayerRoster.PlayerRosterUpdated += OnRosterChanged;
        PlayerRoster.CabinProgressChanged += Refresh;
        OverworldSessionHandoff.StateChanged += OnSessionChanged;
        Refresh();
    }

    void OnDisable()
    {
        _saveUsernameButton.onClick.RemoveListener(SaveUsername);
        _mortalTeamButton.onClick.RemoveListener(HandleMortalClicked);
        _ghostTeamButton.onClick.RemoveListener(HandleGhostClicked);
        PlayerRoster.PlayerRosterUpdated -= OnRosterChanged;
        PlayerRoster.CabinProgressChanged -= Refresh;
        OverworldSessionHandoff.StateChanged -= OnSessionChanged;
    }

    void OnRosterChanged(object sender, PlayerRoster.PlayerRosterUpdatedArgs args) => Refresh();
    void OnSessionChanged(SessionManager.SessionChangedArgs state) => Refresh();

    void Refresh()
    {
        PlayerRoster roster = PlayerRoster.Local;
        bool showName = roster != null ? roster.CanSetUsername :
            NetworkManager.Singleton is not { IsListening: true } &&
            OverworldSessionHandoff.Local is not { IsStarting: true } and not { IsTravelling: true };
        bool showTeams = roster != null && roster.CanSwitchTeams;
        _panel.alpha = showName ? 1f : 0f;
        _panel.interactable = _panel.blocksRaycasts = showName;
        _mortalTeamButton.gameObject.SetActive(showTeams);
        _ghostTeamButton.gameObject.SetActive(showTeams);
    }

    void SaveUsername()
    {
        if (!_panel.interactable) return;
        PlayerIdentity.LocalSetUsername(_usernameInput.text);
        _usernameInput.text = LocalUsername;
    }

    void HandleMortalClicked() => SwitchTeam(GameTeam.Mortal);
    void HandleGhostClicked() => SwitchTeam(GameTeam.Ghost);

    void SwitchTeam(GameTeam team)
    {
        if (PlayerRoster.Local is not { CanSwitchTeams: true }) return;
        PlayerIdentity.LocalSwitchTeam(team);
    }
}
