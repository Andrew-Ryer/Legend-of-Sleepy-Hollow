using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
internal sealed class OverworldSpringButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    const float FixedStep = 1f / 120f;
    const float Omega = 2f * Mathf.PI * 4f;
    const float Stiffness = Omega * Omega;
    const float Damping = 2f * Omega * 0.4f;
    const float PressKick = 16f;

    Button _button;
    OverworldRealm _realm;
    RectTransform _rect;
    RectTransform _hitRect;
    Vector3 _restScale;
    int? _pressedPointer;
    float _value;
    float _velocity;
    float _stepTime;

    internal static Image Attach(Button button, OverworldRealm realm) =>
        button.gameObject.AddComponent<OverworldSpringButton>().Initialize(button, realm);

    Image Initialize(Button button, OverworldRealm realm)
    {
        _button = button;
        _realm = realm;
        _rect = (RectTransform)button.transform;
        _restScale = _rect.localScale;

        // Keep the original artwork and Button transitions while keeping the hit box still.
        foreach (Graphic graphic in button.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

        var hit = new GameObject("Hit Area", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        hit.gameObject.layer = button.gameObject.layer;
        hit.color = Color.clear;
        hit.canvasRenderer.cullTransparentMesh = false;
        _hitRect = hit.rectTransform;
        _hitRect.SetParent(_rect, false);
        _hitRect.pivot = _rect.pivot;
        _hitRect.anchorMin = Vector2.zero;
        _hitRect.anchorMax = Vector2.one;
        _hitRect.offsetMin = _hitRect.offsetMax = Vector2.zero;

        button.onClick.AddListener(Activate);
        return hit;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || _pressedPointer.HasValue ||
            !_button.isActiveAndEnabled || !_button.IsInteractable()) return;
        _pressedPointer = eventData.pointerId;
        _velocity = Mathf.Max(_velocity, PressKick);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && _pressedPointer == eventData.pointerId)
            _pressedPointer = null;
    }

    void Activate()
    {
        // OnClick also covers UGUI submit; the kick lets it and very fast taps register visually.
        if (isActiveAndEnabled && _value < 0.15f) _velocity = Mathf.Max(_velocity, PressKick);
        _realm.PlayClick();
    }

    void LateUpdate()
    {
        if (_pressedPointer.HasValue && (!_button.isActiveAndEnabled || !_button.IsInteractable()))
            _pressedPointer = null;
        float target = _pressedPointer.HasValue ? 1f : 0f;
        if (_value == target && _velocity == 0f) return;

        _stepTime += Time.unscaledDeltaTime;
        if (_stepTime < FixedStep) return;
        while (_stepTime >= FixedStep)
        {
            _velocity += (Stiffness * (target - _value) - Damping * _velocity) * FixedStep;
            _value += _velocity * FixedStep;
            _stepTime -= FixedStep;
            if (Mathf.Abs(target - _value) < 0.001f && Mathf.Abs(_velocity) < 0.02f)
            {
                _value = target;
                _velocity = _stepTime = 0f;
                break;
            }
        }
        UpdateScale();
    }

    void UpdateScale()
    {
        // Deliberately unclamped: the undershoot on release gives the rebound.
        float x = 1f + 0.09f * _value;
        float y = 1f - 0.22f * _value;
        _rect.localScale = new Vector3(_restScale.x * x, _restScale.y * y, _restScale.z);
        _hitRect.localScale = new Vector3(1f / x, 1f / y, 1f);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) _pressedPointer = null;
    }

    void OnDisable()
    {
        _pressedPointer = null;
        _value = _velocity = _stepTime = 0f;
        UpdateScale();
    }

    void OnDestroy() => _button.onClick.RemoveListener(Activate);
}
