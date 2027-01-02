using System.Collections.Generic;

namespace WorldboxAccessories
{
    internal enum AccessoryEvent
    {
        AttackTarget,
        BeforeDeath,
        Death,
        GetHit,
        Heal,
        SpecialEffect,
        LevelUp,
        Kill
    }

    /// <summary>
    /// 佩戴者内部组件：槽位占用、槽位加成、周期计时与分发缓存。
    /// 首次佩戴时延迟创建。
    /// </summary>
    internal sealed class AccessoryComponent
    {
        internal readonly Actor actor;

        private readonly Dictionary<string, SortedDictionary<int, Accessory>> _slots =
            new Dictionary<string, SortedDictionary<int, Accessory>>();

        private readonly Dictionary<string, Dictionary<string, int>> _bonusSlots =
            new Dictionary<string, Dictionary<string, int>>();

        private readonly Dictionary<AccessoryEvent, List<Accessory>> _cache =
            new Dictionary<AccessoryEvent, List<Accessory>>();

        internal readonly List<SealedAccessory> sealed_list = new List<SealedAccessory>();

        private int _cacheVersion = -1;

        internal double next_periodic_time;

        // 只在原人物的 die 调用期间保留；嵌套销毁不能覆盖攻击者或提前转交饰品。
        internal sealed class DeathContext
        {
            internal long actorId;
            internal BaseSimObject killer;
            internal bool confirmed;
        }

        internal DeathContext death;

        internal AccessoryComponent(Actor pActor)
        {
            actor = pActor;
        }

        internal SortedDictionary<int, Accessory> GetSlotMap(string typeId)
        {
            if (string.IsNullOrEmpty(typeId))
            {
                return null;
            }

            _slots.TryGetValue(typeId, out SortedDictionary<int, Accessory> map);
            return map;
        }

        private SortedDictionary<int, Accessory> GetOrCreateSlotMap(string typeId)
        {
            if (!_slots.TryGetValue(typeId, out SortedDictionary<int, Accessory> map))
            {
                map = new SortedDictionary<int, Accessory>();
                _slots[typeId] = map;
            }

            return map;
        }

        internal int GetMaxSlots(string typeId)
        {
            return GetMaxSlots(actor, typeId, this);
        }

        internal static int GetMaxSlots(Actor actor, string typeId, AccessoryComponent comp)
        {
            AccessoryTypeAsset type = AccessoryTypeAssetLibrary.instance.get(typeId);
            if (type == null)
            {
                return 0;
            }

            // 只读原版已合并属性，不从查询发起 updateStats，避免同类饰品加槽时重入。
            double total = System.Math.Max(0, type.default_slots);
            total += comp?.SumBonuses(typeId) ?? 0;
            string statId = type.slot_stat_id;
            if (statId != null && actor?.stats != null)
            {
                float bonus = actor.stats.get(statId);
                if (!float.IsNaN(bonus) && !float.IsInfinity(bonus))
                {
                    total += System.Math.Truncate(bonus);
                }
            }
            return total <= 0 ? 0 : total >= int.MaxValue ? int.MaxValue : (int)total;
        }

        internal int GetUsedSlots(string typeId)
        {
            SortedDictionary<int, Accessory> map = GetSlotMap(typeId);
            return map != null ? map.Count : 0;
        }

        internal Accessory GetAt(string typeId, int slot)
        {
            SortedDictionary<int, Accessory> map = GetSlotMap(typeId);
            if (map != null && map.TryGetValue(slot, out Accessory acc))
            {
                return acc;
            }

            return null;
        }

        internal int FindFreeSlot(string typeId)
        {
            int max = GetMaxSlots(typeId);
            if (max <= 0)
            {
                return -1;
            }

            SortedDictionary<int, Accessory> map = GetSlotMap(typeId);
            for (int i = 0; i < max; i++)
            {
                if (map == null || !map.ContainsKey(i))
                {
                    return i;
                }
            }

            return -1;
        }

        internal bool Place(Accessory accessory)
        {
            if (accessory == null)
            {
                return false;
            }

            SortedDictionary<int, Accessory> map = GetOrCreateSlotMap(accessory.type_id);
            if (map.ContainsKey(accessory.slot))
            {
                return false;
            }

            map[accessory.slot] = accessory;
            AccessoryPersistence.NoteReference(accessory.asset.id);
            InvalidateCache();
            return true;
        }

        internal bool Owns(Accessory accessory)
        {
            return accessory.is_equipped && ReferenceEquals(accessory.wearer, actor)
                && ReferenceEquals(AccessoryRuntime.GetComponentRaw(actor, false), this) && Contains(accessory);
        }

        internal bool Contains(Accessory accessory)
        {
            if (accessory == null)
            {
                return false;
            }

            SortedDictionary<int, Accessory> map = GetSlotMap(accessory.type_id);
            return map != null
                && map.TryGetValue(accessory.slot, out Accessory current)
                && ReferenceEquals(current, accessory);
        }

        internal bool Remove(Accessory accessory, string placedType = null)
        {
            if (accessory == null)
            {
                return false;
            }

            SortedDictionary<int, Accessory> map = GetSlotMap(placedType ?? accessory.type_id);
            if (map == null || !map.TryGetValue(accessory.slot, out Accessory current) || !ReferenceEquals(current, accessory))
            {
                return false;
            }

            map.Remove(accessory.slot);
            InvalidateCache();
            return true;
        }

        internal List<Accessory> AllAccessories()
        {
            List<Accessory> result = new List<Accessory>();
            foreach (SortedDictionary<int, Accessory> map in _slots.Values)
            {
                result.AddRange(map.Values);
            }

            result.Sort((a, b) => a.uid.CompareTo(b.uid));
            return result;
        }

        internal List<Accessory> GetByType(string typeId)
        {
            SortedDictionary<int, Accessory> map = GetSlotMap(typeId);
            if (map == null)
            {
                return new List<Accessory>();
            }

            return new List<Accessory>(map.Values);
        }

        internal Accessory FindByAsset(string assetId)
        {
            if (string.IsNullOrEmpty(assetId))
            {
                return null;
            }

            List<Accessory> all = AllAccessories();
            for (int i = 0; i < all.Count; i++)
            {
                AccessoryAsset asset = all[i].asset;
                if (asset != null && asset.id == assetId)
                {
                    return all[i];
                }
            }

            return null;
        }

        // 每帧复用按 uid 排序的佩戴快照；开关从定义实时读取，不缓存开关值。
        private List<Accessory> _renderSnapshot;
        internal IReadOnlyList<Accessory> RenderSnapshot => _renderSnapshot ??= AllAccessories();

        internal void InvalidateCache()
        {
            _renderSnapshot = null;
            next_periodic_time = 0;
            _cache.Clear();
            _cacheVersion = -1;
        }

        internal List<Accessory> GetEventList(AccessoryEvent ev)
        {
            int version = AccessoryRuntime.DefinitionVersion;
            if (version != _cacheVersion)
            {
                _cache.Clear();
                _cacheVersion = version;
            }

            if (_cache.TryGetValue(ev, out List<Accessory> cached))
            {
                return cached;
            }

            return _cache[ev] = BuildEventList(ev);
        }

        // 只在缓存失效时新建快照，不重排正在分发的列表，也不改变 AllAccessories 的顺序。
        private List<Accessory> BuildEventList(AccessoryEvent ev)
        {
            List<Accessory> list = new List<Accessory>();
            foreach (SortedDictionary<int, Accessory> map in _slots.Values)
            {
                foreach (Accessory acc in map.Values)
                {
                    if (acc.asset != null && AccessoryDispatch.GetCallback(acc.asset, ev).callback != null)
                    {
                        list.Add(acc);
                    }
                }
            }

            if (list.Count > 1)
            {
                list.Sort((a, b) =>
                {
                    int first = AccessoryDispatch.GetCallback(a.asset, ev).priority;
                    int second = AccessoryDispatch.GetCallback(b.asset, ev).priority;
                    int order = second.CompareTo(first);
                    return order != 0 ? order : a.uid.CompareTo(b.uid);
                });
            }
            return list;
        }

        internal void CopyBonusSlots(List<KeyValuePair<string, KeyValuePair<string, int>>> pOut)
        {
            foreach (KeyValuePair<string, Dictionary<string, int>> typeEntry in _bonusSlots)
            {
                foreach (KeyValuePair<string, int> sourceEntry in typeEntry.Value)
                {
                    pOut.Add(new KeyValuePair<string, KeyValuePair<string, int>>(
                        typeEntry.Key,
                        new KeyValuePair<string, int>(sourceEntry.Key, sourceEntry.Value)));
                }
            }
        }

        internal void SetBonus(string typeId, string sourceKey, int delta)
        {
            if (!_bonusSlots.TryGetValue(typeId, out Dictionary<string, int> map))
            {
                if (delta == 0)
                {
                    return;
                }

                map = new Dictionary<string, int>();
                _bonusSlots[typeId] = map;
            }

            if (delta == 0)
            {
                map.Remove(sourceKey);
            }
            else
            {
                map[sourceKey] = delta;
            }
        }

        internal int GetBonus(string typeId, string sourceKey)
        {
            if (_bonusSlots.TryGetValue(typeId, out Dictionary<string, int> map)
                && map.TryGetValue(sourceKey, out int value))
            {
                return value;
            }

            return 0;
        }

        internal int GetBonusTotal(string typeId)
        {
            long total = SumBonuses(typeId);
            return (int)System.Math.Max(int.MinValue, System.Math.Min(int.MaxValue, total));
        }

        private long SumBonuses(string typeId)
        {
            if (!_bonusSlots.TryGetValue(typeId, out Dictionary<string, int> map))
            {
                return 0;
            }

            long total = 0;
            foreach (int value in map.Values)
            {
                total += value;
            }

            return total;
        }

        internal bool MoveAccessory(Accessory accessory, int targetSlot)
        {
            if (accessory == null || !accessory.is_equipped || !ReferenceEquals(accessory.wearer, actor))
            {
                return false;
            }

            // 定义的 type 可能在佩戴后被改写，不能误删另一种类的同号槽。
            if (targetSlot < 0 || !Contains(accessory))
            {
                return false;
            }

            if (targetSlot == accessory.slot)
            {
                return true;
            }

            SortedDictionary<int, Accessory> map = GetSlotMap(accessory.type_id);
            if (map.ContainsKey(targetSlot) || targetSlot >= GetMaxSlots(accessory.type_id))
            {
                return false;
            }

            if (!map.Remove(accessory.slot)) return false;
            accessory.slot = targetSlot;
            map[targetSlot] = accessory;
            InvalidateCache();
            return true;
        }

        internal bool SwapSlots(string typeId, int slotA, int slotB)
        {
            if (string.IsNullOrEmpty(typeId) || slotA < 0 || slotB < 0)
            {
                return false;
            }

            if (slotA == slotB)
            {
                return true;
            }

            SortedDictionary<int, Accessory> map = GetSlotMap(typeId);
            Accessory a = null;
            Accessory b = null;
            if (map != null)
            {
                map.TryGetValue(slotA, out a);
                map.TryGetValue(slotB, out b);
            }

            if (a == null && b == null)
            {
                return false;
            }

            int max = GetMaxSlots(typeId);
            if (a != null && b == null && slotB >= max)
            {
                return false;
            }

            if (b != null && a == null && slotA >= max)
            {
                return false;
            }

            if (a != null)
            {
                map.Remove(slotA);
            }

            if (b != null)
            {
                map.Remove(slotB);
            }

            if (a != null)
            {
                a.slot = slotB;
                map[slotB] = a;
            }

            if (b != null)
            {
                b.slot = slotA;
                map[slotA] = b;
            }

            InvalidateCache();
            return true;
        }
    }
}
