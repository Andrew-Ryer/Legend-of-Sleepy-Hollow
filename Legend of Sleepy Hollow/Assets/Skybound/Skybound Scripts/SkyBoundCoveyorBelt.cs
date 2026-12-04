using System.Runtime.CompilerServices;
using Unity.VisualScripting;
using UnityEngine;

public class SkyboundCoveyorBelt : MonoBehaviour
{
    [SerializeField] private float velocity = 10f;

    
    void Start()
    {
        
    }

    // Update is called once per frame
    
    
    private void OnCollisionStay(Collision collision)
    {
        Debug.Log("Collision Detected");
        CharacterController controller =
        collision.gameObject.GetComponentInChildren<CharacterController>();

        if (controller == null)
            Debug.Log("No controller");
            return;

        Vector3 movement =
            transform.forward * velocity * Time.fixedDeltaTime;

        controller.Move(movement);



    }

}

