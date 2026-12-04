using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Ракета турели RocketTurret: летит к цели и наносит урон по площади при взрыве.
    /// </summary>
    public class RocketProjectile : MonoBehaviour
    {
        [SerializeField] float speed = 1.65f;
        [SerializeField] float splashRadius = 0.22f;
        [SerializeField] float maxLifetime = 2.4f;

        EnemyBase target;
        Vector3 moveDir;
        float damage;
        float lifeTimer;

        public void Launch(EnemyBase targetEnemy, float dmg)
        {
            target = targetEnemy;
            damage = dmg;
            lifeTimer = maxLifetime;

            moveDir = target != null
                ? (target.transform.position - transform.position).normalized
                : transform.forward;
        }

        void Update()
        {
            lifeTimer -= Time.deltaTime;
            if (lifeTimer <= 0f)
            {
                Explode();
                return;
            }

            if (target != null && !target.IsDead)
            {
                Vector3 toTarget = (target.transform.position + Vector3.up * 0.03f) - transform.position;
                float dist = toTarget.magnitude;
                float step = speed * Time.deltaTime;

                if (dist <= step + 0.035f)
                {
                    Explode();
                    return;
                }

                moveDir = Vector3.Slerp(moveDir, toTarget / dist, 8f * Time.deltaTime).normalized;
            }

            transform.position += moveDir * (speed * Time.deltaTime);
            if (moveDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(moveDir);
        }

        void Explode()
        {
            var enemies = EnemyBase.ActiveEnemies;
            float radiusSqr = splashRadius * splashRadius;
            Vector3 myPos = transform.position;

            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var e = enemies[i];
                if (e == null || e.IsDead || !e.IsGroundEnemy) continue;
                if ((e.transform.position - myPos).sqrMagnitude <= radiusSqr)
                {
                    e.TakeDamage(damage);
                }
            }

            VfxHelper.SpawnSciFiExplosion(myPos, new Color(1f, 0.55f, 0.12f), new Color(1f, 0.2f, 0.05f), 0.9f, 20);
            SfxManager.PlayExplosion(myPos);
            Destroy(gameObject);
        }
    }
}
