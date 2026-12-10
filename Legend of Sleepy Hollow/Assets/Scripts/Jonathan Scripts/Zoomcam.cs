using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.InputSystem;

public class Zoomcam : MonoBehaviour
{
    private CinemachineCamera cam;

    public float zoomSpeed = 5f;
    public float minFOV = 30f;
    public float maxFOV = 70f;

    void Start()
    {
        cam = GetComponentInChildren<CinemachineCamera>(true);
    }

    void Update()
    {
        if (Mouse.current == null || cam == null)
            return;
        float scroll = Mouse.current.scroll.ReadValue().y;
        if (scroll == 0)
            return;
        var lens = cam.Lens;
        lens.FieldOfView -= scroll * zoomSpeed;
        lens.FieldOfView = Mathf.Clamp(lens.FieldOfView, minFOV, maxFOV);
        cam.Lens = lens;
    }
}
