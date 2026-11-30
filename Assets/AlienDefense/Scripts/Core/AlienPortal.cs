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
        ParticleSystem ambientPs;

        LineRenderer routeLine;
        Transform routePulseOrb;
        Vector3 routeStart;
        Vector3 routeEnd;
        float routePreviewTimer;
        float routePreviewTotal;

        void Awake()
        {
            targetScale = transform.localScale;
            transform.localScale = Vector3.one * 0.01f;
        }

        void Start()
        {
            ForceDoubleSidedMaterials();
            CreateAmbientParticles();
            SfxManager.PlayPortalAlarm(transform.position);
        }

        public void SetPathPreview(Vector3 corePosition, float duration = 9.5f)
        {
            routeStart = transform.position;
            routeEnd = corePosition;
            routePreviewTotal = Mathf.Max(1f, duration);
            routePreviewTimer = routePreviewTotal;

            if (routeLine == null)
            {
                var lineGo = new GameObject("RoutePreviewLine");
                lineGo.transform.SetParent(transform, true);
                routeLine = lineGo.AddComponent<LineRenderer>();
                routeLine.useWorldSpace = true;
                routeLine.positionCount = 16;
                routeLine.startWidth = portalKind == PortalKind.Surface ? 0.014f : 0.008f;
                routeLine.endWidth = portalKind == PortalKind.Surface ? 0.009f : 0.005f;
                routeLine.numCapVertices = 4;

                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    Color c = portalKind == PortalKind.Surface
                        ? new Color(1f, 0.28f, 0.72f, 0.85f)
                        : new Color(0.25f, 0.85f, 1f, 0.65f);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                    else mat.color = c;
                    routeLine.material = mat;
                }
            }

            if (routePulseOrb == null)
            {
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "RoutePulseOrb";
                orb.transform.SetParent(transform, true);
                Destroy(orb.GetComponent<Collider>());
                orb.transform.localScale = Vector3.one * (portalKind == PortalKind.Surface ? 0.026f : 0.032f);
                var r = orb.GetComponent<Renderer>();
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (r != null && shader != null)
                {
                    var mat = new Material(shader);
                    Color c = portalKind == PortalKind.Surface
                        ? new Color(1f, 0.45f, 0.85f, 1f)
                        : new Color(0.35f, 0.95f, 1f, 1f);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                    else mat.color = c;
                    r.material = mat;
                }
                routePulseOrb = orb.transform;
            }

            UpdateRouteLineGeometry();
        }

        void UpdateRouteLineGeometry()
        {
            if (routeLine == null) return;
            int count = routeLine.positionCount;
            float archHeight = portalKind == PortalKind.Surface ? 0.022f : 0.14f;
            float baseLift = portalKind == PortalKind.Surface ? 0.015f : 0.0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                Vector3 pt = Vector3.Lerp(routeStart, routeEnd, t);
                pt.y += baseLift + Mathf.Sin(t * Mathf.PI) * archHeight;
                routeLine.SetPosition(i, pt);
            }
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
            if (ambientPs != null)
                ambientPs.Emit(14);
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

            if (routePreviewTimer > 0f && routeLine != null)
            {
                routePreviewTimer -= Time.deltaTime;
                float fade = Mathf.Clamp01(routePreviewTimer / 1.8f);
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 6.5f);
                Color cStart = portalKind == PortalKind.Surface
                    ? new Color(1f, 0.25f, 0.72f, 0.9f * fade * pulse)
                    : new Color(0.25f, 0.88f, 1f, 0.7f * fade * pulse);
                Color cEnd = portalKind == PortalKind.Surface
                    ? new Color(1f, 0.75f, 0.2f, 0.75f * fade)
                    : new Color(0.65f, 0.35f, 1f, 0.55f * fade);
                routeLine.startColor = cStart;
                routeLine.endColor = cEnd;

                if (routePulseOrb != null)
                {
                    float moveT = (Time.time * 0.85f) % 1f;
                    float archHeight = portalKind == PortalKind.Surface ? 0.022f : 0.14f;
                    float baseLift = portalKind == PortalKind.Surface ? 0.015f : 0.0f;
                    Vector3 orbPos = Vector3.Lerp(routeStart, routeEnd, moveT);
                    orbPos.y += baseLift + Mathf.Sin(moveT * Mathf.PI) * archHeight;
                    routePulseOrb.position = orbPos;
                    routePulseOrb.localScale = Vector3.one * ((portalKind == PortalKind.Surface ? 0.026f : 0.032f) * fade);
                }

                if (routePreviewTimer <= 0f)
                {
                    routeLine.enabled = false;
                    if (routePulseOrb != null) routePulseOrb.gameObject.SetActive(false);
                }
            }
        }

        void CreateAmbientParticles()
        {
            var fx = new GameObject("PortalParticles");
            fx.transform.SetParent(transform, false);
            fx.transform.localPosition = Vector3.zero;

            var ps = fx.AddComponent<ParticleSystem>();
            ambientPs = ps;
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startSpeed = portalKind == PortalKind.Surface ? 0.08f : 0.14f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.016f, portalKind == PortalKind.Surface ? 0.036f : 0.052f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = portalKind == PortalKind.Surface ? 0.085f : 0.16f;
            shape.radiusThickness = 0.35f; // Emit along glowing outer rim!
            if (portalKind == PortalKind.Surface)
                shape.rotation = new Vector3(-90f, 0f, 0f);

            // Swirling orbital energy motion
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            if (portalKind == PortalKind.Surface)
            {
                vel.orbitalY = 2.4f;
                vel.y = 0.09f;
            }
            else
            {
                vel.orbitalZ = 2.6f;
                vel.z = 0.12f;
            }

            // Smooth neon gradient fade-in and fade-out
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            Color c1 = portalKind == PortalKind.Surface ? new Color(0.95f, 0.35f, 1f) : new Color(0.35f, 0.85f, 1f);
            Color c2 = portalKind == PortalKind.Surface ? new Color(0.45f, 0.15f, 1f) : new Color(0.78f, 0.25f, 1f);
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(c1, 0.25f), new GradientColorKey(c2, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.2f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 0.05f));

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = VfxHelper.GetAdditiveGlowMaterial();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
        }
    }
}
