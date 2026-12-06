using System.Collections;
using UnityEngine;

/// <summary>
/// Damageable target dummy with hit flash, damage popups, optional loot drop, and respawn.
/// </summary>
[RequireComponent(typeof(Health))]
public class TargetDummy : MonoBehaviour
{
    [SerializeField] private Color BaseColor = new Color(0.82f, 0.25f, 0.22f);
    [SerializeField] private bool AutoRespawn = true;
    [SerializeField, Min(0.2f)] private float RespawnDelay = 3f;
    [SerializeField, Range(0f, 1f)] private float DropChance = 1f;
    [SerializeField] private GunScriptableObject[] LootPool;

    private Health health;
    private Renderer[] renderers;
    private Collider[] colliders;
    private static Texture2D barTex;

    private void Awake()
    {
        health = GetComponent<Health>();
        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);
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

    private void OnGUI()
    {
        if (health == null || health.IsDead || Camera.main == null) return;
        Vector3 screen = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.45f);
        if (screen.z <= 0f || screen.z > 35f) return;

        float x = screen.x - 35f;
        float y = Screen.height - screen.y - 6f;
        DrawBar(new Rect(x, y, 70f, 8f), new Color(0f, 0f, 0f, 0.75f));
        float pct = health.MaxHealth > 0f ? Mathf.Clamp01(health.CurrentHealth / health.MaxHealth) : 0f;
        DrawBar(new Rect(x + 1f, y + 1f, 68f * pct, 6f), new Color(0.9f, 0.24f, 0.2f));
    }

    public void ConfigureLootPool(GunScriptableObject[] lootPool, float dropChance = 1f)
    {
        LootPool = lootPool;
        DropChance = Mathf.Clamp01(dropChance);
    }

    private void HandleDamaged(float amount, Vector3 hitPoint, Vector3 hitDir)
    {
        DamageNumberPopup.Spawn(hitPoint, amount, health != null && health.IsDead);
        StartCoroutine(FlashRoutine());
    }

    private void HandleDied()
    {
        if (LootPool != null && LootPool.Length > 0 && Random.value <= DropChance)
        {
            GunScriptableObject chosen = LootPool[Random.Range(0, LootPool.Length)];
            if (chosen != null) WeaponPickup.SpawnDrop(WeaponInstance.RollLoot(chosen), transform.position);
        }

        SetVisible(false);
        if (AutoRespawn) StartCoroutine(RespawnRoutine());
        else Destroy(gameObject, 0.05f);
    }

    private IEnumerator FlashRoutine() { SetRendererColor(Color.white); yield return new WaitForSeconds(0.08f); SetRendererColor(BaseColor); }

    private IEnumerator RespawnRoutine()
    {
        yield return new WaitForSeconds(RespawnDelay);
        health.ResetHealth();
        SetRendererColor(BaseColor);
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in renderers) if (r != null) r.enabled = visible;
        foreach (Collider c in colliders) if (c != null) c.enabled = visible;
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
