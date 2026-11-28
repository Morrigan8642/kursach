using UnityEngine;
using UnityEngine.UI;

namespace AlienDefenseMR
{
    /// <summary>
    /// Module 1 (Command Desk 2.3.1): Floating Main Menu with «ИГРАТЬ», «ПРАВИЛА» (+ «НАЗАД»), and «ВЫХОД».
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] GameObject mainPanel;
        [SerializeField] GameObject rulesPanel;

        [Header("Buttons")]
        [SerializeField] Button playButton;
        [SerializeField] Button rulesButton;
        [SerializeField] Button quitButton;
        [SerializeField] Button backFromRulesButton;

        void Start()
        {
            if (playButton != null)
                playButton.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null)
                        GameManager.Instance.StartNewGame();
                });

            if (rulesButton != null)
                rulesButton.onClick.AddListener(() => ShowRules(true));

            if (backFromRulesButton != null)
                backFromRulesButton.onClick.AddListener(() => ShowRules(false));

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
            if (rulesPanel != null) rulesPanel.SetActive(false);

            if (visible) PositionInFrontOfPlayer();
        }

        void ShowRules(bool show)
        {
            if (mainPanel != null) mainPanel.SetActive(!show);
            if (rulesPanel != null) rulesPanel.SetActive(show);
        }

        void PositionInFrontOfPlayer()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            transform.position = cam.transform.position + fwd * 0.85f + Vector3.up * -0.04f;
            transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }
    }
}
