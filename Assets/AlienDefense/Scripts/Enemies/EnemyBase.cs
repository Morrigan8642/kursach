using System;
using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Base class for all enemies (Runner, Tank, Boss, FlyingSaucer).
    /// Handles HP, speed scaling, slow effects, hit flash, knockback, and death rewards.
    /// </summary>
    public abstract class EnemyBase : MonoBehaviour
    {
        [Header("Stats")]
        [SerializeField] protected EnemyKind enemyKind = EnemyKind.GroundRunner;
        [SerializeField] protected float maxHealth = 35f;
        [SerializeField] protected float moveSpeed = 0.14f;
        [SerializeField] protected float attackDamage = 8f;
        [SerializeField] protected float attackInterval = 1.0f;
        [SerializeField] protected float attackRange = 0.10f;
        [SerializeField] protected int energyReward = 15;
        [SerializeField] protected int scoreReward = 25;

        [Header("Visuals")]
        [SerializeField] protected Renderer bodyRenderer;
        [SerializeField] protected Transform healthBarFill;

        public EnemyKind Kind => enemyKind;
        public bool IsGroundEnemy => enemyKind != EnemyKind.FlyingSaucer && enemyKind != EnemyKind.ArmoredSaucer;
        public bool IsDead { get; protected set; }
        public float CurrentHealth { get; protected set; }

        public event Action<EnemyBase> OnEnemyRemoved;

        protected CoreFlag targetCore;
        protected float slowMultiplier = 1f;
        protected float attackCooldown;
        float slowTimer;
        float hitFlashTimer;
        Color baseColor = Color.green;

        public virtual void Initialize(CoreFlag core, float healthMultiplier, float speedMultiplier = 1f)
        {
            targetCore = core;
            maxHealth *= healthMultiplier;
            moveSpeed *= speedMultiplier;
            CurrentHealth = maxHealth;

            if (bodyRenderer != null && bodyRenderer.material.HasProperty("_BaseColor"))
                baseColor = bodyRenderer.material.GetColor("_BaseColor");

            UpdateHealthBar();
        }

        protected virtual void Update()
        {
            if (attackCooldown > 0f)
                attackCooldown -= Time.deltaTime;

            if (slowTimer > 0f)
            {
                slowTimer -= Time.deltaTime;
                if (slowTimer <= 0f)
                {
                    slowMultiplier = 1f;
                    RestoreColor();
                }
            }

            if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= Time.deltaTime;
                if (hitFlashTimer <= 0f)
                    RestoreColor();
            }
        }

        public void ApplySlow(float factor, float duration)
        {
            if (IsDead) return;
            slowMultiplier = Mathf.Min(slowMultiplier, Mathf.Clamp(factor, 0.25f, 1f));
            slowTimer = Mathf.Max(slowTimer, duration);
            if (bodyRenderer != null && bodyRenderer.material.HasProperty("_BaseColor"))
                bodyRenderer.material.SetColor("_BaseColor", new Color(0.3f, 0.8f, 1f));
        }

        public virtual void TakeDamage(float amount)
        {
            if (IsDead) return;

            CurrentHealth -= amount;
            hitFlashTimer = 0.14f;
            if (bodyRenderer != null && bodyRenderer.material.HasProperty("_BaseColor"))
                bodyRenderer.material.SetColor("_BaseColor", Color.white);

            UpdateHealthBar();

            if (CurrentHealth <= 0f)
            {
                Die(rewardPlayer: true);
            }
        }

        /// <summary>
        /// Called by HandSwatter when punched/swatted by the player's hand or controller.
        /// </summary>
        public virtual void OnHandHit(Vector3 handVelocity, float damage)
        {
            TakeDamage(damage);
        }

        protected void AttackCoreTick()
        {
            if (IsDead || targetCore == null || attackCooldown > 0f) return;
            targetCore.TakeDamage(attackDamage);
            attackCooldown = attackInterval;
        }

        protected virtual void Die(bool rewardPlayer)
        {
            if (IsDead) return;
            IsDead = true;

            if (rewardPlayer && GameManager.Instance != null)
            {
                GameManager.Instance.AddEnergy(energyReward);
                GameManager.Instance.AddScore(scoreReward);
                GameManager.Instance.RegisterEnemyKill();
            }

            SpawnDeathBurst();
            OnEnemyRemoved?.Invoke(this);
            Destroy(gameObject);
        }

        protected void SpawnDeathBurst()
        {
            var fx = new GameObject("DeathBurst");
            fx.transform.position = transform.position;
            var ps = fx.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.4f;
            main.loop = false;
            main.startLifetime = 0.35f;
            main.startSpeed = 0.65f;
            main.startSize = enemyKind == EnemyKind.GroundBoss ? 0.045f : 0.025f;
            main.startColor = enemyKind switch
            {
                EnemyKind.FlyingSaucer => new Color(1f, 0.45f, 0.1f),
                EnemyKind.GroundBoss => new Color(1f, 0.1f, 0.45f),
                EnemyKind.GroundTank => new Color(0.65f, 0.25f, 1f),
                _ => new Color(0.2f, 1f, 0.35f)
            };
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, enemyKind == EnemyKind.GroundBoss ? 26 : 14) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.03f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
                renderer.material = new Material(shader);

            ps.Play();
        }

        void RestoreColor()
        {
            if (bodyRenderer == null || !bodyRenderer.material.HasProperty("_BaseColor")) return;
            if (slowTimer > 0f)
                bodyRenderer.material.SetColor("_BaseColor", new Color(0.3f, 0.8f, 1f));
            else
                bodyRenderer.material.SetColor("_BaseColor", baseColor);
        }

        void UpdateHealthBar()
        {
            if (healthBarFill == null) return;
            float ratio = Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
            var s = healthBarFill.localScale;
            s.x = Mathf.Max(0.001f, ratio);
            healthBarFill.localScale = s;
        }

        void OnDestroy()
        {
            if (!IsDead)
            {
                IsDead = true;
                OnEnemyRemoved?.Invoke(this);
            }
        }
    }
}
