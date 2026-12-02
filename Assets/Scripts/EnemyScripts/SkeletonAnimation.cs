using UnityEngine;

public class SkeletonAnimation : MonoBehaviour
{

    // Class to used for animator
    [SerializeField] private Animator animator;
    // Transform that lets the skeleton know its reached its target
    [SerializeField] private Transform target;

    // Update is called once per frame
    void Update()
    {
        // If the model itself ever moves in any direction, play the walking animation
        if (transform.hasChanged)
        {
            animator.SetBool("isWalking", true);
            transform.hasChanged = false;
        }
        else
            animator.SetBool("isWalking", false);
    }
}
