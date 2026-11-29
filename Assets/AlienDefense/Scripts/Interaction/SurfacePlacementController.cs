using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

namespace AlienDefenseMR
{
    /// <summary>
    /// Handles aiming at horizontal surfaces (real ARPlanes from Space Setup, table colliders,
    /// OR a smart virtual tabletop fallback at waist height if the room hasn't been scanned yet),
    /// showing a green/red ghost preview, and placing Core Flag or Defenses via XR Trigger, Hand Pinch, or Mouse Click.
    /// </summary>
    public class SurfacePlacementController : MonoBehaviour
    {
        [Header("Placeable Items")]
        [SerializeField] CoreFlag coreFlagPrefab;
        [SerializeField] List<DefenseConfig> defenseConfigs = new();

        [Header("Ghost Preview")]
        [SerializeField] GameObject ghostPreviewPrefab;
        [SerializeField] Material ghostValidMaterial;
        [SerializeField] Material ghostInvalidMaterial;

        [Header("Placement Rules")]
        [SerializeField] float minSpacingBetweenObjects = 0.11f;
        [SerializeField] float maxPlacementDistance = 4.5f;
        [SerializeField] float fallbackTableOffsetBelowHead = 0.48f;
        [SerializeField] LayerMask placementLayerMask = ~0;

        [Header("References")]
        [SerializeField] ARRaycastManager arRaycastManager;
        [SerializeField] Transform rightAimTransform;
        [SerializeField] Transform xrOriginTransform;

        public PlacementItemType SelectedItem { get; private set; } = PlacementItemType.None;

        GameObject ghostInstance;
        Renderer[] ghostRenderers;
        readonly List<ARRaycastHit> arHits = new();
        readonly List<Vector3> placedPositions = new();

        bool prevTriggerPressed;
        bool prevPinchPressed;
        float aimSearchTimer;
        float ignorePlaceUntilTime;
        XRHandSubsystem handSubsystem;

        void Start()
        {
            if (xrOriginTransform == null)
            {
                var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (origin != null) xrOriginTransform = origin.transform;
            }

            CreateGhost();
            TryGetHandSubsystem();
            AutoFindAimTransform();
        }

        void Update()
        {
            if (arRaycastManager == null)
                arRaycastManager = FindAnyObjectByType<ARRaycastManager>();

            if (SelectedItem == PlacementItemType.None)
            {
                SetGhostVisible(false);
                return;
            }

            if (handSubsystem == null || !handSubsystem.running)
                TryGetHandSubsystem();

            // Periodically refresh aim transform in case player switches between Controllers and Hands
            aimSearchTimer -= Time.deltaTime;
            if (aimSearchTimer <= 0f || rightAimTransform == null || !rightAimTransform.gameObject.activeInHierarchy)
            {
                AutoFindAimTransform();
                aimSearchTimer = 1.0f;
            }

            bool hasHit = TryGetSurfaceHit(out Vector3 hitPos, out Vector3 hitNormal, out Bounds? surfaceBounds);
            bool valid = hasHit && IsPlacementValid(hitPos, hitNormal);

            if (hasHit && ghostInstance != null)
            {
                SetGhostVisible(true);
                ghostInstance.transform.position = hitPos + Vector3.up * 0.006f;
                ghostInstance.transform.rotation = Quaternion.identity;
                ApplyGhostMaterial(valid);
            }
            else
            {
                SetGhostVisible(false);
            }

            if (valid && WasPlaceInputPressedThisFrame())
            {
                PlaceSelectedItem(hitPos, surfaceBounds);
            }
        }

        public void SelectItem(PlacementItemType itemType)
        {
            SelectedItem = itemType;
            ignorePlaceUntilTime = Time.time + 0.3f;
            if (itemType == PlacementItemType.CoreFlag)
                placedPositions.Clear();
        }

        public DefenseConfig GetDefenseConfig(PlacementItemType type)
        {
            foreach (var cfg in defenseConfigs)
            {
                if (cfg.itemType == type) return cfg;
            }
            return null;
        }

        void PlaceSelectedItem(Vector3 position, Bounds? surfaceBounds)
        {
            if (GameManager.Instance == null) return;

            if (SelectedItem == PlacementItemType.CoreFlag)
            {
                if (coreFlagPrefab == null) return;
                var core = Instantiate(coreFlagPrefab, position, Quaternion.identity);
                placedPositions.Clear();
                placedPositions.Add(position);
                GameManager.Instance.RegisterCore(core, surfaceBounds);
                return;
            }

            var cfg = GetDefenseConfig(SelectedItem);
            if (cfg == null || cfg.prefab == null) return;

            if (!GameManager.Instance.SpendEnergy(cfg.cost))
            {
                GameManager.Instance.Notify($"Недостаточно ресурсов! Нужно {cfg.cost}.");
                return;
            }

            var defense = Instantiate(cfg.prefab, position, Quaternion.identity);
            placedPositions.Add(position);
            GameManager.Instance.RegisterDefense(defense);
        }

        bool IsPlacementValid(Vector3 pos, Vector3 normal)
        {
            if (Vector3.Dot(normal.normalized, Vector3.up) < 0.8f)
                return false;

            if (SelectedItem != PlacementItemType.CoreFlag)
            {
                var cfg = GetDefenseConfig(SelectedItem);
                if (cfg == null || GameManager.Instance == null || !GameManager.Instance.CanAfford(cfg.cost))
                    return false;

                if (GameManager.Instance.ActiveCore != null)
                {
                    Vector3 corePos = GameManager.Instance.ActiveCore.transform.position;
                    float flatDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(corePos.x, corePos.z));
                    if (flatDist > GameManager.Instance.PlayZoneRadius)
                        return false;
                }
            }

            foreach (var existing in placedPositions)
            {
                if (Vector3.Distance(existing, pos) < minSpacingBetweenObjects)
                    return false;
            }

            return true;
        }

        bool TryGetSurfaceHit(out Vector3 hitPos, out Vector3 hitNormal, out Bounds? surfaceBounds)
        {
            hitPos = Vector3.zero;
            hitNormal = Vector3.up;
            surfaceBounds = null;

            Ray aimRay = GetAimRay();

            // 1. Real AR Foundation Planes (Quest 3 Space Setup tables / floors)
            if (arRaycastManager != null && arRaycastManager.enabled &&
                arRaycastManager.Raycast(aimRay, arHits, TrackableType.PlaneWithinPolygon))
            {
                foreach (var hit in arHits)
                {
                    var plane = hit.trackable as ARPlane;
                    if (plane != null && plane.alignment == PlaneAlignment.HorizontalUp)
                    {
                        hitPos = hit.pose.position;
                        hitNormal = Vector3.up;
                        surfaceBounds = new Bounds(plane.center, new Vector3(plane.size.x, 0.1f, plane.size.y));
                        return true;
                    }
                }
            }

            // 2. Physics Raycast against any horizontal collider (ARPlane mesh collider or EditorTestTable)
            if (Physics.Raycast(aimRay, out RaycastHit physHit, maxPlacementDistance, placementLayerMask))
            {
                if (physHit.collider.GetComponentInParent<EnemyBase>() == null &&
                    physHit.collider.GetComponentInParent<TurretBase>() == null &&
                    physHit.collider.GetComponentInParent<DefenseWall>() == null &&
                    physHit.collider.GetComponentInParent<CoreFlag>() == null &&
                    Vector3.Dot(physHit.normal, Vector3.up) >= 0.8f)
                {
                    hitPos = physHit.point;
                    hitNormal = physHit.normal;
                    surfaceBounds = physHit.collider.bounds;
                    return true;
                }
            }

            // 3. Smart Fallback Virtual Tabletop (so placing ALWAYS works on Quest 3 even if room wasn't scanned!)
            float virtualY = GetFallbackTableY();
            Plane virtualTable = new Plane(Vector3.up, new Vector3(0f, virtualY, 0f));
            if (virtualTable.Raycast(aimRay, out float enter) && enter > 0.25f && enter <= maxPlacementDistance)
            {
                Vector3 pt = aimRay.GetPoint(enter);
                hitPos = pt;
                hitNormal = Vector3.up;
                surfaceBounds = new Bounds(pt, new Vector3(1.3f, 0.05f, 1.0f));
                return true;
            }

            return false;
        }

        float GetFallbackTableY()
        {
            if (GameManager.Instance != null && GameManager.Instance.ActiveCore != null)
                return GameManager.Instance.ActiveCore.transform.position.y;

            if (Camera.main != null)
                return Mathf.Max(0.55f, Camera.main.transform.position.y - fallbackTableOffsetBelowHead);

            return 0.85f;
        }

        Ray GetAimRay()
        {
            if (XRSettings.isDeviceActive)
            {
                // If Hand Tracking right hand is tracked, aim from index/palm forward
                if (handSubsystem != null && handSubsystem.running && handSubsystem.rightHand.isTracked)
                {
                    var palm = handSubsystem.rightHand.GetJoint(XRHandJointID.Palm);
                    if (palm.TryGetPose(out Pose palmPose))
                    {
                        Vector3 pos = xrOriginTransform != null
                            ? xrOriginTransform.TransformPoint(palmPose.position)
                            : palmPose.position;
                        Vector3 fwd = xrOriginTransform != null
                            ? xrOriginTransform.TransformDirection(palmPose.forward)
                            : palmPose.forward;
                        return new Ray(pos, fwd);
                    }
                }

                if (rightAimTransform != null && rightAimTransform.gameObject.activeInHierarchy)
                {
                    return new Ray(rightAimTransform.position, rightAimTransform.forward);
                }
            }

            // Editor / Desktop fallback: mouse cursor
            var cam = Camera.main;
            if (cam != null && Mouse.current != null && !XRSettings.isDeviceActive)
            {
                return cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            }

            return cam != null
                ? new Ray(cam.transform.position, cam.transform.forward)
                : new Ray(transform.position, transform.forward);
        }

        bool WasPlaceInputPressedThisFrame()
        {
            if (Time.time < ignorePlaceUntilTime)
                return false;

            // Ignore clicks over UI panels
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return false;

            // 1. XR Controller Right Trigger
            XRInputDevice rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (rightController.isValid && rightController.TryGetFeatureValue(XRCommonUsages.triggerButton, out bool triggerDown))
            {
                bool justPressed = triggerDown && !prevTriggerPressed;
                prevTriggerPressed = triggerDown;
                if (justPressed) return true;
            }

            // 2. XR Hand Tracking Pinch (Right Hand thumb + index tip close together)
            if (handSubsystem != null && handSubsystem.running && handSubsystem.rightHand.isTracked)
            {
                var thumb = handSubsystem.rightHand.GetJoint(XRHandJointID.ThumbTip);
                var index = handSubsystem.rightHand.GetJoint(XRHandJointID.IndexTip);
                if (thumb.TryGetPose(out Pose tPose) && index.TryGetPose(out Pose iPose))
                {
                    bool pinching = Vector3.Distance(tPose.position, iPose.position) < 0.026f;
                    bool justPinched = pinching && !prevPinchPressed;
                    prevPinchPressed = pinching;
                    if (justPinched) return true;
                }
            }

            // 3. Mouse Left Click (Editor testing)
            if (!XRSettings.isDeviceActive && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return true;

            return false;
        }

        void CreateGhost()
        {
            if (ghostPreviewPrefab != null)
            {
                ghostInstance = Instantiate(ghostPreviewPrefab);
            }
            else
            {
                ghostInstance = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ghostInstance.name = "PlacementGhost";
                ghostInstance.transform.localScale = new Vector3(0.11f, 0.015f, 0.11f);
                Destroy(ghostInstance.GetComponent<Collider>());
            }

            ghostRenderers = ghostInstance.GetComponentsInChildren<Renderer>();
            SetGhostVisible(false);
        }

        void SetGhostVisible(bool visible)
        {
            if (ghostInstance != null && ghostInstance.activeSelf != visible)
                ghostInstance.SetActive(visible);
        }

        void ApplyGhostMaterial(bool isValid)
        {
            if (ghostRenderers == null) return;
            Material mat = isValid ? ghostValidMaterial : ghostInvalidMaterial;
            if (mat == null) return;

            foreach (var r in ghostRenderers)
            {
                if (r != null) r.sharedMaterial = mat;
            }
        }

        void TryGetHandSubsystem()
        {
            var subsystems = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            if (subsystems.Count > 0)
                handSubsystem = subsystems[0];
        }

        void AutoFindAimTransform()
        {
            // Priority 1: Active NearFarInteractor or XRRayInteractor on Right hand/controller
            foreach (var interactor in FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None))
            {
                if (!interactor.gameObject.activeInHierarchy) continue;
                string fullName = interactor.transform.root.name + "/" + interactor.name;
                if (interactor.transform.parent != null)
                    fullName = interactor.transform.parent.name + "/" + interactor.name;

                if (fullName.ToLowerInvariant().Contains("right") &&
                    (interactor is NearFarInteractor || interactor is XRRayInteractor))
                {
                    rightAimTransform = interactor.attachTransform != null ? interactor.attachTransform : interactor.transform;
                    return;
                }
            }

            // Priority 2: Transform named Right Controller / Right Hand
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.gameObject.activeInHierarchy) continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("right controller") || n == "rightcontroller" || n.Contains("right hand"))
                {
                    rightAimTransform = t;
                    return;
                }
            }
        }
    }
}
