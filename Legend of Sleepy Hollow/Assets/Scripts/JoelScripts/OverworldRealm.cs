using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public sealed class OverworldRealm : MonoBehaviour
{
    [Serializable]
    public struct Theme
    {
        public GameObject environment;
        public Light mainLight;
        public Transform[] arrivals;
        public Sprite panel;
        public Sprite button;
        public Sprite frame;
        public Color panelColor;
        public Color buttonColor;
        public Color frameColor;
        public Color text;
        public Color ambient;
        public Color fog;
        public string title;
    }

    [SerializeField] Theme _mortal;
    [SerializeField] Theme _ghost;
    [SerializeField] Image[] _panels;
    [SerializeField] Image[] _buttons;
    [SerializeField] Image[] _frames;
    [SerializeField] TMP_Text[] _labels;
    [SerializeField] TMP_Text _realmTitle;
    [SerializeField] GameTeam _previewTeam;
    bool _applied;

    public static GameTeam LocalTeam { get; private set; }
    public static OverworldRealm Local { get; private set; }
    internal TMP_FontAsset UiFont => _realmTitle.font;

    internal Theme ThemeFor(GameTeam team) => team == GameTeam.Ghost ? _ghost : _mortal;

    public Transform ActiveArea
    {
        get
        {
            GameTeam team = Application.isPlaying ? LocalTeam : _previewTeam;
            return (team == GameTeam.Ghost ? _ghost : _mortal).environment.transform;
        }
    }

    public Vector3 GetArrival(GameTeam team, int slot)
    {
        Transform[] arrivals = team == GameTeam.Ghost ? _ghost.arrivals : _mortal.arrivals;
        return arrivals[slot % arrivals.Length].position;
    }
    public static event Action<GameTeam> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        LocalTeam = GameTeam.Mortal;
        Local = null;
        Changed = null;
    }

    void OnEnable()
    {
        PlayerRoster.PlayerRosterUpdated += HandleRosterUpdated;
        Local = this;
        SessionManager.SessionChanged += HandleSessionChanged;
        Apply(_previewTeam);
        Refresh();
    }

    void OnDisable()
    {
        PlayerRoster.PlayerRosterUpdated -= HandleRosterUpdated;
        if (Local == this) Local = null;
        SessionManager.SessionChanged -= HandleSessionChanged;
    }

    void HandleRosterUpdated(object sender, PlayerRoster.PlayerRosterUpdatedArgs e) => Refresh();

    void HandleSessionChanged(object sender, SessionManager.SessionChangedArgs e)
    {
        if (!e.connected && !e.connecting) Apply(_previewTeam);
        else Refresh();
    }

    void Refresh()
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null || PlayerRoster.Local == null) return;
        PlayerRosterEntry? player = PlayerRoster.Local.FindByClientId(manager.LocalClientId);
        if (player.HasValue) Apply(player.Value.Team);
    }

    void Apply(GameTeam team)
    {
        if (_applied && LocalTeam == team) return;
        _applied = true;
        LocalTeam = team;
        bool ghost = team == GameTeam.Ghost;
        Theme theme = ThemeFor(team);
        _mortal.mainLight.enabled = !ghost;
        _ghost.mainLight.enabled = ghost;
        foreach (Image panel in _panels)
        {
            panel.sprite = theme.panel;
            panel.color = theme.panelColor;
        }
        foreach (Image button in _buttons)
        {
            button.sprite = theme.button;
            button.color = theme.buttonColor;
        }
        foreach (Image frame in _frames)
        {
            frame.sprite = theme.frame;
            frame.color = theme.frameColor;
        }
        foreach (TMP_Text label in _labels) label.color = theme.text;
        _realmTitle.text = theme.title;
        RenderSettings.ambientLight = theme.ambient;
        RenderSettings.fogColor = theme.fog;
        Changed?.Invoke(team);
    }
}
