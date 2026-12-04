using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class SkyboundTimer : NetworkBehaviour
{
    public static SkyboundTimer Instance { get; private set; }

    public static event Action<int> OnTimerEnded;

    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI countdownText;
    [SerializeField] private float countdownSeconds = 10f;
    [SerializeField] private float timerSeconds = 120f;
    [SerializeField] private float firstFinishTimer = 35f;

    public NetworkVariable<float> CurrentCountdown { get; } = new NetworkVariable<float>(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<bool> CountdownActive { get; } = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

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

    private bool pendingCountdownStart;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        UpdateTimerText(CurrentTimer.Value);
        UpdateCountdownText(CurrentCountdown.Value, CountdownActive.Value);
    }

    public override void OnNetworkSpawn()
    {
        CurrentTimer.OnValueChanged += OnCurrentTimerChanged;
        CurrentCountdown.OnValueChanged += OnCurrentCountdownChanged;
        CountdownActive.OnValueChanged += OnCountdownActiveChanged;

        UpdateTimerText(CurrentTimer.Value);
        UpdateCountdownText(CurrentCountdown.Value, CountdownActive.Value);

        if (IsServer && pendingCountdownStart)
        {
            pendingCountdownStart = false;
            BeginCountdownServer();
        }
    }

    public override void OnNetworkDespawn()
    {
        CurrentTimer.OnValueChanged -= OnCurrentTimerChanged;
        CurrentCountdown.OnValueChanged -= OnCurrentCountdownChanged;
        CountdownActive.OnValueChanged -= OnCountdownActiveChanged;
    }

    public override void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
        base.OnDestroy();
    }
    public void StartGame()
    {
        if (IsServer)
        {
            if (IsSpawned)
            {
                BeginCountdownServer();
            }
            else
            {
                pendingCountdownStart = true;
            }
        }
        else if (IsClient && IsSpawned)
        {
            RequestStartGameServerRpc();
        }
        else
        {
            pendingCountdownStart = true;
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestStartGameServerRpc()
    {
        BeginCountdownServer();
    }

    private void OnCurrentTimerChanged(float previousValue, float newValue)
    {
        UpdateTimerText(newValue);
    }

    private void OnCurrentCountdownChanged(float previousValue, float newValue)
    {
        UpdateCountdownText(newValue, CountdownActive.Value);
    }

    private void OnCountdownActiveChanged(bool previousValue, bool isActive)
    {
        UpdateCountdownText(CurrentCountdown.Value, isActive);
    }

    private void UpdateTimerText(float seconds)
    {
        if (timerText == null) return;
        int secs = Mathf.FloorToInt(seconds);
        timerText.SetText(secs.ToString());
    }

    private void UpdateCountdownText(float seconds, bool isActive)
    {
        if (countdownText == null) return;

        if (isActive)
        {
            countdownText.gameObject.SetActive(true);
            int displayNumber = Mathf.CeilToInt(seconds);
            countdownText.SetText(Mathf.Max(1, displayNumber).ToString());
        }
        else
        {
            countdownText.SetText(string.Empty);
            countdownText.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!IsServer || !IsSpawned) return;

        if (CountdownActive.Value)
        {
            float nextCountdown = CurrentCountdown.Value - Time.deltaTime;
            if (nextCountdown <= 0f)
            {
                CurrentCountdown.Value = 0f;
                CountdownActive.Value = false;
                StartRaceServer();
            }
            else
            {
                CurrentCountdown.Value = nextCountdown;
            }
            return;
        }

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

    public void BeginCountdownServer()
    {
        if (!IsServer || !IsSpawned)
        {
            Debug.LogWarning($"BeginCountdownServer ignored. IsServer={IsServer}, IsSpawned={IsSpawned}");
            return;
        }

        RaceStarted.Value = false;
        RaceEnded.Value = false;
        CurrentTimer.Value = timerSeconds;
        CurrentCountdown.Value = countdownSeconds;
        CountdownActive.Value = true;
    }

    public void StartRaceServer()
    {
        if (!IsServer || !IsSpawned)
        {
            Debug.LogWarning($"StartRaceServer ignored. IsServer={IsServer}, IsSpawned={IsSpawned}");
            return;
        }

        CountdownActive.Value = false;
        CurrentTimer.Value = timerSeconds;
        RaceStarted.Value = true;
        RaceEnded.Value = false;
        SkyboundGamemanager.Instance.NotifyGameStarted();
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
        CountdownActive.Value = false;
        OnTimerEnded?.Invoke(1);
    }

    public void StopTimer()
    {
        if (!IsServer || !IsSpawned) return;
        RaceEnded.Value = true;
        RaceStarted.Value = false;
        CountdownActive.Value = false;
        OnTimerEnded?.Invoke(0);
    }
}