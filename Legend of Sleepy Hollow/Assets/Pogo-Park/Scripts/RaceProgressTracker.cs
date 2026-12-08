using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Netcode;
using UnityEngine;

// Tracks player progress, leaderboard positions, and final points via multiple points in the map
public class RaceProgressTracker : MonoBehaviour
{
    [SerializeField] Transform _spawnPoint;
    [SerializeField] Transform _finishPoint;
    [SerializeField] SpringTimer _springTimer;
    [SerializeField] PointsEventScript _pointsEventScript;
    [SerializeField] List<Transform> _routeWaypoints = new();
    [SerializeField] bool _debugLogs;

    const float PrintIntervalSeconds = 1f;

    float _nextPrintTime;
    bool _raceFinished;

    readonly Dictionary<ulong, PlayerProgress> _players = new();
    readonly Dictionary<ulong, float> _finishTimes = new();
    readonly List<PlayerProgress> _rankedPlayers = new();
    readonly List<PlayerProgress> _finalPlayers = new();
    Vector2[] _routePoints = System.Array.Empty<Vector2>();
    float[] _routeDistances = System.Array.Empty<float>();
    float _routeLength;

    public struct PlayerProgress
    {
        public ulong ClientId;
        public string PlayerName;
        public float Progress;
        public int Points;
        public int PlayerId;
        public bool HasFinished;
        public float FinishTime;
    }

    public IReadOnlyList<PlayerProgress> RankedPlayers => _rankedPlayers;
    public bool RaceFinished => _raceFinished;

    public void GetFinishCounts(out int totalPlayers, out int finishedPlayers)
    {
        totalPlayers = 0;
        finishedPlayers = 0;

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null ||
            !networkManager.IsListening ||
            networkManager.SpawnManager == null)
        {
            return;
        }

        foreach (NetworkObject networkObject in
                 networkManager.SpawnManager.SpawnedObjectsList)
        {
            if (networkObject == null ||
                !networkObject.IsPlayerObject ||
                !networkObject.TryGetComponent(
                    out SpringPlayerMovementInput player))
            {
                continue;
            }

            totalPlayers++;

            if (player.HasFinished)
                finishedPlayers++;
        }
    }

    public IReadOnlyList<PlayerProgress> FinalPlayers
    {
        get
        {
            if (!_raceFinished)
            {
                _finalPlayers.Clear();
                return _finalPlayers;
            }

            CaptureFinalProgress();
            _finalPlayers.Clear();

            foreach (PlayerProgress player in _players.Values)
                _finalPlayers.Add(player);

            _finalPlayers.Sort(CompareFinalResults);
            return _finalPlayers;
        }
    }

    void Awake()
    {
        if (_springTimer == null)
            _springTimer = FindFirstObjectByType<SpringTimer>();

        if (_pointsEventScript == null)
            _pointsEventScript = GetComponent<PointsEventScript>();

        if (_pointsEventScript == null)
            _pointsEventScript = FindFirstObjectByType<PointsEventScript>();

        RebuildRoute();
    }

    void OnEnable()
    {
        if (_springTimer != null)
            _springTimer.TimerExpired += HandleTimerExpired;
    }

    void OnDisable()
    {
        if (_springTimer != null)
            _springTimer.TimerExpired -= HandleTimerExpired;
    }

    void Update()
    {
        if (_raceFinished ||
            _spawnPoint == null ||
            _finishPoint == null ||
            _springTimer == null)
        {
            return;
        }

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null || !networkManager.IsListening)
            return;

        if (_routeLength <= Mathf.Epsilon)
            return;

        CapturePlayerProgress(networkManager);
        RefreshRankedPlayers();

        if (_rankedPlayers.Count == 0)
            return;

        if (AllPlayersFinished())
        {
            FinishRace(true, networkManager.IsServer);
            return;
        }

        if (networkManager.IsServer && Time.time >= _nextPrintTime)
        {
            _nextPrintTime = Time.time + PrintIntervalSeconds;

            if (_debugLogs)
                Debug.Log(BuildLiveLeaderboard(), this);
        }
    }

    public void RegisterPlayerFinished(SpringPlayerMovementInput player)
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        if (_raceFinished ||
            _springTimer == null ||
            !_springTimer.GameplayStarted ||
            networkManager == null ||
            !networkManager.IsServer ||
            player == null)
        {
            return;
        }

        NetworkObject networkObject =
            player.GetComponent<NetworkObject>();

        if (networkObject == null || !player.MarkFinished())
            return;

        ulong clientId = networkObject.OwnerClientId;
        PlayerRosterEntry? rosterEntry = FindRosterEntry(clientId);

        PlayerProgress finishedPlayer = new PlayerProgress
        {
            ClientId = clientId,
            PlayerId = rosterEntry.HasValue
                ? rosterEntry.Value.PlayerId
                : -1,
            PlayerName = rosterEntry.HasValue
                ? rosterEntry.Value.Username
                : $"Player {clientId + 1}",
            Progress = 100f,
            HasFinished = true,
            FinishTime = _springTimer.ElapsedTime
        };

        _players[clientId] = finishedPlayer;
        _finishTimes[clientId] = _springTimer.ElapsedTime;
        player.SetFinishTime(_springTimer.ElapsedTime);
        RefreshRankedPlayers();
    }

    void RefreshRankedPlayers()
    {
        _rankedPlayers.Clear();
        _rankedPlayers.AddRange(_players.Values);

        _rankedPlayers.Sort((a, b) =>
        {
            int progressOrder = b.Progress.CompareTo(a.Progress);

            return progressOrder != 0
                ? progressOrder
                : a.ClientId.CompareTo(b.ClientId);
        });
    }

    void CapturePlayerProgress(NetworkManager networkManager)
    {
        foreach (NetworkObject networkObject in
                 networkManager.SpawnManager.SpawnedObjectsList)
        {
            if (networkObject == null ||
                !networkObject.IsPlayerObject ||
                !networkObject.TryGetComponent(
                    out SpringPlayerMovementInput player))
            {
                continue;
            }

            ulong clientId = networkObject.OwnerClientId;

            float progress = player.HasFinished
                ? 100f
                : Mathf.Min(99f, GetRouteProgress(player.transform.position) * 100f);

            PlayerRosterEntry? rosterEntry =
                FindRosterEntry(clientId);

            _players[clientId] = new PlayerProgress
            {
                ClientId = clientId,
                PlayerId = rosterEntry.HasValue
                    ? rosterEntry.Value.PlayerId
                    : -1,
                PlayerName = rosterEntry.HasValue
                    ? rosterEntry.Value.Username
                    : $"Player {clientId + 1}",
                Progress = progress,
                Points = player.FinalPoints,
                HasFinished = player.HasFinished,
                FinishTime = player.FinishTime
            };
        }
    }

    bool AllPlayersFinished()
    {
        if (_rankedPlayers.Count == 0)
            return false;

        foreach (PlayerProgress player in _rankedPlayers)
        {
            if (player.Progress < 100f)
                return false;
        }

        return true;
    }

    bool AnyPlayerFinished()
    {
        foreach (PlayerProgress player in _players.Values)
        {
            if (player.HasFinished)
                return true;
        }

        return false;
    }

    void HandleTimerExpired()
    {
        NetworkManager networkManager = NetworkManager.Singleton;

        FinishRace(false, networkManager == null || networkManager.IsServer);
    }

    void FinishRace(bool allPlayersFinished, bool shouldLog)
    {
        if (_raceFinished)
            return;

        CaptureFinalProgress();
        AssignFinalPoints();
        RefreshRankedPlayers();
        _raceFinished = true;

        // On timeout SpringTimer has already entered its Finished state
        if (_springTimer.IsRunning)
            _springTimer.StopTimer();

        if (shouldLog)
        {
            if (allPlayersFinished)
                _springTimer.PlayVictorySound();
            else if (AnyPlayerFinished())
                _springTimer.PlayRaceIncompleteSound();
            else
                _springTimer.PlayNoPlayersFinishedSound();
        }

        if (!shouldLog || !_debugLogs)
            return;

        StringBuilder message = new StringBuilder();

        if (allPlayersFinished)
            message.AppendLine("All players reached the end!");

        message.Append(BuildFinalResults());
        Debug.Log(message.ToString());
    }

    void CaptureFinalProgress()
    {
        if (_spawnPoint == null || _finishPoint == null)
            return;

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null ||
            !networkManager.IsListening ||
            networkManager.SpawnManager == null)
        {
            return;
        }

        if (_routeLength > Mathf.Epsilon)
            CapturePlayerProgress(networkManager);
    }

    void RebuildRoute()
    {
        List<Vector2> points = new();

        if (_spawnPoint != null)
            AddRoutePoint(points, _spawnPoint.position);

        if (_routeWaypoints != null)
        {
            foreach (Transform waypoint in _routeWaypoints)
            {
                if (waypoint != null)
                    AddRoutePoint(points, waypoint.position);
            }
        }

        if (_finishPoint != null)
            AddRoutePoint(points, _finishPoint.position);

        _routePoints = points.ToArray();
        _routeDistances = new float[_routePoints.Length];
        _routeLength = 0f;

        for (int i = 1; i < _routePoints.Length; i++)
        {
            _routeLength += Vector2.Distance(
                _routePoints[i - 1],
                _routePoints[i]);

            _routeDistances[i] = _routeLength;
        }

        if (_routeLength <= Mathf.Epsilon)
        {
            Debug.LogError(
                "RaceProgressTracker needs Spawn Point, Finish Point, and a route with non-zero length in the XY plane.",
                this);
        }
    }

    static void AddRoutePoint(List<Vector2> points, Vector3 position)
    {
        Vector2 point = new Vector2(position.x, position.y);

        if (points.Count == 0 ||
            (points[points.Count - 1] - point).sqrMagnitude > 0.0001f)
        {
            points.Add(point);
        }
    }

    float GetRouteProgress(Vector3 worldPosition)
    {
        if (_routePoints.Length < 2 || _routeLength <= Mathf.Epsilon)
            return 0f;

        Vector2 position = new Vector2(worldPosition.x, worldPosition.y);
        float closestDistanceSquared = float.PositiveInfinity;
        float distanceAlongRoute = 0f;

        for (int i = 0; i < _routePoints.Length - 1; i++)
        {
            Vector2 start = _routePoints[i];
            Vector2 segment = _routePoints[i + 1] - start;
            float segmentLengthSquared = segment.sqrMagnitude;

            if (segmentLengthSquared <= Mathf.Epsilon)
                continue;

            float t = Mathf.Clamp01(
                Vector2.Dot(position - start, segment) /
                segmentLengthSquared);

            Vector2 closestPoint = start + segment * t;
            float distanceSquared = (position - closestPoint).sqrMagnitude;

            if (distanceSquared >= closestDistanceSquared)
                continue;

            closestDistanceSquared = distanceSquared;
            float segmentLength = Mathf.Sqrt(segmentLengthSquared);
            distanceAlongRoute =
                _routeDistances[i] + t * segmentLength;
        }

        return Mathf.Clamp01(distanceAlongRoute / _routeLength);
    }

    void OnDrawGizmosSelected()
    {
        List<Vector3> points = new();

        if (_spawnPoint != null)
        {
            points.Add(new Vector3(
                _spawnPoint.position.x,
                _spawnPoint.position.y,
                0f));
        }

        if (_routeWaypoints != null)
        {
            foreach (Transform waypoint in _routeWaypoints)
            {
                if (waypoint != null)
                {
                    points.Add(new Vector3(
                        waypoint.position.x,
                        waypoint.position.y,
                        0f));
                }
            }
        }

        if (_finishPoint != null)
        {
            points.Add(new Vector3(
                _finishPoint.position.x,
                _finishPoint.position.y,
                0f));
        }

        Gizmos.color = Color.cyan;

        for (int i = 0; i < points.Count; i++)
        {
            Gizmos.DrawSphere(points[i], 0.45f);

            if (i + 1 < points.Count)
                Gizmos.DrawLine(points[i], points[i + 1]);
        }
    }

    void AssignFinalPoints()
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        bool isServer = networkManager != null && networkManager.IsServer;
        List<ulong> clientIds = new List<ulong>(_players.Keys);

        foreach (ulong clientId in clientIds)
        {
            PlayerProgress player = _players[clientId];

            player.Points = _pointsEventScript != null
                ? _pointsEventScript.CalculatePoints(player.Progress)
                : Mathf.Clamp(
                    Mathf.RoundToInt(player.Progress),
                    0,
                    100);

            // The server adds this round's points to the player's session total
            if (isServer)
            {
                PlayerRoster roster = PlayerRoster.Local;

                PlayerRosterEntry? rosterEntry =
                    roster != null
                        ? roster.FindByClientId(clientId)
                        : null;

                if (rosterEntry.HasValue)
                {
                    player.PlayerId = rosterEntry.Value.PlayerId;

                    PlayerRoster.AddPoints(
                        player.PlayerId,
                        player.Points);
                }
                else
                {
                    Debug.LogWarning(
                        $"RaceProgressTracker: client {clientId} is not on PlayerRoster; " +
                        "their points were not added to the session total.",
                        this);
                }
            }

            _players[clientId] = player;

            if (networkManager == null ||
                !networkManager.IsServer ||
                networkManager.SpawnManager == null)
            {
                continue;
            }

            foreach (NetworkObject networkObject in
                     networkManager.SpawnManager.SpawnedObjectsList)
            {
                if (networkObject == null ||
                    !networkObject.IsPlayerObject ||
                    networkObject.OwnerClientId != clientId)
                {
                    continue;
                }

                if (networkObject.TryGetComponent(
                    out SpringPlayerMovementInput movement))
                {
                    movement.SetFinalPoints(player.Points);
                }

                break;
            }
        }
    }

    static PlayerRosterEntry? FindRosterEntry(ulong clientId)
    {
        PlayerRoster roster = PlayerRoster.Local;

        return roster != null
            ? roster.FindByClientId(clientId)
            : null;
    }

    string BuildLiveLeaderboard()
    {
        StringBuilder message = new StringBuilder();

        for (int i = 0; i < _rankedPlayers.Count; i++)
        {
            if (i > 0)
                message.Append(" - ");

            int place = i + 1;

            message.Append(place)
                .Append(GetPlaceSuffix(place))
                .Append(" Place: ")
                .Append(_rankedPlayers[i].PlayerName)
                .Append(" (")
                .Append(Mathf.RoundToInt(_rankedPlayers[i].Progress))
                .Append("%)");
        }

        return message.ToString();
    }

    string BuildFinalResults()
    {
        List<PlayerProgress> players =
            new List<PlayerProgress>(_players.Values);

        players.Sort(CompareFinalResults);

        StringBuilder message = new StringBuilder();

        for (int i = 0; i < players.Count; i++)
        {
            int place = i + 1;

            message.Append(place)
                .Append(GetPlaceSuffix(place))
                .Append(" Place: ")
                .Append(players[i].PlayerName)
                .Append(" (")
                .Append(Mathf.RoundToInt(players[i].Progress))
                .Append("%, ")
                .Append(players[i].Points)
                .Append(" points, ");

            if (_finishTimes.TryGetValue(
                    players[i].ClientId,
                    out float finishTime))
            {
                message.Append(
                    finishTime.ToString(
                        "F3",
                        CultureInfo.InvariantCulture))
                    .Append('s');
            }
            else
            {
                message.Append("n/a");
            }

            message.AppendLine(")");
        }

        return message.ToString();
    }

    static int CompareFinalResults(PlayerProgress a, PlayerProgress b)
    {
        if (a.HasFinished && b.HasFinished)
        {
            int timeOrder = a.FinishTime.CompareTo(b.FinishTime);

            return timeOrder != 0
                ? timeOrder
                : a.ClientId.CompareTo(b.ClientId);
        }

        if (a.HasFinished)
            return -1;

        if (b.HasFinished)
            return 1;

        int progressOrder = b.Progress.CompareTo(a.Progress);

        return progressOrder != 0
            ? progressOrder
            : a.ClientId.CompareTo(b.ClientId);
    }

    static string GetPlaceSuffix(int place)
    {
        int lastTwoDigits = place % 100;

        if (lastTwoDigits >= 11 && lastTwoDigits <= 13)
            return "th";

        return (place % 10) switch
        {
            1 => "st",
            2 => "nd",
            3 => "rd",
            _ => "th"
        };
    }
}