using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Spawns a punchy comic-book "BOOM!" starburst popup in Mixed Reality right where
    /// the player swats or throws a flying saucer!
    /// - Billboards toward the player's eyes with a playful comic tilt
    /// - Elastic pop-in -> brief comic shake -> upward float & smooth fade-out
    /// </summary>
    public class ComicHitPopup : MonoBehaviour
    {
        static Sprite cachedDefaultSprite;

        SpriteRenderer spriteRenderer;
        float elapsed;
        float lifetime = 0.78f;
        float targetScale = 0.042f;
        float tiltDegrees;
        Vector3 basePos;

        public static void SetDefaultSprite(Sprite sprite)
        {
            if (sprite != null)
                cachedDefaultSprite = sprite;
        }

        public static void Spawn(Vector3 worldPos, Sprite sprite = null, float worldWidthMeters = 0.28f)
        {
            Sprite useSprite = sprite != null ? sprite : cachedDefaultSprite;
            if (useSprite == null) return;

            var go = new GameObject("ComicBoomPopup");
            go.transform.position = worldPos + Vector3.up * 0.03f;

            var popup = go.AddComponent<ComicHitPopup>();
            popup.Initialize(useSprite, worldWidthMeters);
        }

        void Initialize(Sprite sprite, float worldWidthMeters)
        {
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = 500;

            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
                spriteRenderer.material = new Material(shader);

            float spriteWorldWidth = Mathf.Max(0.01f, sprite.bounds.size.x);
            targetScale = worldWidthMeters / spriteWorldWidth;
            tiltDegrees = Random.Range(-11f, 11f);
            basePos = transform.position;
            transform.localScale = Vector3.one * (targetScale * 0.05f);

            FaceCamera();
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float t = elapsed / lifetime;

            // Elastic comic-book pop-in, brief impact shake, then punchy fade-out
            float scaleFactor;
            if (t < 0.14f)
            {
                float p = t / 0.14f;
                scaleFactor = Mathf.Lerp(0.08f, 1.22f, 1f - Mathf.Pow(1f - p, 3f));
            }
            else if (t < 0.26f)
            {
                float p = (t - 0.14f) / 0.12f;
                scaleFactor = Mathf.Lerp(1.22f, 1.0f, p);
            }
            else if (t < 0.70f)
            {
                scaleFactor = 1.0f + Mathf.Sin(elapsed * 22f) * 0.03f;
            }
            else
            {
                float p = (t - 0.70f) / 0.30f;
                scaleFactor = Mathf.Lerp(1.0f, 1.18f, p);
            }

            transform.localScale = Vector3.one * (targetScale * scaleFactor);

            // Subtle comic shake on impact + gentle upward float
            Vector3 shake = t < 0.25f
                ? new Vector3(Mathf.Sin(elapsed * 75f), Mathf.Cos(elapsed * 68f), 0f) * 0.008f
                : Vector3.zero;
            transform.position = basePos + Vector3.up * (t * 0.075f) + shake;

            FaceCamera();

            if (spriteRenderer != null)
            {
                float alpha = t < 0.68f ? 1f : Mathf.Clamp01(1f - (t - 0.68f) / 0.32f);
                spriteRenderer.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        void FaceCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 toCam = transform.position - cam.transform.position;
            if (toCam.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                transform.rotation = look * Quaternion.Euler(0f, 0f, tiltDegrees);
            }
        }
    }
}
