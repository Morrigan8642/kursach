using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Базовый класс для всех турелей и защитников на столе.
    /// Ищет ближайшего врага в радиусе range и плавно поворачивает голову к цели.
    /// </summary>
    public abstract class TurretBase : MonoBehaviour
    {
        [Header("Targeting")]
        [SerializeField] protected float range = 0.55f;
        [SerializeField] protected float turnSpeed = 12f;
        [SerializeField] protected bool targetGroundOnly = true;
        [SerializeField] protected Transform turretHead;
        [SerializeField] protected Transform firePoint;

        protected EnemyBase currentTarget;
        float retargetTimer;

        protected virtual void Update()
        {
            retargetTimer -= Time.deltaTime;
            if (retargetTimer <= 0f || currentTarget == null || currentTarget.IsDead || !IsInRange(currentTarget))
            {
                currentTarget = FindNearestTarget();
                retargetTimer = 0.15f;
            }

            if (currentTarget != null && turretHead != null)
            {
                Vector3 dir = currentTarget.transform.position - turretHead.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    Quaternion desired = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    turretHead.rotation = Quaternion.Slerp(turretHead.rotation, desired, turnSpeed * Time.deltaTime);
                }
            }
        }

        protected bool IsInRange(EnemyBase enemy)
        {
            if (enemy == null || enemy.IsDead) return false;
            return Vector3.Distance(transform.position, enemy.transform.position) <= range;
        }

        protected EnemyBase FindNearestTarget()
        {
            var enemies = EnemyBase.ActiveEnemies;
            EnemyBase best = null;
            float bestDistSqr = range * range;
            Vector3 myPos = transform.position;

            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                if (targetGroundOnly && !e.IsGroundEnemy) continue;

                // Сравниваем квадраты расстояний (sqrMagnitude быстрее, т.к. не считает квадратный корень)
                float distSqr = (e.transform.position - myPos).sqrMagnitude;
                if (distSqr <= bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    best = e;
                }
            }

            return best;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0f, 0.8f, 1f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, range);
        }
    }
}
