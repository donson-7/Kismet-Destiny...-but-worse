using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

/// <summary>
/// Represents an individual weapon instance in the player's inventory, backed by a
/// <see cref="GunScriptableObject"/> template, per-instance loot stats, and an isolated runtime clone.
/// </summary>
[Serializable]
public class WeaponInstance
{
    [SerializeField]
    private string instanceId;
    [SerializeField]
    private GunScriptableObject definition;
    [SerializeField]
    private WeaponRarity rarity = WeaponRarity.Common;
    [SerializeField]
    private float damageMultiplier = 1f;
    [SerializeField]
    private float fireRateMultiplier = 1f;
    [SerializeField]
    private int bonusMagazineCapacity;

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

    public float EffectiveDamage =>
        definition != null && definition.ShootConfig != null
            ? Mathf.Max(1f, Mathf.Round(definition.ShootConfig.BaseDamage * damageMultiplier * 10f) / 10f)
            : 0f;

    public float EffectiveFireRate =>
        definition != null && definition.ShootConfig != null
            ? Mathf.Max(0.02f, definition.ShootConfig.FireRate * fireRateMultiplier)
            : 0.25f;

    public int EffectiveMagazineSize =>
        definition != null && definition.ShootConfig != null
            ? Mathf.Max(1, definition.ShootConfig.MagazineSize + bonusMagazineCapacity)
            : 1;

    public int CurrentAmmo =>
        runtimeGun != null ? runtimeGun.CurrentAmmo : EffectiveMagazineSize;

    public int MaxAmmo =>
        runtimeGun != null ? runtimeGun.MaxAmmo : EffectiveMagazineSize;

    public bool IsReloading =>
        runtimeGun != null && runtimeGun.IsReloading;

    public WeaponInstance(GunScriptableObject definition)
        : this(definition, Guid.NewGuid().ToString("N"), WeaponRarity.Common, 1f, 1f, 0)
    {
    }

    public WeaponInstance(GunScriptableObject definition, string instanceId)
        : this(definition, instanceId, WeaponRarity.Common, 1f, 1f, 0)
    {
    }

    public WeaponInstance(
        GunScriptableObject definition,
        WeaponRarity rarity,
        float damageMultiplier,
        float fireRateMultiplier,
        int bonusMagazineCapacity)
        : this(
            definition,
            Guid.NewGuid().ToString("N"),
            rarity,
            damageMultiplier,
            fireRateMultiplier,
            bonusMagazineCapacity)
    {
    }

    public WeaponInstance(
        GunScriptableObject definition,
        string instanceId,
        WeaponRarity rarity,
        float damageMultiplier,
        float fireRateMultiplier,
        int bonusMagazineCapacity)
    {
        if (definition == null)
        {
            throw new ArgumentNullException(nameof(definition));
        }

        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("Instance ID cannot be null or whitespace.", nameof(instanceId));
        }

        this.definition = definition;
        this.instanceId = instanceId;
        this.rarity = rarity;
        this.damageMultiplier = Mathf.Max(0.1f, damageMultiplier);
        this.fireRateMultiplier = Mathf.Clamp(fireRateMultiplier, 0.2f, 3f);
        this.bonusMagazineCapacity = Mathf.Max(0, bonusMagazineCapacity);
    }

    /// <summary>
    /// Creates a new <see cref="WeaponInstance"/> with randomized rarity and stat rolls.
    /// </summary>
    public static WeaponInstance RollLoot(GunScriptableObject definition, WeaponRarity? forcedRarity = null)
    {
        if (definition == null)
        {
            throw new ArgumentNullException(nameof(definition));
        }

        WeaponRarity rolledRarity = forcedRarity ?? WeaponRarityUtility.RollRandomRarity();
        WeaponRarityUtility.GetStatRollRanges(
            rolledRarity,
            out float minDmg,
            out float maxDmg,
            out float minFr,
            out float maxFr,
            out int maxBonusMag);

        float dmgMult = Random.Range(minDmg, maxDmg);
        float frMult = Random.Range(minFr, maxFr);
        int bonusMag = Random.Range(0, maxBonusMag + 1);

        return new WeaponInstance(definition, rolledRarity, dmgMult, frMult, bonusMag);
    }

    /// <summary>
    /// Returns the runtime <see cref="GunScriptableObject"/> clone for this instance,
    /// creating it lazily with an isolated <see cref="ShootConfig"/> clone so rolled stats
    /// and ammo state never mutate the shared ScriptableObject asset.
    /// </summary>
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

    public void Spawn(Transform parent, MonoBehaviour activeMonoBehaviour)
    {
        GunScriptableObject gun = GetOrCreateRuntimeGun();
        if (gun != null)
        {
            gun.Spawn(parent, activeMonoBehaviour);
        }
    }

    public void SetActive(bool isActive)
    {
        if (runtimeGun != null)
        {
            runtimeGun.SetModelActive(isActive);
        }
    }

    public void Despawn()
    {
        if (runtimeGun != null)
        {
            runtimeGun.Despawn();
        }
    }

    /// <summary>
    /// Despawns the spawned model and destroys the cloned runtime ScriptableObjects.
    /// </summary>
    public void ReleaseRuntimeResources()
    {
        Despawn();

        if (clonedShootConfig != null)
        {
            DestroyUnityObject(clonedShootConfig);
            clonedShootConfig = null;
        }

        if (runtimeGun != null)
        {
            DestroyUnityObject(runtimeGun);
            runtimeGun = null;
        }
    }

    private static void DestroyUnityObject(Object obj)
    {
        if (obj == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Object.Destroy(obj);
        }
        else
        {
            Object.DestroyImmediate(obj);
        }
    }
}
