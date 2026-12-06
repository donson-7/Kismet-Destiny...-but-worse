using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// <summary>
/// NavMesh-driven enemy that patrols, chases the player, fires visible tracers,
/// displays an overhead health bar, flashes/pops damage numbers on hit, and drops rolled loot.
/// </summary>
[RequireComponent(typeof(Health))]
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour
{
    [Header("Combat & AI")]
    [SerializeField, Min(1f)]
    private float DetectionRange = 22f;
    [SerializeField, Min(1f)]
    private float AttackRange = 11f;
    [SerializeField, Min(0.2f)]
    private float AttackInterval = 1.35f;
    [SerializeField, Min(1f)]
    private float AttackDamage = 12f;
    [SerializeField, Min(0f)]
    private float AimInaccuracy = 0.06f;
    [SerializeField, Min(1f)]
    private float PatrolRadius = 7f;
    [SerializeField, Min(0.5f)]
    private float PatrolWaitTime = 2f;

    [Header("Visuals & Respawn")]
    [SerializeField]
    private Color BaseColor = new Color(0.22f, 0.36f, 0.78f, 1f);
    [SerializeField]
    private Color HitFlashColor = Color.white;
    [SerializeField]
    private float HitFlashDuration = 0.08f;
    [SerializeField]
    private bool AutoRespawn = true;
    [SerializeField, Min(0.5f)]
    private float RespawnDelay = 6f;
    [SerializeField, Range(0f, 1f)]
    private float DropChance = 1f;
    [SerializeField]
    private GunScriptableObject[] LootPool;

    private Health health;
    private NavMeshAgent agent;
    private Renderer[] renderers;
    private Collider[] colliders;
    private Image healthFillImage;
    private Transform healthBarCanvasTransform;

    private Transform playerTransform;
    private Health playerHealth;
    private Vector3 spawnPosition;
    private float nextAttackTime;
    private float patrolWaitTimer;
    private Coroutine flashCoroutine;
    private Coroutine respawnCoroutine;
    private static Sprite cachedSolidSprite;
    private static Material cachedTracerMaterial;

    private void Awake()
    {
        health = GetComponent<Health>();
        agent = GetComponent<NavMeshAgent>();
        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);
        spawnPosition = transform.position;

        agent.stoppingDistance = Mathf.Max(1.5f, AttackRange * 0.75f);
        SetRendererColor(BaseColor);
        BuildHealthBar();
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnHealthChanged += HandleHealthChanged;
            health.OnDamaged += HandleDamaged;
            health.OnDied += HandleDied;
            HandleHealthChanged(health.CurrentHealth, health.MaxHealth);
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnHealthChanged -= HandleHealthChanged;
            health.OnDamaged -= HandleDamaged;
            health.OnDied -= HandleDied;
        }
    }

    private void Update()
    {
        if (health == null || health.IsDead)
        {
            return;
        }

        ResolvePlayer();

        if (playerTransform != null && playerHealth != null && !playerHealth.IsDead)
        {
            float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);
            if (distanceToPlayer <= DetectionRange)
            {
                bool hasSight = HasLineOfSightToPlayer();
                if (distanceToPlayer <= AttackRange && hasSight)
                {
                    SetAgentStopped(true);
                    FaceTarget(playerTransform.position);
                    TryAttackPlayer();
                }
                else
                {
                    SetAgentStopped(false);
                    SetAgentDestination(playerTransform.position);
                }

                return;
            }
        }

        PatrolBehavior();
    }

    private void LateUpdate()
    {
        if (healthBarCanvasTransform != null && Camera.main != null)
        {
            healthBarCanvasTransform.rotation = Quaternion.LookRotation(
                healthBarCanvasTransform.position - Camera.main.transform.position);
        }
    }

    public void ConfigureLootPool(GunScriptableObject[] lootPool, float dropChance = 1f)
    {
        LootPool = lootPool;
        DropChance = Mathf.Clamp01(dropChance);
    }

    public void SetSpawnPosition(Vector3 position)
    {
        spawnPosition = position;
    }

    private void ResolvePlayer()
    {
        if (playerTransform != null)
        {
            return;
        }

        PlayerGunSelector selector = FindAnyObjectByType<PlayerGunSelector>();
        if (selector != null)
        {
            playerTransform = selector.transform;
            playerHealth = selector.GetComponent<Health>();
        }
    }

    private void PatrolBehavior()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        SetAgentStopped(false);

        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.35f)
        {
            patrolWaitTimer -= Time.deltaTime;
            if (patrolWaitTimer <= 0f)
            {
                Vector3 randomOffset = Random.insideUnitSphere * PatrolRadius;
                randomOffset.y = 0f;
                if (NavMesh.SamplePosition(spawnPosition + randomOffset, out NavMeshHit navHit, PatrolRadius, NavMesh.AllAreas))
                {
                    agent.SetDestination(navHit.position);
                }

                patrolWaitTimer = PatrolWaitTime;
            }
        }
    }

    private bool HasLineOfSightToPlayer()
    {
        if (playerTransform == null)
        {
            return false;
        }

        Vector3 eyePos = transform.position + Vector3.up * 0.55f;
        Vector3 targetPos = playerTransform.position + Vector3.up * 1.1f;
        Vector3 dir = targetPos - eyePos;
        float dist = dir.magnitude;
        if (dist <= 0.01f)
        {
            return true;
        }

        // Check default layer obstacles blocking line of sight
        if (Physics.Raycast(eyePos, dir.normalized, out RaycastHit hit, dist, 1, QueryTriggerInteraction.Ignore))
        {
            return hit.transform.IsChildOf(playerTransform);
        }

        return true;
    }

    private void TryAttackPlayer()
    {
        if (Time.time < nextAttackTime || playerTransform == null || playerHealth == null)
        {
            return;
        }

        nextAttackTime = Time.time + AttackInterval;

        Vector3 muzzlePos = transform.position + Vector3.up * 0.55f + transform.forward * 0.5f;
        Vector3 targetPos = playerTransform.position + Vector3.up * 1.15f;
        Vector3 shootDir = (targetPos - muzzlePos).normalized
            + new Vector3(
                Random.Range(-AimInaccuracy, AimInaccuracy),
                Random.Range(-AimInaccuracy * 0.5f, AimInaccuracy * 0.5f),
                Random.Range(-AimInaccuracy, AimInaccuracy));
        shootDir.Normalize();

        Vector3 endPoint = muzzlePos + shootDir * (AttackRange + 4f);
        int mask = ~(1 << 2); // Ignore Raycast layer
        if (Physics.Raycast(muzzlePos, shootDir, out RaycastHit hit, AttackRange + 4f, mask, QueryTriggerInteraction.Ignore))
        {
            endPoint = hit.point;
            Health hitHealth = hit.collider != null ? hit.collider.GetComponentInParent<Health>() : null;
            if (hitHealth == playerHealth && !playerHealth.IsDead)
            {
                playerHealth.TakeDamage(AttackDamage, hit.point, shootDir);
            }
        }

        StartCoroutine(ShowTracerRoutine(muzzlePos, endPoint));
    }

    private void FaceTarget(Vector3 targetWorldPos)
    {
        Vector3 lookDir = targetWorldPos - transform.position;
        lookDir.y = 0f;
        if (lookDir.sqrMagnitude > 0.001f)
        {
            Quaternion desired = Quaternion.LookRotation(lookDir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, desired, Time.deltaTime * 8f);
        }
    }

    private void SetAgentDestination(Vector3 target)
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.SetDestination(target);
        }
    }

    private void SetAgentStopped(bool stopped)
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = stopped;
        }
    }

    private void HandleHealthChanged(float current, float max)
    {
        if (healthFillImage != null)
        {
            healthFillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        }
    }

    private void HandleDamaged(float amount, Vector3 hitPoint, Vector3 hitDirection)
    {
        DamageNumberPopup.Spawn(hitPoint, amount, health != null && health.IsDead);

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
        }

        flashCoroutine = StartCoroutine(FlashRoutine());
    }

    private void HandleDied()
    {
        TryDropLoot();
        SetEnemyActive(false);

        if (AutoRespawn)
        {
            if (respawnCoroutine != null)
            {
                StopCoroutine(respawnCoroutine);
            }

            respawnCoroutine = StartCoroutine(RespawnRoutine());
        }
        else
        {
            Destroy(gameObject, 0.1f);
        }
    }

    private void TryDropLoot()
    {
        if (LootPool == null || LootPool.Length == 0 || Random.value > DropChance)
        {
            return;
        }

        GunScriptableObject chosen = LootPool[Random.Range(0, LootPool.Length)];
        if (chosen == null)
        {
            return;
        }

        WeaponInstance rolled = WeaponInstance.RollLoot(chosen);
        Vector3 dropPos = transform.position + new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f));
        if (Physics.Raycast(dropPos + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f, 1, QueryTriggerInteraction.Ignore))
        {
            dropPos = hit.point;
        }

        WeaponPickup.SpawnDrop(rolled, dropPos);
    }

    private IEnumerator FlashRoutine()
    {
        SetRendererColor(HitFlashColor);
        yield return new WaitForSeconds(HitFlashDuration);
        SetRendererColor(BaseColor);
        flashCoroutine = null;
    }

    private IEnumerator RespawnRoutine()
    {
        yield return new WaitForSeconds(RespawnDelay);

        if (agent != null)
        {
            agent.enabled = true;
            if (NavMesh.SamplePosition(spawnPosition, out NavMeshHit hit, 4f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
            else
            {
                transform.position = spawnPosition;
            }
        }
        else
        {
            transform.position = spawnPosition;
        }

        health.ResetHealth();
        SetRendererColor(BaseColor);
        SetEnemyActive(true);
        respawnCoroutine = null;
    }

    private IEnumerator ShowTracerRoutine(Vector3 start, Vector3 end)
    {
        GameObject tracerObj = new GameObject("EnemyTracer");
        LineRenderer lr = tracerObj.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = 0.04f;
        lr.endWidth = 0.02f;
        lr.material = GetTracerMaterial();
        lr.startColor = new Color(1f, 0.28f, 0.2f, 1f);
        lr.endColor = new Color(1f, 0.6f, 0.2f, 0.4f);

        yield return new WaitForSeconds(0.08f);
        Destroy(tracerObj);
    }

    private void SetEnemyActive(bool active)
    {
        if (agent != null)
        {
            agent.enabled = active;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = active;
            }
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = active;
            }
        }

        if (healthBarCanvasTransform != null)
        {
            healthBarCanvasTransform.gameObject.SetActive(active);
        }
    }

    private void SetRendererColor(Color color)
    {
        if (renderers == null)
        {
            return;
        }

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                continue;
            }

            renderers[i].GetPropertyBlock(block);
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            renderers[i].SetPropertyBlock(block);
        }
    }

    private void BuildHealthBar()
    {
        GameObject canvasObj = new GameObject("EnemyHealthBar");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = new Vector3(0f, 1.4f, 0f);
        canvasObj.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
        healthBarCanvasTransform = canvasObj.transform;

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasObj.GetComponent<RectTransform>().sizeDelta = new Vector2(140f, 20f);

        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(canvasObj.transform, false);
        Image bg = bgObj.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.78f);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(bgObj.transform, false);
        healthFillImage = fillObj.AddComponent<Image>();
        healthFillImage.color = new Color(0.95f, 0.30f, 0.22f, 1f);
        healthFillImage.type = Image.Type.Filled;
        healthFillImage.fillMethod = Image.FillMethod.Horizontal;
        healthFillImage.sprite = CreateSolidSprite();
        RectTransform fillRect = fillObj.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);
    }

    private static Sprite CreateSolidSprite()
    {
        if (cachedSolidSprite == null)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            cachedSolidSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        }

        return cachedSolidSprite;
    }

    private static Material GetTracerMaterial()
    {
        if (cachedTracerMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            if (shader != null)
            {
                cachedTracerMaterial = new Material(shader);
            }
        }

        return cachedTracerMaterial;
    }
}
