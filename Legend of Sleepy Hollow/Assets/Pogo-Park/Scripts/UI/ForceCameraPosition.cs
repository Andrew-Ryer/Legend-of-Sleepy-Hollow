using UnityEngine;

[DefaultExecutionOrder(10000)]
public class ForceCameraPosition : MonoBehaviour
{
    [SerializeField] private float worldZ = -100f;

    private void LateUpdate()
    {
        Vector3 position = transform.position;
        position.z = worldZ;
        transform.position = position;
    }
}