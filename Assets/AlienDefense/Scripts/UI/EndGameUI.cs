using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefenseMR
{
    /// <summary>
    /// Module 9 (Command Desk 2.3.9): End Game summary screen (Victory / Defeat)
    /// showing waves cleared, enemies destroyed, and buttons «ЗАНОВО» and «В МЕНЮ».
    /// </summary>
    public class EndGameUI : MonoBehaviour
    {
        [Header("Root & Texts")]
        [SerializeField] GameObject endPanelRoot;
        [SerializeField] TMP_Text resultTitleText;
        [SerializeField] TMP_Text summaryText;

        [Header("Buttons")]
        [SerializeField] Button replayButton;
        [SerializeField] Button mainMenuButton;

        void Start()
        {
            if (replayButton != null)
                replayButton.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null)
                        GameManager.Instance.StartNewGame();
                });

            if (mainMenuButton != null)
                mainMenuButton.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null)
                        GameManager.Instance.GoToMainMenu();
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
            bool show = phase == GamePhase.Victory || phase == GamePhase.GameOver;
            if (endPanelRoot != null)
                endPanelRoot.SetActive(show);

            if (!show || GameManager.Instance == null) return;

            var gm = GameManager.Instance;
            if (resultTitleText != null)
            {
                resultTitleText.text = phase == GamePhase.Victory ? "ПОБЕДА!" : "ПОРАЖЕНИЕ";
                resultTitleText.color = phase == GamePhase.Victory
                    ? new Color(0.25f, 1f, 0.45f)
                    : new Color(1f, 0.25f, 0.25f);
            }

            if (summaryText != null)
            {
                summaryText.text =
                    $"Пройдено волн: {gm.WavesCleared} / {gm.TotalWaves}\n" +
                    $"Уничтожено противников: {gm.EnemiesKilled}\n" +
                    $"Итоговый счёт: {gm.Score}";
            }

            PositionInFrontOfPlayer();
        }

        void PositionInFrontOfPlayer()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            transform.position = cam.transform.position + fwd * 0.8f;
            transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }
    }
}
