using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Cryo / EMP tower that emits periodic pulses slowing and lightly damaging all nearby ground aliens.
    /// </summary>
    public class CryoTower : TurretBase
    {
        [Header("Cryo Stats")]
        [SerializeField] float pulseInterval = 1.4f;
        [SerializeField] float slowFactor = 0.45f;
        [SerializeField] float slowDuration = 2.2f;
        [SerializeField] float pulseDamage = 6f;
        [SerializeField] Transform pulseRingVisual;

        float pulseTimer;
        float ringAnim;

        protected override void Update()
        {
            base.Update();

            pulseTimer -= Time.deltaTime;
            if (pulseTimer <= 0f)
            {
                pulseTimer = pulseInterval;
                EmitPulse();
            }

            if (pulseRingVisual != null)
            {
                if (ringAnim > 0f)
                {
                    ringAnim -= Time.deltaTime * 2.5f;
                    float progress = 1f - Mathf.Clamp01(ringAnim);
                    float diameter = Mathf.Lerp(0.05f, range * 2f, progress);
                    pulseRingVisual.localScale = new Vector3(diameter, 0.004f, diameter);
                    pulseRingVisual.gameObject.SetActive(ringAnim > 0f);
                }
                else
                {
                    pulseRingVisual.gameObject.SetActive(false);
                }
            }
        }

        void EmitPulse()
        {
            EnemyBase[] enemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
            bool hitAny = false;

            foreach (var e in enemies)
            {
                if (e == null || e.IsDead) continue;
                if (targetGroundOnly && !e.IsGroundEnemy) continue;

                if (Vector3.Distance(transform.position, e.transform.position) <= range)
                {
                    e.ApplySlow(slowFactor, slowDuration);
                    e.TakeDamage(pulseDamage);
                    hitAny = true;
                }
            }

            if (hitAny)
            {
                ringAnim = 1f;
            }
        }
    }
}
