using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Human Space Marine tabletop defender (cost: 40).
    /// Rapidly shoots plasma bolts at nearby ground aliens and rotates to face targets.
    /// </summary>
    public class SpaceMarineDefender : TurretBase
    {
        [Header("Marine Rifle Stats")]
        [SerializeField] TurretProjectile boltPrefab;
        [SerializeField] float fireRate = 2.0f;
        [SerializeField] float damage = 6.5f;

        float fireCooldown;
        AutoPlayGLBAnimation animPlayer;

        void Awake()
        {
            range = 0.48f;
            animPlayer = GetComponent<AutoPlayGLBAnimation>();
        }

        protected override void Update()
        {
            base.Update();

            if (fireCooldown > 0f)
                fireCooldown -= Time.deltaTime;

            if (currentTarget != null && !currentTarget.IsDead)
            {
                if (animPlayer != null)
                    animPlayer.PlayAttack(0.6f);

                if (fireCooldown <= 0f)
                {
                    Shoot(currentTarget);
                    fireCooldown = 1f / Mathf.Max(0.1f, fireRate);
                }
            }
        }

        void Shoot(EnemyBase target)
        {
            if (boltPrefab == null) return;
            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position + Vector3.up * 0.07f;
            Quaternion spawnRot = firePoint != null ? firePoint.rotation : transform.rotation;
            var bolt = Instantiate(boltPrefab, spawnPos, spawnRot);
            bolt.Launch(target, damage);
            SfxManager.PlayMarine(spawnPos);
        }
    }
}
