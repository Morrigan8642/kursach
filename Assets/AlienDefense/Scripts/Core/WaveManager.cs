using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefenseMR
{
    /// <summary>
    /// Manages 10 escalating waves of Insectoid Runners, Alien Invaders, Heavy Brute Tanks,
    /// Bosses (Waves 5 & 10), Classic Flying Saucers, and Armored Assault Saucers.
    /// </summary>
    public class WaveManager : MonoBehaviour
    {
        [Header("Enemy Prefabs")]
        [SerializeField] EnemyBase runnerPrefab;
        [SerializeField] EnemyBase invaderPrefab;
        [SerializeField] EnemyBase tankPrefab;
        [SerializeField] EnemyBase bossPrefab;
        [SerializeField] EnemyBase flyingSaucerPrefab;
        [SerializeField] EnemyBase armoredSaucerPrefab;

        [Header("References")]
        [SerializeField] PortalManager portalManager;

        [Header("Wave Pacing")]
        [SerializeField] float baseSpawnInterval = 1.65f;
        [SerializeField] float minSpawnInterval = 0.65f;

        public int CurrentWave { get; private set; }
        public int ActiveEnemyCount => activeEnemies.Count;
        public int RemainingEnemies => pendingToSpawn + activeEnemies.Count;

        readonly List<EnemyBase> activeEnemies = new();
        int pendingToSpawn;
        Coroutine waveRoutine;

        void Awake()
        {
            if (portalManager == null)
                portalManager = FindAnyObjectByType<PortalManager>();
        }

        public void StartWave(int waveNumber, Action<int> onWaveCleared)
        {
            CurrentWave = waveNumber;
            if (waveRoutine != null) StopCoroutine(waveRoutine);
            waveRoutine = StartCoroutine(RunWaveCoroutine(waveNumber, onWaveCleared));
        }

        public void StopAllWaves()
        {
            if (waveRoutine != null)
            {
                StopCoroutine(waveRoutine);
                waveRoutine = null;
            }

            foreach (var e in activeEnemies)
            {
                if (e != null) Destroy(e.gameObject);
            }
            activeEnemies.Clear();
            pendingToSpawn = 0;
            CurrentWave = 0;
        }

        IEnumerator RunWaveCoroutine(int waveNumber, Action<int> onWaveCleared)
        {
            int runnerCount = 2 + waveNumber;
            int invaderCount = 2 + waveNumber;
            int tankCount = waveNumber >= 2 ? 1 + (waveNumber / 2) : 0;
            int saucerCount = 1 + (waveNumber + 1) / 2;
            int armoredSaucerCount = waveNumber >= 3 ? (waveNumber - 1) / 2 : 0;
            bool includeBoss = (waveNumber == 5 || waveNumber == 10);

            float interval = Mathf.Max(minSpawnInterval, baseSpawnInterval - (waveNumber - 1) * 0.11f);
            float healthMult = 1f + (waveNumber - 1) * 0.18f;
            float speedMult = 1f + (waveNumber - 1) * 0.04f;

            List<EnemyKind> queue = new();
            for (int i = 0; i < runnerCount; i++) queue.Add(EnemyKind.GroundRunner);
            for (int i = 0; i < invaderCount; i++) queue.Add(EnemyKind.GroundInvader);
            for (int i = 0; i < tankCount; i++) queue.Add(EnemyKind.GroundTank);
            for (int i = 0; i < saucerCount; i++) queue.Add(EnemyKind.FlyingSaucer);
            for (int i = 0; i < armoredSaucerCount; i++) queue.Add(EnemyKind.ArmoredSaucer);

            for (int i = queue.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (queue[i], queue[j]) = (queue[j], queue[i]);
            }

            if (includeBoss)
                queue.Add(EnemyKind.GroundBoss);

            pendingToSpawn = queue.Count;

            foreach (var kind in queue)
            {
                if (GameManager.Instance == null || GameManager.Instance.CurrentPhase != GamePhase.WaveInProgress)
                {
                    pendingToSpawn = 0;
                    yield break;
                }

                SpawnEnemy(kind, healthMult, speedMult);
                pendingToSpawn = Mathf.Max(0, pendingToSpawn - 1);
                yield return new WaitForSeconds(interval);
            }

            while (activeEnemies.Count > 0)
            {
                activeEnemies.RemoveAll(e => e == null);
                if (GameManager.Instance == null || GameManager.Instance.CurrentPhase != GamePhase.WaveInProgress)
                    yield break;
                yield return new WaitForSeconds(0.2f);
            }

            waveRoutine = null;
            onWaveCleared?.Invoke(waveNumber);
        }

        void SpawnEnemy(EnemyKind kind, float healthMult, float speedMult)
        {
            if (portalManager == null || GameManager.Instance == null || GameManager.Instance.ActiveCore == null)
                return;

            AlienPortal portal = null;
            EnemyBase prefab = null;

            if (kind == EnemyKind.FlyingSaucer || kind == EnemyKind.ArmoredSaucer)
            {
                if (portalManager.WallPortals.Count > 0)
                    portal = portalManager.WallPortals[UnityEngine.Random.Range(0, portalManager.WallPortals.Count)];

                prefab = kind == EnemyKind.ArmoredSaucer && armoredSaucerPrefab != null
                    ? armoredSaucerPrefab
                    : flyingSaucerPrefab;
            }
            else
            {
                if (portalManager.SurfacePortals.Count > 0)
                    portal = portalManager.SurfacePortals[UnityEngine.Random.Range(0, portalManager.SurfacePortals.Count)];

                prefab = kind switch
                {
                    EnemyKind.GroundInvader => invaderPrefab != null ? invaderPrefab : runnerPrefab,
                    EnemyKind.GroundTank => tankPrefab != null ? tankPrefab : runnerPrefab,
                    EnemyKind.GroundBoss => bossPrefab != null ? bossPrefab : (tankPrefab != null ? tankPrefab : runnerPrefab),
                    _ => runnerPrefab
                };
            }

            if (portal == null || prefab == null) return;

            portal.PlaySpawnPulse();
            var enemy = Instantiate(prefab, portal.SpawnPosition, portal.SpawnRotation);
            enemy.Initialize(GameManager.Instance.ActiveCore, healthMult, speedMult);
            enemy.OnEnemyRemoved += HandleEnemyRemoved;
            activeEnemies.Add(enemy);
        }

        void HandleEnemyRemoved(EnemyBase enemy)
        {
            activeEnemies.Remove(enemy);
        }
    }
}
