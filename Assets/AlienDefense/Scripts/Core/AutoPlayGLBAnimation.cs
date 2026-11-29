using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Automatically loops the embedded animation clip inside imported Meshy GLB characters.
    /// </summary>
    public class AutoPlayGLBAnimation : MonoBehaviour
    {
        [SerializeField] float playbackSpeed = 1.0f;

        void Start()
        {
            var anim = GetComponentInChildren<Animation>();
            if (anim != null)
            {
                anim.wrapMode = WrapMode.Loop;
                foreach (AnimationState state in anim)
                {
                    state.wrapMode = WrapMode.Loop;
                    state.speed = playbackSpeed;
                    anim.Play(state.name);
                    break;
                }
            }
        }
    }
}
