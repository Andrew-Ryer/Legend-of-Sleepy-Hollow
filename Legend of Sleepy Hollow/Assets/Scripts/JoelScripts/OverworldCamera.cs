using UnityEngine;

[ExecuteAlways]
[DefaultExecutionOrder(-10)]
[RequireComponent(typeof(Camera))]
public sealed class OverworldCamera : MonoBehaviour
{
    [SerializeField] OverworldRealm _realm;
    [SerializeField] Bounds _mapBounds = new(new Vector3(0f, 4f, 0f), new Vector3(44f, 8f, 44f));
    [SerializeField] Vector3 _viewOffset = new(0f, 42f, -32f);
    [SerializeField] Vector2 _screenPadding = new(0.05f, 0.15f);

    Camera _camera;
    float _aspect;
    Transform _area;

    void OnEnable()
    {
        _camera = GetComponent<Camera>();
        _aspect = 0f;
    }

    void OnValidate() => _aspect = 0f;

    void LateUpdate()
    {
        OverworldRealm realm = _realm;
        if (realm == null) return;
        Transform area = realm.ActiveArea;
        if (_camera.aspect == _aspect && area == _area) return;
        _aspect = _camera.aspect;
        _area = area;
        Vector3 right = transform.right;
        Vector3 up = transform.up;
        Vector3 extents = _mapBounds.extents;
        float halfWidth = Mathf.Abs(right.x) * extents.x + Mathf.Abs(right.y) * extents.y + Mathf.Abs(right.z) * extents.z;
        float halfHeight = Mathf.Abs(up.x) * extents.x + Mathf.Abs(up.y) * extents.y + Mathf.Abs(up.z) * extents.z;
        _camera.orthographicSize = Mathf.Max(
            halfHeight / (1f - 2f * _screenPadding.y),
            halfWidth / (_aspect * (1f - 2f * _screenPadding.x)));
        Vector3 offset = _viewOffset - right * Vector3.Dot(_viewOffset, right) - up * Vector3.Dot(_viewOffset, up);
        transform.position = area.TransformPoint(_mapBounds.center) + offset;
    }
}
