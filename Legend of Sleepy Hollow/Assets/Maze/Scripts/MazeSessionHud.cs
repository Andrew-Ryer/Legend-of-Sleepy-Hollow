using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MazeSessionHud : MonoBehaviour
{
    [SerializeField]
    MazeSessionManager _sessionManager;

    [SerializeField]
    TMP_Text _winnerText;

    SessionStateMachine _sessionStateMachine;

    public enum SessionAction
    {
        Host,
        Client,
        Disconnect,
    }

    public static EventHandler<SessionRequestedArgs> SessionRequested;

    public class SessionRequestedArgs : EventArgs
    {
        public SessionAction action;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetEvents() => SessionRequested = null;

    void OnEnable()
    {
        _sessionStateMachine = FindFirstObjectByType<SessionStateMachine>();
        MazeSessionManager.SessionChanged += HandleSessionChanged;
        ApplyState(_sessionManager.State);
    }

    void OnDisable()
    {
        MazeSessionManager.SessionChanged -= HandleSessionChanged;
    }

    void Update()
    {
        if (_sessionStateMachine == null)
            _sessionStateMachine = FindFirstObjectByType<SessionStateMachine>();

        if (_sessionStateMachine == null)
        {
            SetWinnerTextVisible(false);
            return;
        }

        bool isGameOver = _sessionStateMachine.CurrentPhase == SessionPhase.GameOver;
        SetWinnerTextVisible(isGameOver);

        if (!isGameOver || _winnerText == null)
            return;

        ulong winnerClientId = _sessionStateMachine.WinnerClientId;
        if (winnerClientId != ulong.MaxValue)
        {
            PlayerRosterEntry? winner = PlayerRoster.Local?.FindByClientId(winnerClientId);
            string winnerName =
                winner.HasValue && !string.IsNullOrWhiteSpace(winner.Value.Username)
                    ? winner.Value.Username
                    : $"Player {winnerClientId + 1}";
            _winnerText.text = $"{winnerName} Wins!";
        }
    }

    void SetWinnerTextVisible(bool isVisible)
    {
        if (_winnerText == null)
            return;

        if (_winnerText.gameObject.activeSelf != isVisible)
            _winnerText.gameObject.SetActive(isVisible);
        _winnerText.enabled = isVisible;
    }

    void HandleHostClicked() => Request(SessionAction.Host);

    void HandleClientClicked() => Request(SessionAction.Client);

    void HandleDisconnectClicked() => Request(SessionAction.Disconnect);

    void Request(SessionAction action)
    {
        SessionRequested?.Invoke(this, new SessionRequestedArgs { action = action });
    }

    void HandleSessionChanged(object sender, MazeSessionManager.SessionChangedArgs e) =>
        ApplyState(e);

    void ApplyState(MazeSessionManager.SessionChangedArgs state)
    {
        bool idle = !state.connected && !state.connecting;
    }
}
