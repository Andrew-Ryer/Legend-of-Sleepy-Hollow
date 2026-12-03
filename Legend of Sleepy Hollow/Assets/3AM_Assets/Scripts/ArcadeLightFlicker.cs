using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class ArcadeLightFlicker : NetworkBehaviour
{
    [Header("Flickering Lights")]
    [SerializeField] private float lightIntensity = 1f;
    private float startingIntensity;
    
    private Light targetLight;
    
    private NetworkVariable<float> networkIntensity = new NetworkVariable<float>();

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            networkIntensity.Value = startingIntensity;

            StartCoroutine(FlickerRoutine());
        }

        targetLight.intensity = networkIntensity.Value;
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
            targetLight.intensity = networkIntensity.Value;
        }
    }

    private IEnumerator FlickerRoutine()
    {
        while (true)
        {
            int randomNumber = Random.Range(1, 6);

            if (randomNumber == 3)
            {
                networkIntensity.Value = lightIntensity;
            }
            else
            {
                networkIntensity.Value = startingIntensity;
            }

            targetLight.intensity = networkIntensity.Value;

            yield return new WaitForSeconds(0.1f);
        }
    }
}