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
    /// World-space MR Defense / Build Menu toggled on a button press
    /// (Controller Menu/X/B button, Left-hand pinch gesture, or M/Tab key in Editor).
    /// </summary>
    public class DefenseMenuUI : MonoBehaviour
    {
        [Header("Menu Root & Positioning")]
        [SerializeField] GameObject menuPanelRoot;
        [SerializeField] float spawnDistanceFromHead = 0.72f;
        [SerializeField] float verticalOffset = -0.06f;

        [Header("Status Texts")]
        [SerializeField] TMP_Text statusText;
        [SerializeField] TMP_Text statsText;

        [Header("Selection Buttons")]
        [SerializeField] Button coreFlagButton;
        [SerializeField] Button wallButton;
        [SerializeField] Button cannonButton;
        [SerializeField] Button laserButton;
        [SerializeField] Button cryoButton;
        [SerializeField] Button rocketButton;
        [SerializeField] Button marineButton;
        [SerializeField] Button combatModeButton;

        [Header("Action Buttons")]
        [SerializeField] Button startWaveButton;
        [SerializeField] Button restartButton;

        [Header("References")]
        [SerializeField] SurfacePlacementController placementController;

        bool isOpen;
        bool prevMenuButtonDown;
        bool prevHandGestureDown;
        float statsRefreshTimer;
        XRHandSubsystem handSubsystem;

        void Start()
        {
            if (placementController == null)
                placementController = FindAnyObjectByType<SurfacePlacementController>();

            BindButtons();
            SubscribeGameEvents();
            TryGetHandSubsystem();

            HandlePhaseChanged(GameManager.Instance != null ? GameManager.Instance.CurrentPhase : GamePhase.MainMenu);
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
                if (p == GamePhase.MainMenu || p == GamePhase.Victory || p == GamePhase.GameOver)
                    return;
            }

            if (handSubsystem == null || !handSubsystem.running)
                TryGetHandSubsystem();

            if (WasMenuTogglePressedThisFrame())
            {
                SetMenuOpen(!isOpen, reposition: true);
            }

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

        public void SetMenuOpen(bool open, bool reposition)
        {
            isOpen = open;
            if (menuPanelRoot != null)
                menuPanelRoot.SetActive(isOpen);

            if (isOpen && reposition)
                PositionInFrontOfPlayer();
        }

        public void PositionInFrontOfPlayer()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();

            transform.position = cam.transform.position + forward * spawnDistanceFromHead + Vector3.up * verticalOffset;
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        void BindButtons()
        {
            if (coreFlagButton != null)
                coreFlagButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.CoreFlag, "Выбрано: Ядро (Флаг)"));

            if (wallButton != null)
                wallButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.DefenseWall, "Выбрано: Стена (20 ресурсов)"));

            if (cannonButton != null)
                cannonButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.CannonTurret, "Выбрано: Пушка (50 ресурсов)"));

            if (laserButton != null)
                laserButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.LaserTower, "Выбрано: Лазер (80 ресурсов)"));

            if (cryoButton != null)
                cryoButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.CryoTower, "Выбрано: Крио-башня (65 ресурсов)"));

            if (rocketButton != null)
                rocketButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.RocketLauncher, "Выбрано: Ракетница (95 ресурсов)"));

            if (marineButton != null)
                marineButton.onClick.AddListener(() => SelectPlacement(PlacementItemType.SpaceMarine, "Выбрано: Солдат-защитник (40 ресурсов)"));

            if (combatModeButton != null)
                combatModeButton.onClick.AddListener(() =>
                {
                    if (placementController != null) placementController.SelectItem(PlacementItemType.None);
                    HandleStatusMessage("Режим боя: бейте врагов и тарелки руками!");
                    SetMenuOpen(false, false);
                });

            if (startWaveButton != null)
                startWaveButton.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null)
                        GameManager.Instance.StartNextWave();
                });

            if (restartButton != null)
                restartButton.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null)
                        GameManager.Instance.StartNewGame();
                });
        }

        void SelectPlacement(PlacementItemType type, string message)
        {
            if (placementController != null)
                placementController.SelectItem(type);
            HandleStatusMessage(message);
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
            if (phase == GamePhase.MainMenu || phase == GamePhase.Victory || phase == GamePhase.GameOver)
            {
                SetMenuOpen(false, false);
            }
            else if (phase == GamePhase.PlaceCore || phase == GamePhase.Preparation)
            {
                SetMenuOpen(true, reposition: true);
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
            string extra = gm.CurrentPhase == GamePhase.Preparation
                ? $"Таймер: {Mathf.CeilToInt(gm.BuildTimerRemaining)}с"
                : $"Врагов: {gm.RemainingEnemies}";

            statsText.text = $"Волна: {gm.CurrentWave}/{gm.TotalWaves} | Ресурсы: {gm.Energy} | Ядро: {coreHp} | {extra}";

            if (startWaveButton != null)
            {
                startWaveButton.interactable = gm.ActiveCore != null && gm.CurrentPhase == GamePhase.Preparation;
            }
        }

        bool WasMenuTogglePressedThisFrame()
        {
            if (Keyboard.current != null &&
                (Keyboard.current.mKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame))
            {
                return true;
            }

            bool pressedNow = false;
            XRInputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (left.isValid)
            {
                if (left.TryGetFeatureValue(XRCommonUsages.menuButton, out bool menuBtn) && menuBtn) pressedNow = true;
                if (left.TryGetFeatureValue(XRCommonUsages.primaryButton, out bool xBtn) && xBtn) pressedNow = true;
            }

            XRInputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (right.isValid)
            {
                if (right.TryGetFeatureValue(XRCommonUsages.secondaryButton, out bool bBtn) && bBtn) pressedNow = true;
            }

            bool controllerJustPressed = pressedNow && !prevMenuButtonDown;
            prevMenuButtonDown = pressedNow;
            if (controllerJustPressed) return true;

            if (handSubsystem != null && handSubsystem.running && handSubsystem.leftHand.isTracked)
            {
                var thumb = handSubsystem.leftHand.GetJoint(XRHandJointID.ThumbTip);
                var middle = handSubsystem.leftHand.GetJoint(XRHandJointID.MiddleTip);
                if (thumb.TryGetPose(out Pose tPose) && middle.TryGetPose(out Pose mPose))
                {
                    bool gestureNow = Vector3.Distance(tPose.position, mPose.position) < 0.025f;
                    bool gestureJustPressed = gestureNow && !prevHandGestureDown;
                    prevHandGestureDown = gestureNow;
                    if (gestureJustPressed) return true;
                }
            }

            return false;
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
