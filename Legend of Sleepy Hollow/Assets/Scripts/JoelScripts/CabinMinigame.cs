using System.Collections;
using TMPro;
using System.Collections.Generic;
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

    static CabinMinigame _enteringCabin;
    //Error?
    TextMeshPro _nameLabel;
    Camera _labelCamera;
    bool _completed;
    bool _entryRequested;
    float _labelLineHeight;
    float _labelAspect;
    float _labelOrthographicSize;
    static readonly List<CabinMinigame> Cabins = new();
    Bounds _entryBounds;
    Bounds _interiorBounds;
    Matrix4x4 _worldToCabin;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCabins() => Cabins.Clear();

    public static bool IsInsideCabin(Vector3 position)
    {
        foreach (CabinMinigame cabin in Cabins)
            if (!cabin._completed && cabin._interiorBounds.Contains(cabin._worldToCabin.MultiplyPoint3x4(position)))
                return true;
        return false;
    }

    void OnEnable()
    {
        _worldToCabin = transform.worldToLocalMatrix;
        _entryBounds = new Bounds(_entrance.center, _entrance.size);
        _interiorBounds = new Bounds(_interior.center, _interior.size);
        Cabins.Add(this);
        _labelCamera = Camera.main;
        PlayerRoster.CabinProgressChanged += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        Cabins.Remove(this);
        PlayerRoster.CabinProgressChanged -= Refresh;
    }

    void Refresh()
    {
        _completed = PlayerRoster.Local != null && PlayerRoster.Local.HasCompletedCabin(_sceneName);
        bool ghost = _realmTeam == GameTeam.Ghost;
        _intact.SetActive(!_completed);
        _ruin.SetActive(_completed);
        _entrance.enabled = !_completed;
        _interior.enabled = !_completed;
        _intactCollisions.SetActive(!_completed);
        _ruinBlocker.enabled = _completed;
        _nameLabel.text = _completed ? $"{_displayName}\n<size=65%>COMPLETED — SEALED</size>" : _displayName;
        _nameLabel.color = ghost ? new Color(0.65f, 0.92f, 1f) : new Color(1f, 0.87f, 0.6f);
        _nameLabel.ForceMeshUpdate();
        TMP_LineInfo line = _nameLabel.textInfo.lineInfo[0];
        _labelLineHeight = line.ascender - line.descender;
        _labelAspect = 0f;
    }

    void LateUpdate()
    {
        if (_labelCamera == null || _labelLineHeight <= 0f) return;
        Transform label = _nameLabel.transform;
        if (label.rotation != _labelCamera.transform.rotation) label.rotation = _labelCamera.transform.rotation;
        if (_labelAspect == _labelCamera.aspect && _labelOrthographicSize == _labelCamera.orthographicSize) return;
        _labelAspect = _labelCamera.aspect;
        _labelOrthographicSize = _labelCamera.orthographicSize;
        float scale = 2f * _labelOrthographicSize * _labelPixelHeight * Mathf.Sqrt(_labelAspect / (1920f * 1080f)) / _labelLineHeight;
        if (!Mathf.Approximately(label.localScale.x, scale)) label.localScale = Vector3.one * scale;
    }

    void OnTriggerStay(Collider other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (_completed || _entryRequested || player == null || !player.IsSpawned || !player.IsOwner || !player.IsHost) return;
        if (OverworldRealm.LocalTeam != _realmTeam) return;
        if (!_entryBounds.Contains(_worldToCabin.MultiplyPoint3x4(player.transform.position))) return;
        _entryRequested = true;
        PlayerRoster.GoTo(_sceneName);
    }

    void OnTriggerExit(Collider other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player != null && player.IsOwner &&
            !_entryBounds.Contains(_worldToCabin.MultiplyPoint3x4(player.transform.position)))
            _entryRequested = false;
    }
}
