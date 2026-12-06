using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

[Serializable]
public class StrikeWave
{
    public string WaveName = "Wave";
    [Min(0f)] public float StartDelay = 1f;
    [Min(1)] public int EnemyCount = 3;
    [Min(1f)] public float EnemyHealth = 100f;
    [Min(0.5f)] public float EnemyMoveSpeed = 3.4f;
    [Min(1f)] public float EnemyAttackDamage = 12f;
    [Min(0.5f)] public float EnemyScale = 1f;
    public Color EnemyColor = new Color(0.22f, 0.36f, 0.78f, 1f);
    public Transform[] SpawnPoints;
}

/// <summary>
/// Controls a Strike room or Boss encounter: locks barrier doors, spawns waves, and unlocks on clear.
/// </summary>
public class StrikeEncounter : MonoBehaviour
{
    public static StrikeEncounter ActiveEncounter { get; private set; }
    public static string CurrentObjectiveText { get; private set; } = "Explore the Strike — Activate a Quadrant";
    public static event Action<string> OnObjectiveChanged;

    [Header("Encounter")]
    [SerializeField] private string EncounterName = "Quadrant A";
    [SerializeField] private string NextObjectiveOnClear = "Proceed to the next Quadrant or return to the Central Area";
    [SerializeField] private StrikeEncounter[] PrerequisiteEncounters;
    [SerializeField] private bool StartOnTriggerEnter;
    [SerializeField] private GameObject[] Doors;

    [Header("Waves & Rewards")]
    [SerializeField] private GameObject EnemyPrefab;
    [SerializeField] private List<StrikeWave> Waves = new List<StrikeWave>
    {
        new StrikeWave { WaveName = "Wave 1", EnemyCount = 3, EnemyHealth = 90f, EnemyMoveSpeed = 3.2f, EnemyAttackDamage = 10f },
        new StrikeWave { WaveName = "Wave 2", EnemyCount = 4, EnemyHealth = 110f, EnemyMoveSpeed = 3.6f, EnemyAttackDamage = 12f },
        new StrikeWave { WaveName = "Wave 3", EnemyCount = 5, EnemyHealth = 140f, EnemyMoveSpeed = 3.8f, EnemyAttackDamage = 14f }
    };
    [SerializeField] private GunScriptableObject[] LootPool;
    [SerializeField, Range(0f, 1f)] private float EnemyDropChance = 0.45f;
    [SerializeField] private bool DropClearReward = true;
    [SerializeField] private WeaponRarity ClearRewardRarity = WeaponRarity.Epic;
    [SerializeField] private Transform ClearRewardSpawnPoint;

    public UnityEvent OnEncounterStarted;
    public UnityEvent OnEncounterCleared;

    private readonly List<Health> aliveEnemies = new List<Health>();
    private int currentWaveIndex = -1;

    public string Name => EncounterName;
    public bool IsActive { get; private set; }
    public bool IsCleared { get; private set; }
    public bool CanStart => !IsActive && !IsCleared && ArePrerequisitesMet;

    public bool ArePrerequisitesMet
    {
        get
        {
            if (PrerequisiteEncounters == null) return true;
            for (int i = 0; i < PrerequisiteEncounters.Length; i++)
            {
                if (PrerequisiteEncounters[i] != null && !PrerequisiteEncounters[i].IsCleared) return false;
            }
            return true;
        }
    }

    private void Awake() => SetDoorsClosed(false);

    private void OnTriggerEnter(Collider other)
    {
        if (StartOnTriggerEnter && other.CompareTag("Player") && CanStart) StartEncounter();
    }

    public bool StartEncounter()
    {
        if (!CanStart) return false;

        EnsureNavMesh();
        IsActive = true;
        ActiveEncounter = this;
        SetDoorsClosed(true);
        OnEncounterStarted?.Invoke();
        StartCoroutine(RunWavesRoutine());
        return true;
    }

    public static void SetObjectiveText(string text)
    {
        CurrentObjectiveText = text;
        OnObjectiveChanged?.Invoke(text);
    }

    private IEnumerator RunWavesRoutine()
    {
        GunScriptableObject[] pool = ResolveLootPool();
        for (int i = 0; i < Waves.Count; i++)
        {
            currentWaveIndex = i;
            StrikeWave wave = Waves[i];
            SetObjectiveText($"{EncounterName}: {wave.WaveName} ({i + 1}/{Waves.Count}) starting...");
            if (wave.StartDelay > 0f) yield return new WaitForSeconds(wave.StartDelay);

            SpawnWave(wave, pool);
            UpdateWaveObjective();
            while (aliveEnemies.Count > 0) yield return null;
        }

        IsActive = false;
        IsCleared = true;
        if (ActiveEncounter == this) ActiveEncounter = null;
        SetDoorsClosed(false);
        DropClearLoot(pool);
        OnEncounterCleared?.Invoke();
        SetObjectiveText(string.IsNullOrWhiteSpace(NextObjectiveOnClear) ? $"{EncounterName} Cleared!" : NextObjectiveOnClear);
    }

    private void SpawnWave(StrikeWave wave, GunScriptableObject[] pool)
    {
        aliveEnemies.Clear();
        for (int i = 0; i < wave.EnemyCount; i++)
        {
            Vector3 pos = GetSpawnPos(wave, i);
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 5f, NavMesh.AllAreas)) pos = hit.position;

            GameObject go = EnemyPrefab != null ? Instantiate(EnemyPrefab, pos, Quaternion.identity) : CreateDefaultEnemy(pos, wave);
            go.transform.localScale = Vector3.one * wave.EnemyScale;

            Health h = go.GetComponent<Health>() ?? go.AddComponent<Health>();
            h.ResetHealth(wave.EnemyHealth);

            if (go.TryGetComponent(out EnemyAI ai))
            {
                ai.SetSpawnPosition(pos);
                ai.ConfigureStats(wave.EnemyMoveSpeed, wave.EnemyAttackDamage, wave.EnemyColor, false);
                ai.ConfigureLootPool(pool, EnemyDropChance);
            }

            aliveEnemies.Add(h);
            h.OnDied += () => { aliveEnemies.Remove(h); if (IsActive) UpdateWaveObjective(); };
        }
    }

    private static GameObject CreateDefaultEnemy(Vector3 pos, StrikeWave wave)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.layer = 0;
        go.transform.position = pos + Vector3.up * wave.EnemyScale;
        NavMeshAgent agent = go.AddComponent<NavMeshAgent>();
        agent.speed = wave.EnemyMoveSpeed;
        agent.angularSpeed = 360f;
        agent.baseOffset = wave.EnemyScale;
        go.AddComponent<Health>();
        go.AddComponent<EnemyAI>();
        return go;
    }

    private void UpdateWaveObjective()
    {
        StrikeWave wave = Waves[currentWaveIndex];
        SetObjectiveText($"{EncounterName} — {wave.WaveName} ({currentWaveIndex + 1}/{Waves.Count}) | Enemies: {aliveEnemies.Count}");
    }

    private void DropClearLoot(GunScriptableObject[] pool)
    {
        if (!DropClearReward || pool.Length == 0) return;
        GunScriptableObject def = pool[UnityEngine.Random.Range(0, pool.Length)];
        if (def == null) return;

        Vector3 pos = ClearRewardSpawnPoint != null ? ClearRewardSpawnPoint.position : transform.position + Vector3.forward * 1.5f;
        if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 12f, 1, QueryTriggerInteraction.Ignore)) pos = hit.point;
        WeaponPickup.SpawnDrop(WeaponInstance.RollLoot(def, ClearRewardRarity), pos);
    }

    private Vector3 GetSpawnPos(StrikeWave wave, int index)
    {
        if (wave.SpawnPoints != null && wave.SpawnPoints.Length > 0 && wave.SpawnPoints[index % wave.SpawnPoints.Length] != null)
            return wave.SpawnPoints[index % wave.SpawnPoints.Length].position;

        float angle = (index / (float)Mathf.Max(1, wave.EnemyCount)) * Mathf.PI * 2f;
        return transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 4f;
    }

    private GunScriptableObject[] ResolveLootPool()
    {
        if (LootPool != null && LootPool.Length > 0) return LootPool;
        WeaponCatalog catalog = Resources.Load<WeaponCatalog>("WeaponCatalog");
        if (catalog != null && catalog.Weapons.Count > 0) return catalog.Weapons.ToArray();
        PlayerGunSelector selector = FindAnyObjectByType<PlayerGunSelector>();
        return selector != null ? new List<GunScriptableObject>(selector.StartingGuns).ToArray() : Array.Empty<GunScriptableObject>();
    }

    private void SetDoorsClosed(bool closed)
    {
        if (Doors == null) return;
        for (int i = 0; i < Doors.Length; i++)
        {
            if (Doors[i] != null) Doors[i].SetActive(closed);
        }
    }

    private static void EnsureNavMesh()
    {
        if (NavMesh.CalculateTriangulation().vertices.Length > 0) return;
        GameObject navObj = new GameObject("RuntimeNavMeshSurface");
        NavMeshSurface surface = navObj.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = 1;
        surface.BuildNavMesh();
    }
}
