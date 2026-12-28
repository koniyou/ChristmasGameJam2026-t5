using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Gizmo_limit : MonoBehaviour
{

    public Color gizmoColor = Color.green;
    public float rayLength = 5f;
    public float sphereRadius = 0.2f;
    // Start is called before the first frame update
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {

    }

    void OnDrawGizmos()
    {
        Gizmos.color = gizmoColor;

        Gizmos.DrawRay(transform.position, transform.forward * rayLength);

        Gizmos.DrawWireSphere(transform.position, sphereRadius);
    }
}
