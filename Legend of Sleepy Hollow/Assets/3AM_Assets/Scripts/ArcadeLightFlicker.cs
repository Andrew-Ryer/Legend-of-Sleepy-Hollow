using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class ArcadeLightsFlicker : NetworkBehaviour
{
    [Header("Flickering Lights")]
    public float lightIntensity = 1f;
    private float startingIntensity;

    private Light targetLight;

    private NetworkVariable<float> networkLightIntensity = new NetworkVariable<float>();

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            networkLightIntensity.Value = startingIntensity;

            StartCoroutine(FlickerRoutine());
        }

        targetLight.intensity = networkLightIntensity.Value;
    }

    public override void OnNetworkDespawn()
    {
        StopAllCoroutines();
    }

    private void Awake()
    {
        targetLight = GetComponent<Light>();

        startingIntensity = targetLight.intensity;
    }

    private void Update()
    {
        if (IsSpawned)
        {
            targetLight.intensity = networkLightIntensity.Value;
        }
    }

    private IEnumerator FlickerRoutine()
    {
        while (true)
        {
            int randomNumber = Random.Range(1, 6);

            if (randomNumber == 3)
            {
                networkLightIntensity.Value = lightIntensity;
            }
            else
            {
                networkLightIntensity.Value = startingIntensity;
            }

            targetLight.intensity = networkLightIntensity.Value;

            yield return new WaitForSeconds(0.1f);
        }
    }
}