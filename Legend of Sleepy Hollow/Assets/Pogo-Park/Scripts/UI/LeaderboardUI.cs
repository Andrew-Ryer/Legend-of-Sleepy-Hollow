using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LeaderboardUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] RaceProgressTracker _raceProgressTracker;
    [SerializeField] RectTransform _leaderboardBackground;
    [SerializeField] RectTransform _leaderboardFrame;
    [SerializeField] RectTransform _slotContainer;
    [SerializeField] RectTransform _slotTemplate;

    [Header("Sizing")]
    [SerializeField, Min(1)] int _startingSlotCapacity = 4;
    [SerializeField, Min(1f)] float _rowSpacing = 20f;

    [Header("Animation")]
    [SerializeField, Min(0f)] float _moveSmoothTime = 0.18f;
    [SerializeField, Min(0f)] float _resizeSmoothTime = 0.18f;

    const float RefreshIntervalSeconds = 0.15f;

    static readonly Color MortalSlotColor = new Color32(0x7C, 0xFF, 0x7C, 0xFF);
    static readonly Color GhostSlotColor = new Color32(0x00, 0xF5, 0xFF, 0xFF);

    readonly Dictionary<ulong, LeaderboardRow> _rowsByClient = new();
    readonly List<LeaderboardRow> _allRows = new();
    readonly HashSet<ulong> _clientsInCurrentRanking = new();
    readonly List<ulong> _clientsToRemove = new();

    Vector2 _firstRowPosition;
    float _panelChromeHeight;
    float _targetPanelHeight;
    float _panelHeightVelocity;
    float _nextRefreshTime;

    class LeaderboardRow
    {
        public RectTransform Transform;
        public TMP_Text Text;
        public Image Background;
        public Image PlayerFrame;
        public Color DefaultTextColor;
        public Color DefaultBackgroundColor;
        public Color DefaultPlayerFrameColor;
        public bool HasBackground;
        public bool HasPlayerFrame;
        public ulong ClientId;
        public bool HasClient;
        public bool HasTargetPosition;
        public Vector2 TargetPosition;
        public Vector2 PositionVelocity;
    }

    void Awake()
    {
        if (_raceProgressTracker == null)
            _raceProgressTracker = FindFirstObjectByType<RaceProgressTracker>();

        if (_leaderboardBackground == null)
            _leaderboardBackground = transform as RectTransform;

        if (_slotContainer == null)
            _slotContainer = _leaderboardBackground;

        if (_leaderboardBackground == null ||
            _slotContainer == null ||
            _slotTemplate == null)
        {
            Debug.LogError(
                "LeaderboardUI needs the Leaderboard background, slot container, and slot template assigned.",
                this);
            enabled = false;
            return;
        }

        if (_slotTemplate.parent != _slotContainer)
            _slotTemplate.SetParent(_slotContainer, true);

        if (_leaderboardFrame != null)
            StretchFrameToBackground();

        _firstRowPosition = _slotTemplate.anchoredPosition;
        _panelChromeHeight = Mathf.Max(0f, _leaderboardBackground.rect.height - (_rowSpacing * _startingSlotCapacity));
        _targetPanelHeight = _leaderboardBackground.rect.height;

        if (_slotTemplate.GetComponentInChildren<TMP_Text>(true) == null)
        {
            Debug.LogError("The leaderboard slot template needs a TextMeshPro UI child.", _slotTemplate);
            enabled = false;
            return;
        }

        _slotTemplate.gameObject.SetActive(false);
    }

    void StretchFrameToBackground()
    {
        if (_leaderboardFrame.parent != _leaderboardBackground)
            _leaderboardFrame.SetParent(_leaderboardBackground, false);

        _leaderboardFrame.anchorMin = Vector2.zero;
        _leaderboardFrame.anchorMax = Vector2.one;
        _leaderboardFrame.pivot = new Vector2(0.5f, 0.5f);
        _leaderboardFrame.offsetMin = Vector2.zero;
        _leaderboardFrame.offsetMax = Vector2.zero;
        _leaderboardFrame.anchoredPosition = Vector2.zero;
        _leaderboardFrame.localScale = Vector3.one;
        _leaderboardFrame.localRotation = Quaternion.identity;
        _leaderboardFrame.SetAsFirstSibling();
    }

    void Update()
    {
        if (_raceProgressTracker != null && Time.unscaledTime >= _nextRefreshTime)
        {
            _nextRefreshTime = Time.unscaledTime + RefreshIntervalSeconds;
            RefreshRows(_raceProgressTracker.RankedPlayers);
        }

        AnimateRowsAndPanel();
    }

    void RefreshRows(IReadOnlyList<RaceProgressTracker.PlayerProgress> rankings)
    {
        _clientsInCurrentRanking.Clear();
        _clientsToRemove.Clear();

        PlayerRoster roster = PlayerRoster.Local;

        for (int i = 0; i < rankings.Count; i++)
        {
            RaceProgressTracker.PlayerProgress player = rankings[i];
            _clientsInCurrentRanking.Add(player.ClientId);

            if (!_rowsByClient.TryGetValue(player.ClientId, out LeaderboardRow row))
            {
                row = GetAvailableRow();
                if (row == null)
                    return;

                row.ClientId = player.ClientId;
                row.HasClient = true;
                row.HasTargetPosition = false;
                row.PositionVelocity = Vector2.zero;
                _rowsByClient[player.ClientId] = row;
            }

            row.Transform.gameObject.SetActive(true);
            row.Text.text = $"{i + 1}. {player.PlayerName} ({Mathf.RoundToInt(player.Progress)}%)";
            row.TargetPosition = _firstRowPosition + Vector2.down * (_rowSpacing * i);

            if (!row.HasTargetPosition)
            {
                // New rows start at their current rank and existing rows are animated when passed by another player
                row.Transform.anchoredPosition = row.TargetPosition;
                row.HasTargetPosition = true;
            }

            ApplyTeamColor(row, roster, player.ClientId);
            row.Transform.SetAsLastSibling();
        }

        foreach (KeyValuePair<ulong, LeaderboardRow> entry in _rowsByClient)
        {
            if (!_clientsInCurrentRanking.Contains(entry.Key))
                _clientsToRemove.Add(entry.Key);
        }

        foreach (ulong clientId in _clientsToRemove)
        {
            LeaderboardRow row = _rowsByClient[clientId];
            row.HasClient = false;
            row.HasTargetPosition = false;
            row.Transform.gameObject.SetActive(false);
            _rowsByClient.Remove(clientId);
        }

        _targetPanelHeight = _panelChromeHeight + (_rowSpacing * rankings.Count);
    }

    static void ApplyTeamColor(LeaderboardRow row, PlayerRoster roster, ulong clientId)
    {
        PlayerRosterEntry? rosterEntry = roster != null ? roster.FindByClientId(clientId) : null;

        if (!rosterEntry.HasValue)
        {
            RestoreDefaultColors(row);
            return;
        }

        Color teamColor = GetTeamSlotColor(rosterEntry.Value.Team);

        if (row.Background != null)
            row.Background.color = teamColor;

        if (row.PlayerFrame != null)
            row.PlayerFrame.color = teamColor;

        if (row.Background == null && row.PlayerFrame == null)
            row.Text.color = teamColor;
    }

    static void RestoreDefaultColors(LeaderboardRow row)
    {
        row.Text.color = row.DefaultTextColor;

        if (row.Background != null)
            row.Background.color = row.DefaultBackgroundColor;

        if (row.PlayerFrame != null)
            row.PlayerFrame.color = row.DefaultPlayerFrameColor;
    }

    static Color GetTeamSlotColor(GameTeam team)
    {
        return team switch
        {
            GameTeam.Mortal => MortalSlotColor,
            GameTeam.Ghost => GhostSlotColor,
            _ => Color.white
        };
    }

    LeaderboardRow GetAvailableRow()
    {
        foreach (LeaderboardRow row in _allRows)
        {
            if (!row.HasClient)
                return row;
        }

        RectTransform rowTransform = Instantiate(_slotTemplate, _slotContainer, false);
        rowTransform.name = $"Leaderboard Slot {_allRows.Count + 1}";
        rowTransform.gameObject.SetActive(true);

        LeaderboardRow newRow = CreateRow(rowTransform);
        if (newRow == null)
        {
            Destroy(rowTransform.gameObject);
            return null;
        }

        _allRows.Add(newRow);
        return newRow;
    }

    LeaderboardRow CreateRow(RectTransform rowTransform)
    {
        TMP_Text text = rowTransform.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            Debug.LogError("The leaderboard slot template needs a TextMeshPro UI child.", rowTransform);
            return null;
        }

        Image playerFrame = null;
        foreach (Image image in rowTransform.GetComponentsInChildren<Image>(true))
        {
            if (image.name.ToLowerInvariant() == "player frame")
            {
                playerFrame = image;
                break;
            }
        }

        Image background = rowTransform.GetComponent<Image>();

        return new LeaderboardRow
        {
            Transform = rowTransform,
            Text = text,
            Background = background,
            PlayerFrame = playerFrame,
            DefaultTextColor = text.color,
            DefaultBackgroundColor = background != null ? background.color : Color.white,
            DefaultPlayerFrameColor = playerFrame != null ? playerFrame.color : Color.white
        };
    }

    void AnimateRowsAndPanel()
    {
        float deltaTime = Time.unscaledDeltaTime;

        foreach (LeaderboardRow row in _allRows)
        {
            if (!row.HasClient || !row.Transform.gameObject.activeSelf || !row.HasTargetPosition)
                continue;

            if (_moveSmoothTime <= 0f)
            {
                row.Transform.anchoredPosition = row.TargetPosition;
            }
            else
            {
                row.Transform.anchoredPosition = Vector2.SmoothDamp(
                    row.Transform.anchoredPosition,
                    row.TargetPosition,
                    ref row.PositionVelocity,
                    _moveSmoothTime,
                    Mathf.Infinity,
                    deltaTime);
            }
        }

        if (_leaderboardBackground == null)
            return;

        float currentHeight = _leaderboardBackground.rect.height;
        if (_resizeSmoothTime <= 0f)
        {
            currentHeight = _targetPanelHeight;
        }
        else
        {
            currentHeight = Mathf.SmoothDamp(
                currentHeight,
                _targetPanelHeight,
                ref _panelHeightVelocity,
                _resizeSmoothTime,
                Mathf.Infinity,
                deltaTime);
        }

        _leaderboardBackground.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical,
            currentHeight);
    }
}
