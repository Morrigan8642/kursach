using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Visual + spawn point for either a Surface Portal (spawns ground aliens)
    /// or a Wall/Air Portal (spawns flying saucers).
    /// </summary>
    public class AlienPortal : MonoBehaviour
    {
        [SerializeField] PortalKind portalKind = PortalKind.Surface;
        [SerializeField] Transform ringVisual;
        [SerializeField] Transform spawnPoint;
        [SerializeField] float spinSpeed = 120f;

        public PortalKind Kind => portalKind;
        public Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : transform.position;
        public Quaternion SpawnRotation => spawnPoint != null ? spawnPoint.rotation : transform.rotation;

        Vector3 targetScale;
        float openProgress;

        void Awake()
        {
            targetScale = transform.localScale;
            transform.localScale = Vector3.one * 0.01f;
        }

        public void Configure(PortalKind kind)
        {
            portalKind = kind;
        }

        void Update()
        {
            if (openProgress < 1f)
            {
                openProgress = Mathf.Min(1f, openProgress + Time.deltaTime * 2.2f);
                float eased = 1f - Mathf.Pow(1f - openProgress, 3f);
                transform.localScale = targetScale * eased;
            }

            if (ringVisual != null)
            {
                ringVisual.Rotate(Vector3.forward, spinSpeed * Time.deltaTime, Space.Self);
            }
        }
    }
}
