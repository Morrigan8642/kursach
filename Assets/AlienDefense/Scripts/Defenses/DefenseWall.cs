using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Placeable barricade wall (cost: 20 resources).
    /// Ground enemies stop and attack the wall until it breaks before continuing to the Core.
    /// </summary>
    public class DefenseWall : MonoBehaviour
    {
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

        void Awake()
        {
            CurrentHealth = maxHealth;
            if (wallRenderer != null && wallRenderer.material.HasProperty("_BaseColor"))
                baseColor = wallRenderer.material.GetColor("_BaseColor");
            UpdateBar();
        }

        void Update()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (wallRenderer != null && wallRenderer.material.HasProperty("_BaseColor"))
                    wallRenderer.material.SetColor("_BaseColor", flashTimer > 0f ? Color.red : baseColor);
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
                Destroy(gameObject);
            }
        }

        void UpdateBar()
        {
            if (healthBarFill == null) return;
            float ratio = Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
            var s = healthBarFill.localScale;
            s.x = Mathf.Max(0.001f, ratio);
            healthBarFill.localScale = s;
        }
    }
}
