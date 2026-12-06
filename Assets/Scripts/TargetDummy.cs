using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Damageable combat target with hit flash, world-space health bar, optional loot drop, and respawn.
/// </summary>
[RequireComponent(typeof(Health))]
public class TargetDummy : MonoBehaviour
{
    [Header("Feedback")]
    [SerializeField]
    private Color BaseColor = new Color(0.82f, 0.25f, 0.22f, 1f);
    [SerializeField]
    private Color HitFlashColor = Color.white;
    [SerializeField]
    private float HitFlashDuration = 0.08f;

    [Header("Respawn & Loot")]
    [SerializeField]
    private bool AutoRespawn = true;
    [SerializeField, Min(0.2f)]
    private float RespawnDelay = 3f;
    [SerializeField, Range(0f, 1f)]
    private float DropChance = 1f;
    [SerializeField]
    private GunScriptableObject[] LootPool;

    private Health health;
    private Renderer[] renderers;
    private Collider[] colliders;
    private Image healthFillImage;
    private Transform healthBarCanvasTransform;
    private Coroutine flashCoroutine;
    private Coroutine respawnCoroutine;
    private static Sprite cachedSolidSprite;

    private void Awake()
    {
        health = GetComponent<Health>();
        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);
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
        SetTargetVisible(false);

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
            Destroy(gameObject, 0.05f);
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

        WeaponInstance dropped = WeaponInstance.RollLoot(chosen);
        Vector3 dropPos = transform.position + new Vector3(Random.Range(-0.4f, 0.4f), 0.1f, Random.Range(-0.4f, 0.4f));
        WeaponPickup.SpawnDrop(dropped, dropPos);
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
        health.ResetHealth();
        SetRendererColor(BaseColor);
        SetTargetVisible(true);
        respawnCoroutine = null;
    }

    private void SetTargetVisible(bool visible)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = visible;
            }
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = visible;
            }
        }

        if (healthBarCanvasTransform != null)
        {
            healthBarCanvasTransform.gameObject.SetActive(visible);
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
        GameObject canvasObj = new GameObject("HealthBarCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = new Vector3(0f, 1.45f, 0f);
        canvasObj.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
        healthBarCanvasTransform = canvasObj.transform;

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(140f, 22f);

        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(canvasObj.transform, false);
        Image bg = bgObj.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.75f);
        RectTransform bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(bgObj.transform, false);
        healthFillImage = fillObj.AddComponent<Image>();
        healthFillImage.color = new Color(0.90f, 0.24f, 0.20f, 1f);
        healthFillImage.type = Image.Type.Filled;
        healthFillImage.fillMethod = Image.FillMethod.Horizontal;
        healthFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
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
}
