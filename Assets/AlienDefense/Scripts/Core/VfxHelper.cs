using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Procedural high-quality glowing VFX library for Mixed Reality (Quest 3 URP):
    /// - Generates a silky radial glow orb texture (no ugly flat squares!)
    /// - Provides reusable Additive URP particle material
    /// - Spawns multi-layered sci-fi explosions (core flash + expanding shockwave ring + glowing embers + dynamic light)
    /// </summary>
    public static class VfxHelper
    {
        static Texture2D cachedGlowTex;
        static Material cachedAdditiveParticleMat;

        public static Texture2D GetSoftGlowTexture()
        {
            if (cachedGlowTex != null) return cachedGlowTex;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = (size - 1) * 0.5f;
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - dist);
                    // Smooth bright hot core + soft outer halo
                    float glow = Mathf.Pow(alpha, 2.2f);
                    float core = Mathf.Pow(alpha, 6.0f);
                    float intensity = Mathf.Clamp01(glow + core * 0.65f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, intensity);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            cachedGlowTex = tex;
            return cachedGlowTex;
        }

        public static Material GetAdditiveGlowMaterial()
        {
            if (cachedAdditiveParticleMat != null) return cachedAdditiveParticleMat;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit")
                         ?? Shader.Find("Sprites/Default");

            var mat = new Material(shader);
            var tex = GetSoftGlowTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);     // Additive
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3050;

            cachedAdditiveParticleMat = mat;
            return cachedAdditiveParticleMat;
        }

        /// <summary>
        /// Spawns a multi-layered sci-fi explosion: bright core flash + glowing sparks/embers + expanding shockwave ring + brief point light.
        /// </summary>
        public static void SpawnSciFiExplosion(Vector3 pos, Color primaryColor, Color secondaryColor, float scale = 1f, int sparkCount = 26)
        {
            var root = new GameObject("SciFiExplosion");
            root.transform.position = pos;

            // 1. Glowing embers & sparks with gravity + color/size fade
            var ps = root.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.65f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.58f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f * scale, 1.15f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f * scale, 0.055f * scale);
            main.gravityModifier = 0.25f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)sparkCount) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.025f * scale;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0.0f),
                    new GradientColorKey(primaryColor, 0.22f),
                    new GradientColorKey(secondaryColor, 0.72f),
                    new GradientColorKey(secondaryColor * 0.4f, 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(1.0f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.35f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = GetAdditiveGlowMaterial();
            pr.renderMode = ParticleSystemRenderMode.Billboard;

            // 2. Central bright flash orb
            var flashGo = new GameObject("FlashCore");
            flashGo.transform.SetParent(root.transform, false);
            var flashPs = flashGo.AddComponent<ParticleSystem>();
            var fMain = flashPs.main;
            fMain.duration = 0.22f;
            fMain.loop = false;
            fMain.startLifetime = 0.20f;
            fMain.startSpeed = 0f;
            fMain.startSize = 0.16f * scale;
            fMain.startColor = Color.Lerp(primaryColor, Color.white, 0.55f);
            var fEm = flashPs.emission;
            fEm.rateOverTime = 0f;
            fEm.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var fSize = flashPs.sizeOverLifetime;
            fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.6f));
            var fCol = flashPs.colorOverLifetime;
            fCol.enabled = true;
            var fGrad = new Gradient();
            fGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(primaryColor, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            fCol.color = new ParticleSystem.MinMaxGradient(fGrad);
            flashPs.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetAdditiveGlowMaterial();

            // 3. Expanding shockwave ring
            var ringGo = new GameObject("ShockwaveRing");
            ringGo.transform.SetParent(root.transform, false);
            var ring = ringGo.AddComponent<ExpandingShockwaveRing>();
            ring.Configure(primaryColor, 0.18f * scale, 0.28f);

            // 4. Brief dynamic point light flash
            var lightGo = new GameObject("FlashLight");
            lightGo.transform.SetParent(root.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = primaryColor;
            l.range = 0.65f * scale;
            l.intensity = 2.6f * scale;
            lightGo.AddComponent<LightFadeOut>().Configure(0.22f);

            ps.Play();
            flashPs.Play();
        }
    }

    public class ExpandingShockwaveRing : MonoBehaviour
    {
        LineRenderer lr;
        Color color;
        float maxRadius;
        float duration;
        float elapsed;
        const int Segments = 24;

        public void Configure(Color col, float radius, float dur)
        {
            color = col;
            maxRadius = radius;
            duration = dur;

            lr = gameObject.AddComponent<LineRenderer>();
            lr.positionCount = Segments;
            lr.loop = true;
            lr.useWorldSpace = false;
            lr.startWidth = 0.012f;
            lr.endWidth = 0.012f;
            lr.sharedMaterial = VfxHelper.GetAdditiveGlowMaterial();
            UpdateRing(0.01f, 1f);
        }

        void Update()
        {
            if (lr == null) return;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float r = Mathf.Lerp(0.015f, maxRadius, eased);
            float alpha = 1f - t;
            lr.startWidth = Mathf.Lerp(0.014f, 0.002f, t);
            lr.endWidth = lr.startWidth;
            UpdateRing(r, alpha);
        }

        void UpdateRing(float r, float alpha)
        {
            Color c = new Color(color.r, color.g, color.b, alpha * 0.9f);
            lr.startColor = c;
            lr.endColor = c;
            for (int i = 0; i < Segments; i++)
            {
                float a = (i / (float)Segments) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0.015f, Mathf.Sin(a) * r));
            }
        }
    }

    public class LightFadeOut : MonoBehaviour
    {
        Light targetLight;
        float startIntensity;
        float duration = 0.2f;
        float elapsed;

        public void Configure(float dur)
        {
            duration = dur;
            targetLight = GetComponent<Light>();
            if (targetLight != null) startIntensity = targetLight.intensity;
        }

        void Update()
        {
            if (targetLight == null) return;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.02f, duration));
            targetLight.intensity = Mathf.Lerp(startIntensity, 0f, t);
        }
    }
}
