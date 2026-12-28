using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RunnerController : MonoBehaviour
{
    private Animator anim;
    void Start()
    {
        anim = GetComponent<Animator>();
    }

    void Update()
    {
        //キーを推している間だけ　true、離すと　false
        bool isPressed = Input.GetKey(KeyCode.W);

        //Animatorのスイッチ "isRunning" を切り替える
        anim.SetBool("isRunning", isPressed);
    }
}
