using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Human Scout Sniper defender (cost: 75).
    /// Long-range, high-damage precision shots with a crisp cyan sniper tracer line.
    /// </summary>
    public class SniperDefender : TurretBase
    {
        [Header("Sniper Stats")]
        [SerializeField] float fireRate = 0.5f;
        [SerializeField] float damage = 28f;
        [SerializeField] LineRenderer tracerLine;

        float fireCooldown;
        float tracerTimer;
        AutoPlayGLBAnimation animPlayer;

        void Awake()
        {
            range = 0.95f;
            animPlayer = GetComponent<AutoPlayGLBAnimation>();
            if (tracerLine != null)
            {
                tracerLine.positionCount = 2;
                tracerLine.enabled = false;
            }
        }

        protected override void Update()
        {
            base.Update();

            if (tracerTimer > 0f)
            {
                tracerTimer -= Time.deltaTime;
                if (tracerTimer <= 0f && tracerLine != null)
                    tracerLine.enabled = false;
            }

            if (fireCooldown > 0f)
                fireCooldown -= Time.deltaTime;

            if (currentTarget != null && !currentTarget.IsDead)
            {
                if (animPlayer != null)
                    animPlayer.PlayAttack(0.8f);

                if (fireCooldown <= 0f)
                {
                    FireSniperShot(currentTarget);
                    fireCooldown = 1f / Mathf.Max(0.1f, fireRate);
                }
            }
        }

        void FireSniperShot(EnemyBase target)
        {
            Vector3 start = firePoint != null ? firePoint.position : transform.position + Vector3.up * 0.075f;
            Vector3 end = target.transform.position + Vector3.up * 0.035f;

            target.TakeDamage(damage);
            SfxManager.PlaySniper(start);

            if (tracerLine != null)
            {
                tracerLine.enabled = true;
                tracerLine.SetPosition(0, start);
                tracerLine.SetPosition(1, end);
                tracerTimer = 0.12f;
            }
        }
    }
}
