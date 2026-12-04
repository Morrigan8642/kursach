using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

namespace AlienDefenseMR
{
    /// <summary>
    /// Controller Pause System for Command Desk MR:
    /// Toggles Pause on Left Controller Menu button (≡), Left Thumbstick Click (L3), or Esc / P in Editor.
    /// Freezes gameplay via Time.timeScale = 0 and displays a floating Pause menu in front of the player.
    /// </summary>
    public class PauseManager : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] GameObject pausePanelRoot;
        [SerializeField] Button resumeButton;
        [SerializeField] Button restartButton;
        [SerializeField] Button mainMenuButton;

        [Header("Positioning")]
        [SerializeField] float distanceFromFace = 0.85f;

        public static bool IsPaused { get; private set; }

        InputAction pauseInputAction;
        bool prevLegacyPressed;
        float nextToggleAllowedTime;

        void OnEnable()
        {
            pauseInputAction = new InputAction("XRPauseToggle", InputActionType.Button);
            pauseInputAction.AddBinding("<XRController>{LeftHand}/{Menu}");
            pauseInputAction.AddBinding("<XRController>{LeftHand}/menuButton");
            pauseInputAction.AddBinding("<OculusTouchController>{LeftHand}/menu");
            pauseInputAction.AddBinding("<XRController>{LeftHand}/{Primary2DAxisClick}");
            pauseInputAction.AddBinding("<OculusTouchController>{LeftHand}/thumbstickClicked");
            pauseInputAction.Enable();
        }

        void OnDisable()
        {
            pauseInputAction?.Disable();
            pauseInputAction?.Dispose();
        }

        void Start()
        {
            if (resumeButton != null)
                resumeButton.onClick.AddListener(() => SetPaused(false));

            if (restartButton != null)
                restartButton.onClick.AddListener(() =>
                {
                    SetPaused(false);
                    if (GameManager.Instance != null)
                        GameManager.Instance.StartNewGame();
                });

            if (mainMenuButton != null)
                mainMenuButton.onClick.AddListener(() =>
                {
                    SetPaused(false);
                    if (GameManager.Instance != null)
                        GameManager.Instance.GoToMainMenu();
                });

            if (GameManager.Instance != null)
                GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;

            SetPaused(false, silent: true);
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            if (GameManager.Instance != null)
                GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        }

        void HandlePhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.MainMenu || phase == GamePhase.Victory || phase == GamePhase.GameOver)
            {
                if (IsPaused) SetPaused(false, silent: true);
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

            if (WasPausePressedThisFrame())
            {
                nextToggleAllowedTime = Time.unscaledTime + 0.30f;
                SetPaused(!IsPaused);
            }
        }

        public void SetPaused(bool paused, bool silent = false)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;

            if (!silent)
                SfxManager.PlayUiClick();

            if (pausePanelRoot != null)
                pausePanelRoot.SetActive(paused);

            if (paused)
            {
                PositionInFrontOfPlayer();
            }
        }

        void PositionInFrontOfPlayer()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            transform.position = cam.transform.position + fwd * distanceFromFace + Vector3.up * -0.02f;
            transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }

        bool WasPausePressedThisFrame()
        {
            bool triggered = pauseInputAction != null && pauseInputAction.WasPressedThisFrame();

            if (Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame))
            {
                triggered = true;
            }

            bool pressedNow = false;
            XRInputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (left.isValid)
            {
                if (left.TryGetFeatureValue(XRCommonUsages.menuButton, out bool menuBtn) && menuBtn) pressedNow = true;
                if (left.TryGetFeatureValue(XRCommonUsages.primary2DAxisClick, out bool l3Btn) && l3Btn) pressedNow = true;
            }

            bool legacyJustPressed = pressedNow && !prevLegacyPressed;
            prevLegacyPressed = pressedNow;

            if (Time.unscaledTime < nextToggleAllowedTime)
                return false;

            return triggered || legacyJustPressed;
        }
    }
}
