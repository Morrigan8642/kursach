using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Base class for all table-mounted defenses.
    /// Automatically finds and tracks GroundAliens (and optionally FlyingSaucers if configured).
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
            EnemyBase[] enemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
            EnemyBase best = null;
            float bestDist = range;

            foreach (var e in enemies)
            {
                if (e == null || e.IsDead) continue;
                if (targetGroundOnly && !e.IsGroundEnemy) continue;

                float d = Vector3.Distance(transform.position, e.transform.position);
                if (d <= bestDist)
                {
                    bestDist = d;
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
