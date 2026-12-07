using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CabinMinigame : MonoBehaviour
{
    [SerializeField] string _sceneName;
    [SerializeField] string _displayName;
    [SerializeField] BoxCollider _entrance;
    [SerializeField] BoxCollider _interior;
    [SerializeField] GameObject _intactCollisions;
    [SerializeField] Collider _ruinBlocker;
    [SerializeField] TMP_Text _nameLabel;
    [SerializeField] GameObject _intact;
    [SerializeField] GameObject _ruin;
    [SerializeField] GameTeam _realmTeam;
    [SerializeField, Min(12f)] float _labelPixelHeight = 24f;

    static readonly List<CabinMinigame> Cabins = new();
    Camera _labelCamera;
    Bounds _interiorBounds;
    bool _completed;
    bool _displayedCompleted;
    int _displayedVotes;
    float _labelLineHeight;
    float _labelAspect;
    float _labelOrthographicSize;

    internal FixedString64Bytes SceneKey { get; private set; }
    internal string DisplayName => _displayName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCabins() => Cabins.Clear();

    public static bool IsInsideCabin(Vector3 position)
    {
        foreach (CabinMinigame cabin in Cabins)
            if (cabin.Contains(position)) return true;
        return false;
    }

    bool Contains(Vector3 position) => !_completed && _interior.enabled &&
        _interiorBounds.Contains(_interior.transform.InverseTransformPoint(position));

    internal static CabinMinigame VotingCabinAt(Vector3 position, GameTeam team, FixedString64Bytes scene = default)
    {
        Scene activeScene = SceneManager.GetActiveScene();
        foreach (CabinMinigame cabin in Cabins)
            if (cabin.gameObject.scene == activeScene && cabin._realmTeam == team &&
                !cabin.SceneKey.IsEmpty && (scene.IsEmpty || cabin.SceneKey.Equals(scene)) &&
                cabin.Contains(position))
                return cabin;
        return null;
    }

    internal static bool AllEligibleCabinsRuined(PlayerRoster roster, Scene scene)
    {
        bool hasCabins = false;
        foreach (CabinMinigame cabin in Cabins)
        {
            if (cabin.gameObject.scene != scene || cabin.SceneKey.IsEmpty) continue;
            if (!roster.HasCompletedCabin(cabin._sceneName)) return false;
            hasCabins = true;
        }
        return hasCabins;
    }

    void OnEnable()
    {
        _interiorBounds = new Bounds(_interior.center, _interior.size);
        OverworldSessionHandoff handoff = OverworldSessionHandoff.Local;
        SceneKey = default;
        if (gameObject.scene.name == PlayerRoster.OverworldScene && _sceneName != PlayerRoster.OverworldScene &&
            handoff != null && handoff.Handles(_sceneName) && Application.CanStreamedLevelBeLoaded(_sceneName))
            SceneKey = new FixedString64Bytes(_sceneName);

        _nameLabel.outlineColor = Color.black;
        _nameLabel.outlineWidth = 0.3f;
        Cabins.Add(this);
        PlayerRoster.CabinProgressChanged += RefreshProgress;
        PlayerRoster.CabinVotesChanged += RefreshLabel;
        RefreshProgress();
    }

    void Start()
    {
        if (gameObject.scene.name == PlayerRoster.OverworldScene)
            CabinVoteHud.EnsureFor(gameObject.scene);
    }

    void OnDisable()
    {
        Cabins.Remove(this);
        PlayerRoster.CabinProgressChanged -= RefreshProgress;
        PlayerRoster.CabinVotesChanged -= RefreshLabel;
    }

    void RefreshProgress()
    {
        _completed = PlayerRoster.Local != null && PlayerRoster.Local.HasCompletedCabin(_sceneName);
        _intact.SetActive(!_completed);
        _ruin.SetActive(_completed);
        _entrance.enabled = !_completed;
        _interior.enabled = !_completed;
        _intactCollisions.SetActive(!_completed);
        _ruinBlocker.enabled = _completed;
        RefreshLabel();
    }

    void RefreshLabel()
    {
        PlayerRoster roster = PlayerRoster.Local;
        int votes = !_completed && !SceneKey.IsEmpty ? roster?.CountCabinVotes(SceneKey) ?? 0 : -1;
        if (_labelLineHeight > 0f && _displayedCompleted == _completed && _displayedVotes == votes) return;
        _displayedCompleted = _completed;
        _displayedVotes = votes;

        string label = _displayName;
        if (_completed) label += "\n<size=65%>COMPLETED — SEALED</size>";
        else if (votes >= 0) label += $"\n<size=80%><color=#FFFFFF>Votes: {votes}</color></size>";

        _nameLabel.text = label;
        _nameLabel.color = _realmTeam == GameTeam.Ghost ? new Color(0.65f, 0.92f, 1f) : new Color(1f, 0.87f, 0.6f);
        _nameLabel.ForceMeshUpdate();
        TMP_LineInfo line = _nameLabel.textInfo.lineInfo[0];
        _labelLineHeight = line.ascender - line.descender;
        _labelAspect = 0f;
    }

    void LateUpdate()
    {
        if (_labelCamera == null) _labelCamera = Camera.main;
        if (_labelCamera == null || _labelLineHeight <= 0f) return;
        Transform label = _nameLabel.transform;
        if (label.rotation != _labelCamera.transform.rotation) label.rotation = _labelCamera.transform.rotation;
        if (_labelAspect == _labelCamera.aspect && _labelOrthographicSize == _labelCamera.orthographicSize) return;
        _labelAspect = _labelCamera.aspect;
        _labelOrthographicSize = _labelCamera.orthographicSize;
        float scale = 2f * _labelOrthographicSize * _labelPixelHeight * Mathf.Sqrt(_labelAspect / (1920f * 1080f)) / _labelLineHeight;
        if (!Mathf.Approximately(label.localScale.x, scale)) label.localScale = Vector3.one * scale;
    }
}
