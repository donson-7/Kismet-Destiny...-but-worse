using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// NavMesh enemy with Patrol, Chase, and Ranged Attack states plus optional loot drop and respawn.
/// </summary>
[RequireComponent(typeof(Health))]
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour
{
    [Header("Combat & Movement")]
    [SerializeField, Min(1f)] private float DetectionRange = 22f;
    [SerializeField, Min(1f)] private float AttackRange = 11f;
    [SerializeField, Min(0.2f)] private float AttackInterval = 1.35f;
    [SerializeField, Min(1f)] private float AttackDamage = 12f;
    [SerializeField, Min(0f)] private float AimInaccuracy = 0.06f;
    [SerializeField, Min(1f)] private float PatrolRadius = 7f;

    [Header("Visuals & Respawn")]
    [SerializeField] private Color BaseColor = new Color(0.22f, 0.36f, 0.78f);
    [SerializeField] private bool AutoRespawn = true;
    [SerializeField, Min(0.5f)] private float RespawnDelay = 6f;
    [SerializeField, Range(0f, 1f)] private float DropChance = 1f;
    [SerializeField] private GunScriptableObject[] LootPool;

    private Health health;
    private NavMeshAgent agent;
    private Renderer[] renderers;
    private Collider[] colliders;
    private Transform playerTransform;
    private Health playerHealth;
    private Vector3 spawnPosition;
    private float nextAttackTime;
    private float patrolTimer;
    private static Texture2D barTex;

    private void Awake()
    {
        health = GetComponent<Health>();
        agent = GetComponent<NavMeshAgent>();
        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);
        spawnPosition = transform.position;
        agent.stoppingDistance = Mathf.Max(1.5f, AttackRange * 0.75f);
        SetRendererColor(BaseColor);
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnDamaged += HandleDamaged;
            health.OnDied += HandleDied;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDamaged -= HandleDamaged;
            health.OnDied -= HandleDied;
        }
    }

    private void Update()
    {
        if (health == null || health.IsDead) return;
        ResolvePlayer();

        if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
        {
            float dist = Vector3.Distance(transform.position, playerTransform.position);
            if (dist <= DetectionRange)
            {
                if (dist <= AttackRange && HasLineOfSight())
                {
                    SetStopped(true);
                    FacePlayer();
                    TryAttack();
                }
                else
                {
                    SetStopped(false);
                    if (agent.isOnNavMesh) agent.SetDestination(playerTransform.position);
                }
                return;
            }
        }

        Patrol();
    }

    private void OnGUI()
    {
        if (health == null || health.IsDead || Camera.main == null) return;
        Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.4f);
        if (screen.z <= 0f || screen.z > 35f) return;

        float x = screen.x - 35f;
        float y = Screen.height - screen.y - 6f;
        DrawBar(new Rect(x, y, 70f, 8f), new Color(0f, 0f, 0f, 0.75f));
        float pct = health.MaxHealth > 0f ? Mathf.Clamp01(health.CurrentHealth / health.MaxHealth) : 0f;
        DrawBar(new Rect(x + 1f, y + 1f, 68f * pct, 6f), new Color(0.95f, 0.3f, 0.22f));
    }

    public void ConfigureLootPool(GunScriptableObject[] lootPool, float dropChance = 1f)
    {
        LootPool = lootPool;
        DropChance = Mathf.Clamp01(dropChance);
    }

    public void ConfigureStats(float moveSpeed, float attackDamage, Color baseColor, bool autoRespawn)
    {
        if (agent != null) agent.speed = Mathf.Max(0.5f, moveSpeed);
        AttackDamage = Mathf.Max(1f, attackDamage);
        BaseColor = baseColor;
        AutoRespawn = autoRespawn;
        SetRendererColor(BaseColor);
    }

    public void SetSpawnPosition(Vector3 position) => spawnPosition = position;

    private void ResolvePlayer()
    {
        if (playerTransform != null) return;
        PlayerGunSelector sel = FindAnyObjectByType<PlayerGunSelector>();
        if (sel != null)
        {
            playerTransform = sel.transform;
            playerHealth = sel.GetComponent<Health>();
        }
    }

    private void Patrol()
    {
        if (!agent.enabled || !agent.isOnNavMesh) return;
        SetStopped(false);
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.35f)
        {
            patrolTimer -= Time.deltaTime;
            if (patrolTimer <= 0f)
            {
                Vector3 rand = Random.insideUnitSphere * PatrolRadius;
                rand.y = 0f;
                if (NavMesh.SamplePosition(spawnPosition + rand, out NavMeshHit hit, PatrolRadius, NavMesh.AllAreas))
                    agent.SetDestination(hit.position);
                patrolTimer = 2f;
            }
        }
    }

    private bool HasLineOfSight()
    {
        Vector3 eye = transform.position + Vector3.up * 0.55f;
        Vector3 dir = (playerTransform.position + Vector3.up * 1.1f) - eye;
        return !Physics.Raycast(eye, dir.normalized, out RaycastHit hit, dir.magnitude, 1, QueryTriggerInteraction.Ignore)
               || hit.transform.IsChildOf(playerTransform);
    }

    private void TryAttack()
    {
        if (Time.time < nextAttackTime) return;
        nextAttackTime = Time.time + AttackInterval;

        Vector3 muzzle = transform.position + Vector3.up * 0.55f + transform.forward * 0.5f;
        Vector3 dir = ((playerTransform.position + Vector3.up * 1.15f) - muzzle).normalized
            + Random.insideUnitSphere * AimInaccuracy;
        dir.Normalize();

        Vector3 end = muzzle + dir * (AttackRange + 4f);
        if (Physics.Raycast(muzzle, dir, out RaycastHit hit, AttackRange + 4f, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            if (hit.collider != null && hit.collider.GetComponentInParent<Health>() == playerHealth && !playerHealth.IsDead)
                playerHealth.TakeDamage(AttackDamage, hit.point, dir);
        }

        StartCoroutine(ShowTracer(muzzle, end));
    }

    private void FacePlayer()
    {
        Vector3 dir = playerTransform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
    }

    private void SetStopped(bool stopped) { if (agent.enabled && agent.isOnNavMesh) agent.isStopped = stopped; }

    private void HandleDamaged(float amount, Vector3 hitPoint, Vector3 hitDir)
    {
        DamageNumberPopup.Spawn(hitPoint, amount, health != null && health.IsDead);
        StartCoroutine(FlashRoutine());
    }

    private void HandleDied()
    {
        if (LootPool != null && LootPool.Length > 0 && Random.value <= DropChance)
        {
            GunScriptableObject gun = LootPool[Random.Range(0, LootPool.Length)];
            if (gun != null)
            {
                Vector3 dropPos = transform.position;
                if (Physics.Raycast(dropPos + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f, 1, QueryTriggerInteraction.Ignore)) dropPos = hit.point;
                WeaponPickup.SpawnDrop(WeaponInstance.RollLoot(gun), dropPos);
            }
        }

        SetActiveState(false);
        if (AutoRespawn) StartCoroutine(RespawnRoutine());
        else Destroy(gameObject, 0.1f);
    }

    private IEnumerator FlashRoutine() { SetRendererColor(Color.white); yield return new WaitForSeconds(0.08f); SetRendererColor(BaseColor); }

    private IEnumerator RespawnRoutine()
    {
        yield return new WaitForSeconds(RespawnDelay);
        agent.enabled = true;
        if (NavMesh.SamplePosition(spawnPosition, out NavMeshHit hit, 4f, NavMesh.AllAreas)) agent.Warp(hit.position);
        health.ResetHealth();
        SetRendererColor(BaseColor);
        SetActiveState(true);
    }

    private IEnumerator ShowTracer(Vector3 start, Vector3 end)
    {
        GameObject go = new GameObject("EnemyTracer");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = 0.04f;
        lr.endWidth = 0.02f;
        lr.startColor = Color.red;
        lr.endColor = Color.yellow;
        yield return new WaitForSeconds(0.08f);
        Destroy(go);
    }

    private void SetActiveState(bool active)
    {
        agent.enabled = active;
        foreach (Renderer r in renderers) if (r != null) r.enabled = active;
        foreach (Collider c in colliders) if (c != null) c.enabled = active;
    }

    private void SetRendererColor(Color color)
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            r.SetPropertyBlock(block);
        }
    }

    private static void DrawBar(Rect rect, Color color)
    {
        if (barTex == null) { barTex = new Texture2D(1, 1); barTex.SetPixel(0, 0, Color.white); barTex.Apply(); }
        Color prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, barTex);
        GUI.color = prev;
    }
}
