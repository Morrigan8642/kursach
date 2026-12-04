using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Крио-башня: периодически испускает импульс, замедляющий всех наземных врагов в радиусе.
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
            var enemies = EnemyBase.ActiveEnemies;
            bool hitAny = false;
            float rangeSqr = range * range;
            Vector3 myPos = transform.position;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                if (targetGroundOnly && !e.IsGroundEnemy) continue;

                if ((e.transform.position - myPos).sqrMagnitude <= rangeSqr)
                {
                    e.ApplySlow(slowFactor, slowDuration);
                    e.TakeDamage(pulseDamage);
                    hitAny = true;
                }
            }

            if (hitAny)
                ringAnim = 1f;
        }
    }
}
