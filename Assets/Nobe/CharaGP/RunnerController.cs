
using UnityEngine;

public class RunnerController : MonoBehaviour
{
    private Animator anim;

    private void Start()
    {
        anim = GetComponent<Animator>();

        // 最初から走るアニメーションを再生
        if (anim != null)
        {
            anim.SetBool("isRunning", true);
        }
    }

    private void LateUpdate()
    {
        transform.localRotation = Quaternion.identity;
    }
}
