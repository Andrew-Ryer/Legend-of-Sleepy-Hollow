using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

public class SessionManager : MonoBehaviour
{
    [SerializeField] NetworkManager _networkManager;
    [SerializeField] UnityTransport _transport;
    [SerializeField] PlayerRoster _rosterPrefab;

    public static SessionManager Local { get; private set; }

    public static EventHandler<SessionChangedArgs> SessionChanged;

    public class SessionChangedArgs : EventArgs
    {
        public string status;
        public bool connected;
        public bool connecting;
    }

    public SessionChangedArgs State { get; private set; } = new() { status = "Disconnected" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetEvents()
    {
        SessionChanged = null;
        Local = null;
    }

    void OnEnable()
    {
        // A trip back to the overworld loads a second copy of this scene. The
        // session already has one NetworkManager and one bootstrap, and that is
        // the one still running, so this copy steps aside instead of starting a
        // second session on top of it.
        if (NetworkManager.Singleton != null && NetworkManager.Singleton != _networkManager)
        {
            Destroy(gameObject);
            return;
        }

        Local = this;
        SessionHud.SessionRequested += HandleSessionRequested;
        _networkManager.OnClientConnectedCallback += HandleClientConnected;
        _networkManager.OnClientStopped += HandleClientStopped;
        _networkManager.OnTransportFailure += HandleTransportFailure;
        _networkManager.ConnectionApprovalCallback += ApproveConnection;
    }

    void OnDisable()
    {
        if (Local == this) Local = null;
        SessionHud.SessionRequested -= HandleSessionRequested;
        _networkManager.OnClientConnectedCallback -= HandleClientConnected;
        _networkManager.OnClientStopped -= HandleClientStopped;
        _networkManager.OnTransportFailure -= HandleTransportFailure;
        _networkManager.ConnectionApprovalCallback -= ApproveConnection;
    }

    void HandleSessionRequested(object sender, SessionHud.SessionRequestedArgs e)
    {
        switch (e.action)
        {
            case SessionHud.SessionAction.Host:
                StartHost();
                break;
            case SessionHud.SessionAction.Client:
                StartClient();
                break;
            case SessionHud.SessionAction.Disconnect:
                Disconnect();
                break;
        }
    }

    public void StartHost()
    {
        if (_networkManager.IsListening || State.connecting) return;
        if (PlayerRoster.InOverworld && (_rosterPrefab == null || !_rosterPrefab.HasInitialPlayerColor()))
        {
            SetState("Cannot host: configure the GameSession prefab and its player color palettes.");
            return;
        }
        _transport.SetConnectionData("127.0.0.1", _transport.ConnectionData.Port, "0.0.0.0");
        SetState("Starting host...", false, true);
        try
        {
            if (!_networkManager.StartHost()) SetState("Could not start host");
        }
        catch (Exception e)
        {
            SetState(e.Message);
        }
    }

    public void StartClient()
    {
        if (_networkManager.IsListening || State.connecting) return;
        SetState("Connecting...", false, true);
        try
        {
            if (!_networkManager.StartClient()) SetState("Could not start client");
        }
        catch (Exception e)
        {
            SetState(e.Message);
        }
    }

    public void Disconnect()
    {
        _networkManager.Shutdown();
        SetState("Disconnected");
    }

    void ApproveConnection(NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        OverworldSessionHandoff.Local?.RegisterConnection(request);
        PlayerRoster roster = PlayerRoster.Local;
        // NGO approves its own host before GameSessionManager creates the roster.
        // Preflight its palette; the synchronous host-connected event claims it.
        bool hostStarting = request.ClientNetworkId == NetworkManager.ServerClientId && _networkManager.IsHost;
        bool approved = roster != null
            ? roster.ServerEnsureEntry(request.ClientNetworkId)
            : !PlayerRoster.InOverworld || hostStarting && _rosterPrefab != null && _rosterPrefab.HasInitialPlayerColor();
        response.Approved = approved;
        response.CreatePlayerObject = approved;
        response.Pending = false;
        if (!approved)
        {
            response.Reason = "No player color is available.";
            return;
        }

        if (PlayerRoster.InOverworld && OverworldRealm.Local != null)
        {
            PlayerRosterEntry? entry = roster != null ? roster.FindByClientId(request.ClientNetworkId) : null;
            int slot = entry.HasValue
                ? entry.Value.ColorIndex == PlayerRoster.UnclaimedColorIndex ? entry.Value.PlayerId : entry.Value.ColorIndex
                : 0;
            response.Position = OverworldRealm.Local.GetArrival(entry?.Team ?? GameTeam.Mortal, slot);
        }
        else
        {
            float angle = request.ClientNetworkId * 137.5f * Mathf.Deg2Rad;
            response.Position = new Vector3(Mathf.Sin(angle) * 2f, 1.05f, Mathf.Cos(angle) * 2f);
        }
        response.Rotation = Quaternion.identity;
    }

    void HandleClientConnected(ulong clientId)
    {
        if (clientId != _networkManager.LocalClientId) return;
        SetState(_networkManager.IsHost ? "Connected: Host" : "Connected: Client", true);
    }

    void HandleClientStopped(bool wasHost)
    {
        string reason = _networkManager.DisconnectReason;
        SetState(string.IsNullOrEmpty(reason) ? "Disconnected" : reason);
    }

    void HandleTransportFailure() => SetState("Connection failed");

    void SetState(string status, bool connected = false, bool connecting = false)
    {
        State = new SessionChangedArgs { status = status, connected = connected, connecting = connecting };
        SessionChanged?.Invoke(this, State);
    }
}
