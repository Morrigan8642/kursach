using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Automatically attaches and loops embedded Meshy GLB AnimationClips on characters.
    /// Clips are wired directly from the GLB sub-assets at build time so animations ALWAYS play!
    /// </summary>
    public class AutoPlayGLBAnimation : MonoBehaviour
    {
        [SerializeField] AnimationClip[] clips;
        [SerializeField] float playbackSpeed = 1.0f;

        void Start()
        {
            Animation anim = GetComponentInChildren<Animation>();

            // If glTFast didn't attach an Animation component, attach one on the model root
            if (anim == null && clips != null && clips.Length > 0)
            {
                Transform target = transform.childCount > 0 ? transform.GetChild(0) : transform;
                anim = target.gameObject.AddComponent<Animation>();
            }

            if (anim == null) return;

            anim.playAutomatically = true;
            anim.wrapMode = WrapMode.Loop;
            anim.cullingType = AnimationCullingType.AlwaysAnimate;

            if (clips != null && clips.Length > 0)
            {
                AnimationClip chosen = clips[0];
                foreach (var c in clips)
                {
                    if (c == null) continue;
                    c.legacy = true;
                    c.wrapMode = WrapMode.Loop;
                    if (anim.GetClip(c.name) == null)
                        anim.AddClip(c, c.name);

                    string lower = c.name.ToLowerInvariant();
                    if (lower.Contains("walk") || lower.Contains("run") || lower.Contains("move") || lower.Contains("idle"))
                        chosen = c;
                }

                if (chosen != null)
                {
                    anim.clip = chosen;
                    anim[chosen.name].wrapMode = WrapMode.Loop;
                    anim[chosen.name].speed = playbackSpeed;
                    anim.Play(chosen.name);
                    return;
                }
            }

            // Fallback: play first state already inside Animation component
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
