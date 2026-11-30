using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace AlienDefenseMR
{
    /// <summary>
    /// Plays embedded Meshy GLB Mecanim AnimationClips reliably on Quest 3 (Android/IL2CPP)
    /// using Unity's PlayableGraph API directly on the GLB model's Animator.
    /// Supports automatic looping + live switching between Move, Attack/Shoot, and Idle clips.
    /// </summary>
    public class AutoPlayGLBAnimation : MonoBehaviour
    {
        [SerializeField] GameObject modelRoot;
        [SerializeField] AnimationClip[] clips;
        [SerializeField] float playbackSpeed = 1.0f;
        [SerializeField] bool defaultToAttackClip;

        public bool HasClips => clips != null && clips.Length > 0;

        PlayableGraph graph;
        AnimationPlayableOutput animOutput;
        AnimationClipPlayable activePlayable;
        AnimationClip activeClip;

        AnimationClip moveClip;
        AnimationClip attackClip;
        AnimationClip idleClip;

        Animator targetAnimator;
        double clipTime;
        float attackHoldTimer;
        bool isPlayingAttack;

        void Start()
        {
            if (clips == null || clips.Length == 0) return;

            CategorizeClips();
            ResolveAnimator();
            if (targetAnimator == null) return;

            graph = PlayableGraph.Create($"GLBAnim_{name}");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            animOutput = AnimationPlayableOutput.Create(graph, "GLBAnimation", targetAnimator);

            AnimationClip initial = defaultToAttackClip
                ? (attackClip != null ? attackClip : clips[0])
                : (moveClip != null ? moveClip : (idleClip != null ? idleClip : clips[0]));

            SwitchToClip(initial, restartIfSame: true);
            graph.Play();
        }

        void Update()
        {
            if (!graph.IsValid() || !activePlayable.IsValid() || activeClip == null) return;

            if (isPlayingAttack && attackHoldTimer > 0f)
            {
                attackHoldTimer -= Time.deltaTime;
                if (attackHoldTimer <= 0f)
                {
                    isPlayingAttack = false;
                    if (!defaultToAttackClip)
                    {
                        AnimationClip fallback = moveClip != null ? moveClip : (idleClip != null ? idleClip : clips[0]);
                        SwitchToClip(fallback, restartIfSame: false);
                    }
                }
            }

            // Defenders with defaultToAttackClip stay in calm ready stance (frame 0) when no enemy is targeted!
            if (defaultToAttackClip && !isPlayingAttack)
            {
                clipTime = 0.0;
                activePlayable.SetTime(0.0);
                graph.Evaluate(0f);
                return;
            }

            float len = Mathf.Max(0.05f, activeClip.length);
            clipTime += Time.deltaTime * playbackSpeed;
            if (clipTime >= len)
                clipTime %= len;

            activePlayable.SetTime(clipTime);
            graph.Evaluate(0f);
        }

        public void PlayMove()
        {
            if (!graph.IsValid()) return;
            isPlayingAttack = false;
            attackHoldTimer = 0f;
            AnimationClip target = moveClip != null ? moveClip : (idleClip != null ? idleClip : (clips.Length > 0 ? clips[0] : null));
            SwitchToClip(target, restartIfSame: false);
        }

        public void PlayAttack(float holdDuration = 0.75f)
        {
            if (!graph.IsValid()) return;
            AnimationClip target = attackClip != null ? attackClip : (clips.Length > 0 ? clips[0] : null);
            if (target == null) return;

            bool restart = !isPlayingAttack || activeClip != target;
            isPlayingAttack = true;
            attackHoldTimer = Mathf.Max(holdDuration, 0.25f);
            SwitchToClip(target, restartIfSame: restart);
        }

        public void PlayIdle()
        {
            if (!graph.IsValid()) return;
            isPlayingAttack = false;
            attackHoldTimer = 0f;
            AnimationClip target = idleClip != null ? idleClip : (moveClip != null ? moveClip : (clips.Length > 0 ? clips[0] : null));
            SwitchToClip(target, restartIfSame: false);
        }

        void SwitchToClip(AnimationClip clip, bool restartIfSame)
        {
            if (clip == null || !graph.IsValid()) return;
            if (activeClip == clip && !restartIfSame) return;

            if (activePlayable.IsValid())
                activePlayable.Destroy();

            activeClip = clip;
            clipTime = 0.0;
            activePlayable = AnimationClipPlayable.Create(graph, clip);
            activePlayable.SetApplyFootIK(false);
            activePlayable.SetApplyPlayableIK(false);
            animOutput.SetSourcePlayable(activePlayable);
            activePlayable.SetTime(0.0);
            graph.Evaluate(0f);
        }

        void CategorizeClips()
        {
            foreach (var c in clips)
            {
                if (c == null) continue;
                string lower = c.name.ToLowerInvariant();

                if (lower.Contains("shoot") || lower.Contains("fire") || lower.Contains("attack") ||
                    lower.Contains("claw") || lower.Contains("strike") || lower.Contains("jab") ||
                    lower.Contains("swing") || lower.Contains("repair"))
                {
                    if (attackClip == null) attackClip = c;
                }
                else if (lower.Contains("run") || lower.Contains("walk") || lower.Contains("move") || lower.Contains("vortex"))
                {
                    // Prefer "run" over "walk" if both exist
                    if (moveClip == null || lower.Contains("run"))
                        moveClip = c;
                }
                else if (lower.Contains("idle"))
                {
                    if (idleClip == null) idleClip = c;
                }
            }

            if (moveClip == null && clips.Length > 0)
                moveClip = clips[0];
            if (idleClip == null)
                idleClip = moveClip != null ? moveClip : (clips.Length > 0 ? clips[0] : null);
            if (attackClip == null)
                attackClip = moveClip;
        }

        void ResolveAnimator()
        {
            if (modelRoot != null)
            {
                targetAnimator = modelRoot.GetComponent<Animator>();
                if (targetAnimator == null)
                    targetAnimator = modelRoot.AddComponent<Animator>();
            }
            else
            {
                targetAnimator = GetComponentInChildren<Animator>();
                if (targetAnimator == null)
                {
                    // Find the actual GLB model root (child of Visuals/PortalVisual)
                    Transform candidate = transform;
                    if (transform.childCount > 0)
                    {
                        Transform first = transform.GetChild(0);
                        candidate = first.childCount > 0 ? first.GetChild(0) : first;
                    }
                    targetAnimator = candidate.gameObject.AddComponent<Animator>();
                }
            }

            if (targetAnimator != null)
            {
                targetAnimator.applyRootMotion = false;
                targetAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        void OnDestroy()
        {
            if (graph.IsValid())
                graph.Destroy();
        }
    }
}
