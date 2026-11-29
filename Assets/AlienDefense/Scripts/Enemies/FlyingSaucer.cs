using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Flying alien saucer that spawns from wall/air portals and glides through the air toward the Core.
    /// Designed to be swatted down directly with the player's hands or controllers!
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class FlyingSaucer : EnemyBase
    {
        [Header("Flight Settings")]
        [SerializeField] float hoverHeightOffset = 0.28f;
        [SerializeField] float bobAmplitude = 0.05f;
        [SerializeField] float bobFrequency = 2.6f;
        [SerializeField] float weaveAmplitude = 0.14f;
        [SerializeField] float saucerSpinSpeed = 160f;
        [SerializeField] Transform saucerDisk;

        [Header("Hand Swat Physics")]
        [SerializeField] float crashDelayAfterSwat = 0.55f;

        Rigidbody rb;
        bool isSwatted;
        float swattedTimer;
        float flightTime;
        float weavePhase;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        public override void Initialize(CoreFlag core, float healthMultiplier, float speedMultiplier = 1f)
        {
            enemyKind = EnemyKind.FlyingSaucer;
            base.Initialize(core, healthMultiplier, speedMultiplier);
            weavePhase = Random.Range(0f, Mathf.PI * 2f);
        }

        public override void OnHandHit(Vector3 handVelocity, float damage)
        {
            SwatByHand(handVelocity, damage);
        }

        protected override void Update()
        {
            base.Update();

            if (saucerDisk != null)
                saucerDisk.Rotate(Vector3.up, saucerSpinSpeed * Time.deltaTime, Space.Self);

            if (IsDead) return;

            if (isSwatted)
            {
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
            Vector3 flatToCore = corePos - transform.position;
            float totalDist = flatToCore.magnitude;

            if (totalDist <= attackRange + 0.05f)
            {
                AttackCoreTick();
                return;
            }

            float descendFactor = Mathf.Clamp01(totalDist / 0.7f);
            float desiredY = corePos.y + 0.08f + hoverHeightOffset * descendFactor
                             + Mathf.Sin(flightTime * bobFrequency + weavePhase) * bobAmplitude * descendFactor;

            Vector3 dir = flatToCore.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 weave = right * (Mathf.Sin(flightTime * 2.1f + weavePhase) * weaveAmplitude * descendFactor * Time.deltaTime);

            Vector3 nextPos = transform.position + dir * (moveSpeed * slowMultiplier * Time.deltaTime) + weave;
            nextPos.y = Mathf.Lerp(transform.position.y, desiredY, 3.5f * Time.deltaTime);

            transform.position = nextPos;

            // Keep UFO strictly horizontal & upright (never pitch sideways/nose-down!)
            Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
            if (flatDir.sqrMagnitude > 0.0001f)
            {
                Quaternion levelRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, levelRot, 6f * Time.deltaTime);
            }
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
