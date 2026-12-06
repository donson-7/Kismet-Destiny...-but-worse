using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Populates a shooting-range set of targets, runtime NavMesh enemies, and world weapon pickups
/// when a scene does not already contain placed <see cref="TargetDummy"/> or <see cref="EnemyAI"/> objects.
/// </summary>
public class LooterShooterSandboxSpawner : MonoBehaviour
{
    [SerializeField]
    private PlayerGunSelector GunSelector;

    private void Start()
    {
        if (GunSelector == null)
        {
            TryGetComponent(out GunSelector);
        }

        if (GunSelector == null)
        {
            return;
        }

        if (FindAnyObjectByType<TargetDummy>() != null || FindAnyObjectByType<EnemyAI>() != null)
        {
            return;
        }

        GunScriptableObject[] lootPool = BuildLootPool();
        EnsureRuntimeNavMesh();
        SpawnDemoTargets(lootPool);
        SpawnDemoEnemies(lootPool);
        SpawnDemoPickups(lootPool);
    }

    private void EnsureRuntimeNavMesh()
    {
        NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
        if (triangulation.vertices != null && triangulation.vertices.Length > 0)
        {
            return;
        }

        GameObject navObj = new GameObject("RuntimeNavMeshSurface");
        NavMeshSurface surface = navObj.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = 1; // Default walkable environment layer
        surface.BuildNavMesh();
    }

    private void SpawnDemoTargets(GunScriptableObject[] lootPool)
    {
        GetHorizontalBasis(out Vector3 forward, out Vector3 right);
        Vector3 origin = transform.position;

        Vector3[] offsets =
        {
            forward * 9f - right * 4.5f,
            forward * 10.5f + right * 4.5f
        };
        float[] healthValues = { 75f, 100f };

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 worldPos = SnapToGround(origin + offsets[i]) + new Vector3(0f, 1f, 0f);
            GameObject dummyObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            dummyObj.name = $"TargetDummy_{i + 1}";
            dummyObj.layer = 0;
            dummyObj.transform.position = worldPos;
            dummyObj.transform.localScale = new Vector3(0.95f, 1f, 0.95f);

            Health health = dummyObj.AddComponent<Health>();
            health.ResetHealth(healthValues[i]);

            TargetDummy dummy = dummyObj.AddComponent<TargetDummy>();
            dummy.ConfigureLootPool(lootPool, 1f);
        }
    }

    private void SpawnDemoEnemies(GunScriptableObject[] lootPool)
    {
        GetHorizontalBasis(out Vector3 forward, out Vector3 right);
        Vector3 origin = transform.position;

        Vector3[] offsets =
        {
            forward * 14f,
            forward * 17f - right * 5.5f,
            forward * 19f + right * 5.5f
        };
        float[] healthValues = { 100f, 125f, 150f };

        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 desired = SnapToGround(origin + offsets[i]);
            if (NavMesh.SamplePosition(desired, out NavMeshHit navHit, 5f, NavMesh.AllAreas))
            {
                desired = navHit.position;
            }

            GameObject enemyObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            enemyObj.name = $"EnemyBot_{i + 1}";
            enemyObj.layer = 0;
            enemyObj.transform.position = desired + Vector3.up * 1f;

            NavMeshAgent agent = enemyObj.AddComponent<NavMeshAgent>();
            agent.speed = 3.2f;
            agent.angularSpeed = 360f;
            agent.acceleration = 10f;
            agent.baseOffset = 1f;

            Health health = enemyObj.AddComponent<Health>();
            health.ResetHealth(healthValues[i]);

            EnemyAI enemy = enemyObj.AddComponent<EnemyAI>();
            enemy.SetSpawnPosition(desired);
            enemy.ConfigureLootPool(lootPool, 1f);
        }
    }

    private void SpawnDemoPickups(GunScriptableObject[] lootPool)
    {
        if (lootPool == null || lootPool.Length == 0)
        {
            return;
        }

        GetHorizontalBasis(out Vector3 forward, out Vector3 right);
        Vector3 origin = transform.position;

        // Prefer spawning Shotgun and Rifle upfront if available in the catalog
        List<GunScriptableObject> featured = new List<GunScriptableObject>();
        AddFirstByType(lootPool, GunType.Shotgun, featured);
        AddFirstByType(lootPool, GunType.Rifle, featured);

        if (featured.Count == 0)
        {
            featured.AddRange(lootPool);
        }

        WeaponRarity[] demoRarities = { WeaponRarity.Rare, WeaponRarity.Legendary };
        Vector3[] offsets =
        {
            forward * 3.5f - right * 1.6f,
            forward * 3.5f + right * 1.6f
        };

        int count = Mathf.Min(offsets.Length, featured.Count);
        for (int i = 0; i < count; i++)
        {
            Vector3 dropPos = SnapToGround(origin + offsets[i]);
            WeaponInstance loot = WeaponInstance.RollLoot(featured[i], demoRarities[i % demoRarities.Length]);
            WeaponPickup.SpawnDrop(loot, dropPos);
        }
    }

    private GunScriptableObject[] BuildLootPool()
    {
        List<GunScriptableObject> pool = new List<GunScriptableObject>();
        HashSet<GunScriptableObject> seen = new HashSet<GunScriptableObject>();

        WeaponCatalog catalog = Resources.Load<WeaponCatalog>("WeaponCatalog");
        if (catalog != null && catalog.Weapons != null)
        {
            for (int i = 0; i < catalog.Weapons.Count; i++)
            {
                GunScriptableObject g = catalog.Weapons[i];
                if (g != null && seen.Add(g))
                {
                    pool.Add(g);
                }
            }
        }

        IReadOnlyList<GunScriptableObject> starting = GunSelector.StartingGuns;
        if (starting != null)
        {
            for (int i = 0; i < starting.Count; i++)
            {
                GunScriptableObject g = starting[i];
                if (g != null && seen.Add(g))
                {
                    pool.Add(g);
                }
            }
        }

        return pool.ToArray();
    }

    private static void AddFirstByType(GunScriptableObject[] pool, GunType type, List<GunScriptableObject> dest)
    {
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] != null && pool[i].Type == type)
            {
                dest.Add(pool[i]);
                return;
            }
        }
    }

    private void GetHorizontalBasis(out Vector3 forward, out Vector3 right)
    {
        forward = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
        if (forward.sqrMagnitude < 0.01f)
        {
            forward = Vector3.forward;
        }

        right = Vector3.Cross(Vector3.up, forward).normalized;
    }

    private static Vector3 SnapToGround(Vector3 position)
    {
        Vector3 rayStart = position + Vector3.up * 4f;
        if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 20f, 1, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }

        return position;
    }
}
