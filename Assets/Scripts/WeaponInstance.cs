using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

/// <summary>
/// Individual owned weapon item backed by a <see cref="GunScriptableObject"/> template,
/// rolled rarity modifiers, and an isolated runtime ScriptableObject clone.
/// </summary>
[Serializable]
public class WeaponInstance
{
    [SerializeField] private string instanceId;
    [SerializeField] private GunScriptableObject definition;
    [SerializeField] private WeaponRarity rarity = WeaponRarity.Common;
    [SerializeField] private float damageMultiplier = 1f;
    [SerializeField] private float fireRateMultiplier = 1f;
    [SerializeField] private int bonusMagazineCapacity;

    private GunScriptableObject runtimeGun;
    private ShootConfig clonedShootConfig;

    public string InstanceId => instanceId;
    public GunScriptableObject Definition => definition;
    public GunScriptableObject RuntimeGun => runtimeGun;
    public GunType Type => definition != null ? definition.Type : default;
    public string Name => definition != null ? definition.Name : string.Empty;
    public WeaponRarity Rarity => rarity;
    public float DamageMultiplier => damageMultiplier;
    public float FireRateMultiplier => fireRateMultiplier;
    public int BonusMagazineCapacity => bonusMagazineCapacity;
    public bool IsSpawned => runtimeGun != null && runtimeGun.IsSpawned;

    public float EffectiveDamage => definition != null && definition.ShootConfig != null
        ? Mathf.Max(1f, Mathf.Round(definition.ShootConfig.BaseDamage * damageMultiplier * 10f) / 10f) : 0f;
    public float EffectiveFireRate => definition != null && definition.ShootConfig != null
        ? Mathf.Max(0.02f, definition.ShootConfig.FireRate * fireRateMultiplier) : 0.25f;
    public int EffectiveMagazineSize => definition != null && definition.ShootConfig != null
        ? Mathf.Max(1, definition.ShootConfig.MagazineSize + bonusMagazineCapacity) : 1;

    public int CurrentAmmo => runtimeGun != null ? runtimeGun.CurrentAmmo : EffectiveMagazineSize;
    public int MaxAmmo => runtimeGun != null ? runtimeGun.MaxAmmo : EffectiveMagazineSize;
    public bool IsReloading => runtimeGun != null && runtimeGun.IsReloading;

    public WeaponInstance(GunScriptableObject definition)
        : this(definition, Guid.NewGuid().ToString("N"), WeaponRarity.Common, 1f, 1f, 0) { }

    public WeaponInstance(GunScriptableObject definition, string instanceId)
        : this(definition, instanceId, WeaponRarity.Common, 1f, 1f, 0) { }

    public WeaponInstance(GunScriptableObject definition, WeaponRarity rarity, float damageMultiplier, float fireRateMultiplier, int bonusMagazineCapacity)
        : this(definition, Guid.NewGuid().ToString("N"), rarity, damageMultiplier, fireRateMultiplier, bonusMagazineCapacity) { }

    public WeaponInstance(GunScriptableObject definition, string instanceId, WeaponRarity rarity, float damageMultiplier, float fireRateMultiplier, int bonusMagazineCapacity)
    {
        if (definition == null) throw new ArgumentNullException(nameof(definition));
        if (string.IsNullOrWhiteSpace(instanceId)) throw new ArgumentException("Instance ID cannot be empty.", nameof(instanceId));

        this.definition = definition;
        this.instanceId = instanceId;
        this.rarity = rarity;
        this.damageMultiplier = Mathf.Max(0.1f, damageMultiplier);
        this.fireRateMultiplier = Mathf.Clamp(fireRateMultiplier, 0.2f, 3f);
        this.bonusMagazineCapacity = Mathf.Max(0, bonusMagazineCapacity);
    }

    public static WeaponInstance RollLoot(GunScriptableObject definition, WeaponRarity? forcedRarity = null)
    {
        if (definition == null) throw new ArgumentNullException(nameof(definition));
        WeaponRarity rolled = forcedRarity ?? WeaponRarityUtility.RollRandomRarity();
        WeaponRarityUtility.GetStatRollRanges(rolled, out float minD, out float maxD, out float minF, out float maxF, out int maxMag);
        return new WeaponInstance(definition, rolled, Random.Range(minD, maxD), Random.Range(minF, maxF), Random.Range(0, maxMag + 1));
    }

    public GunScriptableObject GetOrCreateRuntimeGun()
    {
        if (runtimeGun == null && definition != null)
        {
            runtimeGun = Object.Instantiate(definition);
            runtimeGun.name = $"{definition.name} ({instanceId})";

            if (definition.ShootConfig != null)
            {
                clonedShootConfig = Object.Instantiate(definition.ShootConfig);
                clonedShootConfig.name = $"{definition.ShootConfig.name} ({instanceId})";
                clonedShootConfig.BaseDamage = EffectiveDamage;
                clonedShootConfig.FireRate = EffectiveFireRate;
                clonedShootConfig.MagazineSize = EffectiveMagazineSize;
                runtimeGun.ShootConfig = clonedShootConfig;
            }
            runtimeGun.InitializeAmmo();
        }
        return runtimeGun;
    }

    public void Spawn(Transform parent, MonoBehaviour owner) => GetOrCreateRuntimeGun()?.Spawn(parent, owner);
    public void SetActive(bool isActive) => runtimeGun?.SetModelActive(isActive);
    public void Despawn() => runtimeGun?.Despawn();

    public void ReleaseRuntimeResources()
    {
        Despawn();
        DestroyObj(clonedShootConfig);
        DestroyObj(runtimeGun);
        clonedShootConfig = null;
        runtimeGun = null;
    }

    private static void DestroyObj(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Object.Destroy(obj);
        else Object.DestroyImmediate(obj);
    }
}
