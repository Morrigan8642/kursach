using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using XRInputDevice = UnityEngine.XR.InputDevice;

namespace AlienDefenseMR
{
    /// <summary>
    /// Hand Combat Module (Command Desk 2.3.7):
    /// Tracks Left & Right hands (XRHandSubsystem) and XR Controllers.
    /// - Velocity-based damage above threshold
    /// - Anti-repeat hit cooldown per enemy so 1 swing = 1 hit
    /// - Visual flash + procedural hit sound + knockback + haptics
    /// - Works on BOTH Flying Saucers and Ground Enemies!
    /// - Warns player if hand tracking is lost.
    /// </summary>
    public class HandSwatter : MonoBehaviour
    {
        [Header("Combat Tuning")]
        [SerializeField] float hitRadius = 0.115f;
        [SerializeField] float minSwingSpeed = 0.35f;
        [SerializeField] float baseHitDamage = 25f;
        [SerializeField] float speedDamageMultiplier = 22f;
        [SerializeField] float maxHitDamage = 110f;
        [SerializeField] float sameEnemyHitCooldown = 0.35f;
        [SerializeField] bool enableEditorRightClickHit = true;

        [Header("Optional Transforms (auto-detected if empty)")]
        [SerializeField] Transform leftHandTransform;
        [SerializeField] Transform rightHandTransform;
        [SerializeField] Transform xrOriginTransform;

        Vector3 prevLeftPos;
        Vector3 prevRightPos;
        bool hasPrevLeft;
        bool hasPrevRight;
        bool wasTrackingLostWarned;

        readonly Collider[] overlapBuffer = new Collider[16];
        readonly Dictionary<int, float> enemyHitCooldowns = new();
        XRHandSubsystem handSubsystem;
        AudioSource audioSource;
        AudioClip punchClip;

        void Start()
        {
            if (xrOriginTransform == null)
            {
                var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (origin != null) xrOriginTransform = origin.transform;
            }

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            punchClip = CreateProceduralPunchClip();

            AutoFindHandTransforms();
            TryGetHandSubsystem();
        }

        void Update()
        {
            if (handSubsystem == null || !handSubsystem.running)
                TryGetHandSubsystem();

            bool leftTracked = TryGetHandWorldPosition(true, out Vector3 leftPos);
            bool rightTracked = TryGetHandWorldPosition(false, out Vector3 rightPos);

            CheckTrackingWarning(leftTracked || rightTracked);

            if (leftTracked)
            {
                Vector3 vel = hasPrevLeft ? (leftPos - prevLeftPos) / Mathf.Max(0.001f, Time.deltaTime) : Vector3.zero;
                prevLeftPos = leftPos;
                hasPrevLeft = true;
                CheckHitAt(leftPos, vel, true);
            }
            else
            {
                hasPrevLeft = false;
            }

            if (rightTracked)
            {
                Vector3 vel = hasPrevRight ? (rightPos - prevRightPos) / Mathf.Max(0.001f, Time.deltaTime) : Vector3.zero;
                prevRightPos = rightPos;
                hasPrevRight = true;
                CheckHitAt(rightPos, vel, false);
            }
            else
            {
                hasPrevRight = false;
            }

            // Editor fallback: Right-click punches any enemy (flying saucer or ground alien) under cursor!
            if (enableEditorRightClickHit && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            {
                TryMouseHit();
            }
        }

        void CheckHitAt(Vector3 worldPos, Vector3 velocity, bool isLeft)
        {
            float speed = velocity.magnitude;
            if (speed < minSwingSpeed) return;

            int hits = Physics.OverlapSphereNonAlloc(worldPos, hitRadius, overlapBuffer);
            float now = Time.time;

            for (int i = 0; i < hits; i++)
            {
                var col = overlapBuffer[i];
                if (col == null) continue;

                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead) continue;

                int id = enemy.GetInstanceID();
                if (enemyHitCooldowns.TryGetValue(id, out float nextAllowedTime) && now < nextAllowedTime)
                    continue;

                enemyHitCooldowns[id] = now + sameEnemyHitCooldown;

                float damage = Mathf.Clamp(baseHitDamage + speed * speedDamageMultiplier, baseHitDamage, maxHitDamage);
                // Flying saucers take extra swat damage so a clean slap knocks them out!
                if (enemy.Kind == EnemyKind.FlyingSaucer)
                    damage = Mathf.Max(damage, 90f);

                enemy.OnHandHit(velocity, damage);
                PlayHitFeedback(enemy.transform.position, isLeft);
            }
        }

        void TryMouseHit()
        {
            var cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, 10f))
            {
                var enemy = hit.collider.GetComponentInParent<EnemyBase>();
                if (enemy != null && !enemy.IsDead)
                {
                    float dmg = enemy.Kind == EnemyKind.FlyingSaucer ? 100f : 45f;
                    enemy.OnHandHit(ray.direction * 3.5f + Vector3.up * 1.2f, dmg);
                    PlayHitFeedback(hit.point, false);
                }
            }
        }

        void PlayHitFeedback(Vector3 pos, bool isLeft)
        {
            if (audioSource != null && punchClip != null)
                audioSource.PlayOneShot(punchClip, 0.7f);

            SpawnHitFlash(pos);
            TriggerHaptics(isLeft);
        }

        void SpawnHitFlash(Vector3 pos)
        {
            var fx = new GameObject("HitFlash");
            fx.transform.position = pos;
            var ps = fx.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = 0.18f;
            main.startSpeed = 0.9f;
            main.startSize = 0.022f;
            main.startColor = new Color(1f, 0.92f, 0.3f);
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.02f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
                renderer.material = new Material(shader);

            ps.Play();
        }

        void CheckTrackingWarning(bool anyHandOrControllerTracked)
        {
            if (!XRSettings.isDeviceActive) return;

            if (!anyHandOrControllerTracked && !wasTrackingLostWarned)
            {
                wasTrackingLostWarned = true;
                if (GameManager.Instance != null && GameManager.Instance.CurrentPhase == GamePhase.WaveInProgress)
                {
                    GameManager.Instance.Notify("Отслеживание рук потеряно! Верните руки в кадр или возьмите контроллеры.");
                }
            }
            else if (anyHandOrControllerTracked && wasTrackingLostWarned)
            {
                wasTrackingLostWarned = false;
            }
        }

        bool TryGetHandWorldPosition(bool isLeft, out Vector3 worldPos)
        {
            if (handSubsystem != null && handSubsystem.running)
            {
                XRHand hand = isLeft ? handSubsystem.leftHand : handSubsystem.rightHand;
                if (hand.isTracked)
                {
                    var palm = hand.GetJoint(XRHandJointID.Palm);
                    if (palm.TryGetPose(out Pose palmPose))
                    {
                        worldPos = xrOriginTransform != null
                            ? xrOriginTransform.TransformPoint(palmPose.position)
                            : palmPose.position;
                        return true;
                    }
                }
            }

            Transform t = isLeft ? leftHandTransform : rightHandTransform;
            if (t != null && t.gameObject.activeInHierarchy)
            {
                worldPos = t.position;
                return true;
            }

            worldPos = Vector3.zero;
            return false;
        }

        void TriggerHaptics(bool isLeft)
        {
            var node = isLeft ? XRNode.LeftHand : XRNode.RightHand;
            XRInputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid && device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
            {
                device.SendHapticImpulse(0, 0.75f, 0.12f);
            }
        }

        static AudioClip CreateProceduralPunchClip()
        {
            int sampleRate = 22050;
            int length = sampleRate / 8; // 0.125s crisp sci-fi thump
            float[] samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 28f);
                float freq = Mathf.Lerp(260f, 75f, (float)i / length);
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.8f;
            }
            AudioClip clip = AudioClip.Create("ProceduralHit", length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void TryGetHandSubsystem()
        {
            var subsystems = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            if (subsystems.Count > 0)
                handSubsystem = subsystems[0];
        }

        void AutoFindHandTransforms()
        {
            if (leftHandTransform != null && rightHandTransform != null) return;

            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                string n = t.name.ToLowerInvariant();
                if (leftHandTransform == null && (n.Contains("left controller") || n == "leftcontroller" || n.Contains("left hand")))
                    leftHandTransform = t;
                if (rightHandTransform == null && (n.Contains("right controller") || n == "rightcontroller" || n.Contains("right hand")))
                    rightHandTransform = t;
            }
        }
    }
}
