using UnityEngine;

// Temporary script that will eventually trigger points when touched (only glows for now)
// WIll now be updated to assign players points based on how long it took them to get to the goal (100 points)
// If they didn't get to the goal then just give them points based on how much progress they have when the
// timer reached 0. Example: 34% progress then 34 points.
[RequireComponent(typeof(Renderer))]
public class PointsEventScript : MonoBehaviour
{
    [SerializeField] RaceProgressTracker _raceProgressTracker;
    public Color defaultGlowColor = Color.red;
    public Color partiallyTriggeredGlowColor = new Color(1f, 0.55f, 0.05f, 1f);
    public Color triggeredGlowColor = Color.green;

    private Renderer cubeRenderer;
    private Material cubeMaterial;
    private Color currentGlowColor;
    private bool hasCurrentGlowColor;

    void Start()
    {
        // Get the cube's renderer and material
        cubeRenderer = GetComponent<Renderer>();
        cubeMaterial = cubeRenderer.material;

        if (_raceProgressTracker == null)
            _raceProgressTracker = FindFirstObjectByType<RaceProgressTracker>();

        // Enable emission keyword so glow works
        cubeMaterial.EnableKeyword("_EMISSION");

        // Set initial glow color
        SetGlow(defaultGlowColor);
    }

    void Update()
    {
        if (_raceProgressTracker == null)
            _raceProgressTracker = FindFirstObjectByType<RaceProgressTracker>();

        if (_raceProgressTracker == null)
            return;

        _raceProgressTracker.GetFinishCounts(
            out int totalPlayers,
            out int finishedPlayers);

        Color targetColor = defaultGlowColor;

        if (totalPlayers > 0 && finishedPlayers >= totalPlayers)
            targetColor = triggeredGlowColor;
        else if (finishedPlayers > 0)
            targetColor = partiallyTriggeredGlowColor;

        SetGlow(targetColor);
    }

    public int CalculatePoints(float progress)
    {
        return Mathf.Clamp(Mathf.RoundToInt(progress), 0, 100);
    }

    // Sets the cubee's glow
    void SetGlow(Color glowColor)
    {
        if (hasCurrentGlowColor && currentGlowColor == glowColor)
            return;

        hasCurrentGlowColor = true;
        currentGlowColor = glowColor;
        cubeMaterial.SetColor("_EmissionColor", glowColor);
    }
}
