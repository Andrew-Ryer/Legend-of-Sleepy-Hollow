using UnityEngine;

// Places one prefab per material band at regular distances along a SplinePath
// Each prefab is positioned relative to its band's outside edge
public class RoadObjectInstantiator : MonoBehaviour
{
    [SerializeField] SplinePath _splinePath;
    [SerializeField] RoadMeshGeneratorStarter _roadMesh;
    public GameObject[] objectsToInstantiate;

    [Header("Placement")]
    [SerializeField, Min(0)] int _objectCount = 1;
    [SerializeField, Min(0f)] float _spacing = 5f;
    [SerializeField, Min(0f)] float _startDistance = 1.75f;
    [SerializeField] bool _alignToRoad = true;
    [SerializeField] bool _rebuildEveryFrame;

    [Header("Band Placement")]
    [SerializeField] float[] _bandInsets = new float[0]; // Inset for each band. Positive values move objects inward from the road edge, negative values place them outside the edge
    [SerializeField, HideInInspector] float _edgeInset = -1f;
    [SerializeField] bool _useLeftEdge;
    [SerializeField] bool _spawnOnBothSides;

    [Header("Generated Objects")]
    [SerializeField] Transform _objectsParent;
    [SerializeField, HideInInspector] Transform _generatedObjects;

    bool _needsRefresh = true;
    int _lastSettingsHash;

    void OnValidate()
    {
        if (Application.isPlaying)
            _needsRefresh = true;
    }

    void Start()
    {
        ResolveReferences();
        _needsRefresh = true;
        RefreshIfNeeded();
    }

    void Update()
    {
        // The road's own checkbox should keep its roadside objects in sync too
        bool refreshWhileEditing = _rebuildEveryFrame || (_roadMesh != null && _roadMesh.rebuildEveryFrame);

        if (refreshWhileEditing && SettingsHash() != _lastSettingsHash)
            _needsRefresh = true;

        RefreshIfNeeded();
    }

    void ResolveReferences()
    {
        if (_splinePath == null)
            _splinePath = GetComponent<SplinePath>();

        if (_roadMesh == null)
            _roadMesh = GetComponent<RoadMeshGeneratorStarter>();
    }

    void RefreshIfNeeded()
    {
        if (!_needsRefresh)
            return;

        _needsRefresh = false;
        RebuildObjects();
        _lastSettingsHash = SettingsHash();
    }

    void RebuildObjects()
    {
        ResolveReferences();
        EnsureGeneratedObjectsParent();
        ClearGeneratedObjects();

        if (_splinePath == null)
        {
            Debug.LogError("RoadObjectInstantiator needs a SplinePath reference.", this);
            return;
        }

        if (objectsToInstantiate == null || objectsToInstantiate.Length == 0)
        {
            Debug.LogWarning("Add at least one prefab to Objects To Instantiate.", this);
            return;
        }

        if (_objectCount <= 0)
            return;

        if (_splinePath.points == null || _splinePath.points.Length < 4 ||
            (_splinePath.points.Length - 1) % 3 != 0)
        {
            Debug.LogError("SplinePath needs 3n + 1 control points before objects can be placed.", this);
            return;
        }

        // The distance lookup must be rebuilt after control points move so the
        // placement distances continue to match the current curve
        _splinePath.BuildDistanceTable();
        float pathLength = _splinePath.TotalLength;

        if (_roadMesh == null)
        {
            Debug.LogError("Assign the RoadMeshGeneratorStarter so each object can be placed relative to its material band.", this);
            return;
        }

        if (objectsToInstantiate.Length > _roadMesh.BandCount)
        {
            Debug.LogWarning("There are more object prefabs than road material bands. Add matching material bands or remove the extra prefabs.", this);
            return;
        }

        int spawnedCount = 0;

        for (int i = 0; i < _objectCount; i++)
        {
            float distance = _startDistance + i * _spacing;
            if (distance > pathLength)
            {
                Debug.LogWarning($"Only spawned {spawnedCount} instances. The requested count and spacing exceed the spline length.", this);
                break;
            }

            float parameter = _splinePath.ParameterAtDistance(distance);
            Vector3 center = _splinePath.SamplePoint(parameter);
            Vector3 tangent = _splinePath.SampleTangent(parameter).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
            if (side.sqrMagnitude < 0.001f)
                side = Vector3.right;

            Quaternion roadRotation = tangent.sqrMagnitude > 0.001f ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;

            for (int bandIndex = 0; bandIndex < objectsToInstantiate.Length; bandIndex++)
            {
                GameObject prefab = objectsToInstantiate[bandIndex];
                if (prefab == null)
                    continue;

                float inset = _bandInsets != null && bandIndex < _bandInsets.Length ? _bandInsets[bandIndex] : _edgeInset;
                float offset = Mathf.Max(0f, _roadMesh.GetBandOuterEdgeOffset(bandIndex) - inset);
                // Apply the prefab's rotation as an offset after aligning it to the road
                Quaternion rotation = _alignToRoad ? roadRotation * prefab.transform.localRotation : prefab.transform.rotation;

                if (_spawnOnBothSides)
                {
                    Instantiate(prefab, center + side * offset, rotation, _generatedObjects);
                    Instantiate(prefab, center - side * offset, rotation, _generatedObjects);
                    spawnedCount += 2;
                }
                else
                {
                    float signedOffset = _useLeftEdge ? -offset : offset;
                    Instantiate(prefab, center + side * signedOffset, rotation, _generatedObjects);
                    spawnedCount++;
                }
            }
        }
    }

    void EnsureGeneratedObjectsParent()
    {
        // Keeping generated copies under this road object makes them follow it
        // when the road GameObject itself is moved
        Transform targetParent = _objectsParent != null ? _objectsParent : transform;
        if (_generatedObjects == null)
        {
            Transform existing = targetParent.Find("Generated Road Objects");
            if (existing != null)
                _generatedObjects = existing;
            else
            {
                GameObject container = new GameObject("Generated Road Objects");
                _generatedObjects = container.transform;
                _generatedObjects.SetParent(targetParent, false);
            }
        }
        else if (_generatedObjects.parent != targetParent)
        {
            _generatedObjects.SetParent(targetParent, false);
        }
    }

    void ClearGeneratedObjects()
    {
        if (_generatedObjects == null)
            return;

        for (int i = _generatedObjects.childCount - 1; i >= 0; i--)
            Destroy(_generatedObjects.GetChild(i).gameObject);
    }

    int SettingsHash()
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + (_splinePath != null ? _splinePath.GetInstanceID() : 0);
            hash = hash * 31 + (_roadMesh != null ? _roadMesh.GetInstanceID() : 0);
            hash = hash * 31 + _objectCount;
            hash = hash * 31 + _spacing.GetHashCode();
            hash = hash * 31 + _startDistance.GetHashCode();
            hash = hash * 31 + _alignToRoad.GetHashCode();
            hash = hash * 31 + _rebuildEveryFrame.GetHashCode();
            hash = hash * 31 + _useLeftEdge.GetHashCode();
            hash = hash * 31 + _spawnOnBothSides.GetHashCode();
            hash = hash * 31 + _edgeInset.GetHashCode();
            hash = hash * 31 + (_objectsParent != null ? _objectsParent.GetInstanceID() : 0);

            if (_bandInsets != null)
            {
                foreach (float inset in _bandInsets)
                    hash = hash * 31 + inset.GetHashCode();
            }

            if (objectsToInstantiate != null)
            {
                foreach (GameObject prefab in objectsToInstantiate)
                    hash = hash * 31 + (prefab != null ? prefab.GetInstanceID() : 0);
            }

            if (_roadMesh != null)
            {
                hash = hash * 31 + _roadMesh.width.GetHashCode();
                hash = hash * 31 + _roadMesh.TotalHalfWidth.GetHashCode();
                hash = hash * 31 + _roadMesh.rebuildEveryFrame.GetHashCode();
                hash = hash * 31 + _roadMesh.BandCount;
                for (int band = 0; band < _roadMesh.BandCount; band++)
                    hash = hash * 31 + _roadMesh.GetBandOuterEdgeOffset(band).GetHashCode();
            }

            if (_splinePath != null)
            {
                hash = hash * 31 + _splinePath.samplesPerSegment;
                if (_splinePath.points != null)
                {
                    foreach (Transform point in _splinePath.points)
                        hash = hash * 31 + (point != null ? point.position.GetHashCode() : 0);
                }
            }

            return hash;
        }
    }
}
