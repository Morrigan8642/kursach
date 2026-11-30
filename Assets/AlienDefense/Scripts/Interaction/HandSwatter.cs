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
        [SerializeField] float hitRadius = 0.065f;
        [SerializeField] float minSwingSpeed = 0.05f;
        [SerializeField] float baseHitDamage = 45f;
        [SerializeField] float speedDamageMultiplier = 28f;
        [SerializeField] float maxHitDamage = 140f;
        [SerializeField] float sameEnemyHitCooldown = 0.30f;
        [SerializeField] bool enableEditorRightClickHit = true;

        [Header("Visuals")]
        [SerializeField] Sprite comicBoomSprite;

        [Header("Optional Transforms (auto-detected if empty)")]
        [SerializeField] Transform leftHandTransform;
        [SerializeField] Transform rightHandTransform;
        [SerializeField] Transform xrOriginTransform;

        Vector3 prevLeftPos;
        Vector3 prevRightPos;
        bool hasPrevLeft;
        bool hasPrevRight;
        bool wasTrackingLostWarned;

        readonly Collider[] overlapBuffer = new Collider[24];
        readonly List<Vector3> leftSamplePoints = new(4);
        readonly List<Vector3> rightSamplePoints = new(4);
        readonly Dictionary<int, float> enemyHitCooldowns = new();
        XRHandSubsystem handSubsystem;
        AudioSource audioSource;
        AudioClip punchClip;
        float nextTransformScanTime;

        void Start()
        {
            if (xrOriginTransform == null)
            {
                var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (origin != null)
                {
                    xrOriginTransform = origin.CameraFloorOffsetObject != null
                        ? origin.CameraFloorOffsetObject.transform
                        : origin.transform;
                }
            }

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            punchClip = CreateProceduralPunchClip();

            if (comicBoomSprite != null)
                ComicHitPopup.SetDefaultSprite(comicBoomSprite);

            AutoFindHandTransforms();
            TryGetHandSubsystem();
        }

        void Update()
        {
            if (handSubsystem == null || !handSubsystem.running)
                TryGetHandSubsystem();

            if (Time.time >= nextTransformScanTime)
            {
                nextTransformScanTime = Time.time + 1.5f;
                AutoFindHandTransforms();
            }

            leftSamplePoints.Clear();
            rightSamplePoints.Clear();

            bool leftTracked = CollectHandWorldPoints(true, leftSamplePoints);
            bool rightTracked = CollectHandWorldPoints(false, rightSamplePoints);

            CheckTrackingWarning(leftTracked || rightTracked);

            if (leftTracked)
            {
                Vector3 leftPos = leftSamplePoints[0];
                Vector3 vel = hasPrevLeft ? (leftPos - prevLeftPos) / Mathf.Max(0.001f, Time.deltaTime) : Vector3.zero;
                prevLeftPos = leftPos;
                hasPrevLeft = true;
                for (int i = 0; i < leftSamplePoints.Count; i++)
                    CheckHitAt(leftSamplePoints[i], vel, true);
            }
            else
            {
                hasPrevLeft = false;
            }

            if (rightTracked)
            {
                Vector3 rightPos = rightSamplePoints[0];
                Vector3 vel = hasPrevRight ? (rightPos - prevRightPos) / Mathf.Max(0.001f, Time.deltaTime) : Vector3.zero;
                prevRightPos = rightPos;
                hasPrevRight = true;
                for (int i = 0; i < rightSamplePoints.Count; i++)
                    CheckHitAt(rightSamplePoints[i], vel, false);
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

            int hits = Physics.OverlapSphereNonAlloc(worldPos, hitRadius, overlapBuffer, ~0, QueryTriggerInteraction.Collide);
            float now = Time.time;

            for (int i = 0; i < hits; i++)
            {
                var col = overlapBuffer[i];
                if (col == null) continue;

                var enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.IsDead) continue;

                // Do not swat a saucer that the player is currently holding in their hand
                if (enemy is FlyingSaucer grabbedSaucer && grabbedSaucer.IsGrabbed)
                    continue;

                // Flying saucers can be swatted on contact/slap; ground aliens require slight swing
                if (enemy.IsGroundEnemy && speed < minSwingSpeed)
                    continue;

                int id = enemy.GetInstanceID();
                if (enemyHitCooldowns.TryGetValue(id, out float nextAllowedTime) && now < nextAllowedTime)
                    continue;

                enemyHitCooldowns[id] = now + sameEnemyHitCooldown;

                float damage = Mathf.Clamp(baseHitDamage + speed * speedDamageMultiplier, baseHitDamage, maxHitDamage);
                // Flying saucers take extra swat damage so a clean slap knocks them out immediately!
                if (!enemy.IsGroundEnemy)
                    damage = Mathf.Max(damage, 120f);

                Vector3 hitVel = speed > 0.15f
                    ? velocity
                    : (enemy.transform.position - worldPos).normalized * 2.5f + Vector3.up * 0.8f;

                enemy.OnHandHit(hitVel, damage);
                PlayHitFeedback(enemy.transform.position, isLeft, !enemy.IsGroundEnemy);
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
                    PlayHitFeedback(hit.point, false, !enemy.IsGroundEnemy);
                }
            }
        }

        void PlayHitFeedback(Vector3 pos, bool isLeft, bool showComicBoom = false)
        {
            if (audioSource != null && punchClip != null)
                audioSource.PlayOneShot(punchClip, 0.7f);

            SpawnHitFlash(pos);
            if (showComicBoom)
                ComicHitPopup.Spawn(pos, comicBoomSprite, 0.28f);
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

        bool CollectHandWorldPoints(bool isLeft, List<Vector3> points)
        {
            // 1) XR Hand Tracking (Palm + IndexTip + MiddleTip)
            if (handSubsystem != null && handSubsystem.running)
            {
                XRHand hand = isLeft ? handSubsystem.leftHand : handSubsystem.rightHand;
                if (hand.isTracked)
                {
                    AddJointWorldPoint(hand, XRHandJointID.Palm, points);
                    AddJointWorldPoint(hand, XRHandJointID.IndexTip, points);
                    AddJointWorldPoint(hand, XRHandJointID.MiddleTip, points);
                }
            }

            // 2) XR Controller devicePosition directly via XRNode (works even if controller GameObjects have custom names!)
            XRInputDevice device = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out Vector3 localPos))
            {
                if (localPos.sqrMagnitude > 0.0001f)
                {
                    Vector3 worldPos = xrOriginTransform != null
                        ? xrOriginTransform.TransformPoint(localPos)
                        : localPos;
                    points.Add(worldPos);
                }
            }

            // 3) Fallback active controller/hand Transform in scene hierarchy
            Transform t = isLeft ? leftHandTransform : rightHandTransform;
            if (t != null && t.gameObject.activeInHierarchy)
            {
                points.Add(t.position);
            }

            return points.Count > 0;
        }

        void AddJointWorldPoint(XRHand hand, XRHandJointID jointId, List<Vector3> points)
        {
            var joint = hand.GetJoint(jointId);
            if (joint.TryGetPose(out Pose pose))
            {
                Vector3 worldPos = xrOriginTransform != null
                    ? xrOriginTransform.TransformPoint(pose.position)
                    : pose.position;
                points.Add(worldPos);
            }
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
            bool needLeft = leftHandTransform == null || !leftHandTransform.gameObject.activeInHierarchy;
            bool needRight = rightHandTransform == null || !rightHandTransform.gameObject.activeInHierarchy;
            if (!needLeft && !needRight) return;

            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.gameObject.activeInHierarchy) continue;
                string n = t.name.ToLowerInvariant();
                if (needLeft && (n.Contains("left controller") || n == "leftcontroller" || n.Contains("left hand")))
                {
                    leftHandTransform = t;
                    needLeft = false;
                }
                if (needRight && (n.Contains("right controller") || n == "rightcontroller" || n.Contains("right hand")))
                {
                    rightHandTransform = t;
                    needRight = false;
                }
            }
        }
    }
}
