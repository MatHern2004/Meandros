using UnityEngine;

public class SkeletonAnimation : MonoBehaviour
{

    // Class to used for animator
    [SerializeField] private Animator animator;

    // Update is called once per frame
    void Update()
    {
        // If the model itself ever moves in any direction, play the walking animation
        if (transform.hasChanged)
            animator.SetBool("isWalking", true);
        else
            animator.SetBool("isWalking", false);
    }
}
