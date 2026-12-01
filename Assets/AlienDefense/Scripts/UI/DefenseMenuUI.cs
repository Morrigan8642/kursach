using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

namespace AlienDefenseMR
{
    /// <summary>
    /// Holographic Building Menu projected above the player's Left Hand / Controller!
    /// - Hidden right after pressing «ИГРАТЬ» so the room is completely clean.
    /// - Toggles on Controller button (X / Y / Menu on left, or B on right), Left pinch, or M/Tab in Editor.
    /// - Smoothly hovers above the left hand/controller facing the player's eyes.
    /// - Pressing «ГОТОВО» closes the hologram and launches the wave!
    /// </summary>
    public class DefenseMenuUI : MonoBehaviour
    {
        [Header("Menu Root & Hologram Positioning")]
        [SerializeField] GameObject menuPanelRoot;
        [SerializeField] GameObject wristToggleRoot;
        [SerializeField] Button wristToggleButton;
        [SerializeField] Vector3 handHoverOffset = new Vector3(0.06f, 0.21f, 0.10f);
        [SerializeField] float hologramScaleXR = 0.00052f;
        [SerializeField] float hologramScaleDesktop = 0.00095f;
        [SerializeField] float desktopDistance = 0.72f;
        [SerializeField] float followSmoothSpeed = 12f;

        [Header("Status Texts")]
        [SerializeField] TMP_Text statusText;
        [SerializeField] TMP_Text statsText;

        [Header("Building Picture Buttons")]
        [SerializeField] Button coreFlagButton;
        [SerializeField] Button wallButton;
        [SerializeField] Button cannonButton;
        [SerializeField] Button laserButton;
        [SerializeField] Button cryoButton;
        [SerializeField] Button rocketButton;
        [SerializeField] Button marineButton;
        [SerializeField] Button engineerButton;
        [SerializeField] Button sniperButton;
        [SerializeField] Button combatModeButton;

        [Header("Action Buttons")]
        [SerializeField] Button startWaveButton;
        [SerializeField] Button sellModeButton;
        [SerializeField] Button restartButton;

        [Header("References")]
        [SerializeField] SurfacePlacementController placementController;
        [SerializeField] Transform leftHandTransform;
        [SerializeField] Transform xrOriginTransform;

        public static bool IsAnyMenuOpen { get; private set; }

        bool isOpen;
        bool prevMenuButtonDown;
        bool prevHandGestureDown;
        float nextToggleAllowedTime;
        float ignoreMenuClicksUntil;
        float statsRefreshTimer;
        XRHandSubsystem handSubsystem;
        InputAction toggleMenuAction;

        void OnEnable()
        {
            toggleMenuAction = new InputAction("XRToggleHoloMenu", InputActionType.Button);
            toggleMenuAction.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
            toggleMenuAction.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
            toggleMenuAction.AddBinding("<XRController>{LeftHand}/{Menu}");
            toggleMenuAction.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            toggleMenuAction.AddBinding("<OculusTouchController>{LeftHand}/primaryButton");
            toggleMenuAction.AddBinding("<OculusTouchController>{LeftHand}/secondaryButton");
            toggleMenuAction.AddBinding("<OculusTouchController>{RightHand}/secondaryButton");
            toggleMenuAction.Enable();
        }

        void OnDisable()
        {
            toggleMenuAction?.Disable();
            toggleMenuAction?.Dispose();
        }

        void Start()
        {
            if (placementController == null)
                placementController = FindAnyObjectByType<SurfacePlacementController>();

            if (xrOriginTransform == null)
            {
                var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
                if (origin != null) xrOriginTransform = origin.transform;
            }

            BindButtons();
            SubscribeGameEvents();
            TryGetHandSubsystem();
            AutoFindLeftHandTransform();

            // Always start hidden when game launches or Play is pressed!
            SetMenuOpen(false, snapPosition: false);
            RefreshStats();
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
                GameManager.Instance.OnEnergyChanged -= HandleEnergyChanged;
                GameManager.Instance.OnScoreChanged -= HandleScoreChanged;
                GameManager.Instance.OnStatusMessage -= HandleStatusMessage;
            }
        }

        void Update()
        {
            if (GameManager.Instance != null)
            {
                var p = GameManager.Instance.CurrentPhase;
                if (p == GamePhase.MainMenu || p == GamePhase.PlaceCore || p == GamePhase.Victory || p == GamePhase.GameOver)
                    return;
            }

            if (handSubsystem == null || !handSubsystem.running)
                TryGetHandSubsystem();

            if (WasMenuTogglePressedThisFrame())
            {
                nextToggleAllowedTime = Time.time + 0.28f;
                SetMenuOpen(!isOpen, snapPosition: true);
            }

            // Always smoothly follow left hand/controller whether showing full hologram or compact wrist toggle pill
            UpdateHologramTransform(snap: false);

            if (isOpen)
            {
                statsRefreshTimer -= Time.deltaTime;
                if (statsRefreshTimer <= 0f)
                {
                    statsRefreshTimer = 0.25f;
                    RefreshStats();
                }
            }
        }

        public void SetMenuOpen(bool open, bool snapPosition)
        {
            isOpen = open;
            bool inGameplay = GameManager.Instance != null &&
                              GameManager.Instance.CurrentPhase != GamePhase.MainMenu &&
                              GameManager.Instance.CurrentPhase != GamePhase.PlaceCore &&
                              GameManager.Instance.CurrentPhase != GamePhase.Victory &&
                              GameManager.Instance.CurrentPhase != GamePhase.GameOver;

            IsAnyMenuOpen = isOpen && inGameplay;

            if (menuPanelRoot != null)
                menuPanelRoot.SetActive(isOpen && inGameplay);

            if (wristToggleRoot != null)
                wristToggleRoot.SetActive(!isOpen && inGameplay);

            float targetScale = XRSettings.isDeviceActive ? hologramScaleXR : hologramScaleDesktop;
            transform.localScale = Vector3.one * targetScale;

            if (snapPosition)
                UpdateHologramTransform(snap: true);

            if (isOpen)
            {
                ignoreMenuClicksUntil = Time.time + 0.42f;
                RefreshStats();
            }
        }

        void UpdateHologramTransform(bool snap)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 targetPos;
            Quaternion targetRot;

            if (XRSettings.isDeviceActive && TryGetLeftHandWorldPosition(out Vector3 handPos))
            {
                // Hover above & slightly inward from the left hand so the left-hand ray passes below the panel (prevents self-clicks!)
                targetPos = handPos
                    + Vector3.up * handHoverOffset.y
                    + cam.transform.forward * handHoverOffset.z
                    + cam.transform.right * handHoverOffset.x;
                Vector3 toFace = targetPos - cam.transform.position;
                targetRot = toFace.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(toFace.normalized, Vector3.up)
                    : cam.transform.rotation;
            }
            else
            {
                // Editor / fallback: hover comfortably in front of camera
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();
                targetPos = cam.transform.position + fwd * desktopDistance + Vector3.up * -0.05f;
                targetRot = Quaternion.LookRotation(fwd, Vector3.up);
            }

            if (snap)
            {
                transform.position = targetPos;
                transform.rotation = targetRot;
            }
            else
            {
                float t = Mathf.Clamp01(followSmoothSpeed * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, targetPos, t);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t);
            }
        }

        bool TryGetLeftHandWorldPosition(out Vector3 worldPos)
        {
            if (handSubsystem != null && handSubsystem.running && handSubsystem.leftHand.isTracked)
            {
                var palm = handSubsystem.leftHand.GetJoint(XRHandJointID.Palm);
                if (palm.TryGetPose(out Pose palmPose))
                {
                    worldPos = xrOriginTransform != null
                        ? xrOriginTransform.TransformPoint(palmPose.position)
                        : palmPose.position;
                    return true;
                }
            }

            if (leftHandTransform == null || !leftHandTransform.gameObject.activeInHierarchy)
                AutoFindLeftHandTransform();

            if (leftHandTransform != null && leftHandTransform.gameObject.activeInHierarchy)
            {
                worldPos = leftHandTransform.position;
                return true;
            }

            worldPos = Vector3.zero;
            return false;
        }

        void BindButtons()
        {
            if (wristToggleButton != null)
                wristToggleButton.onClick.AddListener(() =>
                {
                    if (Time.time < nextToggleAllowedTime) return;
                    nextToggleAllowedTime = Time.time + 0.35f;
                    SfxManager.PlayUiClick();
                    if (placementController != null)
                        placementController.SuppressPlacementBriefly(0.45f);
                    SetMenuOpen(true, snapPosition: true);
                });

            if (coreFlagButton != null)
                coreFlagButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.CoreFlag, "Выбрано: Ядро (Флаг)"));

            if (wallButton != null)
                wallButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.DefenseWall, "Выбрано: Стена (25)"));

            if (cannonButton != null)
                cannonButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.CannonTurret, "Выбрано: Пушка (65)"));

            if (laserButton != null)
                laserButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.LaserTower, "Выбрано: Лазер (165)"));

            if (cryoButton != null)
                cryoButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.CryoTower, "Выбрано: Крио (105)"));

            if (rocketButton != null)
                rocketButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.RocketLauncher, "Выбрано: Ракетница (220)"));

            if (marineButton != null)
                marineButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.SpaceMarine, "Выбрано: Солдат (45)"));

            if (engineerButton != null)
                engineerButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.SpaceEngineer, "Выбрано: Инженер (85)"));

            if (sniperButton != null)
                sniperButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.SniperTrooper, "Выбрано: Снайпер (145)"));

            if (combatModeButton != null)
                combatModeButton.onClick.AddListener(() =>
                {
                    if (Time.time < ignoreMenuClicksUntil) return;
                    SfxManager.PlayUiClick();
                    if (placementController != null) placementController.SelectItem(PlacementItemType.None);
                    SetMenuOpen(false, false);
                });

            if (startWaveButton != null)
                startWaveButton.onClick.AddListener(() =>
                {
                    if (Time.time < ignoreMenuClicksUntil) return;
                    SfxManager.PlayUiClick();
                    if (GameManager.Instance == null) return;
                    if (GameManager.Instance.ActiveCore == null)
                    {
                        HandleStatusMessage("Сначала поставьте Ядро (Флаг) на стол!");
                        return;
                    }

                    if (placementController != null)
                        placementController.SelectItem(PlacementItemType.None);

                    SetMenuOpen(false, false);
                    GameManager.Instance.StartNextWave();
                });

            if (sellModeButton != null)
                sellModeButton.onClick.AddListener(() =>
                {
                    if (Time.time < ignoreMenuClicksUntil) return;
                    SelectPlacement(PlacementItemType.DeleteMode, "Наведите на постройку и нажмите Триггер, чтобы удалить (+возврат)");
                });

            if (restartButton != null)
                restartButton.onClick.AddListener(() =>
                {
                    if (Time.time < ignoreMenuClicksUntil) return;
                    SfxManager.PlayUiClick();
                    if (GameManager.Instance != null)
                        GameManager.Instance.StartNewGame();
                });
        }

        void SelectPlacement(PlacementItemType type, string message)
        {
            if (Time.time < ignoreMenuClicksUntil) return;
            SfxManager.PlayUiClick();
            if (placementController != null)
                placementController.SelectItem(type);
            HandleStatusMessage(message);
            // Auto-hide hologram so the right ray is 100% unobstructed when placing on the table!
            SetMenuOpen(false, false);
        }

        void SubscribeGameEvents()
        {
            if (GameManager.Instance == null) return;
            GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
            GameManager.Instance.OnEnergyChanged += HandleEnergyChanged;
            GameManager.Instance.OnScoreChanged += HandleScoreChanged;
            GameManager.Instance.OnStatusMessage += HandleStatusMessage;
        }

        void HandlePhaseChanged(GamePhase phase)
        {
            // Keep hologram hidden on MainMenu, right after Play (PlaceCore), and on EndGame!
            if (phase == GamePhase.MainMenu || phase == GamePhase.PlaceCore ||
                phase == GamePhase.Victory || phase == GamePhase.GameOver)
            {
                SetMenuOpen(false, false);
            }

            RefreshStats();
        }

        void HandleEnergyChanged(int energy) => RefreshStats();
        void HandleScoreChanged(int score) => RefreshStats();

        void HandleStatusMessage(string msg)
        {
            if (statusText != null)
                statusText.text = msg;
        }

        void RefreshStats()
        {
            if (statsText == null || GameManager.Instance == null) return;

            var gm = GameManager.Instance;
            int coreHp = gm.ActiveCore != null ? Mathf.CeilToInt(gm.ActiveCore.CurrentHealth) : 0;
            statsText.text = $"Волна: {gm.CurrentWave}/{gm.TotalWaves}  |  Ресурсы: {gm.Energy}  |  Ядро: {coreHp}";

            if (startWaveButton != null)
            {
                startWaveButton.interactable = gm.ActiveCore != null && gm.CurrentPhase != GamePhase.WaveInProgress;
            }
        }

        bool WasMenuTogglePressedThisFrame()
        {
            bool actionTriggered = toggleMenuAction != null && toggleMenuAction.WasPressedThisFrame();

            if (Keyboard.current != null &&
                (Keyboard.current.mKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame))
            {
                actionTriggered = true;
            }

            // Always update legacy button state every frame so it never double-fires on the next frame!
            bool pressedNow = false;
            XRInputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (left.isValid)
            {
                if (left.TryGetFeatureValue(XRCommonUsages.menuButton, out bool menuBtn) && menuBtn) pressedNow = true;
                if (left.TryGetFeatureValue(XRCommonUsages.primaryButton, out bool xBtn) && xBtn) pressedNow = true;
                if (left.TryGetFeatureValue(XRCommonUsages.secondaryButton, out bool yBtn) && yBtn) pressedNow = true;
            }

            XRInputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (right.isValid)
            {
                if (right.TryGetFeatureValue(XRCommonUsages.secondaryButton, out bool bBtn) && bBtn) pressedNow = true;
            }

            bool controllerJustPressed = pressedNow && !prevMenuButtonDown;
            prevMenuButtonDown = pressedNow;

            bool gestureJustPressed = false;
            if (handSubsystem != null && handSubsystem.running && handSubsystem.leftHand.isTracked)
            {
                var thumb = handSubsystem.leftHand.GetJoint(XRHandJointID.ThumbTip);
                var middle = handSubsystem.leftHand.GetJoint(XRHandJointID.MiddleTip);
                if (thumb.TryGetPose(out Pose tPose) && middle.TryGetPose(out Pose mPose))
                {
                    bool gestureNow = Vector3.Distance(tPose.position, mPose.position) < 0.025f;
                    gestureJustPressed = gestureNow && !prevHandGestureDown;
                    prevHandGestureDown = gestureNow;
                }
            }

            if (Time.time < nextToggleAllowedTime)
                return false;

            return actionTriggered || controllerJustPressed || gestureJustPressed;
        }

        void TryGetHandSubsystem()
        {
            var subsystems = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            if (subsystems.Count > 0)
                handSubsystem = subsystems[0];
        }

        void AutoFindLeftHandTransform()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.gameObject.activeInHierarchy) continue;
                string n = t.name.ToLowerInvariant();
                if (n.Contains("left controller") || n == "leftcontroller" || n.Contains("left hand"))
                {
                    leftHandTransform = t;
                    return;
                }
            }
        }
    }
}
