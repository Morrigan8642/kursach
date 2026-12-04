using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace AlienDefenseMR
{
    /// <summary>
    /// Главный менеджер игры (Singleton + конечный автомат фаз):
    /// MainMenu -> PlaceCore -> Preparation <-> WaveInProgress (10 волн) -> Victory / GameOver.
    /// Хранит ресурсы, очки, список построек и управляет якорями ARAnchor.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Economy & Rules")]
        [SerializeField] int startingEnergy = 120;
        [SerializeField] int waveClearBonus = 30;
        [SerializeField] int totalWaves = 10;
        [SerializeField] bool autoStartWaveAfterTimer = false;
        [SerializeField] float buildPhaseDuration = 25f;
        [SerializeField] float playZoneRadius = 0.85f;

        [Header("References")]
        [SerializeField] PortalManager portalManager;
        [SerializeField] WaveManager waveManager;
        [SerializeField] SurfacePlacementController placementController;

        public GamePhase CurrentPhase { get; private set; } = GamePhase.MainMenu;
        public int Energy { get; private set; }
        public int Score { get; private set; }
        public int EnemiesKilled { get; private set; }
        public int WavesCleared { get; private set; }
        public int CurrentWave => waveManager != null ? waveManager.CurrentWave : 0;
        public int TotalWaves => totalWaves;
        public int RemainingEnemies => waveManager != null ? waveManager.RemainingEnemies : 0;
        public float InvasionCountdown => waveManager != null ? waveManager.InvasionCountdown : 0f;
        public bool IsWaveTelegraphing => waveManager != null && waveManager.IsTelegraphing;
        public float BuildTimerRemaining { get; private set; }
        public float PlayZoneRadius => playZoneRadius;
        public CoreFlag ActiveCore { get; private set; }
        public Bounds? TableBounds { get; private set; }
        public TableZone? ActiveTableZone { get; private set; }
        public float TableSurfaceY { get; private set; }
        public IReadOnlyList<GameObject> SpawnedDefenses => spawnedDefenses;

        readonly List<GameObject> spawnedDefenses = new();

        public event Action<GamePhase> OnPhaseChanged;
        public event Action<int> OnEnergyChanged;
        public event Action<int> OnScoreChanged;
        public event Action<string> OnStatusMessage;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void Start()
        {
            if (portalManager == null) portalManager = FindAnyObjectByType<PortalManager>();
            if (waveManager == null) waveManager = FindAnyObjectByType<WaveManager>();
            if (placementController == null) placementController = FindAnyObjectByType<SurfacePlacementController>();

            GoToMainMenu();
        }

        void Update()
        {
            if (autoStartWaveAfterTimer && CurrentPhase == GamePhase.Preparation && ActiveCore != null)
            {
                BuildTimerRemaining -= Time.deltaTime;
                if (BuildTimerRemaining <= 0f)
                {
                    BuildTimerRemaining = 0f;
                    StartNextWave();
                }
            }
        }

        public void GoToMainMenu()
        {
            CleanupSession();
            SetPhase(GamePhase.MainMenu);
            if (placementController != null)
                placementController.SelectItem(PlacementItemType.None);
        }

        public void StartNewGame()
        {
            CleanupSession();

            Energy = startingEnergy;
            Score = 0;
            EnemiesKilled = 0;
            WavesCleared = 0;
            BuildTimerRemaining = buildPhaseDuration;

            OnEnergyChanged?.Invoke(Energy);
            OnScoreChanged?.Invoke(Score);

            SetPhase(GamePhase.PlaceCore);
            if (placementController != null)
                placementController.SelectItem(PlacementItemType.None);

            Notify("Нажмите кнопку на контроллере, чтобы открыть голограмму построек!");
        }

        // Kept for compatibility with UI buttons
        public void ResetGame() => StartNewGame();

        void CleanupSession()
        {
            if (waveManager != null) waveManager.StopAllWaves();
            if (portalManager != null) portalManager.ClearPortals();

            foreach (var def in spawnedDefenses)
            {
                if (def != null) Destroy(def);
            }
            spawnedDefenses.Clear();

            if (ActiveCore != null)
            {
                Destroy(ActiveCore.gameObject);
                ActiveCore = null;
            }

            TableBounds = null;
            ActiveTableZone = null;
        }

        public void RegisterCore(CoreFlag core, Bounds? surfaceBounds, TableZone? tableZone = null)
        {
            if (ActiveCore != null)
                Destroy(ActiveCore.gameObject);

            ActiveCore = core;
            TableBounds = surfaceBounds;
            ActiveTableZone = tableZone;
            TableSurfaceY = core.transform.position.y;

            // World-lock the Core with an ARAnchor so it stays anchored in real room space even if player walks away
            if (core.GetComponent<ARAnchor>() == null)
                core.gameObject.AddComponent<ARAnchor>();

            core.OnCoreDestroyed += HandleCoreDestroyed;

            BuildTimerRemaining = buildPhaseDuration;
            SetPhase(GamePhase.Preparation);
            if (placementController != null)
                placementController.SelectItem(PlacementItemType.None);

            Notify("База установлена! Откройте меню построек, расставьте защиту и нажмите «ГОТОВО».");
        }

        public void RegisterDefense(GameObject defenseObj)
        {
            if (defenseObj != null)
            {
                spawnedDefenses.Add(defenseObj);
                if (defenseObj.GetComponent<ARAnchor>() == null)
                    defenseObj.AddComponent<ARAnchor>();
            }
        }

        public bool RemoveAndRefundDefense(GameObject defenseObj, int refundAmount)
        {
            if (defenseObj == null) return false;
            spawnedDefenses.Remove(defenseObj);
            if (refundAmount > 0)
                AddEnergy(refundAmount);
            SfxManager.PlaySellRefund(defenseObj.transform.position);
            Destroy(defenseObj);
            return true;
        }

        public void UpdateActiveTableZone(TableZone updatedZone)
        {
            ActiveTableZone = updatedZone;
            TableSurfaceY = updatedZone.center.y;
        }

        public void ShiftTableHeight(float deltaY)
        {
            if (Mathf.Abs(deltaY) < 0.0001f) return;

            if (ActiveTableZone.HasValue)
            {
                var tz = ActiveTableZone.Value;
                tz.center.y += deltaY;
                ActiveTableZone = tz;
                TableSurfaceY = tz.center.y;
            }
            else
            {
                TableSurfaceY += deltaY;
            }

            if (ActiveCore != null)
            {
                var anchor = ActiveCore.GetComponent<ARAnchor>();
                if (anchor != null) Destroy(anchor);
                var p = ActiveCore.transform.position;
                p.y = TableSurfaceY;
                ActiveCore.transform.position = p;
                ActiveCore.gameObject.AddComponent<ARAnchor>();
            }

            foreach (var def in spawnedDefenses)
            {
                if (def == null) continue;
                var anchor = def.GetComponent<ARAnchor>();
                if (anchor != null) Destroy(anchor);
                var p = def.transform.position;
                p.y = TableSurfaceY;
                def.transform.position = p;
                def.AddComponent<ARAnchor>();
            }
        }

        public bool CanAfford(int cost) => Energy >= cost;

        public bool SpendEnergy(int cost)
        {
            if (Energy < cost) return false;
            Energy -= cost;
            OnEnergyChanged?.Invoke(Energy);
            return true;
        }

        public void AddEnergy(int amount)
        {
            Energy += amount;
            OnEnergyChanged?.Invoke(Energy);
        }

        public void AddScore(int points)
        {
            Score += points;
            OnScoreChanged?.Invoke(Score);
        }

        public void RegisterEnemyKill()
        {
            EnemiesKilled++;
        }

        public void StartNextWave()
        {
            if (ActiveCore == null)
            {
                Notify("Сначала установите Ядро на стол!");
                return;
            }

            if (CurrentPhase == GamePhase.WaveInProgress)
                return;

            if (CurrentPhase == GamePhase.Victory || CurrentPhase == GamePhase.GameOver)
            {
                StartNewGame();
                return;
            }

            int nextWaveNumber = (waveManager != null ? waveManager.CurrentWave : 0) + 1;
            if (nextWaveNumber > totalWaves)
            {
                SetPhase(GamePhase.Victory);
                Notify("ПОБЕДА! Все 10 волн отбиты!");
                return;
            }

            if (portalManager != null)
            {
                portalManager.SpawnPortalsForWave(
                    ActiveCore.transform.position,
                    TableBounds,
                    nextWaveNumber);
            }

            SetPhase(GamePhase.WaveInProgress);
            Notify("ТРЕВОГА! Разлом открыт — вторжение через 5 с!");

            if (waveManager != null)
                waveManager.StartWave(nextWaveNumber, HandleWaveCleared);
        }

        void HandleWaveCleared(int clearedWave)
        {
            if (CurrentPhase == GamePhase.GameOver) return;

            WavesCleared = clearedWave;
            if (portalManager != null) portalManager.ClearPortals();

            AddEnergy(waveClearBonus);
            AddScore(clearedWave * 100);

            if (clearedWave >= totalWaves)
            {
                SetPhase(GamePhase.Victory);
                Notify($"ПОБЕДА! Пройдено волн: {WavesCleared}, уничтожено врагов: {EnemiesKilled}");
            }
            else
            {
                if (ActiveCore != null)
                    ActiveCore.Heal(25f);
                BuildTimerRemaining = buildPhaseDuration;
                SetPhase(GamePhase.Preparation);
                Notify($"Волна {clearedWave} отбита! +{waveClearBonus} ресурсов, Ядро +25 HP.");
            }
        }

        void HandleCoreDestroyed()
        {
            if (CurrentPhase == GamePhase.GameOver) return;

            if (waveManager != null) waveManager.StopAllWaves();
            if (portalManager != null) portalManager.ClearPortals();

            SetPhase(GamePhase.GameOver);
            Notify($"Ядро уничтожено! Пройдено волн: {WavesCleared}");
        }

        void SetPhase(GamePhase phase)
        {
            CurrentPhase = phase;
            OnPhaseChanged?.Invoke(phase);
        }

        public void Notify(string message)
        {
            Debug.Log($"[CommandDesk] {message}");
            OnStatusMessage?.Invoke(message);
        }
    }
}
