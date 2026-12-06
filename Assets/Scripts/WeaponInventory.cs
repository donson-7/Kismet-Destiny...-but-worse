using System;
using System.Collections.Generic;

/// <summary>
/// Manages stored <see cref="WeaponInstance"/> items, equipped loadout slots, and active slot switching.
/// </summary>
public class WeaponInventory
{
    private readonly List<WeaponInstance> weapons = new List<WeaponInstance>();
    private readonly WeaponInstance[] equippedSlots;

    public IReadOnlyList<WeaponInstance> Weapons => weapons;
    public IReadOnlyList<WeaponInstance> EquippedSlots => equippedSlots;
    public int EquippedSlotCount => equippedSlots.Length;
    public int MaxCapacity { get; }
    public int ActiveSlotIndex { get; private set; } = -1;
    public bool IsFull => MaxCapacity > 0 && weapons.Count >= MaxCapacity;
    public WeaponInstance ActiveWeapon => IsValidSlot(ActiveSlotIndex) ? equippedSlots[ActiveSlotIndex] : null;

    public int EquippedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < equippedSlots.Length; i++) if (equippedSlots[i] != null) count++;
            return count;
        }
    }

    public event Action<WeaponInstance> OnWeaponAdded;
    public event Action<WeaponInstance> OnWeaponRemoved;
    public event Action<WeaponInstance, int> OnWeaponEquipped;
    public event Action<WeaponInstance, int> OnWeaponUnequipped;
    public event Action<WeaponInstance, WeaponInstance> OnActiveWeaponChanged;

    public WeaponInventory(int equippedSlotCount = 2, int maxCapacity = 0)
    {
        if (equippedSlotCount < 1) throw new ArgumentOutOfRangeException(nameof(equippedSlotCount));
        MaxCapacity = maxCapacity;
        equippedSlots = new WeaponInstance[equippedSlotCount];
    }

    public WeaponInstance AddWeapon(GunScriptableObject definition)
    {
        if (definition == null || IsFull) return null;
        WeaponInstance instance = new WeaponInstance(definition);
        return AddWeapon(instance) ? instance : null;
    }

    public bool AddWeapon(WeaponInstance instance)
    {
        if (instance == null || instance.Definition == null || IsFull || Contains(instance) || GetById(instance.InstanceId) != null)
            return false;

        weapons.Add(instance);
        OnWeaponAdded?.Invoke(instance);
        return true;
    }

    public bool RemoveWeapon(WeaponInstance instance)
    {
        if (instance == null || !weapons.Contains(instance)) return false;
        if (IsEquipped(instance)) Unequip(instance);
        weapons.Remove(instance);
        OnWeaponRemoved?.Invoke(instance);
        return true;
    }

    public bool RemoveWeapon(string instanceId) => RemoveWeapon(GetById(instanceId));
    public bool Contains(WeaponInstance instance) => instance != null && weapons.Contains(instance);
    public WeaponInstance GetById(string id) => string.IsNullOrEmpty(id) ? null : weapons.Find(w => w.InstanceId == id);
    public WeaponInstance FindFirstByType(GunType type) => weapons.Find(w => w.Type == type);
    public WeaponInstance FindFirstByDefinition(GunScriptableObject def) => def == null ? null : weapons.Find(w => w.Definition == def);
    public WeaponInstance GetWeaponInSlot(int slot) => IsValidSlot(slot) ? equippedSlots[slot] : null;
    public int GetSlotIndex(WeaponInstance instance) => instance == null ? -1 : Array.IndexOf(equippedSlots, instance);
    public bool IsEquipped(WeaponInstance instance) => GetSlotIndex(instance) != -1;

    public bool Equip(WeaponInstance instance)
    {
        if (!Contains(instance)) return false;
        int existing = GetSlotIndex(instance);
        if (existing != -1) { if (ActiveSlotIndex == -1) SwitchToSlot(existing); return true; }

        int empty = Array.IndexOf(equippedSlots, null);
        return Equip(instance, empty != -1 ? empty : Math.Max(0, ActiveSlotIndex));
    }

    public bool Equip(WeaponInstance instance, int slotIndex)
    {
        if (!Contains(instance) || !IsValidSlot(slotIndex)) return false;
        int existing = GetSlotIndex(instance);
        if (existing == slotIndex) { if (ActiveSlotIndex == -1) SwitchToSlot(slotIndex); return true; }

        WeaponInstance prevActive = ActiveWeapon;
        bool movingActive = existing != -1 && existing == ActiveSlotIndex;

        if (existing != -1) equippedSlots[existing] = null;
        WeaponInstance displaced = equippedSlots[slotIndex];
        equippedSlots[slotIndex] = instance;

        if (ActiveSlotIndex == -1 || movingActive) ActiveSlotIndex = slotIndex;

        if (existing != -1) OnWeaponUnequipped?.Invoke(instance, existing);
        if (displaced != null) OnWeaponUnequipped?.Invoke(displaced, slotIndex);
        OnWeaponEquipped?.Invoke(instance, slotIndex);
        if (ActiveWeapon != prevActive) OnActiveWeaponChanged?.Invoke(prevActive, ActiveWeapon);
        return true;
    }

    public bool UnequipSlot(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || equippedSlots[slotIndex] == null) return false;
        WeaponInstance removed = equippedSlots[slotIndex];
        bool wasActive = ActiveSlotIndex == slotIndex;
        equippedSlots[slotIndex] = null;

        OnWeaponUnequipped?.Invoke(removed, slotIndex);
        if (wasActive)
        {
            ActiveSlotIndex = FindNextOccupied(slotIndex, 1);
            OnActiveWeaponChanged?.Invoke(removed, ActiveWeapon);
        }
        return true;
    }

    public bool Unequip(WeaponInstance instance) => UnequipSlot(GetSlotIndex(instance));

    public bool SwitchToSlot(int slotIndex)
    {
        if (!IsValidSlot(slotIndex) || equippedSlots[slotIndex] == null) return false;
        if (ActiveSlotIndex == slotIndex) return true;

        WeaponInstance prev = ActiveWeapon;
        ActiveSlotIndex = slotIndex;
        OnActiveWeaponChanged?.Invoke(prev, equippedSlots[slotIndex]);
        return true;
    }

    public bool SwitchNext() => SwitchByStep(1);
    public bool SwitchPrevious() => SwitchByStep(-1);

    private bool SwitchByStep(int step)
    {
        int start = ActiveSlotIndex >= 0 ? ActiveSlotIndex : (step > 0 ? -1 : 0);
        int candidate = FindNextOccupied(start, step);
        return candidate != -1 && candidate != ActiveSlotIndex && SwitchToSlot(candidate);
    }

    private int FindNextOccupied(int start, int step)
    {
        int n = equippedSlots.Length;
        for (int i = 1; i <= n; i++)
        {
            int idx = ((start + i * step) % n + n) % n;
            if (equippedSlots[idx] != null) return idx;
        }
        return -1;
    }

    private bool IsValidSlot(int slot) => slot >= 0 && slot < equippedSlots.Length;
}
