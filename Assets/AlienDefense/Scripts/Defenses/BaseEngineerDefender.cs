using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Инженер поддержки: чинит Ядро и ближайшие повреждённые стены зелёным лучом ремонта.
    /// </summary>
    public class BaseEngineerDefender : MonoBehaviour
    {
        [Header("Repair Stats")]
        [SerializeField] float repairRange = 0.65f;
        [SerializeField] float healPerSecond = 2.8f;
        [SerializeField] Transform visualsRoot;
        [SerializeField] Transform emitterPoint;
        [SerializeField] LineRenderer repairBeam;

        void Awake()
        {
            if (repairBeam != null)
            {
                repairBeam.positionCount = 2;
                repairBeam.enabled = false;
            }
        }

        void Update()
        {
            Transform healTarget = null;

            // Priority 1: Repair Core Flag if damaged
            if (GameManager.Instance != null && GameManager.Instance.ActiveCore != null)
            {
                var core = GameManager.Instance.ActiveCore;
                if (!core.IsDestroyed && core.CurrentHealth < core.MaxHealth &&
                    Vector3.Distance(transform.position, core.transform.position) <= repairRange)
                {
                    core.Heal(healPerSecond * Time.deltaTime);
                    healTarget = core.transform;
                }
            }

            // Приоритет 2: починка ближайшей повреждённой стены (через статический список без FindObjectsByType)
            if (healTarget == null)
            {
                DefenseWall bestWall = null;
                float bestDistSqr = repairRange * repairRange;
                Vector3 myPos = transform.position;
                var walls = DefenseWall.ActiveWalls;

                for (int i = 0; i < walls.Count; i++)
                {
                    var w = walls[i];
                    if (w == null || w.IsDestroyed || w.CurrentHealth >= w.MaxHealth) continue;
                    float distSqr = (w.transform.position - myPos).sqrMagnitude;
                    if (distSqr <= bestDistSqr)
                    {
                        bestDistSqr = distSqr;
                        bestWall = w;
                    }
                }

                if (bestWall != null)
                {
                    bestWall.Heal(healPerSecond * 1.4f * Time.deltaTime);
                    healTarget = bestWall.transform;
                }
            }

            if (healTarget != null)
            {
                if (visualsRoot != null)
                {
                    Vector3 dir = healTarget.position - visualsRoot.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.001f)
                        visualsRoot.rotation = Quaternion.Slerp(visualsRoot.rotation, Quaternion.LookRotation(dir.normalized), 8f * Time.deltaTime);
                }

                if (repairBeam != null)
                {
                    repairBeam.enabled = true;
                    Vector3 start = emitterPoint != null ? emitterPoint.position : transform.position + Vector3.up * 0.06f;
                    repairBeam.SetPosition(0, start);
                    repairBeam.SetPosition(1, healTarget.position + Vector3.up * 0.05f);
                }
            }
            else if (repairBeam != null && repairBeam.enabled)
            {
                repairBeam.enabled = false;
            }
        }
    }
}
