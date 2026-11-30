using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Ground alien (Runner, Blaster Invader, Tank, or Boss) that advances across the table toward the Core.
    /// - Plays real embedded Meshy skeletal walk/run & attack/shoot animations via AutoPlayGLBAnimation.
    /// - Blaster Invaders stop at medium range and fire visible glowing plasma bolts!
    /// - Melee aliens (Insectoid, Brute, Boss) slash/smash DefenseWalls and the Core.
    /// </summary>
    public class GroundAlien : EnemyBase
    {
        [Header("Ground Movement")]
        [SerializeField] Transform visualsRoot;
        [SerializeField] float waddleFrequency = 10f;
        [SerializeField] float waddleAngle = 12f;
        [SerializeField] float wallDetectDistance = 0.085f;
        [SerializeField] float knockbackResistance = 1f;
        [SerializeField] bool isRangedBlaster;

        float surfaceY;
        float phaseOffset;
        Vector3 knockbackVel;
        DefenseWall blockingWall;
        AutoPlayGLBAnimation animPlayer;

        LineRenderer blasterBeam;
        float blasterBeamTimer;

        void Awake()
        {
            animPlayer = GetComponent<AutoPlayGLBAnimation>();
        }

        public override void Initialize(CoreFlag core, float healthMultiplier, float speedMultiplier = 1f)
        {
            base.Initialize(core, healthMultiplier, speedMultiplier);
            surfaceY = core != null ? core.transform.position.y : transform.position.y;
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);

            if (enemyKind == EnemyKind.GroundInvader)
            {
                isRangedBlaster = true;
                attackRange = Mathf.Max(attackRange, 0.30f);
                CreateBlasterBeam();
            }

            if (animPlayer != null)
                animPlayer.PlayMove();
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

            if (blasterBeamTimer > 0f)
            {
                blasterBeamTimer -= Time.deltaTime;
                if (blasterBeamTimer <= 0f && blasterBeam != null)
                    blasterBeam.enabled = false;
            }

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
            Vector3 dir = dist > 0.0001f ? toTarget / dist : transform.forward;

            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion lookRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, 10f * Time.deltaTime);
            }

            // 1. Check FIRST if a DefenseWall is blocking our line to the Core -> stop and attack/shoot it!
            float wallCheckDist = isRangedBlaster
                ? Mathf.Min(dist, Mathf.Max(attackRange, wallDetectDistance))
                : Mathf.Min(dist, wallDetectDistance);
            if (blockingWall == null || blockingWall.IsDestroyed)
            {
                blockingWall = FindBlockingWall(currentPos + Vector3.up * 0.03f, dir, wallCheckDist);
            }

            if (blockingWall != null && !blockingWall.IsDestroyed)
            {
                float distToWall = Vector3.Distance(currentPos, blockingWall.transform.position);
                if (distToWall <= wallCheckDist + 0.08f)
                {
                    if (animPlayer != null)
                        animPlayer.PlayAttack(attackInterval + 0.15f);

                    if (attackCooldown <= 0f)
                    {
                        blockingWall.TakeDamage(attackDamage);
                        attackCooldown = attackInterval;
                        if (isRangedBlaster)
                            FireBlasterVisual(blockingWall.transform.position + Vector3.up * 0.045f);
                    }
                    return;
                }
                else
                {
                    blockingWall = null;
                }
            }

            // 2. Check if in range of Core -> attack / shoot blaster!
            if (dist <= attackRange)
            {
                if (animPlayer != null)
                    animPlayer.PlayAttack(attackInterval + 0.15f);

                if (attackCooldown <= 0f)
                {
                    AttackCoreTick();
                    if (isRangedBlaster)
                        FireBlasterVisual(targetCore.transform.position + Vector3.up * 0.055f);
                }
                return;
            }

            // 3. Move toward Core
            if (animPlayer != null)
                animPlayer.PlayMove();

            float step = moveSpeed * slowMultiplier * Time.deltaTime;
            transform.position = currentPos + dir * step;

            // Only apply procedural waddle if there is NO embedded skeletal animation
            if (visualsRoot != null && (animPlayer == null || !animPlayer.HasClips))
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

        void CreateBlasterBeam()
        {
            if (blasterBeam != null) return;
            blasterBeam = gameObject.AddComponent<LineRenderer>();
            blasterBeam.positionCount = 2;
            blasterBeam.startWidth = 0.009f;
            blasterBeam.endWidth = 0.004f;
            blasterBeam.useWorldSpace = true;
            blasterBeam.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader);
                Color col = new Color(0.25f, 1f, 0.45f, 1f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                else mat.color = col;
                blasterBeam.material = mat;
            }
            blasterBeam.startColor = new Color(0.45f, 1f, 0.55f);
            blasterBeam.endColor = new Color(0.1f, 0.9f, 0.25f);
        }

        void FireBlasterVisual(Vector3 hitPos)
        {
            if (blasterBeam == null) CreateBlasterBeam();
            if (blasterBeam == null) return;

            Vector3 muzzle = transform.position + Vector3.up * 0.055f + transform.forward * 0.03f;
            blasterBeam.enabled = true;
            blasterBeam.SetPosition(0, muzzle);
            blasterBeam.SetPosition(1, hitPos);
            blasterBeamTimer = 0.16f;
        }

        DefenseWall FindBlockingWall(Vector3 origin, Vector3 dir, float maxDist)
        {
            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxDist))
            {
                return hit.collider.GetComponentInParent<DefenseWall>();
            }
            return null;
        }
    }
}
