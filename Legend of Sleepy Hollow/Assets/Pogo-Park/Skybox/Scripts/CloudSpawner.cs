using System.Collections.Generic;
using UnityEngine;

public class CloudSpawner : MonoBehaviour
{
    [Header("Cloud Prefabs")]
    [SerializeField] private List<GameObject> cloudPrefabs = new List<GameObject>();
    [SerializeField] private Transform spawnCenter;

    [Header("Circular Layout")]
    [SerializeField, Min(0.1f)] private float radius = 60f;
    [Tooltip("Minimum distance between neighboring clouds along the ring.")]
    [SerializeField, Min(0f)] private float minimumCloudSpacing = 25f;
    [SerializeField] private Vector2 heightRange = new Vector2(20f, 45f);
    [SerializeField] private Vector2 scaleRange = new Vector2(4f, 12f);
    [SerializeField] private float startingAngle;

    [Header("Cloud Limits")]
    [SerializeField, Min(1)] private int maxClouds = 16;
    [SerializeField, Min(0f)] private float cloudLifetime = 120f;

    [Header("Cloud Movement")]
    [Tooltip("Each cloud picks a random horizontal direction when it spawns.")]
    [SerializeField] private Vector2 driftSpeedRange = new Vector2(0.2f, 0.8f);
    [Tooltip("Rotates the cloud ring while keeping clouds on the circle.")]
    [SerializeField] private float orbitSpeedDegreesPerSecond = 0f;

    [Header("Fade In")]
    [SerializeField, Min(0f)] private float fadeInDuration = 2f;

    private readonly List<CloudRecord> clouds = new List<CloudRecord>();
    private GameObject lastPrefab;

    private class CloudRecord
    {
        public Transform cloudTransform;
        public int slot;
        public float height;
        public float spawnTime;
        public Vector3 driftDirection;
        public float driftSpeed;
        public RendererFade[] renderers;
    }

    private class RendererFade
    {
        public Renderer renderer;
        public int colorPropertyId;
        public Color originalColor;
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public bool TrySpawnCloud()
    {
        RemoveDestroyedClouds();

        if (cloudPrefabs == null || cloudPrefabs.Count == 0)
        {
            Debug.LogWarning("CloudSpawner needs at least one cloud prefab assigned.", this);
            return false;
        }

        Transform center = spawnCenter != null ? spawnCenter : transform;
        int slotCount = GetRingSlotCount();

        if (clouds.Count >= Mathf.Min(maxClouds, slotCount))
            return false;

        int slot = FindFreeSlot(slotCount);
        if (slot < 0)
            return false;

        GameObject prefab = ChoosePrefab();
        if (prefab == null)
        {
            Debug.LogWarning("CloudSpawner's prefab list contains no valid prefabs.", this);
            return false;
        }

        float driftAngle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        Vector3 randomDriftDirection = new Vector3(
            Mathf.Cos(driftAngle),
            0f,
            Mathf.Sin(driftAngle)
        );

        GameObject cloud = Instantiate(
            prefab,
            center.position,
            Quaternion.identity,
            transform
        );

        cloud.transform.localScale *= Random.Range(scaleRange.x, scaleRange.y);

        CloudRecord record = new CloudRecord
        {
            cloudTransform = cloud.transform,
            slot = slot,
            height = Random.Range(heightRange.x, heightRange.y),
            spawnTime = Time.time,
            driftDirection = randomDriftDirection,
            driftSpeed = Random.Range(driftSpeedRange.x, driftSpeedRange.y),
            renderers = GetRendererFades(cloud)
        };

        clouds.Add(record);
        ApplyCloudPosition(record, center, slotCount);
        SetFade(record, 0f);

        return true;
    }

    private void Update()
    {
        RemoveDestroyedClouds();

        Transform center = spawnCenter != null ? spawnCenter : transform;
        int slotCount = GetRingSlotCount();

        for (int i = clouds.Count - 1; i >= 0; i--)
        {
            CloudRecord record = clouds[i];
            float age = Time.time - record.spawnTime;

            ApplyCloudPosition(record, center, slotCount);

            if (fadeInDuration > 0f && age < fadeInDuration)
                SetFade(record, age / fadeInDuration);
            else
                SetFade(record, 1f);

            if (cloudLifetime > 0f && age >= cloudLifetime)
            {
                Destroy(record.cloudTransform.gameObject);
                clouds.RemoveAt(i);
            }
        }
    }

    private void ApplyCloudPosition(CloudRecord cloud, Transform center, int slotCount)
    {
        float slotAngle = 360f / slotCount * cloud.slot;
        float orbitAngle = orbitSpeedDegreesPerSecond * (Time.time - cloud.spawnTime);
        float angleRadians = (startingAngle + slotAngle + orbitAngle) * Mathf.Deg2Rad;

        Vector3 ringOffset = new Vector3(
            Mathf.Cos(angleRadians) * radius,
            cloud.height,
            Mathf.Sin(angleRadians) * radius
        );

        float age = Time.time - cloud.spawnTime;
        Vector3 driftOffset = cloud.driftDirection * cloud.driftSpeed * age;

        // Keep drift horizontal even if the direction is ever changed
        driftOffset.y = 0f;

        cloud.cloudTransform.position = center.position + ringOffset + driftOffset;
    }

    private int GetRingSlotCount()
    {
        int desiredCount = Mathf.Max(1, maxClouds);

        if (minimumCloudSpacing <= 0f || desiredCount == 1)
            return desiredCount;

        for (int count = desiredCount; count >= 2; count--)
        {
            float neighborDistance =
                2f * radius * Mathf.Sin(Mathf.PI / count);

            if (neighborDistance >= minimumCloudSpacing)
                return count;
        }

        return 1;
    }

    private int FindFreeSlot(int slotCount)
    {
        HashSet<int> occupiedSlots = new HashSet<int>();

        foreach (CloudRecord cloud in clouds)
        {
            if (cloud.cloudTransform != null)
                occupiedSlots.Add(cloud.slot);
        }

        int firstSlot = Random.Range(0, slotCount);

        for (int i = 0; i < slotCount; i++)
        {
            int slot = (firstSlot + i) % slotCount;

            if (!occupiedSlots.Contains(slot))
                return slot;
        }

        return -1;
    }

    private GameObject ChoosePrefab()
    {
        List<GameObject> validPrefabs = new List<GameObject>();

        foreach (GameObject prefab in cloudPrefabs)
        {
            if (prefab != null)
                validPrefabs.Add(prefab);
        }

        if (validPrefabs.Count == 0)
            return null;

        if (validPrefabs.Count == 1)
        {
            lastPrefab = validPrefabs[0];
            return lastPrefab;
        }

        GameObject chosenPrefab;
        int attempts = 0;

        do
        {
            chosenPrefab = validPrefabs[Random.Range(0, validPrefabs.Count)];
            attempts++;
        }
        while (chosenPrefab == lastPrefab && attempts < 10);

        lastPrefab = chosenPrefab;
        return chosenPrefab;
    }

    private RendererFade[] GetRendererFades(GameObject cloud)
    {
        Renderer[] foundRenderers = cloud.GetComponentsInChildren<Renderer>(true);
        List<RendererFade> fades = new List<RendererFade>();

        foreach (Renderer renderer in foundRenderers)
        {
            if (renderer.sharedMaterial == null)
                continue;

            Material material = renderer.sharedMaterial;
            int colorPropertyId;

            if (material.HasProperty(BaseColorId))
                colorPropertyId = BaseColorId;
            else if (material.HasProperty(ColorId))
                colorPropertyId = ColorId;
            else
                continue;

            fades.Add(new RendererFade
            {
                renderer = renderer,
                colorPropertyId = colorPropertyId,
                originalColor = material.GetColor(colorPropertyId)
            });
        }

        return fades.ToArray();
    }

    private void SetFade(CloudRecord cloud, float amount)
    {
        amount = Mathf.Clamp01(amount);

        foreach (RendererFade fade in cloud.renderers)
        {
            if (fade.renderer == null)
                continue;

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            fade.renderer.GetPropertyBlock(block);

            Color color = fade.originalColor;
            color.a *= amount;
            block.SetColor(fade.colorPropertyId, color);

            fade.renderer.SetPropertyBlock(block);
        }
    }

    private void RemoveDestroyedClouds()
    {
        for (int i = clouds.Count - 1; i >= 0; i--)
        {
            if (clouds[i].cloudTransform == null)
                clouds.RemoveAt(i);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Transform center = spawnCenter != null ? spawnCenter : transform;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(center.position, radius);
    }
}