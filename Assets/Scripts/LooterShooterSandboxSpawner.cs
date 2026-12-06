using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Spawns demo targets, NavMesh enemies, and pickups in scenes without placed encounters or targets.
/// </summary>
public class LooterShooterSandboxSpawner : MonoBehaviour
{
    [SerializeField] private PlayerGunSelector GunSelector;

    private void Start()
    {
        if (GunSelector == null) TryGetComponent(out GunSelector);
        if (GunSelector == null || FindAnyObjectByType<TargetDummy>() != null || FindAnyObjectByType<EnemyAI>() != null || FindAnyObjectByType<StrikeEncounter>() != null) return;

        if (NavMesh.CalculateTriangulation().vertices.Length == 0)
        {
            NavMeshSurface surface = new GameObject("RuntimeNavMeshSurface").AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1;
            surface.BuildNavMesh();
        }

        GunScriptableObject[] pool = BuildPool();
        Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

        SpawnTarget(transform.position + fwd * 9f - right * 4.5f, 75f, pool);
        SpawnTarget(transform.position + fwd * 10.5f + right * 4.5f, 100f, pool);

        SpawnEnemy(transform.position + fwd * 14f, 100f, pool);
        SpawnEnemy(transform.position + fwd * 17f - right * 5.5f, 125f, pool);
        SpawnEnemy(transform.position + fwd * 19f + right * 5.5f, 150f, pool);

        if (pool.Length > 0)
        {
            WeaponPickup.SpawnDrop(WeaponInstance.RollLoot(pool[pool.Length - 1], WeaponRarity.Rare), Snap(transform.position + fwd * 3.5f - right * 1.6f));
            WeaponPickup.SpawnDrop(WeaponInstance.RollLoot(pool[0], WeaponRarity.Legendary), Snap(transform.position + fwd * 3.5f + right * 1.6f));
        }
    }

    private static void SpawnTarget(Vector3 pos, float hp, GunScriptableObject[] pool)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.layer = 0;
        go.transform.position = Snap(pos) + Vector3.up;
        go.AddComponent<Health>().ResetHealth(hp);
        go.AddComponent<TargetDummy>().ConfigureLootPool(pool, 1f);
    }

    private static void SpawnEnemy(Vector3 pos, float hp, GunScriptableObject[] pool)
    {
        pos = Snap(pos);
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 5f, NavMesh.AllAreas)) pos = hit.position;
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.layer = 0;
        go.transform.position = pos + Vector3.up;
        NavMeshAgent agent = go.AddComponent<NavMeshAgent>();
        agent.speed = 3.2f;
        agent.angularSpeed = 360f;
        agent.baseOffset = 1f;
        go.AddComponent<Health>().ResetHealth(hp);
        EnemyAI ai = go.AddComponent<EnemyAI>();
        ai.SetSpawnPosition(pos);
        ai.ConfigureLootPool(pool, 1f);
    }

    private GunScriptableObject[] BuildPool()
    {
        List<GunScriptableObject> list = new List<GunScriptableObject>();
        WeaponCatalog cat = Resources.Load<WeaponCatalog>("WeaponCatalog");
        if (cat != null) list.AddRange(cat.Weapons);
        if (list.Count == 0 && GunSelector.StartingGuns != null) list.AddRange(GunSelector.StartingGuns);
        return list.ToArray();
    }

    private static Vector3 Snap(Vector3 pos) =>
        Physics.Raycast(pos + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 20f, 1, QueryTriggerInteraction.Ignore) ? hit.point : pos;
}
