using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefenseMR
{
    /// <summary>
    /// Module 8 (Command Desk 2.3.8): Holographic Command Desk HUD floating right above the Core.
    /// Displays Core HP bar (turns RED below 30%), Wave number, Resources, and
    /// either the 25s build countdown or remaining enemy count.
    /// </summary>
    public class CommandDeskHUD : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] Image hpBarFill;
        [SerializeField] TMP_Text hpText;
        [SerializeField] TMP_Text waveText;
        [SerializeField] TMP_Text resourcesText;
        [SerializeField] TMP_Text phaseTimerOrEnemiesText;

        [Header("Colors")]
        [SerializeField] Color healthyColor = new Color(0.15f, 0.9f, 0.4f);
        [SerializeField] Color criticalColor = new Color(0.95f, 0.15f, 0.15f);

        Canvas hudCanvas;

        void Awake()
        {
            hudCanvas = GetComponent<Canvas>();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.ActiveCore == null) return;

            bool hideOnEnd = gm.CurrentPhase == GamePhase.GameOver ||
                             gm.CurrentPhase == GamePhase.Victory ||
                             gm.CurrentPhase == GamePhase.MainMenu;
            if (hudCanvas != null && hudCanvas.enabled == hideOnEnd)
                hudCanvas.enabled = !hideOnEnd;
            if (hideOnEnd) return;

            // Gently face the player's camera
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 dir = transform.position - cam.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            float hpRatio = Mathf.Clamp01(gm.ActiveCore.CurrentHealth / Mathf.Max(1f, gm.ActiveCore.MaxHealth));
            if (hpBarFill != null)
            {
                hpBarFill.fillAmount = hpRatio;
                hpBarFill.color = hpRatio < 0.3f ? criticalColor : healthyColor;
            }

            if (hpText != null)
                hpText.text = $"ЯДРО: {Mathf.CeilToInt(gm.ActiveCore.CurrentHealth)}/{Mathf.CeilToInt(gm.ActiveCore.MaxHealth)}";

            if (waveText != null)
                waveText.text = $"ВОЛНА: {gm.CurrentWave}/{gm.TotalWaves}";

            if (resourcesText != null)
                resourcesText.text = $"РЕСУРСЫ: {gm.Energy}";

            if (phaseTimerOrEnemiesText != null)
            {
                if (gm.CurrentPhase == GamePhase.Preparation)
                {
                    phaseTimerOrEnemiesText.text = "ПОДГОТОВКА — НАЖМИТЕ «ГОТОВО»";
                }
                else if (gm.CurrentPhase == GamePhase.WaveInProgress)
                {
                    if (gm.IsWaveTelegraphing)
                    {
                        int sec = Mathf.CeilToInt(gm.InvasionCountdown);
                        phaseTimerOrEnemiesText.text = $"ТРЕВОГА! ВТОРЖЕНИЕ ЧЕРЕЗ {sec} С...";
                        phaseTimerOrEnemiesText.color = Mathf.Sin(Time.time * 10f) > 0f
                            ? new Color(1f, 0.3f, 0.25f)
                            : new Color(1f, 0.85f, 0.2f);
                    }
                    else
                    {
                        bool hasLiveSaucer = FindAnyObjectByType<FlyingSaucer>() != null;
                        if (hasLiveSaucer && gm.CurrentWave <= 2)
                        {
                            phaseTimerOrEnemiesText.text = $"НЛО! СБИВАЙ РУКАМИ / GRIP  ({gm.RemainingEnemies})";
                            phaseTimerOrEnemiesText.color = Mathf.Sin(Time.time * 7f) > 0f
                                ? new Color(1f, 0.85f, 0.2f)
                                : new Color(0.35f, 0.95f, 1f);
                        }
                        else
                        {
                            phaseTimerOrEnemiesText.text = $"ВРАГОВ ОСТАЛОСЬ: {gm.RemainingEnemies}";
                            phaseTimerOrEnemiesText.color = Color.white;
                        }
                    }
                }
                else
                {
                    phaseTimerOrEnemiesText.text = gm.CurrentPhase == GamePhase.Victory ? "ПОБЕДА!" : "БОЙ ОКОНЧЕН";
                    phaseTimerOrEnemiesText.color = Color.white;
                }
            }
        }
    }
}
