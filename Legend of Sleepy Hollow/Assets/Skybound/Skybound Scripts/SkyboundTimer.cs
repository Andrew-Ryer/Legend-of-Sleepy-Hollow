using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class SkyboundTimer : NetworkBehaviour
{
    public static SkyboundTimer Instance { get; private set; }

    public static event Action<int> OnTimerEnded;

    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private float timerSeconds = 120f;
    [SerializeField] private float firstFinishTimer = 35f;

    public NetworkVariable<float> CurrentTimer { get; } = new NetworkVariable<float>(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<bool> RaceStarted { get; } = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<bool> RaceEnded { get; } = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        UpdateTimerText(CurrentTimer.Value);
    }

    public override void OnNetworkSpawn()
    {
        CurrentTimer.OnValueChanged += OnCurrentTimerChanged;
        UpdateTimerText(CurrentTimer.Value);
    }

    public override void OnNetworkDespawn()
    {
        CurrentTimer.OnValueChanged -= OnCurrentTimerChanged;
    }

    public override void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        base.OnDestroy();
    }

    private void OnCurrentTimerChanged(float previousValue, float newValue)
    {
        UpdateTimerText(newValue);
    }

    private void UpdateTimerText(float seconds)
    {
        if (timerText == null) return;
        int secs = Mathf.FloorToInt(seconds);
        timerText.SetText(secs.ToString());
    }

    private void Update()
    {
        if (!IsServer || !IsSpawned) return;
        if (RaceEnded.Value || !RaceStarted.Value) return;

        float nextTime = CurrentTimer.Value - Time.deltaTime;
        if (nextTime <= 0f)
        {
            CurrentTimer.Value = 0f;
            TimeOut();
            CurrentTimer.Value = 0f;
        }
        else
        {
            CurrentTimer.Value = nextTime;
        }
    }

    public void StartRaceServer()
    {
        if (!IsServer || !IsSpawned)
        {
            Debug.LogWarning($"StartRaceServer ignored. IsServer={IsServer}, IsSpawned={IsSpawned}");
            return;
        }

        CurrentTimer.Value = timerSeconds;
        RaceStarted.Value = true;
        RaceEnded.Value = false;
    }

    public void firstFinish()
    {
        if (!IsServer || !IsSpawned || RaceEnded.Value) return;

        CurrentTimer.Value = firstFinishTimer;
        Debug.Log($"Server: First player finished! Grace period timer set to {firstFinishTimer} seconds.");
    }

    private void TimeOut()
    {
        if (!IsServer || RaceEnded.Value) return;

        RaceEnded.Value = true;
        RaceStarted.Value = false;
        OnTimerEnded?.Invoke(1);
        Debug.Log("Out of Time");
    }

    public void StopTimer()
    {
        if (!IsServer || !IsSpawned) return;
        RaceEnded.Value = true;
        RaceStarted.Value = false;
        OnTimerEnded?.Invoke(0);
        Debug.Log("All Players Finished");
    }
}