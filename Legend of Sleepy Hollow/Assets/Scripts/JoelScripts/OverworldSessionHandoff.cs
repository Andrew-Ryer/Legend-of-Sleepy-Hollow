using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class OverworldSessionHandoff : MonoBehaviour
{
    public enum SessionDriver { NetworkManager, SessionManager, Maze, Basic, Buttons }

    [Serializable]
    public struct Destination
    {
        public string scene;
        public SessionDriver driver;
        public string hostButtonPath;
        public string clientButtonPath;
        public GameObject playerPrefab;
    }

    [Serializable]
    sealed class TravelState
    {
        public string scene;
        public string cabin;
        public PlayerRosterEntry[] players;
        public string[] completed;
    }

    [SerializeField] Destination[] _destinations;
    [SerializeField] GameObject _sessionPrefab;
    [SerializeField] GameObject _hudPrefab;

    const string MessageName = "Overworld.SessionHandoff";
    const byte Prepare = 0;
    const byte Ready = 1;
    const byte Request = 2;
    public static OverworldSessionHandoff Local { get; private set; }
    public static event Action<SessionManager.SessionChangedArgs> StateChanged;
    public NetworkManager Manager => _manager;
    public bool IsTravelling => _pending != null;
    public SessionManager.SessionChangedArgs State => new()
    {
        status = IsTravelling ? "Travelling..." : _manager != null && _manager.IsConnectedClient
            ? _manager.IsHost ? "Connected: Host" : "Connected: Client" : "Disconnected",
        connected = _manager != null && _manager.IsConnectedClient,
        connecting = IsTravelling || _manager != null && _manager.IsListening && !_manager.IsConnectedClient,
    };

    readonly Guid _identity = Guid.NewGuid();
    readonly Dictionary<ulong, Guid> _connectionIdentities = new();
    readonly Dictionary<Guid, int> _playerIdentities = new();
    readonly HashSet<ulong> _waiting = new();
    NetworkManager _manager;
    Button _hostButton;
    Button _clientButton;
    Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> _nativeApproval;
    bool _approveAll;
    bool _host;
    bool _quitting;
    bool _loading;
    string _address;
    ushort _port;
    string _cabin;
    PlayerRosterEntry[] _players;
    string[] _completed = Array.Empty<string>();
    TravelState _pending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        Local = null;
        StateChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        var prefab = Resources.Load<OverworldSessionHandoff>(nameof(OverworldSessionHandoff));
        if (prefab != null) Instantiate(prefab);
    }

    void Awake()
    {
        if (Local != null) { Destroy(gameObject); return; }
        Local = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnApplicationQuit() => _quitting = true;

    void OnDestroy()
    {
        if (Local != this) return;
        Unbind();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Local = null;
    }

    public bool Handles(string scene)
    {
        if (scene == PlayerRoster.OverworldScene) return true;
        foreach (Destination destination in _destinations)
            if (destination.scene == scene) return true;
        return false;
    }

    Destination FindDestination(string scene)
    {
        foreach (Destination destination in _destinations)
            if (destination.scene == scene) return destination;
        throw new InvalidOperationException("No overworld session route for " + scene);
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Handles(scene.name)) return;
        // NetworkManager leaves the scene for DontDestroyOnLoad during Awake.
        NetworkManager owner = NetworkManager.Singleton;
        if (owner == null) throw new InvalidOperationException(scene.name + " has no native NetworkManager.");
        _hostButton = null;
        _clientButton = null;
        if (scene.name != PlayerRoster.OverworldScene)
        {
            Destination destination = FindDestination(scene.name);
            GameObject player = destination.playerPrefab;
            if (player != null)
            {
                owner.NetworkConfig.PlayerPrefab = player;
                bool registered = false;
                foreach (NetworkPrefab prefab in owner.NetworkConfig.Prefabs.Prefabs)
                    if (prefab.Prefab == player) { registered = true; break; }
                if (!registered) owner.AddNetworkPrefab(player);
            }
            if (destination.driver == SessionDriver.Buttons)
            {
                _hostButton = GameObject.Find(destination.hostButtonPath).GetComponent<Button>();
                _clientButton = GameObject.Find(destination.clientButtonPath).GetComponent<Button>();
            }
        }
        Bind(owner);
        SessionHud hud = FindFirstObjectByType<SessionHud>();
        if (scene.name != PlayerRoster.OverworldScene && (hud == null || !SessionHud.HasReturnButton))
        {
            GameObject controls = Instantiate(_hudPrefab);
            controls.GetComponentInChildren<EventSystem>(true).gameObject.SetActive(EventSystem.current == null);
        }
        if (_pending != null) StartCoroutine(StartDestination(scene.name));
        PublishState();
    }

    void Bind(NetworkManager owner)
    {
        if (_manager == owner) return;
        Unbind();
        _manager = owner;
        _connectionIdentities.Clear();
        _approveAll = !owner.NetworkConfig.ConnectionApproval;
        owner.NetworkConfig.ConnectionApproval = true;
        owner.NetworkConfig.ConnectionData = _identity.ToByteArray();
        bool registered = false;
        foreach (NetworkPrefab prefab in owner.NetworkConfig.Prefabs.Prefabs)
            if (prefab.Prefab == _sessionPrefab) { registered = true; break; }
        if (!registered) owner.AddNetworkPrefab(_sessionPrefab);
        _nativeApproval = owner.ConnectionApprovalCallback;
        owner.ConnectionApprovalCallback = ObserveApproval;
        owner.OnClientConnectedCallback += HandleConnected;
        owner.OnClientDisconnectCallback += HandleDisconnected;
        owner.OnClientStopped += HandleStopped;
        owner.OnServerStopped += HandleStopped;
        owner.OnServerStarted += HandleServerStarted;
        owner.CustomMessagingManager?.RegisterNamedMessageHandler(MessageName, Receive);
    }

    void Unbind()
    {
        if (_manager == null) return;
        _manager.CustomMessagingManager?.UnregisterNamedMessageHandler(MessageName);
        if (_manager.ConnectionApprovalCallback == ObserveApproval) _manager.ConnectionApprovalCallback = _nativeApproval;
        _nativeApproval = null;
        _manager.OnClientConnectedCallback -= HandleConnected;
        _manager.OnClientDisconnectCallback -= HandleDisconnected;
        _manager.OnClientStopped -= HandleStopped;
        _manager.OnServerStopped -= HandleStopped;
        _manager.OnServerStarted -= HandleServerStarted;
        _manager = null;
    }

    public void RegisterConnection(NetworkManager.ConnectionApprovalRequest request)
    {
        if (request.Payload != null && request.Payload.Length == 16)
            _connectionIdentities[request.ClientNetworkId] = new Guid(request.Payload);
    }

    void ObserveApproval(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        RegisterConnection(request);
        if (_nativeApproval != null)
        {
            _nativeApproval(request, response);
            return;
        }
        if (!_approveAll) return;
        response.Approved = true;
        response.CreatePlayerObject = _manager.NetworkConfig.PlayerPrefab != null;
        response.Pending = false;
    }

    public bool TryGetPlayerId(ulong clientId, out int playerId)
    {
        if (_connectionIdentities.TryGetValue(clientId, out Guid identity) &&
            _playerIdentities.TryGetValue(identity, out playerId)) return true;
        playerId = -1;
        return false;
    }

    public void RememberPlayer(ulong clientId, int playerId)
    {
        if (!_connectionIdentities.TryGetValue(clientId, out Guid identity)) return;
        Guid previous = identity;
        foreach (KeyValuePair<Guid, int> player in _playerIdentities)
        {
            if (player.Value != playerId) continue;
            previous = player.Key;
            break;
        }
        if (previous != identity) _playerIdentities.Remove(previous);
        _playerIdentities[identity] = playerId;
    }

    public void RestoreRoster(PlayerRoster roster)
    {
        if (_players != null) roster.RestoreSession(_players, _completed);
    }

    void HandleServerStarted()
    {
        _manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, Receive);
        StartCoroutine(EnsureRoster());
    }

    IEnumerator EnsureRoster()
    {
        yield return null;
        if (_manager != null && _manager.IsServer && PlayerRoster.Local == null)
            Instantiate(_sessionPrefab).GetComponent<NetworkObject>().Spawn();
    }

    void HandleConnected(ulong clientId)
    {
        _manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, Receive);
        PublishState();
    }

    void HandleDisconnected(ulong clientId)
    {
        if (_manager != null && _manager.IsServer && _pending != null)
        {
            _waiting.Remove(clientId);
            StopWhenReady();
        }
        PublishState();
    }

    public void Travel(string scene)
    {
        if (_manager == null || !_manager.IsConnectedClient || !Handles(scene) || IsTravelling) return;
        if (_manager.IsServer) BeginTravel(scene);
        else SendText(NetworkManager.ServerClientId, Request, scene);
    }

    void BeginTravel(string scene)
    {
        if (scene == SceneManager.GetActiveScene().name || IsTravelling) return;
        if (!Loader.CanLoad(scene)) return;
        if (PlayerRoster.InOverworld && PlayerRoster.Local != null && PlayerRoster.Local.HasCompletedCabin(scene)) return;
        _players = PlayerRoster.Local != null ? PlayerRoster.Local.Snapshot() : _players;
        if (PlayerRoster.Local != null) _completed = PlayerRoster.Local.CompletedScenes();
        if (scene == PlayerRoster.OverworldScene && !string.IsNullOrEmpty(_cabin))
        {
            var completed = new List<string>(_completed);
            if (!completed.Contains(_cabin)) completed.Add(_cabin);
            _completed = completed.ToArray();
            _cabin = null;
        }
        else if (PlayerRoster.InOverworld) _cabin = scene;
        var state = new TravelState { scene = scene, cabin = _cabin, players = _players, completed = _completed };
        string json = JsonUtility.ToJson(state);
        _waiting.Clear();
        foreach (ulong clientId in _manager.ConnectedClientsIds)
            if (clientId != _manager.LocalClientId) _waiting.Add(clientId);
        PrepareLocal(state);
        foreach (ulong clientId in _waiting) SendText(clientId, Prepare, json);
        StopWhenReady();
    }

    void PrepareLocal(TravelState state)
    {
        _pending = state;
        _players = state.players;
        _completed = state.completed;
        _cabin = state.cabin;
        _host = _manager.IsServer;
        var transport = _manager.GetComponent<UnityTransport>();
        _address = transport.ConnectionData.Address;
        _port = transport.ConnectionData.Port;
        Time.timeScale = 1f;
        PublishState();
    }

    void StopWhenReady()
    {
        if (_manager != null && _manager.IsServer && _pending != null && _waiting.Count == 0 && !_manager.ShutdownInProgress)
            _manager.Shutdown();
    }

    void HandleStopped(bool wasHost)
    {
        if (!_quitting && _pending != null && !_loading) StartCoroutine(LoadDestination());
        else if (_pending == null && wasHost)
        {
            _players = null;
            _completed = Array.Empty<string>();
            _cabin = null;
            _playerIdentities.Clear();
            _connectionIdentities.Clear();
        }
        PublishState();
    }

    IEnumerator LoadDestination()
    {
        _loading = true;
        string scene = _pending.scene;
        NetworkManager old = _manager;
        Unbind();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            root.SetActive(false);
        foreach (GameSessionManager bootstrap in FindObjectsByType<GameSessionManager>(FindObjectsSortMode.None))
            Destroy(bootstrap.gameObject);
        foreach (SessionManager session in FindObjectsByType<SessionManager>(FindObjectsSortMode.None))
            Destroy(session.gameObject);
        Destroy(old.gameObject);
        // Complete transport disposal and deferred destruction before native scene Awake runs.
        yield return null;
        Loader.Load(scene);
    }

    IEnumerator StartDestination(string scene)
    {
        yield return null;
        _manager.GetComponent<UnityTransport>().SetConnectionData(_address, _port, "0.0.0.0");
        _pending = null;
        _loading = false;
        StartSession(_host);
    }

    public void StartSession(bool host)
    {
        if (_manager == null || _manager.IsListening || IsTravelling) return;
        string scene = SceneManager.GetActiveScene().name;
        SessionDriver driver = scene == PlayerRoster.OverworldScene ? SessionDriver.SessionManager : FindDestination(scene).driver;
        switch (driver)
        {
            case SessionDriver.SessionManager:
                if (host) SessionManager.Local.StartHost(); else SessionManager.Local.StartClient();
                break;
            case SessionDriver.Maze:
                var maze = FindFirstObjectByType<MazeSessionManager>();
                if (host) maze.StartHost(); else maze.StartClient();
                break;
            case SessionDriver.Basic:
                var basic = FindFirstObjectByType<BasicSessionManager>();
                if (host) basic.StartHost(); else basic.StartClient();
                break;
            case SessionDriver.Buttons:
                (host ? _hostButton : _clientButton).onClick.Invoke();
                break;
            default:
                if (host) _manager.StartHost(); else _manager.StartClient();
                break;
        }
    }

    public void Disconnect() => _manager?.Shutdown();

    void Receive(ulong sender, FastBufferReader reader)
    {
        if (!reader.TryBeginRead(1)) return;
        reader.ReadValueSafe(out byte kind);
        if (kind == Ready && _manager.IsServer && _pending != null)
        {
            _waiting.Remove(sender);
            StopWhenReady();
            return;
        }
        reader.ReadValueSafe(out string text);
        if (kind == Prepare && sender == NetworkManager.ServerClientId && !_manager.IsServer)
        {
            PrepareLocal(JsonUtility.FromJson<TravelState>(text));
            using var writer = new FastBufferWriter(1, Allocator.Temp);
            writer.WriteValueSafe(Ready);
            _manager.CustomMessagingManager.SendNamedMessage(MessageName, sender, writer, NetworkDelivery.ReliableSequenced);
        }
        else if (kind == Request && _manager.IsServer && Handles(text)) BeginTravel(text);
    }

    void SendText(ulong recipient, byte kind, string text)
    {
        using var writer = new FastBufferWriter(Encoding.UTF8.GetByteCount(text) * 2 + 16, Allocator.Temp);
        writer.WriteValueSafe(kind);
        writer.WriteValueSafe(text);
        _manager.CustomMessagingManager.SendNamedMessage(MessageName, recipient, writer, NetworkDelivery.ReliableFragmentedSequenced);
    }

    void PublishState() => StateChanged?.Invoke(State);
}
