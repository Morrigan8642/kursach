using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Автоматическая пушка: стреляет снарядами по ближайшим наземным врагам.
    /// </summary>
    public class CannonTurret : TurretBase
    {
        [Header("Cannon Stats")]
        [SerializeField] TurretProjectile projectilePrefab;
        [SerializeField] float fireRate = 1.35f;
        [SerializeField] float damage = 10f;

        float fireCooldown;

        protected override void Update()
        {
            base.Update();

            if (fireCooldown > 0f)
                fireCooldown -= Time.deltaTime;

            if (currentTarget != null && !currentTarget.IsDead && fireCooldown <= 0f)
            {
                FireAt(currentTarget);
                fireCooldown = 1f / Mathf.Max(0.1f, fireRate);
            }
        }

        void FireAt(EnemyBase target)
        {
            if (projectilePrefab == null) return;

            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position + Vector3.up * 0.06f;
            Quaternion spawnRot = firePoint != null ? firePoint.rotation : transform.rotation;

            var proj = Instantiate(projectilePrefab, spawnPos, spawnRot);
            proj.Launch(target, damage);
            SfxManager.PlayCannon(spawnPos);
        }
    }
}
