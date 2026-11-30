using System;
using UnityEngine;

namespace AlienDefenseMR
{
    public enum GamePhase
    {
        MainMenu,
        PlaceCore,
        Preparation,
        WaveInProgress,
        Victory,
        GameOver
    }

    public enum PlacementItemType
    {
        None,
        CoreFlag,
        DefenseWall,
        CannonTurret,
        LaserTower,
        CryoTower,
        RocketLauncher,
        SpaceMarine,
        SpaceEngineer,
        SniperTrooper,
        DeleteMode
    }

    public enum EnemyKind
    {
        GroundRunner,
        GroundInvader,
        GroundTank,
        GroundBoss,
        FlyingSaucer,
        ArmoredSaucer
    }

    public enum PortalKind
    {
        Surface,
        Wall
    }

    [Serializable]
    public class DefenseConfig
    {
        public PlacementItemType itemType;
        public string displayName;
        public int cost;
        public GameObject prefab;
    }

    /// <summary>
    /// Oriented rectangular tabletop play zone captured from Meta Quest 3 Space Setup
    /// (ARBoundingBox / ARPlane) so buildings and surface portals stay strictly on the real desk.
    /// </summary>
    [Serializable]
    public struct TableZone
    {
        public Vector3 center;
        public Quaternion rotation;
        public Vector2 size; // X = width, Y = depth

        public TableZone(Vector3 center, Quaternion rotation, Vector2 size)
        {
            this.center = center;
            this.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            this.size = new Vector2(Mathf.Max(0.45f, size.x), Mathf.Max(0.35f, size.y));
        }

        public bool Contains(Vector3 worldPos, float margin = 0.03f)
        {
            Vector3 local = Quaternion.Inverse(rotation) * (worldPos - center);
            float halfW = Mathf.Max(0.10f, size.x * 0.5f - margin);
            float halfD = Mathf.Max(0.10f, size.y * 0.5f - margin);
            return Mathf.Abs(local.x) <= halfW && Mathf.Abs(local.z) <= halfD;
        }

        public Vector3 ClampPoint(Vector3 worldPos, float margin = 0.05f)
        {
            Vector3 local = Quaternion.Inverse(rotation) * (worldPos - center);
            float halfW = Mathf.Max(0.10f, size.x * 0.5f - margin);
            float halfD = Mathf.Max(0.10f, size.y * 0.5f - margin);
            local.x = Mathf.Clamp(local.x, -halfW, halfW);
            local.z = Mathf.Clamp(local.z, -halfD, halfD);
            local.y = 0f;
            Vector3 clamped = center + rotation * local;
            clamped.y = center.y;
            return clamped;
        }

        public Vector3[] GetCorners(float yOffset = 0.006f)
        {
            float hx = size.x * 0.5f;
            float hz = size.y * 0.5f;
            Vector3 y = Vector3.up * yOffset;
            return new[]
            {
                center + rotation * new Vector3(-hx, 0f, -hz) + y,
                center + rotation * new Vector3( hx, 0f, -hz) + y,
                center + rotation * new Vector3( hx, 0f,  hz) + y,
                center + rotation * new Vector3(-hx, 0f,  hz) + y
            };
        }
    }
}
