using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Animated Alien Portal (Surface Warp Pad or Vertical Wall Stargate):
    /// - Smooth ease-out opening animation
    /// - Continuous swirling energy vortex + breathing pulse
    /// - Procedural rising/swirling energy particle sparks
    /// - Bright spawn pulse whenever an enemy emerges!
    /// </summary>
    public class AlienPortal : MonoBehaviour
    {
        [SerializeField] PortalKind portalKind = PortalKind.Surface;
        [SerializeField] Transform ringVisual;
        [SerializeField] Transform vortexVisual;
        [SerializeField] Transform spawnPoint;
        [SerializeField] float spinSpeed = 140f;
        [SerializeField] float pulseAmplitude = 0.06f;

        public PortalKind Kind => portalKind;
        public Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : transform.position;
        public Quaternion SpawnRotation => spawnPoint != null ? spawnPoint.rotation : transform.rotation;

        Vector3 targetScale;
        float openProgress;
        float spawnPulse;

        void Awake()
        {
            targetScale = transform.localScale;
            transform.localScale = Vector3.one * 0.01f;
        }

        void Start()
        {
            ForceDoubleSidedMaterials();
            CreateAmbientParticles();
        }

        void ForceDoubleSidedMaterials()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (m.HasProperty("_Cull"))
                        m.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                    if (m.HasProperty("_CullMode"))
                        m.SetInt("_CullMode", (int)UnityEngine.Rendering.CullMode.Off);
                    m.doubleSidedGI = true;
                }
            }
        }

        public void Configure(PortalKind kind)
        {
            portalKind = kind;
        }

        public void PlaySpawnPulse()
        {
            spawnPulse = 1f;
        }

        void Update()
        {
            if (openProgress < 1f)
            {
                openProgress = Mathf.Min(1f, openProgress + Time.deltaTime * 2.0f);
            }

            if (spawnPulse > 0f)
                spawnPulse = Mathf.Max(0f, spawnPulse - Time.deltaTime * 3.5f);

            float eased = 1f - Mathf.Pow(1f - openProgress, 3f);
            float breath = 1f + Mathf.Sin(Time.time * 3.8f) * pulseAmplitude + spawnPulse * 0.18f;
            transform.localScale = targetScale * (eased * breath);

            // Spin fallback vortex only if no embedded GLB animation is present
            if (vortexVisual != null)
            {
                Vector3 spinAxis = portalKind == PortalKind.Surface ? Vector3.up : Vector3.forward;
                vortexVisual.Rotate(spinAxis, (spinSpeed + spawnPulse * 240f) * Time.deltaTime, Space.Self);
            }
        }

        void CreateAmbientParticles()
        {
            var fx = new GameObject("PortalParticles");
            fx.transform.SetParent(transform, false);
            fx.transform.localPosition = Vector3.zero;

            var ps = fx.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.9f;
            main.startSpeed = portalKind == PortalKind.Surface ? 0.14f : 0.22f;
            main.startSize = portalKind == PortalKind.Surface ? 0.014f : 0.022f;
            main.startColor = portalKind == PortalKind.Surface
                ? new Color(0.85f, 0.25f, 1f, 0.9f)
                : new Color(0.25f, 0.72f, 1f, 0.9f);

            var emission = ps.emission;
            emission.rateOverTime = 14f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = portalKind == PortalKind.Surface ? 0.07f : 0.13f;
            if (portalKind == PortalKind.Surface)
                shape.rotation = new Vector3(-90f, 0f, 0f);

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
                renderer.material = new Material(shader);

            ps.Play();
        }
    }
}
