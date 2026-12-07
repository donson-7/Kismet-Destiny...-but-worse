using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class WeaponInventoryTests
{
    private readonly List<Object> createdObjects = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                Object.DestroyImmediate(createdObjects[i]);
            }
        }

        createdObjects.Clear();
    }

    [Test]
    public void AddWeapon_AllowsMultipleInstancesOfSameDefinition()
    {
        GunScriptableObject handCannon = CreateTestGun("HandCannon", GunType.HandCannon);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 2, maxCapacity: 10);

        WeaponInstance first = inventory.AddWeapon(handCannon);
        WeaponInstance second = inventory.AddWeapon(handCannon);

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.AreNotSame(first, second);
        Assert.AreNotEqual(first.InstanceId, second.InstanceId);
        Assert.AreEqual(2, inventory.Weapons.Count);
        Assert.AreSame(handCannon, first.Definition);
        Assert.AreSame(handCannon, second.Definition);
    }

    [Test]
    public void AddWeapon_RespectsMaxCapacity()
    {
        GunScriptableObject gun = CreateTestGun("Rifle", GunType.Rifle);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 2, maxCapacity: 2);

        Assert.IsNotNull(inventory.AddWeapon(gun));
        Assert.IsNotNull(inventory.AddWeapon(gun));
        Assert.IsTrue(inventory.IsFull);
        Assert.IsNull(inventory.AddWeapon(gun));
        Assert.AreEqual(2, inventory.Weapons.Count);
    }

    [Test]
    public void EquipAndUnequip_KeepsWeaponStoredInInventory()
    {
        GunScriptableObject rifle = CreateTestGun("Rifle", GunType.Rifle);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 2);
        WeaponInstance instance = inventory.AddWeapon(rifle);

        bool equipped = inventory.Equip(instance, 0);

        Assert.IsTrue(equipped);
        Assert.IsTrue(inventory.IsEquipped(instance));
        Assert.AreEqual(0, inventory.ActiveSlotIndex);
        Assert.AreSame(instance, inventory.ActiveWeapon);

        bool unequipped = inventory.UnequipSlot(0);

        Assert.IsTrue(unequipped);
        Assert.IsFalse(inventory.IsEquipped(instance));
        Assert.AreEqual(-1, inventory.ActiveSlotIndex);
        Assert.IsNull(inventory.ActiveWeapon);
        Assert.IsTrue(inventory.Contains(instance));
        Assert.AreEqual(1, inventory.Weapons.Count);
    }

    [Test]
    public void Equip_RejectsWeaponNotInInventory()
    {
        GunScriptableObject gun = CreateTestGun("Shotgun", GunType.Shotgun);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 2);
        WeaponInstance foreign = new WeaponInstance(gun);

        Assert.IsFalse(inventory.Equip(foreign, 0));
        Assert.AreEqual(0, inventory.EquippedCount);
    }

    [Test]
    public void Equip_MovingActiveWeaponToOccupiedSlotDisplacesOtherAndPreservesActive()
    {
        GunScriptableObject gunA = CreateTestGun("HandCannon", GunType.HandCannon);
        GunScriptableObject gunB = CreateTestGun("Rifle", GunType.Rifle);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 2);

        WeaponInstance a = inventory.AddWeapon(gunA);
        WeaponInstance b = inventory.AddWeapon(gunB);
        inventory.Equip(a, 0);
        inventory.Equip(b, 1);

        Assert.AreSame(a, inventory.ActiveWeapon);

        bool moved = inventory.Equip(a, 1);

        Assert.IsTrue(moved);
        Assert.IsNull(inventory.GetWeaponInSlot(0));
        Assert.AreSame(a, inventory.GetWeaponInSlot(1));
        Assert.IsFalse(inventory.IsEquipped(b));
        Assert.IsTrue(inventory.Contains(b));
        Assert.AreEqual(1, inventory.ActiveSlotIndex);
        Assert.AreSame(a, inventory.ActiveWeapon);
    }

    [Test]
    public void UnequipActiveSlot_FallsBackToRemainingEquippedWeapon()
    {
        GunScriptableObject gunA = CreateTestGun("HandCannon", GunType.HandCannon);
        GunScriptableObject gunB = CreateTestGun("Rifle", GunType.Rifle);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 3);

        WeaponInstance a = inventory.AddWeapon(gunA);
        WeaponInstance b = inventory.AddWeapon(gunB);
        inventory.Equip(a, 0);
        inventory.Equip(b, 2);

        Assert.AreEqual(0, inventory.ActiveSlotIndex);

        inventory.UnequipSlot(0);

        Assert.AreEqual(2, inventory.ActiveSlotIndex);
        Assert.AreSame(b, inventory.ActiveWeapon);
    }

    [Test]
    public void SwitchNextAndPrevious_SkipsEmptySlotsAndWrapsAround()
    {
        GunScriptableObject gunA = CreateTestGun("HandCannon", GunType.HandCannon);
        GunScriptableObject gunB = CreateTestGun("Sniper", GunType.Sniper);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 3);

        WeaponInstance a = inventory.AddWeapon(gunA);
        WeaponInstance b = inventory.AddWeapon(gunB);
        inventory.Equip(a, 0);
        inventory.Equip(b, 2); // slot 1 intentionally empty

        Assert.AreEqual(0, inventory.ActiveSlotIndex);

        Assert.IsTrue(inventory.SwitchNext());
        Assert.AreEqual(2, inventory.ActiveSlotIndex);
        Assert.AreSame(b, inventory.ActiveWeapon);

        Assert.IsTrue(inventory.SwitchNext());
        Assert.AreEqual(0, inventory.ActiveSlotIndex);
        Assert.AreSame(a, inventory.ActiveWeapon);

        Assert.IsTrue(inventory.SwitchPrevious());
        Assert.AreEqual(2, inventory.ActiveSlotIndex);
        Assert.AreSame(b, inventory.ActiveWeapon);
    }

    [Test]
    public void SwitchNext_ReturnsFalseWhenZeroOrOneWeaponEquipped()
    {
        GunScriptableObject gun = CreateTestGun("Rifle", GunType.Rifle);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 2);

        Assert.IsFalse(inventory.SwitchNext());
        Assert.IsFalse(inventory.SwitchPrevious());

        WeaponInstance a = inventory.AddWeapon(gun);
        inventory.Equip(a, 0);

        Assert.IsFalse(inventory.SwitchNext());
        Assert.IsFalse(inventory.SwitchPrevious());
        Assert.AreEqual(0, inventory.ActiveSlotIndex);
    }

    [Test]
    public void RemoveWeapon_UnequipsAndRemovesFromStorage()
    {
        GunScriptableObject gun = CreateTestGun("Rifle", GunType.Rifle);
        WeaponInventory inventory = new WeaponInventory(equippedSlotCount: 2);
        WeaponInstance instance = inventory.AddWeapon(gun);
        inventory.Equip(instance, 0);

        bool removed = inventory.RemoveWeapon(instance.InstanceId);

        Assert.IsTrue(removed);
        Assert.IsFalse(inventory.Contains(instance));
        Assert.IsFalse(inventory.IsEquipped(instance));
        Assert.AreEqual(-1, inventory.ActiveSlotIndex);
        Assert.IsNull(inventory.ActiveWeapon);
        Assert.AreEqual(0, inventory.Weapons.Count);
    }

    [Test]
    public void PlayerGunSelector_IntegratesEquipSwitchAndUnequipWithSpawnedModels()
    {
        GunScriptableObject handCannon = CreateTestGun("HandCannon", GunType.HandCannon);
        GunScriptableObject rifle = CreateTestGun("Rifle", GunType.Rifle);

        GameObject playerObj = Track(new GameObject("Player"));
        GameObject gunParentObj = Track(new GameObject("GunParent"));
        PlayerGunSelector selector = playerObj.AddComponent<PlayerGunSelector>();

        SetPrivateField(selector, "Gun", GunType.HandCannon);
        SetPrivateField(selector, "GunParent", gunParentObj.transform);
        SetPrivateField(selector, "Guns", new List<GunScriptableObject> { handCannon, rifle });
        SetPrivateField(selector, "EquippedSlotCount", 3);
        SetPrivateField(selector, "EnableCanvasHUD", false);
        SetPrivateField(selector, "EnablePlayerHealth", false);

        InvokePrivateMethod(selector, "Start");

        Assert.AreEqual(2, selector.Inventory.Weapons.Count);
        Assert.AreEqual(2, selector.Inventory.EquippedCount);
        Assert.IsNotNull(selector.ActiveGun);
        Assert.AreEqual(GunType.HandCannon, selector.ActiveGun.Type);
        Assert.IsTrue(selector.ActiveGun.IsSpawned);
        Assert.IsTrue(selector.ActiveGun.IsModelActive);

        WeaponInstance firstInstance = selector.ActiveWeaponInstance;
        Assert.IsTrue(selector.SwitchNextWeapon());
        Assert.AreEqual(GunType.Rifle, selector.ActiveGun.Type);
        Assert.IsTrue(selector.ActiveGun.IsSpawned);
        Assert.IsTrue(selector.ActiveGun.IsModelActive);
        Assert.IsFalse(firstInstance.RuntimeGun.IsModelActive);

        WeaponInstance rifleInstance = selector.ActiveWeaponInstance;
        Assert.IsTrue(selector.UnequipWeapon(rifleInstance));
        Assert.IsFalse(rifleInstance.IsSpawned);
        Assert.IsTrue(selector.Inventory.Contains(rifleInstance));
        Assert.AreSame(firstInstance, selector.ActiveWeaponInstance);
        Assert.IsTrue(firstInstance.RuntimeGun.IsModelActive);

        // Cleanup runtime clones created during test
        InvokePrivateMethod(selector, "OnDestroy");
    }

    [Test]
    public void WeaponInstance_RolledStatsIsolateRuntimeShootConfigFromAsset()
    {
        GunScriptableObject assetGun = CreateTestGun("HandCannon", GunType.HandCannon);
        assetGun.ShootConfig.BaseDamage = 20f;
        assetGun.ShootConfig.FireRate = 0.5f;
        assetGun.ShootConfig.MagazineSize = 10;

        WeaponInstance common = new WeaponInstance(assetGun, WeaponRarity.Common, 1.0f, 1.0f, 0);
        WeaponInstance legendary = new WeaponInstance(assetGun, WeaponRarity.Legendary, 2.0f, 0.7f, 6);

        GunScriptableObject commonRuntime = common.GetOrCreateRuntimeGun();
        GunScriptableObject legendaryRuntime = legendary.GetOrCreateRuntimeGun();

        Assert.AreNotSame(assetGun.ShootConfig, commonRuntime.ShootConfig);
        Assert.AreNotSame(assetGun.ShootConfig, legendaryRuntime.ShootConfig);
        Assert.AreEqual(20f, assetGun.ShootConfig.BaseDamage, 0.01f);
        Assert.AreEqual(40f, legendaryRuntime.ShootConfig.BaseDamage, 0.01f);
        Assert.AreEqual(0.35f, legendaryRuntime.ShootConfig.FireRate, 0.01f);
        Assert.AreEqual(16, legendaryRuntime.MaxAmmo);
        Assert.AreEqual(10, commonRuntime.MaxAmmo);

        common.ReleaseRuntimeResources();
        legendary.ReleaseRuntimeResources();
    }

    [Test]
    public void Health_TakesDamageFiresEventsAndDies()
    {
        GameObject targetObj = Track(new GameObject("Dummy"));
        Health health = targetObj.AddComponent<Health>();
        InvokePrivateMethod(health, "Awake");

        bool died = false;
        float lastReported = -1f;
        health.OnHealthChanged += (cur, max) => lastReported = cur;
        health.OnDied += () => died = true;

        health.TakeDamage(40f, Vector3.zero, Vector3.forward);
        Assert.IsFalse(health.IsDead);
        Assert.AreEqual(60f, health.CurrentHealth, 0.01f);
        Assert.AreEqual(60f, lastReported, 0.01f);

        health.Heal(25f);
        Assert.AreEqual(85f, health.CurrentHealth, 0.01f);
        Assert.AreEqual(85f, lastReported, 0.01f);

        health.TakeDamage(100f, Vector3.zero, Vector3.forward);
        Assert.IsTrue(health.IsDead);
        Assert.IsTrue(died);
        Assert.AreEqual(0f, health.CurrentHealth, 0.01f);

        health.ResetHealth(150f);
        Assert.IsFalse(health.IsDead);
        Assert.AreEqual(150f, health.CurrentHealth, 0.01f);
    }

    [Test]
    public void PickupAndDrop_TransfersWeaponInstanceToAndFromInventory()
    {
        GunScriptableObject rifle = CreateTestGun("Rifle", GunType.Rifle);

        GameObject playerObj = Track(new GameObject("Player"));
        GameObject gunParentObj = Track(new GameObject("GunParent"));
        PlayerGunSelector selector = playerObj.AddComponent<PlayerGunSelector>();
        SetPrivateField(selector, "GunParent", gunParentObj.transform);
        SetPrivateField(selector, "EquippedSlotCount", 2);
        SetPrivateField(selector, "EnableCanvasHUD", false);
        SetPrivateField(selector, "EnablePlayerHealth", false);
        InvokePrivateMethod(selector, "Start");

        WeaponInstance loot = WeaponInstance.RollLoot(rifle, WeaponRarity.Epic);
        WeaponPickup pickup = WeaponPickup.SpawnDrop(loot, Vector3.zero);
        Track(pickup.gameObject);

        Assert.IsTrue(pickup.TryCollect(selector));
        Assert.AreEqual(1, selector.Inventory.Weapons.Count);
        Assert.AreSame(loot, selector.ActiveWeaponInstance);

        WeaponPickup dropped = selector.DropWeapon(loot);
        Assert.IsNotNull(dropped);
        Track(dropped.gameObject);
        Assert.AreEqual(0, selector.Inventory.Weapons.Count);
        Assert.IsNull(selector.ActiveWeaponInstance);
        Assert.AreSame(loot, dropped.WeaponInstance);

        InvokePrivateMethod(selector, "OnDestroy");
    }

    [Test]
    public void GunScriptableObject_PreservesMultiPelletConfigOnClone()
    {
        GunScriptableObject shotgun = CreateTestGun("Scattershot", GunType.Shotgun);
        shotgun.ShootConfig.PelletsPerShot = 8;
        shotgun.ShootConfig.BaseDamage = 12f;

        WeaponInstance instance = WeaponInstance.RollLoot(shotgun, WeaponRarity.Rare);
        GunScriptableObject runtime = instance.GetOrCreateRuntimeGun();

        Assert.AreEqual(8, runtime.ShootConfig.PelletsPerShot);
        Assert.GreaterOrEqual(runtime.ShootConfig.BaseDamage, 15f);

        instance.ReleaseRuntimeResources();
    }

    [Test]
    public void ShootConfig_DamageFalloffScalesDamageByDistance()
    {
        ShootConfig config = Track(ScriptableObject.CreateInstance<ShootConfig>());
        config.BaseDamage = 100f;
        config.FalloffStartDistance = 10f;
        config.FalloffEndDistance = 30f;
        config.MinFalloffMultiplier = 0.3f;

        Assert.AreEqual(100f, config.GetDamageAtDistance(5f), 0.01f);
        Assert.AreEqual(100f, config.GetDamageAtDistance(10f), 0.01f);
        Assert.AreEqual(65f, config.GetDamageAtDistance(20f), 0.01f);
        Assert.AreEqual(30f, config.GetDamageAtDistance(30f), 0.01f);
        Assert.AreEqual(30f, config.GetDamageAtDistance(60f), 0.01f);
    }

    private GunScriptableObject CreateTestGun(string gunName, GunType gunType)
    {
        GunScriptableObject gun = Track(ScriptableObject.CreateInstance<GunScriptableObject>());
        gun.Name = gunName;
        gun.Type = gunType;

        GameObject prefab = Track(new GameObject($"{gunName}_Prefab"));
        prefab.AddComponent<ParticleSystem>();
        gun.ModelPrefab = prefab;

        ShootConfig shootConfig = Track(ScriptableObject.CreateInstance<ShootConfig>());
        TrailConfig trailConfig = Track(ScriptableObject.CreateInstance<TrailConfig>());
        gun.ShootConfig = shootConfig;
        gun.TrailConfig = trailConfig;

        return gun;
    }

    private T Track<T>(T obj) where T : Object
    {
        createdObjects.Add(obj);
        return obj;
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}.");
        field.SetValue(target, value);
    }

    private static void InvokePrivateMethod(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, $"Method '{methodName}' not found on {target.GetType().Name}.");
        method.Invoke(target, null);
    }
}
