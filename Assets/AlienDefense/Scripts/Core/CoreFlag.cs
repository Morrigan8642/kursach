using System;
using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// The player's Core (Flag / Energy Beacon) placed on the table.
    /// Aliens target this object; when HP reaches 0, the game ends.
    /// </summary>
    public class CoreFlag : MonoBehaviour
    {
        [Header("Health")]
        [SerializeField] float maxHealth = 150f;

        [Header("Visuals")]
        [SerializeField] Transform rotatingCrystal;
        [SerializeField] Transform healthBarFill;
        [SerializeField] Renderer coreRenderer;

        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public bool IsDestroyed => CurrentHealth <= 0f;

        public event Action<float, float> OnHealthChanged;
        public event Action OnCoreDestroyed;

        Color baseColor = new Color(0.15f, 0.85f, 1f);
        float flashTimer;

        void Awake()
        {
            CurrentHealth = maxHealth;
            if (coreRenderer != null && coreRenderer.material.HasProperty("_BaseColor"))
                baseColor = coreRenderer.material.GetColor("_BaseColor");
            UpdateHealthBar();
        }

        void Update()
        {
            if (rotatingCrystal != null)
            {
                rotatingCrystal.Rotate(Vector3.up, 75f * Time.deltaTime, Space.Self);
                var pos = rotatingCrystal.localPosition;
                pos.y = 0.14f + Mathf.Sin(Time.time * 3f) * 0.012f;
                rotatingCrystal.localPosition = pos;
            }

            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (coreRenderer != null && coreRenderer.material.HasProperty("_BaseColor"))
                {
                    coreRenderer.material.SetColor("_BaseColor",
                        flashTimer > 0f ? Color.red : baseColor);
                }
            }
        }

        public void Heal(float amount)
        {
            if (IsDestroyed) return;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            UpdateHealthBar();
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        public void TakeDamage(float amount)
        {
            if (IsDestroyed) return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            flashTimer = 0.18f;
            UpdateHealthBar();
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (CurrentHealth <= 0f)
            {
                OnCoreDestroyed?.Invoke();
            }
        }

        void UpdateHealthBar()
        {
            if (healthBarFill == null) return;
            float ratio = Mathf.Clamp01(CurrentHealth / maxHealth);
            var s = healthBarFill.localScale;
            s.x = Mathf.Max(0.001f, ratio);
            healthBarFill.localScale = s;
        }
    }
}
