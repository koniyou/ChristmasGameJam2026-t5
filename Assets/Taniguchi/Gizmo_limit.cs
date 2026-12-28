using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Gizmo_limit : MonoBehaviour
{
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
        Gizmos.color = Color.green;

        Gizmos.DrawRay(transform.position, transform.forward * 5f);

        Gizmos.DrawWireSphere(transform.position, 0.2f);
    }
}
