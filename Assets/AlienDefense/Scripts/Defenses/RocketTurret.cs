using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Heavy Rocket / Missile Launcher turret (cost: 95) that fires AoE splash rockets.
    /// </summary>
    public class RocketTurret : TurretBase
    {
        [Header("Rocket Stats")]
        [SerializeField] RocketProjectile rocketPrefab;
        [SerializeField] float fireRate = 0.42f;
        [SerializeField] float splashDamage = 24f;

        float fireCooldown;

        void Awake()
        {
            range = 0.72f;
        }

        protected override void Update()
        {
            base.Update();

            if (fireCooldown > 0f)
                fireCooldown -= Time.deltaTime;

            if (currentTarget != null && !currentTarget.IsDead && fireCooldown <= 0f)
            {
                FireRocket(currentTarget);
                fireCooldown = 1f / Mathf.Max(0.1f, fireRate);
            }
        }

        void FireRocket(EnemyBase target)
        {
            if (rocketPrefab == null) return;
            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position + Vector3.up * 0.09f;
            Quaternion spawnRot = firePoint != null ? firePoint.rotation : transform.rotation;
            var rocket = Instantiate(rocketPrefab, spawnPos, spawnRot);
            rocket.Launch(target, splashDamage);
            SfxManager.PlayRocket(spawnPos);
        }
    }
}
