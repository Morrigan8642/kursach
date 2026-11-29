using UnityEngine;
using UnityEngine.UI;

namespace AlienDefenseMR
{
    /// <summary>
    /// Clean floating Main Menu right in front of the player's face with «ИГРАТЬ» and «ВЫХОД».
    /// Pressing «ИГРАТЬ» hides everything so the player sees the clean real room until they open the hand hologram.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] GameObject mainPanel;

        [Header("Buttons")]
        [SerializeField] Button playButton;
        [SerializeField] Button quitButton;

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
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
        }

        void HandlePhaseChanged(GamePhase phase)
        {
            bool visible = phase == GamePhase.MainMenu;
            if (mainPanel != null) mainPanel.SetActive(visible);

            if (visible) PositionInFrontOfPlayer();
        }

        void PositionInFrontOfPlayer()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            transform.position = cam.transform.position + fwd * 0.85f + Vector3.up * -0.02f;
            transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }
    }
}
