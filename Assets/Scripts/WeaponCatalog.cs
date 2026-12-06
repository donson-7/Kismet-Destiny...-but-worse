using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime-loadable catalog of weapon templates for loot pools, spawners, and HUD testing.
/// </summary>
[CreateAssetMenu(fileName = "WeaponCatalog", menuName = "Guns/Weapon Catalog")]
public class WeaponCatalog : ScriptableObject
{
    public List<GunScriptableObject> Weapons = new List<GunScriptableObject>();
}
