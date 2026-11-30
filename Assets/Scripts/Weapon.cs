using UnityEngine;

public abstract class Weapon : MonoBehaviour
{
    [Header("Weapon Data")]
    public WeaponData weaponData;

    [Header("Weapon Information")]
    public string weaponName;

    [Header("Weapon Stats")]
    public float damage = 25f;
    public float fireRate = 5f;
    public float range = 100f;

    [Header("Ammo")]
    public int magazineSize = 30;
    public int currentAmmo;
    public int reserveAmmo = 120;

    protected float nextFireTime;
    protected bool isReloading;

    protected virtual void Awake()
    {
        ApplyWeaponData();
        currentAmmo = magazineSize;
    }

    protected virtual void OnValidate()
    {
        if (weaponData != null)
            ApplyWeaponData();
    }

    public virtual void ApplyWeaponData()
    {
        if (weaponData == null)
            return;

        weaponName = weaponData.weaponName;
        damage = weaponData.damage;
        fireRate = weaponData.fireRate;
        range = weaponData.range;
        magazineSize = weaponData.magazineSize;
        reserveAmmo = weaponData.startingReserveAmmo;

        if (currentAmmo > magazineSize)
            currentAmmo = magazineSize;
    }

    public virtual void TryShoot()
    {
        if (isReloading) return;
        if (currentAmmo <= 0) return;
        if (Time.time < nextFireTime) return;

        nextFireTime = Time.time + (1f / fireRate);

        currentAmmo--;

        Fire();
    }

    protected abstract void Fire();

    public virtual void Reload()
    {
        if (isReloading) return;
        if (currentAmmo >= magazineSize) return;
        if (reserveAmmo <= 0) return;

        int ammoNeeded = magazineSize - currentAmmo;
        int ammoToReload = Mathf.Min(ammoNeeded, reserveAmmo);

        currentAmmo += ammoToReload;
        reserveAmmo -= ammoToReload;
    }
}

