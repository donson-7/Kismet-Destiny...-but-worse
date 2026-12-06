using System;
using System.Collections.Generic;

/// <summary>
/// Manages stored <see cref="WeaponInstance"/> items, equipped loadout slots,
/// and the currently active equipped weapon.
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

    public WeaponInstance ActiveWeapon =>
        IsValidSlotIndex(ActiveSlotIndex) ? equippedSlots[ActiveSlotIndex] : null;

    public int EquippedCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < equippedSlots.Length; i++)
            {
                if (equippedSlots[i] != null)
                {
                    count++;
                }
            }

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
        if (equippedSlotCount < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(equippedSlotCount),
                "Equipped slot count must be at least 1.");
        }

        MaxCapacity = maxCapacity;
        equippedSlots = new WeaponInstance[equippedSlotCount];
    }

    public WeaponInstance AddWeapon(GunScriptableObject definition)
    {
        if (definition == null || IsFull)
        {
            return null;
        }

        WeaponInstance instance = new WeaponInstance(definition);
        return AddWeapon(instance) ? instance : null;
    }

    public bool AddWeapon(WeaponInstance instance)
    {
        if (instance == null || instance.Definition == null || IsFull)
        {
            return false;
        }

        if (Contains(instance) || GetById(instance.InstanceId) != null)
        {
            return false;
        }

        weapons.Add(instance);
        OnWeaponAdded?.Invoke(instance);
        return true;
    }

    public bool RemoveWeapon(WeaponInstance instance)
    {
        if (instance == null || !weapons.Contains(instance))
        {
            return false;
        }

        if (IsEquipped(instance))
        {
            Unequip(instance);
        }

        weapons.Remove(instance);
        OnWeaponRemoved?.Invoke(instance);
        return true;
    }

    public bool RemoveWeapon(string instanceId)
    {
        WeaponInstance instance = GetById(instanceId);
        return RemoveWeapon(instance);
    }

    public bool Contains(WeaponInstance instance)
    {
        return instance != null && weapons.Contains(instance);
    }

    public WeaponInstance GetById(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId))
        {
            return null;
        }

        for (int i = 0; i < weapons.Count; i++)
        {
            if (weapons[i].InstanceId == instanceId)
            {
                return weapons[i];
            }
        }

        return null;
    }

    public WeaponInstance FindFirstByType(GunType type)
    {
        for (int i = 0; i < weapons.Count; i++)
        {
            if (weapons[i].Type == type)
            {
                return weapons[i];
            }
        }

        return null;
    }

    public WeaponInstance FindFirstByDefinition(GunScriptableObject definition)
    {
        if (definition == null)
        {
            return null;
        }

        for (int i = 0; i < weapons.Count; i++)
        {
            if (weapons[i].Definition == definition)
            {
                return weapons[i];
            }
        }

        return null;
    }

    public WeaponInstance GetWeaponInSlot(int slotIndex)
    {
        return IsValidSlotIndex(slotIndex) ? equippedSlots[slotIndex] : null;
    }

    public int GetSlotIndex(WeaponInstance instance)
    {
        if (instance == null)
        {
            return -1;
        }

        for (int i = 0; i < equippedSlots.Length; i++)
        {
            if (equippedSlots[i] == instance)
            {
                return i;
            }
        }

        return -1;
    }

    public bool IsEquipped(WeaponInstance instance)
    {
        return GetSlotIndex(instance) != -1;
    }

    /// <summary>
    /// Equips an inventory weapon into the first available slot, or replaces the active slot if all slots are full.
    /// </summary>
    public bool Equip(WeaponInstance instance)
    {
        if (!Contains(instance))
        {
            return false;
        }

        int existingSlot = GetSlotIndex(instance);
        if (existingSlot != -1)
        {
            if (ActiveSlotIndex == -1)
            {
                SwitchToSlot(existingSlot);
            }

            return true;
        }

        int emptySlot = FindFirstEmptySlot();
        int targetSlot = emptySlot != -1
            ? emptySlot
            : (ActiveSlotIndex >= 0 ? ActiveSlotIndex : 0);

        return Equip(instance, targetSlot);
    }

    /// <summary>
    /// Equips an inventory weapon into a specific loadout slot.
    /// </summary>
    public bool Equip(WeaponInstance instance, int slotIndex)
    {
        if (!Contains(instance) || !IsValidSlotIndex(slotIndex))
        {
            return false;
        }

        int existingSlot = GetSlotIndex(instance);
        if (existingSlot == slotIndex)
        {
            if (ActiveSlotIndex == -1)
            {
                SwitchToSlot(slotIndex);
            }

            return true;
        }

        WeaponInstance previousActive = ActiveWeapon;
        bool wasActiveSlot = existingSlot != -1 && existingSlot == ActiveSlotIndex;

        if (existingSlot != -1)
        {
            equippedSlots[existingSlot] = null;
        }

        WeaponInstance displaced = equippedSlots[slotIndex];
        equippedSlots[slotIndex] = instance;

        if (ActiveSlotIndex == -1 || wasActiveSlot)
        {
            ActiveSlotIndex = slotIndex;
        }

        if (existingSlot != -1)
        {
            OnWeaponUnequipped?.Invoke(instance, existingSlot);
        }

        if (displaced != null)
        {
            OnWeaponUnequipped?.Invoke(displaced, slotIndex);
        }

        OnWeaponEquipped?.Invoke(instance, slotIndex);

        WeaponInstance newActive = ActiveWeapon;
        if (newActive != previousActive)
        {
            OnActiveWeaponChanged?.Invoke(previousActive, newActive);
        }

        return true;
    }

    public bool UnequipSlot(int slotIndex)
    {
        if (!IsValidSlotIndex(slotIndex) || equippedSlots[slotIndex] == null)
        {
            return false;
        }

        WeaponInstance removed = equippedSlots[slotIndex];
        bool wasActive = ActiveSlotIndex == slotIndex;
        equippedSlots[slotIndex] = null;

        OnWeaponUnequipped?.Invoke(removed, slotIndex);

        if (wasActive)
        {
            ActiveSlotIndex = FindFallbackOccupiedSlot(slotIndex);
            OnActiveWeaponChanged?.Invoke(removed, ActiveWeapon);
        }

        return true;
    }

    public bool Unequip(WeaponInstance instance)
    {
        int slotIndex = GetSlotIndex(instance);
        return slotIndex != -1 && UnequipSlot(slotIndex);
    }

    public bool SwitchToSlot(int slotIndex)
    {
        if (!IsValidSlotIndex(slotIndex) || equippedSlots[slotIndex] == null)
        {
            return false;
        }

        if (ActiveSlotIndex == slotIndex)
        {
            return true;
        }

        WeaponInstance previous = ActiveWeapon;
        ActiveSlotIndex = slotIndex;
        OnActiveWeaponChanged?.Invoke(previous, equippedSlots[slotIndex]);
        return true;
    }

    public bool SwitchNext()
    {
        return SwitchByOffset(1);
    }

    public bool SwitchPrevious()
    {
        return SwitchByOffset(-1);
    }

    private bool SwitchByOffset(int step)
    {
        int slotCount = equippedSlots.Length;
        if (slotCount == 0)
        {
            return false;
        }

        int start = ActiveSlotIndex;
        if (start < 0)
        {
            start = step > 0 ? -1 : 0;
        }

        for (int offset = 1; offset <= slotCount; offset++)
        {
            int candidate = ((start + (offset * step)) % slotCount + slotCount) % slotCount;
            if (equippedSlots[candidate] != null)
            {
                if (candidate == ActiveSlotIndex)
                {
                    return false;
                }

                return SwitchToSlot(candidate);
            }
        }

        return false;
    }

    private int FindFirstEmptySlot()
    {
        for (int i = 0; i < equippedSlots.Length; i++)
        {
            if (equippedSlots[i] == null)
            {
                return i;
            }
        }

        return -1;
    }

    private int FindFallbackOccupiedSlot(int clearedSlot)
    {
        int slotCount = equippedSlots.Length;
        for (int offset = 1; offset < slotCount; offset++)
        {
            int candidate = (clearedSlot + offset) % slotCount;
            if (equippedSlots[candidate] != null)
            {
                return candidate;
            }
        }

        return -1;
    }

    private bool IsValidSlotIndex(int slotIndex)
    {
        return slotIndex >= 0 && slotIndex < equippedSlots.Length;
    }
}
