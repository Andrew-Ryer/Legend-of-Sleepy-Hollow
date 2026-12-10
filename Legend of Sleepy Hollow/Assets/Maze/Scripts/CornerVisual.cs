using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class CornerVisual : MonoBehaviour
{
    [SerializeField, Range(0, 3)]
    int _cornerIndex;

    [SerializeField]
    Material _reachedMaterial;

    Renderer _renderer;
    bool _isReached;

    void Awake() => _renderer = GetComponent<Renderer>();

    public static bool MarkReached(int cornerIndex)
    {
        bool found = false;
        bool marked = false;
        foreach (
            CornerVisual corner in FindObjectsByType<CornerVisual>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            )
        )
        {
            if (corner._cornerIndex != cornerIndex)
                continue;

            found = true;
            marked |= corner.SetReached();
        }

        if (!found)
            Debug.LogWarning($"No visual configured for maze corner {cornerIndex}.");

        return marked;
    }

    bool SetReached()
    {
        if (_isReached)
            return false;

        if (_reachedMaterial == null)
        {
            Debug.LogError(
                $"Reached material is not assigned for maze corner {_cornerIndex}.",
                this
            );
            return false;
        }

        _renderer.sharedMaterial = _reachedMaterial;
        _isReached = true;
        return true;
    }
}
