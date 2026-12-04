using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Базовый класс для всех врагов (наземных и летающих).
    /// Отвечает за здоровье, замедление, мигание при попадании и награду за уничтожение.
    /// </summary>
    public abstract class EnemyBase : MonoBehaviour
    {
        // Статический список активных врагов — чтобы турели не вызывали тяжёлый FindObjectsByType в Update
        public static readonly List<EnemyBase> ActiveEnemies = new();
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

        protected virtual void OnEnable()
        {
            if (!ActiveEnemies.Contains(this))
                ActiveEnemies.Add(this);
        }

        protected virtual void OnDisable()
        {
            ActiveEnemies.Remove(this);
        }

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
            Color primary;
            Color secondary;
            float scale = 1.0f;
            int sparks = 26;

            switch (enemyKind)
            {
                case EnemyKind.FlyingSaucer:
                case EnemyKind.ArmoredSaucer:
                    primary = new Color(1f, 0.62f, 0.12f);
                    secondary = new Color(1f, 0.18f, 0.05f);
                    scale = 1.25f;
                    sparks = 32;
                    break;
                case EnemyKind.GroundBoss:
                    primary = new Color(1f, 0.15f, 0.55f);
                    secondary = new Color(0.55f, 0.1f, 1f);
                    scale = 1.85f;
                    sparks = 45;
                    break;
                case EnemyKind.GroundTank:
                    primary = new Color(0.75f, 0.3f, 1f);
                    secondary = new Color(0.3f, 0.1f, 0.9f);
                    scale = 1.3f;
                    sparks = 30;
                    break;
                default:
                    primary = new Color(0.3f, 1f, 0.45f);
                    secondary = new Color(0.1f, 0.85f, 0.95f);
                    scale = 0.95f;
                    sparks = 22;
                    break;
            }

            VfxHelper.SpawnSciFiExplosion(transform.position + Vector3.up * 0.03f, primary, secondary, scale, sparks);
            SfxManager.PlayExplosion(transform.position);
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
