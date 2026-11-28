using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Exploding rocket fired by RocketTurret with AoE splash damage against clusters of ground aliens.
    /// </summary>
    public class RocketProjectile : MonoBehaviour
    {
        [SerializeField] float speed = 1.65f;
        [SerializeField] float splashRadius = 0.22f;
        [SerializeField] float maxLifetime = 2.4f;

        EnemyBase target;
        Vector3 moveDir;
        float damage;
        float lifeTimer;

        public void Launch(EnemyBase targetEnemy, float dmg)
        {
            target = targetEnemy;
            damage = dmg;
            lifeTimer = maxLifetime;

            moveDir = target != null
                ? (target.transform.position - transform.position).normalized
                : transform.forward;
        }

        void Update()
        {
            lifeTimer -= Time.deltaTime;
            if (lifeTimer <= 0f)
            {
                Explode();
                return;
            }

            if (target != null && !target.IsDead)
            {
                Vector3 toTarget = (target.transform.position + Vector3.up * 0.03f) - transform.position;
                float dist = toTarget.magnitude;
                float step = speed * Time.deltaTime;

                if (dist <= step + 0.035f)
                {
                    Explode();
                    return;
                }

                moveDir = Vector3.Slerp(moveDir, toTarget / dist, 8f * Time.deltaTime).normalized;
            }

            transform.position += moveDir * (speed * Time.deltaTime);
            if (moveDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(moveDir);
        }

        void Explode()
        {
            EnemyBase[] enemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
            foreach (var e in enemies)
            {
                if (e == null || e.IsDead || !e.IsGroundEnemy) continue;
                if (Vector3.Distance(transform.position, e.transform.position) <= splashRadius)
                {
                    e.TakeDamage(damage);
                }
            }

            // Explosion particle burst
            var fx = new GameObject("RocketExplosion");
            fx.transform.position = transform.position;
            var ps = fx.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.45f;
            main.loop = false;
            main.startLifetime = 0.35f;
            main.startSpeed = 0.9f;
            main.startSize = 0.035f;
            main.startColor = new Color(1f, 0.42f, 0.08f);
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.03f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
                renderer.material = new Material(shader);

            ps.Play();
            Destroy(gameObject);
        }
    }
}
