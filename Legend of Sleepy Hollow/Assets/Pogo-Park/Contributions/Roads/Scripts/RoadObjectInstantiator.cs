using System;
using UnityEngine;

// Places one prefab per material band at regular distances along a SplinePath
// Each prefab is positioned relative to its band's outside edge
public class RoadObjectInstantiator : MonoBehaviour
{
    [SerializeField] SplinePath _splinePath;
    [SerializeField] RoadMeshGeneratorStarter _roadMesh;
    public GameObject[] objectsToInstantiate;

    [Header("Placement")]
    [SerializeField, HideInInspector, Min(0)] int _objectCount = 1;
    [SerializeField, HideInInspector, Min(0f)] float _spacing = 5f;
    [SerializeField, HideInInspector, Min(0f)] float _startDistance = 1.75f;
    [SerializeField] bool _alignToRoad = true;
    [SerializeField] bool _rebuildEveryFrame;

    [Header("Placement By Row")]
    [SerializeField, Min(0)] int[] _objectCountsByRow = new int[0]; // Number of objects to create in each prefab row
    [SerializeField, Min(0f)] float[] _startDistancesByRow = new float[0]; // Starting distance for each prefab row
    [SerializeField, Min(0f)] float[] _spacingsByRow = new float[0]; // Distance between objects in each prefab row
    [SerializeField] bool[] _randomizeYRotationByRow = new bool[0]; // Randomizes each object's Y rotation by up to 35 degrees

    [Header("Band Placement")]
    [SerializeField] float[] _bandInsets = new float[0]; // Inset for each band. Positive values move objects inward from the road edge, negative values place them outside the edge
    [SerializeField, HideInInspector] float _edgeInset = -1f;
    [SerializeField] bool _useLeftEdge;
    [SerializeField] bool _spawnOnBothSides;
    [SerializeField] bool[] _faceOppositeSideInwardByRow = new bool[0]; // One option per object row; rotates that row on the opposite side by 180 degrees

    [Header("Generated Objects")]
    [SerializeField] Transform _objectsParent;
    [SerializeField, HideInInspector] Transform _generatedObjects;

    bool _needsRefresh = true;
    int _lastSettingsHash;

    void OnValidate()
    {
        ResizeBandSettings();

        if (Application.isPlaying)
            _needsRefresh = true;
    }

    void ResizeBandSettings()
    {
        int rowCount = objectsToInstantiate != null ? objectsToInstantiate.Length : 0;

        ResizeIntArray(ref _objectCountsByRow, rowCount, _objectCount);
        ResizeFloatArray(ref _bandInsets, rowCount, _edgeInset);
        ResizeFloatArray(ref _startDistancesByRow, rowCount, _startDistance);
        ResizeFloatArray(ref _spacingsByRow, rowCount, _spacing);
        ResizeBoolArray(ref _faceOppositeSideInwardByRow, rowCount);
        ResizeBoolArray(ref _randomizeYRotationByRow, rowCount);
    }

    void ResizeIntArray(ref int[] values, int size, int defaultValue)
    {
        if (values == null)
            values = new int[0];

        int oldSize = values.Length;
        if (oldSize == size)
            return;

        Array.Resize(ref values, size);
        for (int i = oldSize; i < size; i++)
            values[i] = defaultValue;
    }

    void ResizeFloatArray(ref float[] values, int size, float defaultValue)
    {
        if (values == null)
            values = new float[0];

        int oldSize = values.Length;
        if (oldSize == size)
            return;

        Array.Resize(ref values, size);
        for (int i = oldSize; i < size; i++)
            values[i] = defaultValue;
    }

    void ResizeBoolArray(ref bool[] values, int size)
    {
        if (values == null)
            values = new bool[0];

        if (values.Length != size)
            Array.Resize(ref values, size);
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
        ResizeBandSettings();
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

        for (int bandIndex = 0; bandIndex < objectsToInstantiate.Length; bandIndex++)
        {
            GameObject prefab = objectsToInstantiate[bandIndex];
            if (prefab == null)
                continue;

            int rowObjectCount = _objectCountsByRow[bandIndex];
            if (rowObjectCount <= 0)
                continue;

            int spawnedInRow = 0;
            float rowStartDistance = _startDistancesByRow[bandIndex];
            float rowSpacing = _spacingsByRow[bandIndex];

            for (int objectIndex = 0; objectIndex < rowObjectCount; objectIndex++)
            {
                float distance = rowStartDistance + objectIndex * rowSpacing;
                if (distance > pathLength)
                {
                    Debug.LogWarning($"Only spawned {spawnedInRow} instances for object row {bandIndex + 1}; its count and spacing exceed the spline length.", this);
                    break;
                }

                float parameter = _splinePath.ParameterAtDistance(distance);
                Vector3 tangent = _splinePath.SampleTangent(parameter).normalized;
                Quaternion roadRotation = tangent.sqrMagnitude > 0.001f ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;

                float inset = _bandInsets != null && bandIndex < _bandInsets.Length ? _bandInsets[bandIndex] : _edgeInset;
                float offset = Mathf.Max(0f, _roadMesh.GetBandOuterEdgeOffset(bandIndex) - inset);
                // Keep the prefab root's authored Y offset; Instantiate's position argument otherwise replaces it
                float prefabHeightOffset = prefab.transform.localPosition.y;
                // Apply the prefab's rotation as an offset after aligning it to the road
                Quaternion rotation = _alignToRoad ? roadRotation * prefab.transform.localRotation : prefab.transform.rotation;
                bool randomizeYRotation = _randomizeYRotationByRow[bandIndex];

                if (_spawnOnBothSides)
                {
                    Vector3 rightSidePosition = _roadMesh.GetRoadTopSurfacePosition(parameter, offset) + Vector3.up * prefabHeightOffset;
                    Vector3 leftSidePosition = _roadMesh.GetRoadTopSurfacePosition(parameter, -offset) + Vector3.up * prefabHeightOffset;
                    bool faceInwardOnOppositeSide = _faceOppositeSideInwardByRow != null && bandIndex < _faceOppositeSideInwardByRow.Length && _faceOppositeSideInwardByRow[bandIndex];
                    Quaternion oppositeSideRotation = faceInwardOnOppositeSide ? Quaternion.AngleAxis(180f, Vector3.up) * rotation : rotation;

                    rotation = AddRandomYRotation(rotation, randomizeYRotation, bandIndex, objectIndex, 0);
                    oppositeSideRotation = AddRandomYRotation(oppositeSideRotation, randomizeYRotation, bandIndex, objectIndex, 1);

                    Instantiate(prefab, rightSidePosition, rotation, _generatedObjects);
                    Instantiate(prefab, leftSidePosition, oppositeSideRotation, _generatedObjects);
                    spawnedInRow += 2;
                }
                else
                {
                    float signedOffset = _useLeftEdge ? -offset : offset;
                    Vector3 position = _roadMesh.GetRoadTopSurfacePosition(parameter, signedOffset) + Vector3.up * prefabHeightOffset;
                    rotation = AddRandomYRotation(rotation, randomizeYRotation, bandIndex, objectIndex, _useLeftEdge ? 1 : 0);
                    Instantiate(prefab, position, rotation, _generatedObjects);
                    spawnedInRow++;
                }
            }
        }
    }

    Quaternion AddRandomYRotation(Quaternion rotation, bool enabled, int rowIndex, int objectIndex, int sideIndex)
    {
        if (!enabled)
            return rotation;

        // Use stable per-instance random values so rebuilding the road does not reshuffle rotations
        unchecked
        {
            int seed = 17;
            seed = seed * 31 + rowIndex;
            seed = seed * 31 + objectIndex;
            seed = seed * 31 + sideIndex;
            System.Random random = new System.Random(seed);
            float angle = (float)(random.NextDouble() * 70.0 - 35.0);
            return Quaternion.AngleAxis(angle, Vector3.up) * rotation;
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

            if (_objectCountsByRow != null)
            {
                foreach (int objectCount in _objectCountsByRow)
                    hash = hash * 31 + objectCount;
            }

            if (_bandInsets != null)
            {
                foreach (float inset in _bandInsets)
                    hash = hash * 31 + inset.GetHashCode();
            }

            if (_faceOppositeSideInwardByRow != null)
            {
                foreach (bool faceInward in _faceOppositeSideInwardByRow)
                    hash = hash * 31 + faceInward.GetHashCode();
            }

            if (_startDistancesByRow != null)
            {
                foreach (float startDistance in _startDistancesByRow)
                    hash = hash * 31 + startDistance.GetHashCode();
            }

            if (_spacingsByRow != null)
            {
                foreach (float spacing in _spacingsByRow)
                    hash = hash * 31 + spacing.GetHashCode();
            }

            if (_randomizeYRotationByRow != null)
            {
                foreach (bool randomize in _randomizeYRotationByRow)
                    hash = hash * 31 + randomize.GetHashCode();
            }

            if (objectsToInstantiate != null)
            {
                foreach (GameObject prefab in objectsToInstantiate)
                {
                    hash = hash * 31 + (prefab != null ? prefab.GetInstanceID() : 0);
                    if (prefab != null)
                    {
                        hash = hash * 31 + prefab.transform.localPosition.GetHashCode();
                        hash = hash * 31 + prefab.transform.localRotation.GetHashCode();
                    }
                }
            }

            if (_roadMesh != null)
            {
                hash = hash * 31 + _roadMesh.width.GetHashCode();
                hash = hash * 31 + _roadMesh.TotalHalfWidth.GetHashCode();
                hash = hash * 31 + _roadMesh.roadThickness.GetHashCode();
                hash = hash * 31 + _roadMesh.rebuildEveryFrame.GetHashCode();
                hash = hash * 31 + _roadMesh.BandCount;
                for (int band = 0; band < _roadMesh.BandCount; band++)
                    hash = hash * 31 + _roadMesh.GetBandOuterEdgeOffset(band).GetHashCode();

                if (_roadMesh.bankAngles != null)
                {
                    foreach (float angle in _roadMesh.bankAngles)
                        hash = hash * 31 + angle.GetHashCode();
                }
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
