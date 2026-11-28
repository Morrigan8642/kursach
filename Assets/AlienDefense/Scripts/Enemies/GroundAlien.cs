using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Ground alien (Runner, Tank, or Boss) that runs across the table toward the Core.
    /// Stops to attack DefenseWalls blocking its path, attacks the Core once per second,
    /// and reacts with knockback when punched by the player's hands!
    /// </summary>
    public class GroundAlien : EnemyBase
    {
        [Header("Ground Movement")]
        [SerializeField] Transform visualsRoot;
        [SerializeField] float waddleFrequency = 10f;
        [SerializeField] float waddleAngle = 12f;
        [SerializeField] float wallDetectDistance = 0.085f;
        [SerializeField] float knockbackResistance = 1f;

        float surfaceY;
        float phaseOffset;
        Vector3 knockbackVel;
        DefenseWall blockingWall;

        public override void Initialize(CoreFlag core, float healthMultiplier, float speedMultiplier = 1f)
        {
            base.Initialize(core, healthMultiplier, speedMultiplier);
            surfaceY = core != null ? core.transform.position.y : transform.position.y;
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);
        }

        public override void OnHandHit(Vector3 handVelocity, float damage)
        {
            base.OnHandHit(handVelocity, damage);
            if (IsDead) return;

            Vector3 flatPush = handVelocity;
            flatPush.y = 0f;
            if (flatPush.sqrMagnitude < 0.01f && targetCore != null)
                flatPush = (transform.position - targetCore.transform.position);
            flatPush.y = 0f;

            if (flatPush.sqrMagnitude > 0.001f)
            {
                float strength = Mathf.Clamp(handVelocity.magnitude * 0.45f, 0.35f, 1.3f) / Mathf.Max(0.5f, knockbackResistance);
                knockbackVel = flatPush.normalized * strength;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || targetCore == null) return;

            // Apply smooth knockback decay when punched by hand
            if (knockbackVel.sqrMagnitude > 0.0005f)
            {
                Vector3 pushed = transform.position + knockbackVel * Time.deltaTime;
                pushed.y = surfaceY;
                transform.position = pushed;
                knockbackVel = Vector3.Lerp(knockbackVel, Vector3.zero, 8f * Time.deltaTime);
                return;
            }

            Vector3 targetPos = targetCore.transform.position;
            targetPos.y = surfaceY;

            Vector3 currentPos = transform.position;
            currentPos.y = surfaceY;

            Vector3 toTarget = targetPos - currentPos;
            float dist = toTarget.magnitude;

            // 1. Check if already in range of Core -> attack once per second
            if (dist <= attackRange)
            {
                AttackCoreTick();
                return;
            }

            Vector3 dir = toTarget / dist;
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion lookRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, 10f * Time.deltaTime);
            }

            // 2. Check if a DefenseWall is blocking our path -> stop and attack it
            if (blockingWall == null || blockingWall.IsDestroyed)
            {
                blockingWall = FindBlockingWall(currentPos + Vector3.up * 0.03f, dir);
            }

            if (blockingWall != null && !blockingWall.IsDestroyed)
            {
                if (Vector3.Distance(currentPos, blockingWall.transform.position) <= wallDetectDistance + 0.06f)
                {
                    if (attackCooldown <= 0f)
                    {
                        blockingWall.TakeDamage(attackDamage);
                        attackCooldown = attackInterval;
                    }
                    return;
                }
                else
                {
                    blockingWall = null;
                }
            }

            // 3. Move toward Core
            float step = moveSpeed * slowMultiplier * Time.deltaTime;
            transform.position = currentPos + dir * step;

            if (visualsRoot != null)
            {
                float t = Time.time * waddleFrequency * slowMultiplier + phaseOffset;
                float tilt = Mathf.Sin(t) * waddleAngle;
                float hop = Mathf.Abs(Mathf.Sin(t)) * 0.008f;
                visualsRoot.localRotation = Quaternion.Euler(0f, 0f, tilt);
                var lp = visualsRoot.localPosition;
                lp.y = hop;
                visualsRoot.localPosition = lp;
            }
        }

        DefenseWall FindBlockingWall(Vector3 origin, Vector3 dir)
        {
            if (Physics.Raycast(origin, dir, out RaycastHit hit, wallDetectDistance))
            {
                return hit.collider.GetComponentInParent<DefenseWall>();
            }
            return null;
        }
    }
}
