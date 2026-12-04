using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Снаряд пушки и солдата, летящий к выбранному наземному врагу.
    /// </summary>
    public class TurretProjectile : MonoBehaviour
    {
        [SerializeField] float speed = 2.4f;
        [SerializeField] float maxLifetime = 1.6f;

        EnemyBase target;
        Vector3 moveDir;
        float damage;
        float lifeTimer;

        public void Launch(EnemyBase targetEnemy, float dmg)
        {
            target = targetEnemy;
            damage = dmg;
            lifeTimer = maxLifetime;

            if (target != null)
                moveDir = (target.transform.position - transform.position).normalized;
            else
                moveDir = transform.forward;
        }

        void Update()
        {
            lifeTimer -= Time.deltaTime;
            if (lifeTimer <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            if (target != null && !target.IsDead)
            {
                Vector3 toTarget = (target.transform.position + Vector3.up * 0.025f) - transform.position;
                float dist = toTarget.magnitude;
                float step = speed * Time.deltaTime;

                if (dist <= step + 0.025f)
                {
                    target.TakeDamage(damage);
                    Destroy(gameObject);
                    return;
                }

                moveDir = toTarget / dist;
            }

            transform.position += moveDir * (speed * Time.deltaTime);
            if (moveDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(moveDir);
        }
    }
}
