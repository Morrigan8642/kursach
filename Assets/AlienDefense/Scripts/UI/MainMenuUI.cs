using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefenseMR
{
    /// <summary>
    /// Clean floating Main Menu right in front of the player's face with «ИГРАТЬ» and «ВЫХОД».
    /// Waits for Quest 3 head tracking to initialize and gently stays in front of the player
    /// so it NEVER spawns 5 meters away or behind your back!
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] GameObject mainPanel;

        [Header("Buttons")]
        [SerializeField] Button playButton;
        [SerializeField] Button quitButton;

        [Header("Positioning")]
        [SerializeField] float distanceFromFace = 0.85f;
        [SerializeField] float followSmooth = 5f;

        bool isVisible;

        void Start()
        {
            if (playButton != null)
                playButton.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null)
                        GameManager.Instance.StartNewGame();
                });

            if (quitButton != null)
                quitButton.onClick.AddListener(() =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                });

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPhaseChanged += HandlePhaseChanged;
                HandlePhaseChanged(GameManager.Instance.CurrentPhase);
            }

            StartCoroutine(SnapAfterTrackingInit());
        }

        IEnumerator SnapAfterTrackingInit()
        {
            // Wait for OpenXR head pose to settle on Quest 3 startup
            yield return new WaitForSeconds(0.25f);
            if (isVisible) PositionInFrontOfPlayer(snap: true);
            yield return new WaitForSeconds(0.6f);
            if (isVisible) PositionInFrontOfPlayer(snap: true);
        }

        void Update()
        {
            if (!isVisible) return;

            var cam = Camera.main;
            if (cam == null) return;

            // Keep menu comfortably in front of player if head tracking shifts or player turns/walks
            float dist = Vector3.Distance(transform.position, cam.transform.position);
            Vector3 toMenu = (transform.position - cam.transform.position).normalized;
            float angle = Vector3.Angle(cam.transform.forward, toMenu);

            if (dist > 1.35f || dist < 0.45f || angle > 42f)
            {
                PositionInFrontOfPlayer(snap: false);
            }
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        }

        void HandlePhaseChanged(GamePhase phase)
        {
            isVisible = phase == GamePhase.MainMenu;
            if (mainPanel != null) mainPanel.SetActive(isVisible);

            if (isVisible) PositionInFrontOfPlayer(snap: true);
        }

        void PositionInFrontOfPlayer(bool snap)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 targetPos = cam.transform.position + fwd * distanceFromFace + Vector3.up * -0.02f;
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
    }
}
