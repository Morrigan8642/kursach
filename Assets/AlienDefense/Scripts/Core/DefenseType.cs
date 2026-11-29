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
        SniperTrooper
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
}
