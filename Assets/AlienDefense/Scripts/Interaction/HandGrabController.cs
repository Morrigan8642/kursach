using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

namespace AlienDefenseMR
{
    /// <summary>
    /// Allows the player to physically GRAB & THROW flying saucers AND pick up & relocate
    /// placed defenses anytime (both Preparation and WaveInProgress) using either hand!
    /// - Touch Plus Controllers: Hold Grip (Left or Right) near a saucer or defense.
    /// - Hand Tracking: Pinch or clench hand near a saucer or defense.
    /// - Released defenses snap cleanly onto the rectangular desk play zone (or return if dropped off-table).
    /// </summary>
    public class HandGrabController : MonoBehaviour
    {
        public static bool IsRelocatingBuilding { get; private set; }

        [Header("Grab Tuning")]
        [SerializeField] float saucerGrabRadius = 0.16f;
        [SerializeField] float defenseGrabRadius = 0.14f;

        [Header("References")]
        [SerializeField] SurfacePlacementController placementController;
        [SerializeField] Transform xrOriginTransform;

        class HandSlot
        {
            public bool isLeft;
            public bool wasGrabHeld;
            public Vector3 prevPos;
            public bool hasPrevPos;
            public readonly Vector3[] velSamples = new Vector3[4];
            public int velIndex;

            public FlyingSaucer heldSaucer;
            public GameObject heldDefense;
            public Vector3 defenseOrigPos;
            public Quaternion defenseOrigRot;
            public readonly List<MonoBehaviour> disabledBehaviors = new();
            public readonly List<Collider> disabledColliders = new();
        }

        readonly HandSlot leftSlot = new() { isLeft = true };
        readonly HandSlot rightSlot = new() { isLeft = false };

        InputAction leftGripAction;
        InputAction rightGripAction;
        XRHandSubsystem handSubsystem;

        // Visual drop-target ring under a held defense
        GameObject dropRingGo;
        Renderer dropRingRenderer;
        Material dropValidMat;
        Material dropInvalidMat;

        void OnEnable()
        {
            leftGripAction = new InputAction("XRLeftGrab", InputActionType.Button);
            leftGripAction.AddBinding("<XRController>{LeftHand}/{GripButton}");
            leftGripAction.AddBinding("<XRController>{LeftHand}/{Grip}").WithInteraction("press(pressPoint=0.55)");
            leftGripAction.AddBinding("<OculusTouchController>{LeftHand}/gripPressed");
            leftGripAction.Enable();

            rightGripAction = new InputAction("XRRightGrab", InputActionType.Button);
            rightGripAction.AddBinding("<XRController>{RightHand}/{GripButton}");
            rightGripAction.AddBinding("<XRController>{RightHand}/{Grip}").WithInteraction("press(pressPoint=0.55)");
            rightGripAction.AddBinding("<OculusTouchController>{RightHand}/gripPressed");
            rightGripAction.Enable();
        }

        void OnDisable()
        {
            ReleaseSlot(leftSlot, Vector3.zero);
            ReleaseSlot(rightSlot, Vector3.zero);
            IsRelocatingBuilding = false;

            leftGripAction?.Disable();
            leftGripAction?.Dispose();
            rightGripAction?.Disable();
            rightGripAction?.Dispose();
        }

        void Start()
        {
            if (placementController == null)
                placementController = FindAnyObjectByType<SurfacePlacementController>();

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

            CreateDropRing();
            TryGetHandSubsystem();
        }

        void Update()
        {
            if (handSubsystem == null || !handSubsystem.running)
                TryGetHandSubsystem();

            UpdateHandSlot(leftSlot);
            UpdateHandSlot(rightSlot);

            IsRelocatingBuilding = leftSlot.heldDefense != null || rightSlot.heldDefense != null;
            UpdateDropRingVisual();
        }

        void UpdateHandSlot(HandSlot slot)
        {
            bool tracked = TryGetHandPose(slot.isLeft, out Vector3 handPos, out Quaternion handRot);
            if (!tracked)
            {
                slot.hasPrevPos = false;
                if (slot.heldSaucer != null || slot.heldDefense != null)
                    ReleaseSlot(slot, Vector3.zero);
                slot.wasGrabHeld = false;
                return;
            }

            // Rolling average velocity for super smooth, accurate throws
            Vector3 instVel = slot.hasPrevPos
                ? (handPos - slot.prevPos) / Mathf.Max(0.001f, Time.deltaTime)
                : Vector3.zero;
            slot.prevPos = handPos;
            slot.hasPrevPos = true;
            slot.velSamples[slot.velIndex] = instVel;
            slot.velIndex = (slot.velIndex + 1) % slot.velSamples.Length;

            bool grabHeld = IsGrabInputHeld(slot.isLeft);
            bool grabPressed = grabHeld && !slot.wasGrabHeld;
            bool grabReleased = !grabHeld && slot.wasGrabHeld;
            slot.wasGrabHeld = grabHeld;

            // Right Grip cancels placement first if user is actively placing a new building
            bool placingActive = !slot.isLeft && placementController != null &&
                                 placementController.SelectedItem != PlacementItemType.None;

            if (grabPressed && !placingActive && !DefenseMenuUI.IsAnyMenuOpen)
            {
                TryGrabNearest(slot, handPos);
            }

            if (grabHeld)
            {
                if (slot.heldSaucer != null)
                {
                    if (slot.heldSaucer.IsDead)
                        slot.heldSaucer = null;
                    else
                        slot.heldSaucer.UpdateGrabPose(handPos, handRot);
                }
                else if (slot.heldDefense != null)
                {
                    if (slot.heldDefense == null)
                    {
                        slot.heldDefense = null;
                    }
                    else
                    {
                        Vector3 targetPos = handPos + Vector3.down * 0.03f;
                        slot.heldDefense.transform.position = Vector3.Lerp(slot.heldDefense.transform.position, targetPos, 20f * Time.deltaTime);
                        Quaternion upright = Quaternion.Euler(0f, handRot.eulerAngles.y, 0f);
                        slot.heldDefense.transform.rotation = Quaternion.Slerp(slot.heldDefense.transform.rotation, upright, 15f * Time.deltaTime);
                    }
                }
            }

            if (grabReleased)
            {
                ReleaseSlot(slot, GetAverageVelocity(slot));
            }
        }

        void TryGrabNearest(HandSlot slot, Vector3 handPos)
        {
            // Priority 1: Flying Saucers!
            FlyingSaucer bestSaucer = null;
            float bestSaucerDist = saucerGrabRadius;
            foreach (var s in FindObjectsByType<FlyingSaucer>(FindObjectsSortMode.None))
            {
                if (s == null || s.IsDead || s.IsGrabbed) continue;
                float d = Vector3.Distance(handPos, s.transform.position);
                if (d < bestSaucerDist)
                {
                    bestSaucerDist = d;
                    bestSaucer = s;
                }
            }

            if (bestSaucer != null)
            {
                slot.heldSaucer = bestSaucer;
                bestSaucer.BeginGrab();
                TriggerHaptics(slot.isLeft, 0.55f, 0.08f);
                return;
            }

            // Priority 2: Player's placed defenses (relocate anytime!)
            if (GameManager.Instance == null || GameManager.Instance.ActiveCore == null) return;

            GameObject bestDefense = null;
            float bestDefDist = defenseGrabRadius;
            var defenses = GameManager.Instance.SpawnedDefenses;
            for (int i = 0; i < defenses.Count; i++)
            {
                var def = defenses[i];
                if (def == null) continue;
                if (def == leftSlot.heldDefense || def == rightSlot.heldDefense) continue;

                // Measure from mid-height of building
                float d = Vector3.Distance(handPos, def.transform.position + Vector3.up * 0.05f);
                if (d < bestDefDist)
                {
                    bestDefDist = d;
                    bestDefense = def;
                }
            }

            if (bestDefense != null)
            {
                slot.heldDefense = bestDefense;
                slot.defenseOrigPos = bestDefense.transform.position;
                slot.defenseOrigRot = bestDefense.transform.rotation;

                slot.disabledBehaviors.Clear();
                slot.disabledColliders.Clear();

                foreach (var mb in bestDefense.GetComponents<MonoBehaviour>())
                {
                    if (mb != null && mb.enabled && !(mb is AutoPlayGLBAnimation))
                    {
                        mb.enabled = false;
                        slot.disabledBehaviors.Add(mb);
                    }
                }
                foreach (var col in bestDefense.GetComponentsInChildren<Collider>())
                {
                    if (col != null && col.enabled)
                    {
                        col.enabled = false;
                        slot.disabledColliders.Add(col);
                    }
                }

                TriggerHaptics(slot.isLeft, 0.4f, 0.06f);
            }
        }

        void ReleaseSlot(HandSlot slot, Vector3 throwVel)
        {
            if (slot.heldSaucer != null)
            {
                if (!slot.heldSaucer.IsDead)
                    slot.heldSaucer.ReleaseThrow(throwVel);
                slot.heldSaucer = null;
                TriggerHaptics(slot.isLeft, 0.65f, 0.1f);
            }

            if (slot.heldDefense != null)
            {
                GameObject def = slot.heldDefense;
                slot.heldDefense = null;

                Vector3 dropPos = GetTableDropPosition(def.transform.position);
                bool validDrop = placementController != null
                    ? placementController.IsPositionValidForDefense(dropPos, def)
                    : true;

                if (validDrop)
                {
                    def.transform.position = dropPos;
                    def.transform.rotation = Quaternion.Euler(0f, def.transform.eulerAngles.y, 0f);
                    TriggerHaptics(slot.isLeft, 0.45f, 0.07f);
                }
                else
                {
                    // Dropped outside the rectangular desk -> return neatly to previous spot!
                    def.transform.position = slot.defenseOrigPos;
                    def.transform.rotation = slot.defenseOrigRot;
                    TriggerHaptics(slot.isLeft, 0.25f, 0.12f);
                }

                foreach (var mb in slot.disabledBehaviors)
                    if (mb != null) mb.enabled = true;
                foreach (var col in slot.disabledColliders)
                    if (col != null) col.enabled = true;

                slot.disabledBehaviors.Clear();
                slot.disabledColliders.Clear();
            }
        }

        Vector3 GetTableDropPosition(Vector3 worldPos)
        {
            float y = GameManager.Instance != null ? GameManager.Instance.TableSurfaceY : worldPos.y;
            return new Vector3(worldPos.x, y, worldPos.z);
        }

        void UpdateDropRingVisual()
        {
            if (dropRingGo == null) return;

            GameObject activeDef = rightSlot.heldDefense != null ? rightSlot.heldDefense : leftSlot.heldDefense;
            if (activeDef == null)
            {
                if (dropRingGo.activeSelf) dropRingGo.SetActive(false);
                return;
            }

            Vector3 dropPos = GetTableDropPosition(activeDef.transform.position);
            bool valid = placementController == null || placementController.IsPositionValidForDefense(dropPos, activeDef);

            if (!dropRingGo.activeSelf) dropRingGo.SetActive(true);
            dropRingGo.transform.position = dropPos + Vector3.up * 0.008f;
            if (dropRingRenderer != null)
                dropRingRenderer.sharedMaterial = valid ? dropValidMat : dropInvalidMat;
        }

        Vector3 GetAverageVelocity(HandSlot slot)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < slot.velSamples.Length; i++)
                sum += slot.velSamples[i];
            return sum / slot.velSamples.Length;
        }

        bool IsGrabInputHeld(bool isLeft)
        {
            // 1. OpenXR Grip Button (Touch Plus Controller)
            var action = isLeft ? leftGripAction : rightGripAction;
            if (action != null && action.IsPressed())
                return true;

            // 2. Legacy XR InputDevice Grip fallback
            XRInputDevice dev = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (dev.isValid)
            {
                if (dev.TryGetFeatureValue(XRCommonUsages.gripButton, out bool gb) && gb) return true;
                if (dev.TryGetFeatureValue(XRCommonUsages.grip, out float gf) && gf > 0.55f) return true;
            }

            // 3. Hand Tracking Pinch or Fist Grab
            if (handSubsystem != null && handSubsystem.running)
            {
                XRHand hand = isLeft ? handSubsystem.leftHand : handSubsystem.rightHand;
                if (hand.isTracked)
                {
                    var thumb = hand.GetJoint(XRHandJointID.ThumbTip);
                    var index = hand.GetJoint(XRHandJointID.IndexTip);
                    if (thumb.TryGetPose(out Pose tPose) && index.TryGetPose(out Pose iPose))
                    {
                        if (Vector3.Distance(tPose.position, iPose.position) < 0.036f)
                            return true;
                    }

                    var palm = hand.GetJoint(XRHandJointID.Palm);
                    var middle = hand.GetJoint(XRHandJointID.MiddleTip);
                    if (palm.TryGetPose(out Pose pPose) && middle.TryGetPose(out Pose mPose) && index.TryGetPose(out Pose idxPose))
                    {
                        if (Vector3.Distance(pPose.position, mPose.position) < 0.065f &&
                            Vector3.Distance(pPose.position, idxPose.position) < 0.065f)
                            return true;
                    }
                }
            }

            return false;
        }

        bool TryGetHandPose(bool isLeft, out Vector3 worldPos, out Quaternion worldRot)
        {
            if (handSubsystem != null && handSubsystem.running)
            {
                XRHand hand = isLeft ? handSubsystem.leftHand : handSubsystem.rightHand;
                if (hand.isTracked)
                {
                    var palm = hand.GetJoint(XRHandJointID.Palm);
                    if (palm.TryGetPose(out Pose pose))
                    {
                        worldPos = xrOriginTransform != null ? xrOriginTransform.TransformPoint(pose.position) : pose.position;
                        worldRot = xrOriginTransform != null ? xrOriginTransform.rotation * pose.rotation : pose.rotation;
                        return true;
                    }
                }
            }

            XRInputDevice dev = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (dev.isValid && dev.TryGetFeatureValue(XRCommonUsages.devicePosition, out Vector3 localPos) && localPos.sqrMagnitude > 0.0001f)
            {
                dev.TryGetFeatureValue(XRCommonUsages.deviceRotation, out Quaternion localRot);
                worldPos = xrOriginTransform != null ? xrOriginTransform.TransformPoint(localPos) : localPos;
                worldRot = xrOriginTransform != null ? xrOriginTransform.rotation * localRot : localRot;
                return true;
            }

            worldPos = Vector3.zero;
            worldRot = Quaternion.identity;
            return false;
        }

        void TriggerHaptics(bool isLeft, float amp, float dur)
        {
            XRInputDevice device = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (device.isValid && device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0, amp, dur);
        }

        void CreateDropRing()
        {
            dropRingGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dropRingGo.name = "RelocateDropRing";
            dropRingGo.transform.SetParent(transform, false);
            dropRingGo.transform.localScale = new Vector3(0.11f, 0.004f, 0.11f);
            Destroy(dropRingGo.GetComponent<Collider>());
            dropRingRenderer = dropRingGo.GetComponent<Renderer>();

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                dropValidMat = new Material(shader);
                dropInvalidMat = new Material(shader);
                Color vCol = new Color(0.15f, 1f, 0.55f, 0.85f);
                Color iCol = new Color(1f, 0.2f, 0.25f, 0.85f);
                if (dropValidMat.HasProperty("_BaseColor")) dropValidMat.SetColor("_BaseColor", vCol);
                else dropValidMat.color = vCol;
                if (dropInvalidMat.HasProperty("_BaseColor")) dropInvalidMat.SetColor("_BaseColor", iCol);
                else dropInvalidMat.color = iCol;
            }

            dropRingGo.SetActive(false);
        }

        void TryGetHandSubsystem()
        {
            var subsystems = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            if (subsystems.Count > 0)
                handSubsystem = subsystems[0];
        }
    }
}
