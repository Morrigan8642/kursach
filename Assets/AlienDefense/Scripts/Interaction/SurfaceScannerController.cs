using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace AlienDefenseMR
{
    /// <summary>
    /// Scans real room surfaces (Meta Quest 3 Space Setup ARBoundingBoxes + Horizontal ARPlanes),
    /// visually highlights detected surfaces, automatically suggests the best tabletop as the play desk,
    /// lets the player cycle/confirm a scanned surface OR switch to manual tabletop placement.
    /// </summary>
    public class SurfaceScannerController : MonoBehaviour
    {
        public struct ScannedSurfaceCandidate
        {
            public string id;
            public string label;
            public TableZone zone;
            public Bounds bounds;
            public int priority; // Higher = better tabletop candidate
            public float distanceToPlayer;
        }

        [Header("UI References")]
        [SerializeField] GameObject setupPanelRoot;
        [SerializeField] TMP_Text scanStatusText;
        [SerializeField] Button confirmSurfaceButton;
        [SerializeField] Button nextSurfaceButton;
        [SerializeField] Button manualModeButton;
        [SerializeField] Button backToScanButton;

        [Header("Scene References")]
        [SerializeField] SurfacePlacementController placementController;
        [SerializeField] ARPlaneManager arPlaneManager;
        [SerializeField] ARBoundingBoxManager boundingBoxManager;

        [Header("Panel Positioning")]
        [SerializeField] float panelDistance = 0.88f;
        [SerializeField] float followSmooth = 5f;

        public static bool IsScanningOrChoosingSurface { get; private set; }
        public bool IsManualMode { get; private set; }

        readonly List<ScannedSurfaceCandidate> candidates = new();
        readonly List<GameObject> highlightObjects = new();
        int selectedIndex;
        float rescanTimer;
        bool isActive;

        Material matSuggestedFill;
        Material matOtherFill;
        Material matSuggestedLine;
        Material matOtherLine;

        void Start()
        {
            if (placementController == null)
                placementController = FindAnyObjectByType<SurfacePlacementController>();
            if (arPlaneManager == null)
                arPlaneManager = FindAnyObjectByType<ARPlaneManager>();
            if (boundingBoxManager == null)
                boundingBoxManager = FindAnyObjectByType<ARBoundingBoxManager>();

            CreateHighlightMaterials();
            BindButtons();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
                HandlePhaseChanged(GameManager.Instance.CurrentPhase);
            }
            else
            {
                SetScannerActive(false);
            }
        }

        void OnDestroy()
        {
            IsScanningOrChoosingSurface = false;
            ClearHighlights();
            if (GameManager.Instance != null)
                GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        }

        void BindButtons()
        {
            if (confirmSurfaceButton != null)
                confirmSurfaceButton.onClick.AddListener(ConfirmSelectedSurface);

            if (nextSurfaceButton != null)
                nextSurfaceButton.onClick.AddListener(SelectNextSurface);

            if (manualModeButton != null)
                manualModeButton.onClick.AddListener(EnterManualMode);

            if (backToScanButton != null)
                backToScanButton.onClick.AddListener(EnterAutoScanMode);
        }

        void HandlePhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.PlaceCore)
            {
                SetScannerActive(true);
                EnterAutoScanMode();
            }
            else
            {
                SetScannerActive(false);
            }
        }

        void SetScannerActive(bool active)
        {
            isActive = active;
            IsScanningOrChoosingSurface = active && !IsManualMode;

            if (setupPanelRoot != null)
                setupPanelRoot.SetActive(active);

            if (active)
            {
                PositionPanelInFront(snap: true);
                RefreshScannedSurfaces();
            }
            else
            {
                IsManualMode = false;
                IsScanningOrChoosingSurface = false;
                ClearHighlights();
            }
        }

        public void EnterAutoScanMode()
        {
            SfxManager.PlayUiClick();
            IsManualMode = false;
            IsScanningOrChoosingSurface = isActive;

            if (placementController != null)
                placementController.SelectItem(PlacementItemType.None);

            RefreshScannedSurfaces();
            UpdateUIState();
        }

        public void EnterManualMode()
        {
            SfxManager.PlayUiClick();
            IsManualMode = true;
            IsScanningOrChoosingSurface = false;
            ClearHighlights();

            if (placementController != null)
                placementController.SelectItem(PlacementItemType.CoreFlag);

            UpdateUIState();
            if (GameManager.Instance != null)
                GameManager.Instance.Notify("Ручной режим: наведите луч на нужное место и нажмите Триггер.");
        }

        public void SelectNextSurface()
        {
            if (candidates.Count <= 1) return;
            SfxManager.PlayUiClick();
            selectedIndex = (selectedIndex + 1) % candidates.Count;
            RebuildHighlights();
            UpdateUIState();
        }

        public void ConfirmSelectedSurface()
        {
            if (candidates.Count == 0 || selectedIndex < 0 || selectedIndex >= candidates.Count)
                return;

            SfxManager.PlayUiClick();
            var chosen = candidates[selectedIndex];
            ClearHighlights();

            if (placementController != null)
            {
                placementController.PlaceCoreAtScannedSurface(chosen.zone, chosen.bounds);
            }
        }

        void Update()
        {
            if (!isActive) return;

            UpdatePanelPosition();

            if (!IsManualMode)
            {
                rescanTimer -= Time.deltaTime;
                if (rescanTimer <= 0f)
                {
                    rescanTimer = 0.5f;
                    RefreshScannedSurfaces();
                }

                AnimateSuggestedHighlight();
            }
        }

        void RefreshScannedSurfaces()
        {
            if (arPlaneManager == null)
                arPlaneManager = FindAnyObjectByType<ARPlaneManager>();
            if (boundingBoxManager == null)
                boundingBoxManager = FindAnyObjectByType<ARBoundingBoxManager>();

            string prevId = (selectedIndex >= 0 && selectedIndex < candidates.Count)
                ? candidates[selectedIndex].id
                : null;

            candidates.Clear();

            Vector3 playerPos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            Vector3 playerFwd = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            playerFwd.y = 0f;
            if (playerFwd.sqrMagnitude > 0.001f) playerFwd.Normalize();

            // 1. Collect Meta Quest 3 Space Setup ARBoundingBoxes (Tables / Desks / Furniture tops)
            if (boundingBoxManager != null && boundingBoxManager.enabled)
            {
                foreach (var box in boundingBoxManager.trackables)
                {
                    if (box == null || !box.gameObject.activeInHierarchy) continue;
                    if (box.size.x < 0.30f || box.size.z < 0.25f) continue;

                    Vector3 topCenter = box.transform.TransformPoint(new Vector3(0f, box.size.y * 0.5f, 0f));
                    float camY = Camera.main != null ? Camera.main.transform.position.y : 1.20f;
                    if (topCenter.y > camY - 0.10f)
                        continue;

                    float dist = Vector3.Distance(playerPos, topCenter);
                    if (dist > 4.5f) continue;

                    bool isDeskHeight = topCenter.y >= camY - 0.95f && topCenter.y <= camY - 0.15f;
                    int prio = isDeskHeight ? 100 : 60;

                    // Bonus if directly in front of player
                    Vector3 toSurf = topCenter - playerPos;
                    toSurf.y = 0f;
                    if (toSurf.sqrMagnitude > 0.01f && Vector3.Dot(playerFwd, toSurf.normalized) > 0.3f)
                        prio += 15;

                    candidates.Add(new ScannedSurfaceCandidate
                    {
                        id = "box_" + box.trackableId,
                        label = isDeskHeight ? "Стол (Space Setup)" : "Поверхность объекта",
                        zone = new TableZone(topCenter, box.transform.rotation, new Vector2(box.size.x, box.size.z)),
                        bounds = new Bounds(topCenter, new Vector3(box.size.x, 0.08f, box.size.z)),
                        priority = prio,
                        distanceToPlayer = dist
                    });
                }
            }

            // 2. Collect Horizontal ARPlanes (Tables, Desks, Shelves, Floor)
            if (arPlaneManager != null && arPlaneManager.enabled)
            {
                foreach (var plane in arPlaneManager.trackables)
                {
                    if (plane == null || !plane.gameObject.activeInHierarchy) continue;
                    if (plane.alignment != PlaneAlignment.HorizontalUp) continue;
                    if (plane.classifications.HasFlag(PlaneClassifications.Floor)) continue;
                    if (plane.size.x < 0.30f || plane.size.y < 0.25f) continue;

                    Vector3 center = plane.center;
                    float camY = Camera.main != null ? Camera.main.transform.position.y : 1.20f;
                    // Reject ceilings (above eyes) AND floor-level planes (below camY - 1.15m)!
                    if (center.y > camY - 0.12f || center.y < camY - 1.15f) continue;

                    float dist = Vector3.Distance(playerPos, center);
                    if (dist > 4.5f) continue;

                    // Avoid duplicating a bounding box at the exact same location
                    bool duplicate = false;
                    foreach (var existing in candidates)
                    {
                        if (Vector3.Distance(existing.zone.center, center) < 0.28f)
                        {
                            duplicate = true;
                            break;
                        }
                    }
                    if (duplicate) continue;

                    bool isTableClass = plane.classifications.HasFlag(PlaneClassifications.Table);
                    bool isElevated = center.y >= camY - 0.95f && center.y <= camY - 0.15f;
                    int prio = isTableClass ? 95 : (isElevated ? 75 : 25);

                    Vector3 toSurf = center - playerPos;
                    toSurf.y = 0f;
                    if (toSurf.sqrMagnitude > 0.01f && Vector3.Dot(playerFwd, toSurf.normalized) > 0.3f)
                        prio += 15;

                    string lbl = isTableClass ? "Стол (ARPlane)" : (isElevated ? "Возвышенная поверхность" : "Горизонтальная плоскость");
                    Vector2 clampedSize = new Vector2(Mathf.Min(plane.size.x, 1.8f), Mathf.Min(plane.size.y, 1.2f));

                    candidates.Add(new ScannedSurfaceCandidate
                    {
                        id = "plane_" + plane.trackableId,
                        label = lbl,
                        zone = new TableZone(center, plane.transform.rotation, clampedSize),
                        bounds = new Bounds(center, new Vector3(clampedSize.x, 0.08f, clampedSize.y)),
                        priority = prio,
                        distanceToPlayer = dist
                    });
                }
            }

            // 3. Editor fallback: detect EditorOnlyTable so the full flow works in Unity Editor too!
            if (!XRSettings.isDeviceActive && candidates.Count == 0)
            {
                var editorTable = FindAnyObjectByType<EditorOnlyTable>();
                if (editorTable != null && editorTable.gameObject.activeInHierarchy)
                {
                    var col = editorTable.GetComponent<Collider>();
                    if (col != null)
                    {
                        var b = col.bounds;
                        Vector3 topCenter = new Vector3(b.center.x, b.max.y, b.center.z);
                        candidates.Add(new ScannedSurfaceCandidate
                        {
                            id = "editor_table",
                            label = "Тестовый стол (Editor)",
                            zone = new TableZone(topCenter, editorTable.transform.rotation, new Vector2(b.size.x, b.size.z)),
                            bounds = new Bounds(topCenter, new Vector3(b.size.x, 0.08f, b.size.z)),
                            priority = 100,
                            distanceToPlayer = Vector3.Distance(playerPos, topCenter)
                        });
                    }
                }
            }

            // Sort best tabletop candidates first (highest priority, then nearest to player)
            candidates.Sort((a, b) =>
            {
                int p = b.priority.CompareTo(a.priority);
                return p != 0 ? p : a.distanceToPlayer.CompareTo(b.distanceToPlayer);
            });

            // Preserve user's previously chosen surface if still present
            selectedIndex = 0;
            if (!string.IsNullOrEmpty(prevId))
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i].id == prevId)
                    {
                        selectedIndex = i;
                        break;
                    }
                }
            }

            RebuildHighlights();
            UpdateUIState();
        }

        void RebuildHighlights()
        {
            ClearHighlights();
            if (!isActive || IsManualMode || candidates.Count == 0) return;

            for (int i = 0; i < candidates.Count; i++)
            {
                bool isSelected = i == selectedIndex;
                var c = candidates[i];
                var go = new GameObject($"ScannedSurfaceHighlight_{i}");
                go.transform.position = c.zone.center + Vector3.up * 0.012f;
                go.transform.rotation = c.zone.rotation;

                // Semi-transparent holographic fill quad
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.transform.SetParent(go.transform, false);
                quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                quad.transform.localScale = new Vector3(c.zone.size.x, c.zone.size.y, 1f);
                Destroy(quad.GetComponent<Collider>());
                var qr = quad.GetComponent<Renderer>();
                if (qr != null) qr.sharedMaterial = isSelected ? matSuggestedFill : matOtherFill;

                // Glowing rectangular border
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 4;
                lr.loop = true;
                lr.useWorldSpace = true;
                lr.startWidth = isSelected ? 0.012f : 0.005f;
                lr.endWidth = isSelected ? 0.012f : 0.005f;
                lr.sharedMaterial = isSelected ? matSuggestedLine : matOtherLine;
                Vector3[] corners = c.zone.GetCorners(0.015f);
                for (int k = 0; k < 4; k++)
                    lr.SetPosition(k, corners[k]);

                // Floating beacon pin on the suggested table center
                if (isSelected)
                {
                    var pin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pin.name = "SuggestedBeacon";
                    pin.transform.SetParent(go.transform, false);
                    pin.transform.localPosition = new Vector3(0f, 0.09f, 0f);
                    pin.transform.localScale = new Vector3(0.025f, 0.09f, 0.025f);
                    Destroy(pin.GetComponent<Collider>());
                    var pr = pin.GetComponent<Renderer>();
                    if (pr != null) pr.sharedMaterial = matSuggestedLine;
                }

                highlightObjects.Add(go);
            }
        }

        void AnimateSuggestedHighlight()
        {
            if (selectedIndex < 0 || selectedIndex >= highlightObjects.Count) return;
            var go = highlightObjects[selectedIndex];
            if (go == null) return;
            var pin = go.transform.Find("SuggestedBeacon");
            if (pin != null)
            {
                var lp = pin.localPosition;
                lp.y = 0.09f + Mathf.Sin(Time.time * 4.5f) * 0.018f;
                pin.localPosition = lp;
            }
        }

        void ClearHighlights()
        {
            foreach (var h in highlightObjects)
            {
                if (h != null) Destroy(h);
            }
            highlightObjects.Clear();
        }

        void UpdateUIState()
        {
            bool hasCandidates = candidates.Count > 0;

            if (confirmSurfaceButton != null)
            {
                confirmSurfaceButton.gameObject.SetActive(!IsManualMode);
                confirmSurfaceButton.interactable = hasCandidates;
            }

            if (nextSurfaceButton != null)
            {
                nextSurfaceButton.gameObject.SetActive(!IsManualMode && candidates.Count > 1);
            }

            if (manualModeButton != null)
                manualModeButton.gameObject.SetActive(!IsManualMode);

            if (backToScanButton != null)
                backToScanButton.gameObject.SetActive(IsManualMode);

            if (scanStatusText != null)
            {
                if (IsManualMode)
                {
                    scanStatusText.text =
                        "РУЧНОЕ РАЗМЕЩЕНИЕ СТОЛА\n" +
                        "Коснись стола правым контроллером + Левый Триггер (высота)\n" +
                        "Стики — высота/размер | Правый Триггер — поставить!";
                }
                else if (hasCandidates)
                {
                    var cur = candidates[selectedIndex];
                    scanStatusText.text =
                        $"Найдено поверхностей: {candidates.Count}\n" +
                        $"Предложенный стол ({selectedIndex + 1}/{candidates.Count}): {cur.label}\n" +
                        $"Размер: {cur.zone.size.x:F2} × {cur.zone.size.y:F2} м";
                }
                else
                {
                    scanStatusText.text =
                        "Сканирование поверхностей комнаты...\n" +
                        "Оглядитесь вокруг или нажмите «РАЗМЕСТИТЬ ВРУЧНУЮ».";
                }
            }
        }

        void UpdatePanelPosition()
        {
            var cam = Camera.main;
            if (cam == null) return;

            float dist = Vector3.Distance(transform.position, cam.transform.position);
            Vector3 toPanel = (transform.position - cam.transform.position).normalized;
            float angle = Vector3.Angle(cam.transform.forward, toPanel);

            if (dist > 1.45f || dist < 0.45f || angle > 48f)
            {
                PositionPanelInFront(snap: false);
            }
        }

        void PositionPanelInFront(bool snap)
        {
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            // Place slightly higher in Manual Mode so it never blocks aiming at the tabletop below!
            float yOffset = IsManualMode ? 0.14f : -0.02f;
            Vector3 targetPos = cam.transform.position + fwd * panelDistance + Vector3.up * yOffset;
            Quaternion targetRot = Quaternion.LookRotation(fwd, Vector3.up);

            if (snap)
            {
                transform.position = targetPos;
                transform.rotation = targetRot;
            }
            else
            {
                float t = Mathf.Clamp01(followSmooth * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, targetPos, t);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t);
            }
        }

        void CreateHighlightMaterials()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (unlit == null) return;

            matSuggestedFill = MakeTransparentMat(unlit, new Color(0.12f, 0.95f, 0.58f, 0.24f));
            matOtherFill = MakeTransparentMat(unlit, new Color(0.18f, 0.65f, 1.0f, 0.14f));
            matSuggestedLine = MakeOpaqueMat(unlit, new Color(0.20f, 1.0f, 0.65f, 1f));
            matOtherLine = MakeOpaqueMat(unlit, new Color(0.25f, 0.78f, 1.0f, 0.85f));
        }

        static Material MakeTransparentMat(Shader shader, Color col)
        {
            var m = new Material(shader);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else m.color = col;
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000;
            return m;
        }

        static Material MakeOpaqueMat(Shader shader, Color col)
        {
            var m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else m.color = col;
            return m;
        }
    }
}
