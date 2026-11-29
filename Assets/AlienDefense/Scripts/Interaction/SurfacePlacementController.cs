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
    /// Precision tabletop placement for Meta Quest 3 & Editor:
    /// 1. Intersects TOP surface of Meta Quest Space Setup ARBoundingBoxes (Tables / Desks) — never places under the table!
    /// 2. Intersects elevated horizontal ARPlanes (tables/counters) before falling back to floor planes.
    /// 3. Falls back to physics colliders (EditorTestTable) or an adjustable virtual tabletop (Right Thumbstick Up/Down).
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
        [SerializeField] float fallbackTableOffsetBelowHead = 0.42f;
        [SerializeField] LayerMask placementLayerMask = ~0;

        [Header("References")]
        [SerializeField] ARRaycastManager arRaycastManager;
        [SerializeField] ARBoundingBoxManager boundingBoxManager;
        [SerializeField] Transform rightAimTransform;
        [SerializeField] Transform xrOriginTransform;

        public PlacementItemType SelectedItem { get; private set; } = PlacementItemType.None;

        GameObject ghostInstance;
        Renderer[] ghostRenderers;
        LineRenderer aimLine;
        readonly List<ARRaycastHit> arHits = new();
        readonly List<Vector3> placedPositions = new();

        bool prevTriggerPressed;
        bool prevPinchPressed;
        float aimSearchTimer;
        float ignorePlaceUntilTime;
        float manualTableHeightOffset;
        XRHandSubsystem handSubsystem;

        void Start()
        {
            if (xrOriginTransform == null)
            {
                var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (origin != null) xrOriginTransform = origin.transform;
            }

            CreateGhost();
            CreateAimLine();
            TryGetHandSubsystem();
            AutoFindAimTransform();
        }

        void Update()
        {
            if (arRaycastManager == null)
                arRaycastManager = FindAnyObjectByType<ARRaycastManager>();
            if (boundingBoxManager == null)
                boundingBoxManager = FindAnyObjectByType<ARBoundingBoxManager>();

            if (SelectedItem == PlacementItemType.None)
            {
                SetGhostVisible(false);
                if (aimLine != null) aimLine.enabled = false;
                return;
            }

            if (handSubsystem == null || !handSubsystem.running)
                TryGetHandSubsystem();

            // Allow fine-tuning fallback table height with Right Thumbstick Up/Down if needed
            UpdateManualHeightAdjust();

            aimSearchTimer -= Time.deltaTime;
            if (aimSearchTimer <= 0f || rightAimTransform == null || !rightAimTransform.gameObject.activeInHierarchy)
            {
                AutoFindAimTransform();
                aimSearchTimer = 1.0f;
            }

            Ray aimRay = GetAimRay();
            bool hasHit = TryGetSurfaceHit(aimRay, out Vector3 hitPos, out Vector3 hitNormal, out Bounds? surfaceBounds);
            bool valid = hasHit && IsPlacementValid(hitPos, hitNormal);

            if (hasHit && ghostInstance != null)
            {
                SetGhostVisible(true);
                ghostInstance.transform.position = hitPos + Vector3.up * 0.006f;
                ghostInstance.transform.rotation = Quaternion.identity;
                ApplyGhostMaterial(valid);

                if (aimLine != null && XRSettings.isDeviceActive)
                {
                    aimLine.enabled = true;
                    aimLine.SetPosition(0, aimRay.origin);
                    aimLine.SetPosition(1, hitPos);
                    Color c = valid ? new Color(0.15f, 1f, 0.55f, 0.85f) : new Color(1f, 0.25f, 0.25f, 0.85f);
                    aimLine.startColor = c;
                    aimLine.endColor = c;
                }
            }
            else
            {
                SetGhostVisible(false);
                if (aimLine != null) aimLine.enabled = false;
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

        void UpdateManualHeightAdjust()
        {
            XRInputDevice rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (rightController.isValid && rightController.TryGetFeatureValue(XRCommonUsages.primary2DAxis, out Vector2 stick))
            {
                if (Mathf.Abs(stick.y) > 0.25f)
                {
                    manualTableHeightOffset = Mathf.Clamp(manualTableHeightOffset + stick.y * 0.35f * Time.deltaTime, -0.5f, 0.5f);
                }
            }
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

        bool TryGetSurfaceHit(Ray aimRay, out Vector3 hitPos, out Vector3 hitNormal, out Bounds? surfaceBounds)
        {
            hitPos = Vector3.zero;
            hitNormal = Vector3.up;
            surfaceBounds = null;

            // 1. Priority 1: TOP surface of Meta Quest 3 Space Setup ARBoundingBoxes (Tables / Desks!)
            if (TryRaycastBoundingBoxTops(aimRay, out hitPos, out surfaceBounds))
            {
                hitNormal = Vector3.up;
                return true;
            }

            // 2. Priority 2: Real AR Foundation Horizontal Planes — ALWAYS prefer elevated tables (y > 0.3m) over the floor!
            if (arRaycastManager != null && arRaycastManager.enabled &&
                arRaycastManager.Raycast(aimRay, arHits, TrackableType.PlaneWithinPolygon))
            {
                ARRaycastHit? bestTableHit = null;
                ARRaycastHit? bestFloorHit = null;

                foreach (var hit in arHits)
                {
                    var plane = hit.trackable as ARPlane;
                    if (plane == null || plane.alignment != PlaneAlignment.HorizontalUp) continue;

                    bool isElevatedOrTable = plane.classifications.HasFlag(PlaneClassifications.Table) ||
                                             hit.pose.position.y > 0.30f;

                    if (isElevatedOrTable)
                    {
                        if (!bestTableHit.HasValue || hit.distance < bestTableHit.Value.distance)
                            bestTableHit = hit;
                    }
                    else
                    {
                        if (!bestFloorHit.HasValue || hit.distance < bestFloorHit.Value.distance)
                            bestFloorHit = hit;
                    }
                }

                ARRaycastHit? chosen = bestTableHit ?? bestFloorHit;
                if (chosen.HasValue)
                {
                    var p = chosen.Value.trackable as ARPlane;
                    hitPos = chosen.Value.pose.position;
                    hitNormal = Vector3.up;
                    if (p != null)
                        surfaceBounds = new Bounds(p.center, new Vector3(p.size.x, 0.1f, p.size.y));
                    return true;
                }
            }

            // 3. Priority 3: Physics Raycast against any horizontal collider (EditorTestTable)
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

            // 4. Priority 4: Smart Virtual Tabletop Fallback (adjustable via Right Thumbstick Up/Down)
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

        /// <summary>
        /// Intersects the top face of any Quest 3 Space Setup ARBoundingBox (tables, desks, counters).
        /// </summary>
        bool TryRaycastBoundingBoxTops(Ray aimRay, out Vector3 hitPos, out Bounds? boxBounds)
        {
            hitPos = Vector3.zero;
            boxBounds = null;

            if (boundingBoxManager == null || !boundingBoxManager.enabled)
                return false;

            float bestDist = maxPlacementDistance;
            bool found = false;

            foreach (var box in boundingBoxManager.trackables)
            {
                if (box == null || !box.gameObject.activeInHierarchy) continue;

                // Transform ray into box's local space to intersect its exact top rectangle (y = +size.y / 2)
                Transform t = box.transform;
                Vector3 localOrigin = t.InverseTransformPoint(aimRay.origin);
                Vector3 localDir = t.InverseTransformDirection(aimRay.direction);

                float halfX = box.size.x * 0.5f;
                float halfY = box.size.y * 0.5f;
                float halfZ = box.size.z * 0.5f;

                // Ignore tiny noise boxes or tall wall-like boxes
                if (box.size.x < 0.2f || box.size.z < 0.2f) continue;

                // Intersect top plane y = +halfY from above (localDir.y < 0)
                if (localDir.y >= -0.01f) continue;
                float dist = (halfY - localOrigin.y) / localDir.y;
                if (dist <= 0.1f || dist >= bestDist) continue;

                Vector3 localHit = localOrigin + localDir * dist;
                if (Mathf.Abs(localHit.x) <= halfX && Mathf.Abs(localHit.z) <= halfZ)
                {
                    Vector3 worldHit = t.TransformPoint(localHit);
                    // Must be a sensible tabletop height (not above head)
                    if (Camera.main != null && worldHit.y > Camera.main.transform.position.y - 0.05f)
                        continue;

                    bestDist = dist;
                    hitPos = worldHit;
                    boxBounds = new Bounds(new Vector3(t.position.x, worldHit.y, t.position.z), new Vector3(box.size.x, 0.1f, box.size.z));
                    found = true;
                }
            }

            return found;
        }

        float GetFallbackTableY()
        {
            if (GameManager.Instance != null && GameManager.Instance.ActiveCore != null)
                return GameManager.Instance.ActiveCore.transform.position.y;

            if (Camera.main != null)
                return Mathf.Max(0.45f, Camera.main.transform.position.y - fallbackTableOffsetBelowHead + manualTableHeightOffset);

            return 0.85f + manualTableHeightOffset;
        }

        Ray GetAimRay()
        {
            if (XRSettings.isDeviceActive)
            {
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

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return false;

            XRInputDevice rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (rightController.isValid && rightController.TryGetFeatureValue(XRCommonUsages.triggerButton, out bool triggerDown))
            {
                bool justPressed = triggerDown && !prevTriggerPressed;
                prevTriggerPressed = triggerDown;
                if (justPressed) return true;
            }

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

        void CreateAimLine()
        {
            var go = new GameObject("PlacementAimLine");
            go.transform.SetParent(transform, false);
            aimLine = go.AddComponent<LineRenderer>();
            aimLine.positionCount = 2;
            aimLine.startWidth = 0.004f;
            aimLine.endWidth = 0.002f;
            aimLine.useWorldSpace = true;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null) aimLine.material = new Material(shader);
            aimLine.enabled = false;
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
            foreach (var interactor in FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None))
            {
                if (!interactor.gameObject.activeInHierarchy) continue;
                string fullName = (interactor.transform.parent != null ? interactor.transform.parent.name + "/" : "") + interactor.name;
                if (fullName.ToLowerInvariant().Contains("right") &&
                    (interactor is NearFarInteractor || interactor is XRRayInteractor))
                {
                    rightAimTransform = interactor.attachTransform != null ? interactor.attachTransform : interactor.transform;
                    return;
                }
            }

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
