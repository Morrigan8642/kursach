using System.Collections.Generic;
using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Защитная стена-барьер. Останавливает наземных врагов и меняет цвет по мере разрушения.
    /// </summary>
    public class DefenseWall : MonoBehaviour
    {
        // Статический список активных стен — для быстрого поиска инженером без FindObjectsByType
        public static readonly List<DefenseWall> ActiveWalls = new();
        [SerializeField] float maxHealth = 80f;
        [SerializeField] Renderer wallRenderer;
        [SerializeField] Transform healthBarFill;

        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public bool IsDestroyed => CurrentHealth <= 0f;

        public void Heal(float amount)
        {
            if (IsDestroyed) return;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            UpdateBar();
        }

        Color baseColor = new Color(0.2f, 0.65f, 0.95f);
        float flashTimer;
        float initialBarWidth = 0.09f;

        void OnEnable()
        {
            if (!ActiveWalls.Contains(this))
                ActiveWalls.Add(this);
        }

        void OnDisable()
        {
            ActiveWalls.Remove(this);
        }

        void Awake()
        {
            CurrentHealth = maxHealth;
            if (wallRenderer != null && wallRenderer.material.HasProperty("_BaseColor"))
                baseColor = wallRenderer.material.GetColor("_BaseColor");
            if (healthBarFill != null)
                initialBarWidth = Mathf.Max(0.01f, healthBarFill.localScale.x);
            UpdateBar();
        }

        void Update()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (wallRenderer != null && wallRenderer.material.HasProperty("_BaseColor"))
                    wallRenderer.material.SetColor("_BaseColor", flashTimer > 0f ? Color.red : GetHealthTintColor());
            }
        }

        public void TakeDamage(float amount)
        {
            if (IsDestroyed) return;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            flashTimer = 0.14f;
            UpdateBar();

            if (CurrentHealth <= 0f)
            {
                VfxHelper.SpawnSciFiExplosion(transform.position + Vector3.up * 0.04f, new Color(0.25f, 0.85f, 1f), new Color(1f, 0.45f, 0.15f), 0.75f, 18);
                SfxManager.PlayExplosion(transform.position);
                Destroy(gameObject);
            }
        }

        Color GetHealthTintColor()
        {
            float ratio = Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
            if (ratio > 0.55f) return baseColor;
            if (ratio > 0.28f) return new Color(1f, 0.65f, 0.15f);
            return new Color(1f, 0.22f, 0.2f);
        }

        void UpdateBar()
        {
            if (wallRenderer != null && flashTimer <= 0f && wallRenderer.material.HasProperty("_BaseColor"))
                wallRenderer.material.SetColor("_BaseColor", GetHealthTintColor());

            if (healthBarFill == null) return;
            float ratio = Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
            var s = healthBarFill.localScale;
            s.x = Mathf.Max(0.001f, initialBarWidth * ratio);
            healthBarFill.localScale = s;
        }
    }
}
