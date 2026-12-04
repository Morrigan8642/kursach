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
    /// Precision tabletop placement for Meta Quest 3 (OpenXR New Input System + Hand Tracking) & Editor:
    /// - Uses native OpenXR InputActions (Right Trigger, Right A button, Pinch) so input ALWAYS fires on Quest 3!
    /// - Intersects TOP surface of ARBoundingBoxes (Tables), elevated horizontal ARPlanes, colliders, or adjustable virtual tabletop.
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
        [SerializeField] float minSpacingBetweenObjects = 0.09f;
        [SerializeField] float maxPlacementDistance = 5.0f;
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
        LineRenderer tableBorderLine;
        LineRenderer rangePreviewRing;
        TableZone? livePreviewTableZone;
        Vector2 manualTableSize = new Vector2(0.95f, 0.60f);
        float manualTableYawOffset;
        readonly List<ARRaycastHit> arHits = new();
        readonly Dictionary<GameObject, int> defenseCosts = new();

        // Native OpenXR InputSystem actions using exact XRI usage bindings
        InputAction placeTriggerAction;
        InputAction placeButtonAction;
        InputAction cancelPlaceAction;
        InputAction snapHeightAction;
        InputAction rightStickAction;
        InputAction leftStickAction;
        XRBaseInteractor rightInteractor;

        bool prevLegacyTrigger;
        bool prevPinchPressed;
        float aimSearchTimer;
        float ignorePlaceUntilTime;
        float manualTableHeightOffset;
        XRHandSubsystem handSubsystem;

        void OnEnable()
        {
            placeTriggerAction = new InputAction("XRPlaceTrigger", InputActionType.Button);
            placeTriggerAction.AddBinding("<XRController>{RightHand}/{TriggerButton}");
            placeTriggerAction.AddBinding("<XRController>{RightHand}/{Trigger}").WithInteraction("press(pressPoint=0.55)");
            placeTriggerAction.AddBinding("<HandInteraction>{RightHand}/pointerActivated");
            placeTriggerAction.AddBinding("<OculusTouchController>{RightHand}/triggerPressed");
            placeTriggerAction.Enable();

            placeButtonAction = new InputAction("XRPlaceButtonA", InputActionType.Button);
            placeButtonAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
            placeButtonAction.AddBinding("<OculusTouchController>{RightHand}/primaryButton");
            placeButtonAction.Enable();

            cancelPlaceAction = new InputAction("XRCancelPlace", InputActionType.Button);
            cancelPlaceAction.AddBinding("<XRController>{RightHand}/{GripButton}");
            cancelPlaceAction.AddBinding("<OculusTouchController>{RightHand}/gripPressed");
            cancelPlaceAction.Enable();

            snapHeightAction = new InputAction("XRSnapTableHeight", InputActionType.Button);
            snapHeightAction.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
            snapHeightAction.AddBinding("<OculusTouchController>{LeftHand}/triggerPressed");
            snapHeightAction.Enable();

            rightStickAction = new InputAction("XRRightStick", InputActionType.Value);
            rightStickAction.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
            rightStickAction.AddBinding("<XRController>{RightHand}/thumbstick");
            rightStickAction.Enable();

            leftStickAction = new InputAction("XRLeftStick", InputActionType.Value);
            leftStickAction.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
            leftStickAction.AddBinding("<XRController>{LeftHand}/thumbstick");
            leftStickAction.Enable();
        }

        void OnDisable()
        {
            placeTriggerAction?.Disable();
            placeTriggerAction?.Dispose();
            placeButtonAction?.Disable();
            placeButtonAction?.Dispose();
            cancelPlaceAction?.Disable();
            cancelPlaceAction?.Dispose();
            snapHeightAction?.Disable();
            snapHeightAction?.Dispose();
            rightStickAction?.Disable();
            rightStickAction?.Dispose();
            leftStickAction?.Disable();
            leftStickAction?.Dispose();
        }

        void Start()
        {
            if (xrOriginTransform == null)
            {
                var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (origin != null) xrOriginTransform = origin.transform;
            }

            CreateGhost();
            CreateAimLine();
            CreateTableBorderLine();
            CreateRangePreviewRing();
            TryGetHandSubsystem();
            AutoFindAimTransform();
        }

        void Update()
        {
            if (arRaycastManager == null)
                arRaycastManager = FindAnyObjectByType<ARRaycastManager>();
            if (boundingBoxManager == null)
                boundingBoxManager = FindAnyObjectByType<ARBoundingBoxManager>();

            UpdateTableZoneLiveAdjust();
            UpdateTableBorderVisual();

            if (SelectedItem == PlacementItemType.None || DefenseMenuUI.IsAnyMenuOpen || PauseManager.IsPaused)
            {
                SetGhostVisible(false);
                if (aimLine != null) aimLine.enabled = false;
                if (rangePreviewRing != null) rangePreviewRing.enabled = false;
                return;
            }

            // Right Grip cancels active placement selection immediately
            if (cancelPlaceAction != null && cancelPlaceAction.WasPressedThisFrame())
            {
                SelectItem(PlacementItemType.None);
                return;
            }

            // If right ray is hovering any UI (like the wrist «ПОСТРОЙКИ» pill), hide ghost & block placement!
            if (IsRightRayHoveringUI())
            {
                SetGhostVisible(false);
                if (aimLine != null) aimLine.enabled = false;
                if (rangePreviewRing != null) rangePreviewRing.enabled = false;
                return;
            }

            if (handSubsystem == null || !handSubsystem.running)
                TryGetHandSubsystem();

            UpdateManualHeightAdjust();

            aimSearchTimer -= Time.deltaTime;
            if (aimSearchTimer <= 0f || rightAimTransform == null || !rightAimTransform.gameObject.activeInHierarchy)
            {
                AutoFindAimTransform();
                aimSearchTimer = 1.0f;
            }

            Ray aimRay = GetAimRay();

            if (SelectedItem == PlacementItemType.DeleteMode)
            {
                SetGhostVisible(false);
                if (rangePreviewRing != null) rangePreviewRing.enabled = false;
                HandleDeleteMode(aimRay);
                return;
            }

            bool hasHit = TryGetSurfaceHit(aimRay, out Vector3 hitPos, out Vector3 hitNormal, out Bounds? surfaceBounds, out TableZone? tableZone);
            bool valid = hasHit && IsPlacementValid(hitPos, hitNormal);

            if (hasHit && ghostInstance != null)
            {
                SetGhostVisible(true);
                ghostInstance.transform.position = hitPos + Vector3.up * 0.008f;
                ghostInstance.transform.rotation = GetPlacementRotation(SelectedItem, hitPos);
                ApplyGhostMaterial(valid);
                UpdateRangePreviewRing(hitPos, valid);
                livePreviewTableZone = (SelectedItem == PlacementItemType.CoreFlag) ? tableZone : null;

                if (aimLine != null && XRSettings.isDeviceActive)
                {
                    aimLine.enabled = true;
                    aimLine.SetPosition(0, aimRay.origin);
                    aimLine.SetPosition(1, hitPos);
                    Color c = valid ? new Color(0.15f, 1f, 0.55f, 0.9f) : new Color(1f, 0.25f, 0.25f, 0.9f);
                    aimLine.startColor = c;
                    aimLine.endColor = c;
                }
            }
            else
            {
                SetGhostVisible(false);
                livePreviewTableZone = null;
                if (aimLine != null) aimLine.enabled = false;
                if (rangePreviewRing != null) rangePreviewRing.enabled = false;
            }

            if (valid && WasPlaceInputPressedThisFrame())
            {
                PlaceSelectedItem(hitPos, surfaceBounds, tableZone);
            }
        }

        public void SuppressPlacementBriefly(float seconds)
        {
            ignorePlaceUntilTime = Mathf.Max(ignorePlaceUntilTime, Time.time + seconds);
        }

        public void SelectItem(PlacementItemType itemType)
        {
            SelectedItem = itemType;
            ignorePlaceUntilTime = Time.time + 0.35f;
        }

        public void PlaceCoreAtScannedSurface(TableZone zone, Bounds bounds)
        {
            if (GameManager.Instance == null || coreFlagPrefab == null) return;
            var core = Instantiate(coreFlagPrefab, zone.center, Quaternion.identity);
            GameManager.Instance.RegisterCore(core, bounds, zone);
            SfxManager.PlayBuildPlace(zone.center);
            ignorePlaceUntilTime = Time.time + 0.4f;
        }

        public DefenseConfig GetDefenseConfig(PlacementItemType type)
        {
            foreach (var cfg in defenseConfigs)
            {
                if (cfg.itemType == type) return cfg;
            }
            return null;
        }

        void UpdateTableZoneLiveAdjust()
        {
            if (GameManager.Instance == null || !GameManager.Instance.ActiveTableZone.HasValue) return;
            if (GameManager.Instance.CurrentPhase != GamePhase.Preparation || DefenseMenuUI.IsAnyMenuOpen) return;

            Vector2 lStick = leftStickAction != null ? leftStickAction.ReadValue<Vector2>() : Vector2.zero;
            Vector2 rStick = rightStickAction != null ? rightStickAction.ReadValue<Vector2>() : Vector2.zero;

            bool changed = false;
            TableZone tz = GameManager.Instance.ActiveTableZone.Value;

            // Left Stick resizes the rectangular desk play zone smoothly to fit ANY table!
            if (Mathf.Abs(lStick.x) > 0.25f)
            {
                tz.size.x = Mathf.Clamp(tz.size.x + lStick.x * 0.55f * Time.deltaTime, 0.50f, 2.40f);
                changed = true;
            }
            if (Mathf.Abs(lStick.y) > 0.25f)
            {
                tz.size.y = Mathf.Clamp(tz.size.y + lStick.y * 0.55f * Time.deltaTime, 0.40f, 1.80f);
                changed = true;
            }
            // Right Stick X rotates the rectangular desk alignment smoothly!
            if (Mathf.Abs(rStick.x) > 0.25f)
            {
                tz.rotation = Quaternion.Euler(0f, tz.rotation.eulerAngles.y + rStick.x * 55f * Time.deltaTime, 0f);
                changed = true;
            }

            if (changed)
                GameManager.Instance.UpdateActiveTableZone(tz);

            // Right Stick Y nudges the entire table + Core + defenses UP/DOWN smoothly during Preparation!
            if (Mathf.Abs(rStick.y) > 0.25f)
            {
                GameManager.Instance.ShiftTableHeight(rStick.y * 0.35f * Time.deltaTime);
            }
        }

        void UpdateManualHeightAdjust()
        {
            Vector2 rStick = rightStickAction != null ? rightStickAction.ReadValue<Vector2>() : Vector2.zero;
            if (Mathf.Abs(rStick.y) > 0.25f)
            {
                manualTableHeightOffset = Mathf.Clamp(manualTableHeightOffset + rStick.y * 0.45f * Time.deltaTime, -0.80f, 0.80f);
            }

            if (SelectedItem == PlacementItemType.CoreFlag)
            {
                // Left Trigger snaps table height directly to where your right controller is touching the real desk!
                if (snapHeightAction != null && snapHeightAction.WasPressedThisFrame() && rightAimTransform != null)
                {
                    float camY = Camera.main != null ? Camera.main.transform.position.y : 1.20f;
                    float defaultOffset = camY > 1.35f ? 0.85f : 0.48f;
                    float baseY = camY - defaultOffset;
                    manualTableHeightOffset = Mathf.Clamp(rightAimTransform.position.y - baseY, -0.80f, 0.80f);
                    SfxManager.PlayUiClick();
                }

                // Left Stick resizes the manual table preview live before placing!
                Vector2 lStick = leftStickAction != null ? leftStickAction.ReadValue<Vector2>() : Vector2.zero;
                if (Mathf.Abs(lStick.x) > 0.25f)
                    manualTableSize.x = Mathf.Clamp(manualTableSize.x + lStick.x * 0.55f * Time.deltaTime, 0.50f, 2.20f);
                if (Mathf.Abs(lStick.y) > 0.25f)
                    manualTableSize.y = Mathf.Clamp(manualTableSize.y + lStick.y * 0.55f * Time.deltaTime, 0.40f, 1.60f);
                if (Mathf.Abs(rStick.x) > 0.25f)
                    manualTableYawOffset += rStick.x * 55f * Time.deltaTime;
            }
        }

        void PlaceSelectedItem(Vector3 position, Bounds? surfaceBounds, TableZone? tableZone)
        {
            if (GameManager.Instance == null) return;

            if (SelectedItem == PlacementItemType.CoreFlag)
            {
                if (coreFlagPrefab == null) return;
                var core = Instantiate(coreFlagPrefab, position, Quaternion.identity);
                GameManager.Instance.RegisterCore(core, surfaceBounds, tableZone);
                SfxManager.PlayBuildPlace(position);
                return;
            }

            var cfg = GetDefenseConfig(SelectedItem);
            if (cfg == null || cfg.prefab == null) return;

            if (!GameManager.Instance.SpendEnergy(cfg.cost))
            {
                GameManager.Instance.Notify($"Недостаточно ресурсов! Нужно {cfg.cost}.");
                return;
            }

            Quaternion rot = GetPlacementRotation(SelectedItem, position);
            var defense = Instantiate(cfg.prefab, position, rot);
            defenseCosts[defense] = cfg.cost;
            GameManager.Instance.RegisterDefense(defense);
            SfxManager.PlayBuildPlace(position);
            ignorePlaceUntilTime = Time.time + 0.25f;
        }

        Quaternion GetPlacementRotation(PlacementItemType itemType, Vector3 position)
        {
            if (itemType == PlacementItemType.DefenseWall &&
                GameManager.Instance != null && GameManager.Instance.ActiveCore != null)
            {
                Vector3 outward = position - GameManager.Instance.ActiveCore.transform.position;
                outward.y = 0f;
                if (outward.sqrMagnitude > 0.001f)
                    return Quaternion.LookRotation(outward.normalized, Vector3.up);
            }
            return Quaternion.identity;
        }

        void HandleDeleteMode(Ray aimRay)
        {
            GameObject hovered = FindDefenseAlongRay(aimRay);

            if (aimLine != null)
            {
                aimLine.enabled = true;
                aimLine.SetPosition(0, aimRay.origin);
                Vector3 endPt = hovered != null
                    ? hovered.transform.position + Vector3.up * 0.05f
                    : aimRay.origin + aimRay.direction * 1.4f;
                aimLine.SetPosition(1, endPt);
                Color c = hovered != null
                    ? new Color(1f, 0.25f, 0.15f, 0.95f)
                    : new Color(1f, 0.65f, 0.15f, 0.75f);
                aimLine.startColor = c;
                aimLine.endColor = c;
            }

            if (hovered != null && WasPlaceInputPressedThisFrame() && GameManager.Instance != null)
            {
                int baseCost = defenseCosts.TryGetValue(hovered, out int c) ? c : 25;
                defenseCosts.Remove(hovered);
                bool fullRefund = GameManager.Instance.CurrentPhase == GamePhase.Preparation;
                int refund = fullRefund ? baseCost : Mathf.RoundToInt(baseCost * 0.5f);
                GameManager.Instance.RemoveAndRefundDefense(hovered, refund);
                GameManager.Instance.Notify($"Постройка удалена (+{refund} рес.)");
                ignorePlaceUntilTime = Time.time + 0.30f;
            }
        }

        GameObject FindDefenseAlongRay(Ray ray)
        {
            if (GameManager.Instance == null) return null;
            GameObject best = null;
            float bestPerpDist = 0.11f;
            var defenses = GameManager.Instance.SpawnedDefenses;
            for (int i = 0; i < defenses.Count; i++)
            {
                var def = defenses[i];
                if (def == null) continue;
                Vector3 target = def.transform.position + Vector3.up * 0.05f;
                Vector3 toDef = target - ray.origin;
                float along = Vector3.Dot(toDef, ray.direction);
                if (along < 0.08f || along > maxPlacementDistance) continue;
                Vector3 closest = ray.origin + ray.direction * along;
                float perp = Vector3.Distance(closest, target);
                if (perp < bestPerpDist)
                {
                    bestPerpDist = perp;
                    best = def;
                }
            }
            return best;
        }

        public bool IsPositionValidForDefense(Vector3 pos, GameObject ignoreDefense = null)
        {
            if (GameManager.Instance == null || GameManager.Instance.ActiveCore == null)
                return false;

            if (GameManager.Instance.ActiveTableZone.HasValue)
            {
                TableZone zone = GameManager.Instance.ActiveTableZone.Value;
                if (!zone.Contains(pos, 0.03f))
                    return false;
                if (Mathf.Abs(pos.y - zone.center.y) > 0.14f)
                    return false;
            }
            else
            {
                Vector3 corePos = GameManager.Instance.ActiveCore.transform.position;
                float flatDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(corePos.x, corePos.z));
                if (flatDist > GameManager.Instance.PlayZoneRadius)
                    return false;
            }

            // Spacing against Core
            if (Vector3.Distance(GameManager.Instance.ActiveCore.transform.position, pos) < minSpacingBetweenObjects)
                return false;

            // Spacing against all live defenses
            var defenses = GameManager.Instance.SpawnedDefenses;
            for (int i = 0; i < defenses.Count; i++)
            {
                var def = defenses[i];
                if (def == null || def == ignoreDefense) continue;
                if (Vector3.Distance(def.transform.position, pos) < minSpacingBetweenObjects)
                    return false;
            }

            return true;
        }

        bool IsPlacementValid(Vector3 pos, Vector3 normal)
        {
            if (Vector3.Dot(normal.normalized, Vector3.up) < 0.75f)
                return false;

            if (SelectedItem != PlacementItemType.CoreFlag)
            {
                var cfg = GetDefenseConfig(SelectedItem);
                if (cfg == null || GameManager.Instance == null || !GameManager.Instance.CanAfford(cfg.cost))
                    return false;

                return IsPositionValidForDefense(pos);
            }

            return true;
        }

        bool TryGetSurfaceHit(Ray aimRay, out Vector3 hitPos, out Vector3 hitNormal, out Bounds? surfaceBounds, out TableZone? tableZone)
        {
            hitPos = Vector3.zero;
            hitNormal = Vector3.up;
            surfaceBounds = null;
            tableZone = null;

            // 1. TOP surface of Meta Quest 3 Space Setup ARBoundingBoxes (Tables / Desks)
            if (TryRaycastBoundingBoxTops(aimRay, out hitPos, out surfaceBounds, out tableZone))
            {
                hitNormal = Vector3.up;
                return true;
            }

            // 2. Real AR Foundation Horizontal Planes — prefer elevated tables (y > 0.3m) over floor
            if (arRaycastManager != null && arRaycastManager.enabled &&
                arRaycastManager.Raycast(aimRay, arHits, TrackableType.PlaneWithinPolygon))
            {
                ARRaycastHit? bestTableHit = null;
                ARRaycastHit? bestFloorHit = null;

                foreach (var hit in arHits)
                {
                    var plane = hit.trackable as ARPlane;
                    if (plane == null || plane.alignment != PlaneAlignment.HorizontalUp) continue;
                    // Never place on ceiling or surfaces above the player's eyes!
                    if (Camera.main != null && hit.pose.position.y > Camera.main.transform.position.y - 0.10f)
                        continue;

                    float camY = Camera.main != null ? Camera.main.transform.position.y : 1.2f;
                    bool isElevatedOrTable = plane.classifications.HasFlag(PlaneClassifications.Table) ||
                                             (hit.pose.position.y > camY - 0.95f && hit.pose.position.y < camY - 0.15f);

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
                    {
                        surfaceBounds = new Bounds(p.center, new Vector3(p.size.x, 0.1f, p.size.y));
                        Vector3 planeCenter = new Vector3(p.center.x, hitPos.y, p.center.z);
                        tableZone = new TableZone(planeCenter, p.transform.rotation, p.size);
                    }
                    return true;
                }
            }

            // 3. Physics Raycast against horizontal colliders (EditorTestTable)
            if (Physics.Raycast(aimRay, out RaycastHit physHit, maxPlacementDistance, placementLayerMask))
            {
                if (physHit.collider.GetComponentInParent<EnemyBase>() == null &&
                    physHit.collider.GetComponentInParent<TurretBase>() == null &&
                    physHit.collider.GetComponentInParent<DefenseWall>() == null &&
                    physHit.collider.GetComponentInParent<CoreFlag>() == null &&
                    Vector3.Dot(physHit.normal, Vector3.up) >= 0.75f)
                {
                    hitPos = physHit.point;
                    hitNormal = physHit.normal;
                    surfaceBounds = physHit.collider.bounds;
                    var b = physHit.collider.bounds;
                    Vector3 colCenter = new Vector3(b.center.x, hitPos.y, b.center.z);
                    tableZone = new TableZone(colCenter, physHit.collider.transform.rotation, new Vector2(b.size.x, b.size.z));
                    return true;
                }
            }

            // 4. Smart Virtual Tabletop Fallback (always works even without Space Setup!)
            float virtualY = GetFallbackTableY();
            Plane virtualTable = new Plane(Vector3.up, new Vector3(0f, virtualY, 0f));
            if (virtualTable.Raycast(aimRay, out float enter) && enter > 0.15f && enter <= maxPlacementDistance)
            {
                Vector3 pt = aimRay.GetPoint(enter);
                hitPos = pt;
                hitNormal = Vector3.up;
                surfaceBounds = new Bounds(pt, new Vector3(manualTableSize.x, 0.05f, manualTableSize.y));
                Quaternion yaw = Camera.main != null
                    ? Quaternion.Euler(0f, Camera.main.transform.eulerAngles.y + manualTableYawOffset, 0f)
                    : Quaternion.Euler(0f, manualTableYawOffset, 0f);
                tableZone = new TableZone(pt, yaw, manualTableSize);
                return true;
            }

            return false;
        }

        bool TryRaycastBoundingBoxTops(Ray aimRay, out Vector3 hitPos, out Bounds? boxBounds, out TableZone? tableZone)
        {
            hitPos = Vector3.zero;
            boxBounds = null;
            tableZone = null;

            if (boundingBoxManager == null || !boundingBoxManager.enabled)
                return false;

            float bestDist = maxPlacementDistance;
            bool found = false;

            foreach (var box in boundingBoxManager.trackables)
            {
                if (box == null || !box.gameObject.activeInHierarchy) continue;

                Transform t = box.transform;
                Vector3 localOrigin = t.InverseTransformPoint(aimRay.origin);
                Vector3 localDir = t.InverseTransformDirection(aimRay.direction);

                float halfX = box.size.x * 0.5f;
                float halfY = box.size.y * 0.5f;
                float halfZ = box.size.z * 0.5f;

                if (box.size.x < 0.2f || box.size.z < 0.2f) continue;
                if (localDir.y >= -0.01f) continue;

                float dist = (halfY - localOrigin.y) / localDir.y;
                if (dist <= 0.1f || dist >= bestDist) continue;

                Vector3 localHit = localOrigin + localDir * dist;
                if (Mathf.Abs(localHit.x) <= halfX && Mathf.Abs(localHit.z) <= halfZ)
                {
                    Vector3 worldHit = t.TransformPoint(localHit);
                    if (Camera.main != null && worldHit.y > Camera.main.transform.position.y - 0.05f)
                        continue;

                    bestDist = dist;
                    hitPos = worldHit;
                    Vector3 topCenter = new Vector3(t.position.x, worldHit.y, t.position.z);
                    boxBounds = new Bounds(topCenter, new Vector3(box.size.x, 0.1f, box.size.z));
                    tableZone = new TableZone(topCenter, t.rotation, new Vector2(box.size.x, box.size.z));
                    found = true;
                }
            }

            return found;
        }

        float GetFallbackTableY()
        {
            if (GameManager.Instance != null && GameManager.Instance.ActiveCore != null)
                return GameManager.Instance.ActiveCore.transform.position.y;

            // Smart standing vs seated desk height relative to eyes!
            float camY = Camera.main != null ? Camera.main.transform.position.y : 1.20f;
            float offsetBelowEyes = camY > 1.35f ? 0.78f : 0.45f;
            float baseTableY = camY - offsetBelowEyes;
            return Mathf.Clamp(baseTableY + manualTableHeightOffset, camY - 1.30f, camY - 0.15f);
        }

        bool IsRightRayHoveringUI()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return true;

            if (rightInteractor is XRRayInteractor rayInteractor && rayInteractor.IsOverUIGameObject())
                return true;

            // Also check via world-space raycast against any UI Canvas collider/rect
            Ray r = GetAimRay();
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas == null || !canvas.isActiveAndEnabled || canvas.renderMode != RenderMode.WorldSpace) continue;
                var rt = canvas.GetComponent<RectTransform>();
                if (rt == null) continue;
                Plane p = new Plane(rt.forward, rt.position);
                if (p.Raycast(r, out float enter) && enter > 0.05f && enter < 2.0f)
                {
                    Vector3 localPt = rt.InverseTransformPoint(r.GetPoint(enter));
                    if (rt.rect.Contains(new Vector2(localPt.x, localPt.y)))
                    {
                        // Check if any active child graphic is visible
                        foreach (var child in canvas.GetComponentsInChildren<UnityEngine.UI.Button>(false))
                        {
                            if (child.gameObject.activeInHierarchy) return true;
                        }
                    }
                }
            }

            return false;
        }

        Ray GetAimRay()
        {
            if (XRSettings.isDeviceActive)
            {
                if (rightAimTransform != null && rightAimTransform.gameObject.activeInHierarchy)
                {
                    return new Ray(rightAimTransform.position, rightAimTransform.forward);
                }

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

            // Block only when a desktop mouse is over UI (on Quest 3, hologram auto-hides on selection)
            if (!XRSettings.isDeviceActive && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return false;

            // 1. Native OpenXR InputSystem: Right Trigger OR Right A button!
            if (placeTriggerAction != null && placeTriggerAction.WasPressedThisFrame())
                return true;

            if (placeButtonAction != null && placeButtonAction.WasPressedThisFrame())
                return true;

            // 2. Legacy XR InputDevice fallback (float trigger > 0.55f or triggerButton)
            XRInputDevice rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (rightController.isValid)
            {
                bool trig = false;
                if (rightController.TryGetFeatureValue(XRCommonUsages.triggerButton, out bool tb) && tb) trig = true;
                if (rightController.TryGetFeatureValue(XRCommonUsages.trigger, out float tf) && tf > 0.55f) trig = true;
                bool justPressed = trig && !prevLegacyTrigger;
                prevLegacyTrigger = trig;
                if (justPressed) return true;
            }

            // 3. XR Hand Tracking Pinch (Right Hand thumb + index tip)
            if (handSubsystem != null && handSubsystem.running && handSubsystem.rightHand.isTracked)
            {
                var thumb = handSubsystem.rightHand.GetJoint(XRHandJointID.ThumbTip);
                var index = handSubsystem.rightHand.GetJoint(XRHandJointID.IndexTip);
                if (thumb.TryGetPose(out Pose tPose) && index.TryGetPose(out Pose iPose))
                {
                    bool pinching = Vector3.Distance(tPose.position, iPose.position) < 0.042f;
                    bool justPinched = pinching && !prevPinchPressed;
                    prevPinchPressed = pinching;
                    if (justPinched) return true;
                }
            }

            // 4. Desktop Editor Left Click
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
                ghostInstance = new GameObject("PlacementGhost");
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.transform.SetParent(ghostInstance.transform, false);
                disc.transform.localScale = new Vector3(0.14f, 0.014f, 0.14f);
                Destroy(disc.GetComponent<Collider>());

                var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beacon.transform.SetParent(ghostInstance.transform, false);
                beacon.transform.localPosition = new Vector3(0f, 0.07f, 0f);
                beacon.transform.localScale = new Vector3(0.025f, 0.07f, 0.025f);
                Destroy(beacon.GetComponent<Collider>());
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
            aimLine.startWidth = 0.005f;
            aimLine.endWidth = 0.0025f;
            aimLine.useWorldSpace = true;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null) aimLine.material = new Material(shader);
            aimLine.enabled = false;
        }

        void CreateTableBorderLine()
        {
            var go = new GameObject("TableZoneNeonBorder");
            go.transform.SetParent(transform, false);
            tableBorderLine = go.AddComponent<LineRenderer>();
            tableBorderLine.positionCount = 4;
            tableBorderLine.loop = true;
            tableBorderLine.startWidth = 0.004f;
            tableBorderLine.endWidth = 0.004f;
            tableBorderLine.useWorldSpace = true;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader);
                Color neon = new Color(0.15f, 0.92f, 1f, 0.95f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", neon);
                else mat.color = neon;
                tableBorderLine.material = mat;
            }
            tableBorderLine.startColor = new Color(0.15f, 0.95f, 1f, 0.9f);
            tableBorderLine.endColor = new Color(0.25f, 0.65f, 1f, 0.9f);
            tableBorderLine.enabled = false;
        }

        void UpdateTableBorderVisual()
        {
            if (tableBorderLine == null) return;

            TableZone? zoneToDraw = null;
            if (SelectedItem == PlacementItemType.CoreFlag && livePreviewTableZone.HasValue)
            {
                zoneToDraw = livePreviewTableZone;
            }
            else if (GameManager.Instance != null && GameManager.Instance.ActiveTableZone.HasValue)
            {
                bool showActive =
                    SelectedItem != PlacementItemType.None ||
                    GameManager.Instance.CurrentPhase == GamePhase.Preparation ||
                    HandGrabController.IsRelocatingBuilding;
                if (showActive)
                    zoneToDraw = GameManager.Instance.ActiveTableZone;
            }

            tableBorderLine.enabled = zoneToDraw.HasValue;
            if (!zoneToDraw.HasValue) return;

            Vector3[] corners = zoneToDraw.Value.GetCorners(0.006f);
            for (int i = 0; i < 4; i++)
                tableBorderLine.SetPosition(i, corners[i]);

            float pulse = 0.72f + Mathf.Sin(Time.time * 3.2f) * 0.22f;
            Color c = new Color(0.15f * pulse, 0.95f * pulse, 1f * pulse, 0.9f);
            tableBorderLine.startColor = c;
            tableBorderLine.endColor = c;
        }

        void CreateRangePreviewRing()
        {
            var go = new GameObject("PlacementRangeRing");
            go.transform.SetParent(transform, false);
            rangePreviewRing = go.AddComponent<LineRenderer>();
            rangePreviewRing.positionCount = 48;
            rangePreviewRing.loop = true;
            rangePreviewRing.startWidth = 0.005f;
            rangePreviewRing.endWidth = 0.005f;
            rangePreviewRing.useWorldSpace = true;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader);
                Color c = new Color(0.25f, 0.95f, 0.65f, 0.85f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                else mat.color = c;
                rangePreviewRing.material = mat;
            }
            rangePreviewRing.enabled = false;
        }

        float GetSelectedRangeMeters(PlacementItemType item)
        {
            return item switch
            {
                PlacementItemType.SpaceMarine => 0.48f,
                PlacementItemType.SpaceEngineer => 0.65f,
                PlacementItemType.CannonTurret => 0.55f,
                PlacementItemType.CryoTower => 0.55f,
                PlacementItemType.LaserTower => 0.55f,
                PlacementItemType.RocketLauncher => 0.72f,
                PlacementItemType.SniperTrooper => 0.95f,
                _ => 0f
            };
        }

        void UpdateRangePreviewRing(Vector3 center, bool valid)
        {
            if (rangePreviewRing == null) return;
            float r = GetSelectedRangeMeters(SelectedItem);
            if (r <= 0.01f)
            {
                rangePreviewRing.enabled = false;
                return;
            }

            rangePreviewRing.enabled = true;
            int count = rangePreviewRing.positionCount;
            float y = center.y + 0.014f;
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f;
                rangePreviewRing.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r));
            }

            Color col = valid ? new Color(0.2f, 0.95f, 0.65f, 0.85f) : new Color(1f, 0.3f, 0.25f, 0.8f);
            rangePreviewRing.startColor = col;
            rangePreviewRing.endColor = col;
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
                    rightInteractor = interactor;
                    rightAimTransform = interactor.transform;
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
