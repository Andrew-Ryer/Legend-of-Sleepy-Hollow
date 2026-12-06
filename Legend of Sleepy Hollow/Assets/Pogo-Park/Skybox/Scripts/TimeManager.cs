using TMPro;
using UnityEngine;

public class TimeManager : MonoBehaviour
{
    [Header("Elapsed time")]
    [SerializeField] private TMP_Text timeText;

    [Header("Cloud spawning")]
    [SerializeField] private CloudSpawner cloudSpawner;
    [SerializeField, Min(0)] private int cloudsAtStart = 5;
    [SerializeField, Min(0.1f)] private float secondsBetweenClouds = 8f;

    private float elapsedSeconds;
    private float spawnCountdown;
    private int lastDisplayedSecond = -1;

    private void Start()
    {
        if (cloudSpawner == null)
            cloudSpawner = GetComponent<CloudSpawner>();

        if (cloudSpawner != null)
        {
            for (int i = 0; i < cloudsAtStart; i++)
            {
                if (!cloudSpawner.TrySpawnCloud())
                    break;
            }
        }

        spawnCountdown = secondsBetweenClouds;
        UpdateTimeText();
    }

    private void Update()
    {
        elapsedSeconds += Time.deltaTime;

        int wholeSeconds = Mathf.FloorToInt(elapsedSeconds);
        if (wholeSeconds != lastDisplayedSecond)
            UpdateTimeText();

        if (cloudSpawner == null)
            return;

        spawnCountdown -= Time.deltaTime;

        if (spawnCountdown <= 0f)
        {
            cloudSpawner.TrySpawnCloud();
            spawnCountdown = secondsBetweenClouds;
        }
    }

    private void UpdateTimeText()
    {
        lastDisplayedSecond = Mathf.FloorToInt(elapsedSeconds);

        if (timeText == null)
            return;

        int minutes = lastDisplayedSecond / 60;
        int seconds = lastDisplayedSecond % 60;
        timeText.text = $"Time: {minutes:00}:{seconds:00}";
    }
}