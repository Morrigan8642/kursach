using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace AlienDefenseMR
{
    /// <summary>
    /// Spawns surface portals on the play table (for walking aliens)
    /// and wall portals on detected vertical ARPlanes (for flying saucers).
    /// Includes smart fallbacks if walls/planes aren't scanned yet (e.g. in Editor).
    /// </summary>
    public class PortalManager : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] AlienPortal surfacePortalPrefab;
        [SerializeField] AlienPortal wallPortalPrefab;

        [Header("AR References")]
        [SerializeField] ARPlaneManager arPlaneManager;

        [Header("Placement Settings")]
        [SerializeField] float minSurfacePortalDistance = 0.52f;
        [SerializeField] float maxSurfacePortalDistance = 0.90f;
        [SerializeField] float minWallPortalDistance = 0.85f;
        [SerializeField] float maxWallPortalDistance = 5.5f;
        [SerializeField] float fallbackAirPortalDistance = 1.65f;
        [SerializeField] float fallbackAirPortalHeight = 0.52f;

        readonly List<AlienPortal> surfacePortals = new();
        readonly List<AlienPortal> wallPortals = new();

        public IReadOnlyList<AlienPortal> SurfacePortals => surfacePortals;
        public IReadOnlyList<AlienPortal> WallPortals => wallPortals;

        void Awake()
        {
            if (arPlaneManager == null)
                arPlaneManager = FindAnyObjectByType<ARPlaneManager>();
        }

        public void ClearPortals()
        {
            foreach (var p in surfacePortals)
                if (p != null) Destroy(p.gameObject);
            foreach (var p in wallPortals)
                if (p != null) Destroy(p.gameObject);

            surfacePortals.Clear();
            wallPortals.Clear();
        }

        public void SpawnPortalsForWave(Vector3 corePosition, Bounds? tableBounds, int waveNumber)
        {
            // Scales from 1 surface portal in waves 1-3, 2 in waves 4-6, up to 3 in waves 7-10
            int desiredSurfacePortals = waveNumber <= 3 ? 1 : (waveNumber <= 6 ? 2 : 3);
            int desiredWallPortals = waveNumber <= 1 ? 1 : (waveNumber <= 5 ? 2 : 3);

            while (surfacePortals.Count < desiredSurfacePortals)
            {
                SpawnSurfacePortal(corePosition, tableBounds, surfacePortals.Count, desiredSurfacePortals);
            }

            while (wallPortals.Count < desiredWallPortals)
            {
                SpawnWallPortal(corePosition, wallPortals.Count, desiredWallPortals);
            }
        }

        void SpawnSurfacePortal(Vector3 corePos, Bounds? tableBounds, int index, int total)
        {
            if (surfacePortalPrefab == null) return;

            Vector3 spawnPos;
            float angleStep = 360f / Mathf.Max(2, total);
            float angleDeg = index * angleStep + Random.Range(-18f, 18f);
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));

            TableZone? zone = GameManager.Instance != null ? GameManager.Instance.ActiveTableZone : null;
            if (zone.HasValue)
            {
                TableZone tz = zone.Value;
                // Sample 16 directions around the Core and pick the farthest spot on the table edge (and away from other portals!)
                Vector3 bestCandidate = corePos + dir * minSurfacePortalDistance;
                float bestScore = -999f;
                float searchRadius = Mathf.Max(maxSurfacePortalDistance, tz.size.magnitude);

                for (int s = 0; s < 16; s++)
                {
                    float a = (s * 22.5f + Random.Range(-8f, 8f)) * Mathf.Deg2Rad;
                    Vector3 sampleDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 clamped = tz.ClampPoint(corePos + sampleDir * searchRadius, 0.07f);
                    clamped.y = corePos.y + 0.01f;

                    float distToCore = Vector3.Distance(clamped, corePos);
                    float minDistToOthers = 10f;
                    foreach (var existing in surfacePortals)
                    {
                        if (existing != null)
                            minDistToOthers = Mathf.Min(minDistToOthers, Vector3.Distance(clamped, existing.transform.position));
                    }

                    // Prefer spots farthest from Core and at least 0.32m away from existing portals
                    float score = distToCore + Mathf.Min(minDistToOthers, 0.45f) * 0.8f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestCandidate = clamped;
                    }
                }

                // If the table is very tiny and even the farthest point is < 0.45m, push it slightly past the edge so it's never on top of Core
                Vector3 fromCore = bestCandidate - corePos;
                fromCore.y = 0f;
                if (fromCore.magnitude < 0.45f && fromCore.sqrMagnitude > 0.001f)
                {
                    bestCandidate = corePos + fromCore.normalized * 0.48f;
                    bestCandidate.y = corePos.y + 0.01f;
                }

                spawnPos = bestCandidate;
            }
            else if (tableBounds.HasValue)
            {
                Bounds b = tableBounds.Value;
                float maxRadiusX = Mathf.Max(0.25f, b.extents.x - 0.08f);
                float maxRadiusZ = Mathf.Max(0.25f, b.extents.z - 0.08f);
                Vector3 candidate = corePos + new Vector3(dir.x * Mathf.Min(maxSurfacePortalDistance, maxRadiusX), 0f,
                                                          dir.z * Mathf.Min(maxSurfacePortalDistance, maxRadiusZ));
                candidate.x = Mathf.Clamp(candidate.x, b.min.x + 0.08f, b.max.x - 0.08f);
                candidate.z = Mathf.Clamp(candidate.z, b.min.z + 0.08f, b.max.z - 0.08f);
                candidate.y = corePos.y + 0.01f;

                if (Vector3.Distance(candidate, corePos) < minSurfacePortalDistance * 0.7f)
                {
                    candidate = corePos + dir * minSurfacePortalDistance;
                    candidate.y = corePos.y + 0.01f;
                }
                spawnPos = candidate;
            }
            else
            {
                float dist = Random.Range(minSurfacePortalDistance, maxSurfacePortalDistance);
                spawnPos = corePos + dir * dist;
                spawnPos.y = corePos.y + 0.01f;
            }

            Vector3 lookDir = (corePos - spawnPos);
            lookDir.y = 0f;
            Quaternion rot = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir.normalized, Vector3.up) : Quaternion.identity;

            var portal = Instantiate(surfacePortalPrefab, spawnPos, rot);
            portal.Configure(PortalKind.Surface);
            portal.SetPathPreview(corePos, 9.5f);
            surfacePortals.Add(portal);
        }

        void SpawnWallPortal(Vector3 corePos, int index, int total)
        {
            if (wallPortalPrefab == null) return;

            if (TryFindWallSpot(corePos, index, out Vector3 wallPos, out Quaternion wallRot))
            {
                var portal = Instantiate(wallPortalPrefab, wallPos, wallRot);
                portal.Configure(PortalKind.Wall);
                portal.SetPathPreview(corePos, 9.5f);
                wallPortals.Add(portal);
                NotifyIfBehindPlayer(wallPos);
                return;
            }

            // Full 360° room fallback: Portal 0 in front/side, Portal 1 ~2.0m BEHIND the player, Portal 2 opposite side!
            Vector3 forward = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            float angleDeg;
            float dist;
            if (index == 0)
            {
                angleDeg = Random.Range(-45f, 45f);
                dist = fallbackAirPortalDistance;
            }
            else if (index == 1)
            {
                // Spawn ~2 meters BEHIND the player so the whole room feels alive!
                angleDeg = 180f + Random.Range(-30f, 30f);
                dist = Random.Range(1.85f, 2.35f);
            }
            else
            {
                angleDeg = (Random.value > 0.5f ? 95f : -95f) + Random.Range(-25f, 25f);
                dist = Random.Range(1.6f, 2.2f);
            }

            Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * forward;
            Vector3 riftPos = corePos + dir * dist + Vector3.up * (fallbackAirPortalHeight + Random.Range(-0.08f, 0.22f));
            Vector3 toCore = (corePos - riftPos).normalized;
            Quaternion riftRot = Quaternion.LookRotation(toCore, Vector3.up);

            var fallbackPortal = Instantiate(wallPortalPrefab, riftPos, riftRot);
            fallbackPortal.Configure(PortalKind.Wall);
            fallbackPortal.SetPathPreview(corePos, 9.5f);
            wallPortals.Add(fallbackPortal);
            NotifyIfBehindPlayer(riftPos);
        }

        void NotifyIfBehindPlayer(Vector3 portalPos)
        {
            if (Camera.main == null || GameManager.Instance == null) return;
            Vector3 camFwd = Camera.main.transform.forward;
            camFwd.y = 0f;
            Vector3 toPortal = portalPos - Camera.main.transform.position;
            toPortal.y = 0f;
            if (camFwd.sqrMagnitude > 0.01f && toPortal.sqrMagnitude > 0.01f &&
                Vector3.Dot(camFwd.normalized, toPortal.normalized) < -0.25f)
            {
                GameManager.Instance.Notify("Внимание: портал открылся ЗА СПИНОЙ!");
            }
        }

        bool TryFindWallSpot(Vector3 corePos, int portalIndex, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;

            if (arPlaneManager == null) return false;

            List<ARPlane> candidateWalls = new();
            List<ARPlane> rearWalls = new();
            Vector3 camFwd = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            camFwd.y = 0f;
            if (camFwd.sqrMagnitude > 0.01f) camFwd.Normalize();

            foreach (var plane in arPlaneManager.trackables)
            {
                if (plane == null || !plane.gameObject.activeInHierarchy) continue;
                if (plane.alignment != PlaneAlignment.Vertical) continue;

                float dist = Vector3.Distance(plane.center, corePos);
                if (dist >= minWallPortalDistance && dist <= maxWallPortalDistance)
                {
                    candidateWalls.Add(plane);
                    Vector3 toPlane = plane.center - corePos;
                    toPlane.y = 0f;
                    if (toPlane.sqrMagnitude > 0.01f && Vector3.Dot(camFwd, toPlane.normalized) < -0.2f)
                        rearWalls.Add(plane);
                }
            }

            if (candidateWalls.Count == 0) return false;

            // On 2nd wall portal, prefer a real wall BEHIND the player if detected!
            ARPlane chosen = (portalIndex >= 1 && rearWalls.Count > 0)
                ? rearWalls[Random.Range(0, rearWalls.Count)]
                : candidateWalls[Random.Range(0, candidateWalls.Count)];
            Vector3 wallNormal = chosen.normal;

            // Ensure portal faces toward the core
            if (Vector3.Dot(wallNormal, corePos - chosen.center) < 0f)
                wallNormal = -wallNormal;

            // Place at a comfortable height above the table on that wall plane
            Vector3 pointOnWall = chosen.center;
            float targetY = corePos.y + Random.Range(0.35f, 0.85f);
            pointOnWall.y = Mathf.Clamp(targetY, chosen.center.y - chosen.size.y * 0.35f, chosen.center.y + chosen.size.y * 0.35f);

            // Offset slightly off the wall to avoid Z-fighting
            pos = pointOnWall + wallNormal * 0.03f;
            rot = Quaternion.LookRotation(wallNormal, Vector3.up);

            // Avoid overlapping existing wall portals
            foreach (var existing in wallPortals)
            {
                if (existing != null && Vector3.Distance(existing.transform.position, pos) < 0.45f)
                {
                    pos += Vector3.Cross(wallNormal, Vector3.up).normalized * 0.45f;
                }
            }

            return true;
        }
    }
}
