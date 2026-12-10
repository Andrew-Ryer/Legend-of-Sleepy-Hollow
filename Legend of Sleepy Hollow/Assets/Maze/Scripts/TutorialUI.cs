using UnityEngine;
using UnityEngine.InputSystem;

public class TutorialUI : MonoBehaviour
{
    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.anyKey.wasPressedThisFrame)
            return;

        SessionStateMachine sessionStateMachine = FindFirstObjectByType<SessionStateMachine>();
        if (
            sessionStateMachine == null
            || !sessionStateMachine.IsSpawned
            || sessionStateMachine.CurrentPhase != SessionPhase.Lobby
        )
            return;

        sessionStateMachine.RequestReady();
        gameObject.SetActive(false);
    }
}
