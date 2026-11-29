using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Flying alien saucer that spawns from wall portals, flies to an orbit ring around the Core,
    /// circles around the base firing glowing alien lasers down at the Core,
    /// and can be swatted right out of the air with the player's hands or controllers!
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class FlyingSaucer : EnemyBase
    {
        [Header("Flight & Orbit Settings")]
        [SerializeField] float hoverHeightOffset = 0.24f;
        [SerializeField] float bobAmplitude = 0.035f;
        [SerializeField] float bobFrequency = 2.4f;
        [SerializeField] float saucerSpinSpeed = 160f;
        [SerializeField] Transform saucerDisk;

        [Header("Hand Swat Physics")]
        [SerializeField] float crashDelayAfterSwat = 0.55f;

        Rigidbody rb;
        bool isSwatted;
        float swattedTimer;
        float flightTime;
        float bobPhase;

        // Orbit parameters
        float orbitRadius;
        float orbitAngle;
        float orbitAngularSpeed; // radians/sec
        float orbitDirection;
        bool isOrbiting;

        // Laser beam visuals
        LineRenderer laserBeam;
        float laserBeamTimer;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
            CreateLaserBeam();
        }

        public override void Initialize(CoreFlag core, float healthMultiplier, float speedMultiplier = 1f)
        {
            if (enemyKind != EnemyKind.ArmoredSaucer)
                enemyKind = EnemyKind.FlyingSaucer;

            base.Initialize(core, healthMultiplier, speedMultiplier);

            bobPhase = Random.Range(0f, Mathf.PI * 2f);
            orbitRadius = Random.Range(0.32f, 0.46f);
            hoverHeightOffset = Random.Range(0.20f, 0.28f);
            orbitDirection = Random.value > 0.5f ? 1f : -1f;
            orbitAngularSpeed = Random.Range(0.85f, 1.25f) * speedMultiplier;
            attackInterval = enemyKind == EnemyKind.ArmoredSaucer ? 1.2f : 1.45f;
            isOrbiting = false;

            if (core != null)
            {
                Vector3 fromCore = transform.position - core.transform.position;
                orbitAngle = Mathf.Atan2(fromCore.z, fromCore.x);
            }
        }

        public override void OnHandHit(Vector3 handVelocity, float damage)
        {
            SwatByHand(handVelocity, damage);
        }

        protected override void Update()
        {
            base.Update();

            if (laserBeamTimer > 0f)
            {
                laserBeamTimer -= Time.deltaTime;
                if (laserBeamTimer <= 0f && laserBeam != null)
                    laserBeam.enabled = false;
            }

            if (saucerDisk != null)
                saucerDisk.Rotate(Vector3.up, saucerSpinSpeed * Time.deltaTime, Space.Self);

            if (IsDead) return;

            if (isSwatted)
            {
                if (laserBeam != null && laserBeam.enabled)
                    laserBeam.enabled = false;

                swattedTimer -= Time.deltaTime;
                if (swattedTimer <= 0f)
                {
                    Die(rewardPlayer: true);
                }
                return;
            }

            if (targetCore == null) return;

            flightTime += Time.deltaTime;
            Vector3 corePos = targetCore.transform.position;
            float desiredY = corePos.y + hoverHeightOffset + Mathf.Sin(flightTime * bobFrequency + bobPhase) * bobAmplitude;

            Vector3 flatOffset = new Vector3(transform.position.x - corePos.x, 0f, transform.position.z - corePos.z);
            float flatDist = flatOffset.magnitude;

            if (!isOrbiting)
            {
                // Phase 1: Approach the orbit ring around the Core
                if (flatDist <= orbitRadius + 0.06f)
                {
                    isOrbiting = true;
                    orbitAngle = Mathf.Atan2(flatOffset.z, flatOffset.x);
                }
                else
                {
                    Vector3 toCoreFlat = -flatOffset.normalized;
                    Vector3 nextPos = transform.position + toCoreFlat * (moveSpeed * slowMultiplier * Time.deltaTime);
                    nextPos.y = Mathf.Lerp(transform.position.y, desiredY, 3.5f * Time.deltaTime);
                    transform.position = nextPos;
                    OrientLevel(toCoreFlat);
                }
            }

            if (isOrbiting)
            {
                // Phase 2: Circle around the Core and fire laser beams down at it!
                orbitAngle += orbitDirection * orbitAngularSpeed * slowMultiplier * Time.deltaTime;

                Vector3 targetOrbitPos = new Vector3(
                    corePos.x + Mathf.Cos(orbitAngle) * orbitRadius,
                    desiredY,
                    corePos.z + Mathf.Sin(orbitAngle) * orbitRadius);

                Vector3 moveDir = targetOrbitPos - transform.position;
                transform.position = Vector3.Lerp(transform.position, targetOrbitPos, 5.5f * Time.deltaTime);

                Vector3 tangent = new Vector3(moveDir.x, 0f, moveDir.z);
                if (tangent.sqrMagnitude > 0.0001f)
                    OrientLevel(tangent.normalized);

                // Fire glowing laser down at Core on cooldown
                if (attackCooldown <= 0f)
                {
                    AttackCoreTick();
                    FireLaserAtCore(corePos + Vector3.up * 0.06f);
                }
            }
        }

        void OrientLevel(Vector3 flatForward)
        {
            if (flatForward.sqrMagnitude < 0.0001f) return;
            Quaternion levelRot = Quaternion.LookRotation(flatForward, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, levelRot, 6f * Time.deltaTime);
        }

        void CreateLaserBeam()
        {
            if (laserBeam != null) return;
            laserBeam = gameObject.AddComponent<LineRenderer>();
            laserBeam.positionCount = 2;
            laserBeam.startWidth = 0.011f;
            laserBeam.endWidth = 0.005f;
            laserBeam.useWorldSpace = true;
            laserBeam.enabled = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader);
                Color col = enemyKind == EnemyKind.ArmoredSaucer
                    ? new Color(1f, 0.25f, 0.55f, 1f)
                    : new Color(0.2f, 1f, 0.4f, 1f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                else mat.color = col;
                laserBeam.material = mat;
            }
        }

        void FireLaserAtCore(Vector3 coreHitPos)
        {
            if (laserBeam == null) CreateLaserBeam();
            if (laserBeam == null) return;

            Color c = enemyKind == EnemyKind.ArmoredSaucer
                ? new Color(1f, 0.25f, 0.6f)
                : new Color(0.25f, 1f, 0.45f);
            laserBeam.startColor = c;
            laserBeam.endColor = Color.white;

            laserBeam.enabled = true;
            laserBeam.SetPosition(0, transform.position - Vector3.up * 0.02f);
            laserBeam.SetPosition(1, coreHitPos);
            laserBeamTimer = 0.22f;
        }

        public void SwatByHand(Vector3 handVelocity, float swatDamage)
        {
            if (IsDead || isSwatted) return;

            CurrentHealth -= swatDamage;
            isSwatted = true;
            swattedTimer = crashDelayAfterSwat;

            rb.isKinematic = false;
            rb.useGravity = true;

            Vector3 impulse = handVelocity.magnitude > 0.35f
                ? handVelocity.normalized * Mathf.Clamp(handVelocity.magnitude * 2.2f, 2.5f, 7.5f)
                : (transform.position - (Camera.main != null ? Camera.main.transform.position : Vector3.zero)).normalized * 3.5f;

            impulse.y += 1.2f;
            rb.AddForce(impulse, ForceMode.Impulse);
            rb.AddTorque(Random.onUnitSphere * 14f, ForceMode.Impulse);

            if (bodyRenderer != null && bodyRenderer.material.HasProperty("_BaseColor"))
                bodyRenderer.material.SetColor("_BaseColor", new Color(1f, 0.35f, 0.05f));

            if (CurrentHealth <= 0f)
            {
                swattedTimer = Mathf.Min(swattedTimer, 0.45f);
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            if (isSwatted && !IsDead)
            {
                Die(rewardPlayer: true);
            }
        }
    }
}
