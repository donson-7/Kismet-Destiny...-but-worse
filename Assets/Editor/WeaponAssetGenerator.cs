using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ensures Shotgun and WeaponCatalog assets exist using the Kenney Blaster models.
/// </summary>
[InitializeOnLoad]
public static class WeaponAssetGenerator
{
    private const string ShotgunGunPath = "Assets/Guns/Shotgun.asset";
    private const string CatalogPath = "Assets/Resources/WeaponCatalog.asset";

    static WeaponAssetGenerator()
    {
        EditorApplication.delayCall += EnsureAssetsIfMissing;
    }

    private static void EnsureAssetsIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (!File.Exists(ShotgunGunPath) || !File.Exists(CatalogPath))
        {
            GenerateMissingAssets();
        }
    }

    [MenuItem("Tools/Looter Shooter/Generate Shotgun Asset")]
    public static void GenerateMissingAssets()
    {
        EnsureFolder("Assets/Guns");
        EnsureFolder("Assets/Guns/Shoot");
        EnsureFolder("Assets/Guns/Trails");
        EnsureFolder("Assets/Prefabs");
        EnsureFolder("Assets/Resources");

        GunScriptableObject shotgun = EnsureWeaponAsset(
            gunPath: ShotgunGunPath,
            shootPath: "Assets/Guns/Shoot/ShotgunShootConfig.asset",
            trailPath: "Assets/Guns/Trails/ShotgunTrailConfig.asset",
            prefabPath: "Assets/Prefabs/Shotgun.prefab",
            modelPath: "Assets/kenney_blasterKit/Models/FBX format/blasterD.fbx",
            muzzleOffset: new Vector3(0f, 0.045f, -0.35f),
            gunType: GunType.Shotgun,
            displayName: "Scattershot",
            spawnPoint: new Vector3(0f, -0.42f, 1.0f),
            spread: new Vector3(0.11f, 0.08f, 0.11f),
            fireRate: 0.75f,
            baseDamage: 12f,
            magazineSize: 6,
            reloadDuration: 1.7f,
            pelletsPerShot: 8,
            recoilKick: 4.5f,
            trailDuration: 0.06f,
            missDistance: 65f);

        EnsureCatalog(shotgun);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static GunScriptableObject EnsureWeaponAsset(
        string gunPath,
        string shootPath,
        string trailPath,
        string prefabPath,
        string modelPath,
        Vector3 muzzleOffset,
        GunType gunType,
        string displayName,
        Vector3 spawnPoint,
        Vector3 spread,
        float fireRate,
        float baseDamage,
        int magazineSize,
        float reloadDuration,
        int pelletsPerShot,
        float recoilKick,
        float trailDuration,
        float missDistance)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            prefab = CreateWeaponPrefab(prefabPath, modelPath, muzzleOffset, displayName);
        }

        ShootConfig shootConfig = AssetDatabase.LoadAssetAtPath<ShootConfig>(shootPath);
        if (shootConfig == null)
        {
            shootConfig = ScriptableObject.CreateInstance<ShootConfig>();
            shootConfig.HitMask = 1;
            shootConfig.Spread = spread;
            shootConfig.FireRate = fireRate;
            shootConfig.BaseDamage = baseDamage;
            shootConfig.MagazineSize = magazineSize;
            shootConfig.ReloadDuration = reloadDuration;
            shootConfig.PelletsPerShot = pelletsPerShot;
            shootConfig.RecoilKick = recoilKick;
            AssetDatabase.CreateAsset(shootConfig, shootPath);
        }

        TrailConfig trailConfig = AssetDatabase.LoadAssetAtPath<TrailConfig>(trailPath);
        if (trailConfig == null)
        {
            TrailConfig referenceTrail = AssetDatabase.LoadAssetAtPath<TrailConfig>("Assets/Guns/Trails/HandCannonTrailConfig.asset");
            trailConfig = referenceTrail != null
                ? Object.Instantiate(referenceTrail)
                : ScriptableObject.CreateInstance<TrailConfig>();
            trailConfig.Duration = trailDuration;
            trailConfig.MissDistance = missDistance;
            AssetDatabase.CreateAsset(trailConfig, trailPath);
        }

        GunScriptableObject gun = AssetDatabase.LoadAssetAtPath<GunScriptableObject>(gunPath);
        if (gun == null)
        {
            gun = ScriptableObject.CreateInstance<GunScriptableObject>();
            gun.Type = gunType;
            gun.Name = displayName;
            gun.ModelPrefab = prefab;
            gun.SpawnPoint = spawnPoint;
            gun.SpawnRotation = new Vector3(0f, 180f, 0f);
            gun.ShootConfig = shootConfig;
            gun.TrailConfig = trailConfig;
            AssetDatabase.CreateAsset(gun, gunPath);
        }

        return gun;
    }

    private static GameObject CreateWeaponPrefab(string prefabPath, string modelPath, Vector3 muzzleOffset, string name)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (modelAsset == null)
        {
            Debug.LogWarning($"WeaponAssetGenerator could not find model at {modelPath}");
            return null;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        instance.name = name;
        instance.transform.localScale = Vector3.one * 1.9f;
        instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        GameObject muzzlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/MuzzleFlash01 Variant.prefab");
        if (muzzlePrefab != null)
        {
            GameObject muzzle = (GameObject)PrefabUtility.InstantiatePrefab(muzzlePrefab, instance.transform);
            muzzle.transform.localPosition = muzzleOffset;
            muzzle.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }
        else
        {
            GameObject fallbackMuzzle = new GameObject("Muzzle");
            fallbackMuzzle.transform.SetParent(instance.transform, false);
            fallbackMuzzle.transform.localPosition = muzzleOffset;
            fallbackMuzzle.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            fallbackMuzzle.AddComponent<ParticleSystem>();
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);
        return saved;
    }

    private static void EnsureCatalog(GunScriptableObject shotgun)
    {
        WeaponCatalog catalog = AssetDatabase.LoadAssetAtPath<WeaponCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<WeaponCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        GunScriptableObject handCannon = AssetDatabase.LoadAssetAtPath<GunScriptableObject>("Assets/Guns/HandCannon.asset");
        GunScriptableObject rifle = AssetDatabase.LoadAssetAtPath<GunScriptableObject>("Assets/Guns/Rifle.asset");

        catalog.Weapons = new List<GunScriptableObject>();
        if (handCannon != null) catalog.Weapons.Add(handCannon);
        if (rifle != null) catalog.Weapons.Add(rifle);
        if (shotgun != null) catalog.Weapons.Add(shotgun);

        EditorUtility.SetDirty(catalog);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
        string folderName = Path.GetFileName(path);
        if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName))
        {
            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
