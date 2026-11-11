using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace LittleAcre;

/// <summary>A stack of items in a slot. Serialized as-is into the save file.</summary>
public class ItemStack
{
    public string Id { get; set; }
    public int Count { get; set; }
    public ItemStack() { }
    public ItemStack(string id, int count) { Id = id; Count = count; }
    [JsonIgnore] public ItemDef Def => Db.Item(Id);
    public ItemStack Clone() => new(Id, Count);
}

/// <summary>
/// Fixed-size slot container used for the player inventory and chests.
/// (Port of the Unity ItemContainer, with the "empty stack never clears" and
/// "full inventory silently deletes items" bugs fixed: Add returns the leftover.)
/// </summary>
public class Inventory
{
    public readonly ItemStack[] Slots;
    public event Action Changed;

    public Inventory(int size) { Slots = new ItemStack[size]; }
    public int Size => Slots.Length;

    public void NotifyChanged() => Changed?.Invoke();

    /// <summary>Adds items, filling existing stacks first. Returns how many did NOT fit.</summary>
    public int Add(string id, int count = 1)
    {
        var def = Db.Item(id);
        if (def == null || count <= 0) return count;
        if (def.Stackable)
        {
            for (int i = 0; i < Slots.Length && count > 0; i++)
            {
                var s = Slots[i];
                if (s != null && s.Id == id && s.Count < def.MaxStack)
                {
                    int n = Math.Min(count, def.MaxStack - s.Count);
                    s.Count += n; count -= n;
                }
            }
        }
        for (int i = 0; i < Slots.Length && count > 0; i++)
        {
            if (Slots[i] == null)
            {
                int n = Math.Min(count, def.MaxStack);
                Slots[i] = new ItemStack(id, n); count -= n;
            }
        }
        NotifyChanged();
        return count;
    }

    public bool CanAdd(string id, int count = 1)
    {
        var def = Db.Item(id);
        if (def == null) return false;
        int room = 0;
        foreach (var s in Slots)
        {
            if (s == null) room += def.MaxStack;
            else if (s.Id == id && def.Stackable) room += def.MaxStack - s.Count;
            if (room >= count) return true;
        }
        return false;
    }

    public int CountOf(string id)
    {
        int n = 0;
        foreach (var s in Slots) if (s != null && s.Id == id) n += s.Count;
        return n;
    }

    /// <summary>Removes exactly <paramref name="count"/> items or nothing at all.</summary>
    public bool Remove(string id, int count = 1)
    {
        if (CountOf(id) < count) return false;
        for (int i = Slots.Length - 1; i >= 0 && count > 0; i--)
        {
            var s = Slots[i];
            if (s == null || s.Id != id) continue;
            int n = Math.Min(count, s.Count);
            s.Count -= n; count -= n;
            if (s.Count <= 0) Slots[i] = null;
        }
        NotifyChanged();
        return true;
    }

    /// <summary>Removes items from a specific slot (used when a held tool/seed is consumed).</summary>
    public void RemoveFromSlot(int index, int count = 1)
    {
        var s = Slots[index];
        if (s == null) return;
        s.Count -= count;
        if (s.Count <= 0) Slots[index] = null;
        NotifyChanged();
    }

    public bool IsEmpty()
    {
        foreach (var s in Slots) if (s != null) return false;
        return true;
    }

    public List<ItemStack> ToList()
    {
        var list = new List<ItemStack>();
        foreach (var s in Slots) list.Add(s?.Clone());
        return list;
    }

    public void FromList(List<ItemStack> list)
    {
        for (int i = 0; i < Slots.Length; i++)
        {
            var s = list != null && i < list.Count ? list[i] : null;
            Slots[i] = s != null && s.Count > 0 && Db.Item(s.Id) != null ? s.Clone() : null;
        }
        NotifyChanged();
    }
}
