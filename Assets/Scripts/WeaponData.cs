using UnityEngine;

[CreateAssetMenu(fileName = "New Weapon", menuName = "Weapons/Weapon Data")]
public class WeaponData : ScriptableObject
{
public string weaponName;
    public float damage;
    public float fireRate;
    public float range;

    public int magazineSize;
    public int startingReserveAmmo;
}

