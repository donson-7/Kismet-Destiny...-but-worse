using UnityEngine;

/// <summary>
/// World loot representation of a <see cref="WeaponInstance"/> that players can pick up.
/// </summary>
public class WeaponPickup : MonoBehaviour
{
    [SerializeField]
    private GunScriptableObject WeaponTemplate;
    [SerializeField]
    private bool RollRandomStats = true;
    [SerializeField]
    private bool UseForcedRarity = false;
    [SerializeField]
    private WeaponRarity ForcedRarity = WeaponRarity.Common;
    [SerializeField]
    private float SpinSpeed = 60f;
    [SerializeField]
    private float BobAmplitude = 0.08f;
    [SerializeField]
    private float BobFrequency = 2f;

    private WeaponInstance weaponInstance;
    private GameObject visualModel;
    private GameObject rarityMarker;
    private Vector3 visualBaseLocalPosition = new Vector3(0f, 0.35f, 0f);
    private bool isCollected;

    public WeaponInstance WeaponInstance
    {
        get
        {
            EnsureWeaponInstance();
            return weaponInstance;
        }
    }

    public static WeaponPickup SpawnDrop(WeaponInstance instance, Vector3 worldPosition)
    {
        if (instance == null || instance.Definition == null)
        {
            return null;
        }

        GameObject pickupObj = new GameObject($"Pickup_{instance.Rarity}_{instance.Name}");
        pickupObj.transform.position = worldPosition;
        // Put pickup on Ignore Raycast so gun shots don't get blocked by dropped loot
        pickupObj.layer = 2;

        SphereCollider trigger = pickupObj.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 1.1f;

        WeaponPickup pickup = pickupObj.AddComponent<WeaponPickup>();
        pickup.Initialize(instance);
        return pickup;
    }

    public void Initialize(WeaponInstance instance)
    {
        weaponInstance = instance;
        WeaponTemplate = instance != null ? instance.Definition : null;
        BuildVisuals();
    }

    private void Start()
    {
        EnsureWeaponInstance();
        if (visualModel == null)
        {
            BuildVisuals();
        }
    }

    private void Update()
    {
        if (visualModel != null)
        {
            visualModel.transform.Rotate(Vector3.up, SpinSpeed * Time.deltaTime, Space.World);
            float bobOffset = Mathf.Sin(Time.time * BobFrequency) * BobAmplitude;
            visualModel.transform.localPosition = visualBaseLocalPosition + new Vector3(0f, bobOffset, 0f);
        }
    }

    public bool TryCollect(PlayerGunSelector selector)
    {
        if (isCollected || selector == null)
        {
            return false;
        }

        WeaponInstance instance = WeaponInstance;
        if (instance == null)
        {
            return false;
        }

        if (!selector.PickupWeapon(instance))
        {
            return false;
        }

        isCollected = true;
        DestroyUnityObject(gameObject);
        return true;
    }

    public string GetPromptText()
    {
        WeaponInstance instance = WeaponInstance;
        if (instance == null)
        {
            return string.Empty;
        }

        return $"[{instance.Rarity}] {instance.Name} ({instance.Type}) | DMG {instance.EffectiveDamage:0.#} | MAG {instance.EffectiveMagazineSize}";
    }

    private void EnsureWeaponInstance()
    {
        if (weaponInstance != null || WeaponTemplate == null)
        {
            return;
        }

        if (RollRandomStats)
        {
            weaponInstance = WeaponInstance.RollLoot(
                WeaponTemplate,
                UseForcedRarity ? ForcedRarity : (WeaponRarity?)null);
        }
        else
        {
            weaponInstance = new WeaponInstance(WeaponTemplate);
        }
    }

    private void BuildVisuals()
    {
        if (visualModel != null)
        {
            DestroyUnityObject(visualModel);
            visualModel = null;
        }

        if (rarityMarker != null)
        {
            DestroyUnityObject(rarityMarker);
            rarityMarker = null;
        }

        WeaponInstance instance = WeaponInstance;
        if (instance == null || instance.Definition == null)
        {
            return;
        }

        Color rarityColor = WeaponRarityUtility.GetColor(instance.Rarity);

        rarityMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rarityMarker.name = "RarityRing";
        rarityMarker.layer = 2;
        if (rarityMarker.TryGetComponent<Collider>(out Collider markerCollider))
        {
            DestroyUnityObject(markerCollider);
        }

        rarityMarker.transform.SetParent(transform, false);
        rarityMarker.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        rarityMarker.transform.localScale = new Vector3(0.75f, 0.025f, 0.75f);
        ApplyTint(rarityMarker, rarityColor);

        if (instance.Definition.ModelPrefab != null)
        {
            visualModel = Instantiate(instance.Definition.ModelPrefab, transform);
            visualModel.name = "PickupVisual";
            visualModel.transform.localPosition = visualBaseLocalPosition;
            visualModel.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);

            foreach (Collider col in visualModel.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            foreach (ParticleSystem ps in visualModel.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    private static void ApplyTint(GameObject target, Color color)
    {
        if (!target.TryGetComponent<Renderer>(out Renderer renderer))
        {
            return;
        }

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetColor("_Color", color);
        block.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(block);
    }

    private static void DestroyUnityObject(Object obj)
    {
        if (obj == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(obj);
        }
        else
        {
            DestroyImmediate(obj);
        }
    }
}
