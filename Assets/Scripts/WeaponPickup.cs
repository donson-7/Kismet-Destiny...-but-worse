using UnityEngine;

/// <summary>
/// World loot representation of a <see cref="WeaponInstance"/> that players can pick up with `[E]`.
/// </summary>
public class WeaponPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private GunScriptableObject WeaponTemplate;
    [SerializeField] private bool RollRandomStats = true;
    [SerializeField] private bool UseForcedRarity;
    [SerializeField] private WeaponRarity ForcedRarity = WeaponRarity.Common;

    private WeaponInstance weaponInstance;
    private GameObject visualModel;
    private GameObject rarityMarker;
    private bool isCollected;

    public WeaponInstance WeaponInstance { get { EnsureInstance(); return weaponInstance; } }
    public Color PromptColor => WeaponInstance != null ? WeaponRarityUtility.GetColor(WeaponInstance.Rarity) : Color.white;

    public static WeaponPickup SpawnDrop(WeaponInstance instance, Vector3 worldPosition)
    {
        if (instance == null || instance.Definition == null) return null;
        GameObject go = new GameObject($"Pickup_{instance.Rarity}_{instance.Name}") { layer = 2 };
        go.transform.position = worldPosition;
        go.AddComponent<SphereCollider>().isTrigger = true;
        go.GetComponent<SphereCollider>().radius = 1.1f;

        WeaponPickup pickup = go.AddComponent<WeaponPickup>();
        pickup.Initialize(instance);
        return pickup;
    }

    public void Initialize(WeaponInstance instance)
    {
        weaponInstance = instance;
        WeaponTemplate = instance?.Definition;
        BuildVisuals();
    }

    private void Start() { EnsureInstance(); if (visualModel == null) BuildVisuals(); }

    private void Update()
    {
        if (visualModel == null) return;
        visualModel.transform.Rotate(Vector3.up, 60f * Time.deltaTime, Space.World);
        visualModel.transform.localPosition = new Vector3(0f, 0.35f + Mathf.Sin(Time.time * 2f) * 0.08f, 0f);
    }

    public bool Interact(PlayerGunSelector selector) => TryCollect(selector);

    public bool TryCollect(PlayerGunSelector selector)
    {
        if (isCollected || selector == null || WeaponInstance == null || !selector.PickupWeapon(WeaponInstance)) return false;
        isCollected = true;
        DestroyObj(gameObject);
        return true;
    }

    public string GetPromptText() => WeaponInstance == null ? string.Empty :
        $"Pick Up [{WeaponInstance.Rarity}] {WeaponInstance.Name} ({WeaponInstance.Type}) | DMG {WeaponInstance.EffectiveDamage:0.#} | MAG {WeaponInstance.EffectiveMagazineSize}";

    private void EnsureInstance()
    {
        if (weaponInstance != null || WeaponTemplate == null) return;
        weaponInstance = RollRandomStats
            ? WeaponInstance.RollLoot(WeaponTemplate, UseForcedRarity ? ForcedRarity : (WeaponRarity?)null)
            : new WeaponInstance(WeaponTemplate);
    }

    private void BuildVisuals()
    {
        DestroyObj(visualModel);
        DestroyObj(rarityMarker);
        visualModel = null;
        rarityMarker = null;

        if (WeaponInstance?.Definition == null) return;

        rarityMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rarityMarker.name = "RarityRing";
        rarityMarker.layer = 2;
        if (rarityMarker.TryGetComponent(out Collider col)) DestroyObj(col);
        rarityMarker.transform.SetParent(transform, false);
        rarityMarker.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        rarityMarker.transform.localScale = new Vector3(0.75f, 0.025f, 0.75f);

        if (rarityMarker.TryGetComponent(out Renderer rend))
        {
            Color c = WeaponRarityUtility.GetColor(WeaponInstance.Rarity);
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            rend.GetPropertyBlock(block);
            block.SetColor("_Color", c);
            block.SetColor("_BaseColor", c);
            rend.SetPropertyBlock(block);
        }

        if (WeaponInstance.Definition.ModelPrefab != null)
        {
            visualModel = Instantiate(WeaponInstance.Definition.ModelPrefab, transform);
            visualModel.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            foreach (Collider c in visualModel.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (ParticleSystem ps in visualModel.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private static void DestroyObj(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }
}
