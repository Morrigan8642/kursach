using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Лазерная башня: наводится на врага и наносит непрерывный урон лучом через LineRenderer.
    /// </summary>
    public class LaserTower : TurretBase
    {
        [Header("Laser Stats")]
        [SerializeField] float damagePerSecond = 16f;
        [SerializeField] LineRenderer beamLine;

        void Awake()
        {
            if (beamLine != null)
            {
                beamLine.enabled = false;
                beamLine.positionCount = 2;
            }
        }

        protected override void Update()
        {
            base.Update();

            if (currentTarget != null && !currentTarget.IsDead)
            {
                Vector3 start = firePoint != null ? firePoint.position : transform.position + Vector3.up * 0.09f;
                Vector3 end = currentTarget.transform.position + Vector3.up * 0.03f;

                if (beamLine != null)
                {
                    beamLine.enabled = true;
                    beamLine.SetPosition(0, start);
                    beamLine.SetPosition(1, end);

                    float pulse = 0.008f + Mathf.Sin(Time.time * 35f) * 0.002f;
                    beamLine.startWidth = pulse;
                    beamLine.endWidth = pulse * 0.6f;
                }

                currentTarget.TakeDamage(damagePerSecond * Time.deltaTime);
                SfxManager.PlayLaser(start);
            }
            else if (beamLine != null && beamLine.enabled)
            {
                beamLine.enabled = false;
            }
        }
    }
}
