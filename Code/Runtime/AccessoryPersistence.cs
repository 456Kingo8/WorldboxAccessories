using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace WorldboxAccessories
{
    /// <summary>掉落和仓库的待转交快照。接收成功前不改写源数据。</summary>
    internal sealed class StoredAccessory
    {
        internal bool transferring;
        internal long uid;
        internal string asset_id;
        internal int durability = -1;
        internal Dictionary<string, string> data = new Dictionary<string, string>();

        internal Accessory CreateInstance(AccessoryAsset asset, Actor actor, int slot)
        {
            AccessoryRuntime.ReserveUid(uid);
            long receivedUid = uid;
            if (AccessoryPersistence.HasRuntimeUid(actor, uid))
            {
                receivedUid = AccessoryRuntime.NextUid();
                ModLog.Warning("饰品转入时编号冲突，已改号：" + uid + " -> " + receivedUid);
            }

            Accessory acc = new Accessory(asset, receivedUid, actor, slot);
            acc.RestoreDurability(durability);
            if (data != null)
            {
                foreach (var kv in data)
                {
                    if (kv.Key != null && kv.Value != null) acc.custom_data[kv.Key] = kv.Value;
                }
            }
            return acc;
        }
    }

    internal sealed class SealedAccessory
    {
        internal long uid;
        internal string asset_id;
        internal int slot;
        internal int durability;
        internal Dictionary<string, string> data = new Dictionary<string, string>();
    }

    internal sealed class AccessorySaveEntry
    {
        [JsonIgnore] internal Accessory source;
        [JsonProperty("uid")] public long uid;
        [JsonProperty("asset")] public string asset;
        [JsonProperty("slot")] public int slot;
        [JsonProperty("durability")] public int durability = -1;
        [JsonProperty("data")] public Dictionary<string, string> data = new Dictionary<string, string>();
    }

    internal sealed class SlotBonusSaveEntry
    {
        [JsonProperty("type")] public string type;
        [JsonProperty("source")] public string source;
        [JsonProperty("delta")] public int delta;
    }

    internal sealed class AccessorySaveData
    {
        [JsonProperty("version")] public int version = 1;
        [JsonProperty("next_uid")] public long next_uid = 1;
        [JsonProperty("accessories")] public List<AccessorySaveEntry> accessories = new List<AccessorySaveEntry>();
        [JsonProperty("sealed")] public List<AccessorySaveEntry> sealed_entries = new List<AccessorySaveEntry>();
        [JsonProperty("bonus_slots")] public List<SlotBonusSaveEntry> bonus_slots = new List<SlotBonusSaveEntry>();
    }

    internal sealed class PersistState
    {
        internal bool restored;
        internal bool locked;
        internal bool pendingWrite;
    }

    /// <summary>
    /// 饰品持久化：随 Actor 的模组扩展数据（custom_data_string）以 JSON 字符串保存和恢复。
    /// </summary>
    internal static class AccessoryPersistence
    {
        internal const string DATA_KEY = "worldboxaccessories.accessories";
        internal const string BROKEN_KEY = DATA_KEY + ".broken";
        internal const int CURRENT_VERSION = 1;

        // 自定义键（包括 $ref、$type 等）和日期形字符串都是内容模组的原始数据。
        internal static readonly JsonSerializerSettings ReadSettings = new JsonSerializerSettings
        {
            MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            DateParseHandling = DateParseHandling.None
        };

        private const int MAX_DATA_KEY_LENGTH = 256;
        private const int MAX_DATA_KEYS = 16;

        private static readonly ConditionalWeakTable<Actor, PersistState> _states =
            new ConditionalWeakTable<Actor, PersistState>();

        private static bool _recovering;

        private static PersistState GetState(Actor actor)
        {
            if (!_states.TryGetValue(actor, out PersistState state))
            {
                state = new PersistState();
                _states.Add(actor, state);
            }

            return state;
        }

        internal static void Forget(Actor actor)
        {
            if (actor == null)
            {
                return;
            }

            try
            {
                _states.Remove(actor);
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>运行期状态已建立（创建组件/写入存档后），不再从存档恢复。</summary>
        internal static void MarkInitialized(Actor actor)
        {
            if (actor == null)
            {
                return;
            }

            GetState(actor).restored = true;
        }

        internal static bool IsValidCustomDataKey(string key)
        {
            return !string.IsNullOrEmpty(key) && key.Length <= MAX_DATA_KEY_LENGTH;
        }

        internal static bool CanAddCustomDataKey(IDictionary<string, string> data, string key)
        {
            if (data == null || !IsValidCustomDataKey(key))
            {
                return false;
            }

            return data.ContainsKey(key) || data.Count < MAX_DATA_KEYS;
        }

        // ---------- 读档恢复 ----------

        internal static bool CanReceive(Actor actor)
        {
            // 首次访问也必须先识别未来格式，不能先建组件把未读数据标成已恢复。
            if (actor == null || actor.data == null || _recovering) return false;
            EnsureRestored(actor);
            return !GetState(actor).locked;
        }

        internal static void EnsureRestored(Actor actor)
        {
            if (actor == null || actor.data == null || _recovering)
            {
                return;
            }

            PersistState state = GetState(actor);
            if (state.restored || state.locked)
            {
                return;
            }

            try
            {
                actor.data.get(DATA_KEY, out string json, "");
                if (string.IsNullOrEmpty(json))
                {
                    // 数据可能尚未载入，保持未恢复状态，后续访问时重试
                    return;
                }

                state.restored = true;

                int version;
                try
                {
                    JObject root = JObject.Parse(json);
                    version = root.Value<int?>("version") ?? 0;
                }
                catch (Exception e)
                {
                    // 损坏数据：备份原始字符串，当前按空数据初始化
                    ModLog.Warning("corrupted accessory data on actor " + actor.data.id + ": " + e.Message);
                    actor.data.set(BROKEN_KEY, json);
                    return;
                }

                if (version > CURRENT_VERSION)
                {
                    // 先上锁，避免同步日志监听器重入发放时覆盖原串。
                    state.locked = true;
                    ModLog.Warning("unsupported accessory data version " + version + " on actor " + actor.data.id + ", data preserved");
                    return;
                }

                AccessorySaveData data;
                try
                {
                    data = JsonConvert.DeserializeObject<AccessorySaveData>(json, ReadSettings);
                }
                catch (Exception e)
                {
                    ModLog.Warning("invalid accessory data on actor " + actor.data.id + ": " + e.Message);
                    actor.data.set(BROKEN_KEY, json);
                    return;
                }

                if (data == null)
                {
                    return;
                }

                ApplyLoadedData(actor, data);
            }
            catch (Exception e)
            {
                ModLog.Error("failed to restore accessories for actor " + (actor.data != null ? actor.data.id : 0L) + ": " + e);
            }
        }

        private static void ApplyLoadedData(Actor actor, AccessorySaveData data)
        {
            _recovering = true;
            try
            {
                AccessoryComponent comp = null;
                HashSet<long> usedUids = new HashSet<long>();

                if (data.next_uid > 0)
                {
                    AccessoryRuntime.EnsureUidCounter(data.next_uid);
                }

                // 先恢复手动加成，原槽冲突时才能找到加成范围内的空位。
                if (data.bonus_slots != null)
                {
                    foreach (SlotBonusSaveEntry entry in data.bonus_slots)
                    {
                        if (entry == null || string.IsNullOrEmpty(entry.type) || string.IsNullOrEmpty(entry.source))
                        {
                            continue;
                        }

                        comp ??= AccessoryRuntime.GetComponentRaw(actor, true);
                        comp.SetBonus(entry.type, entry.source, entry.delta);
                    }
                }

                int missingCount = 0;
                string firstMissing = null;
                if (data.accessories != null)
                {
                    for (int i = 0; i < data.accessories.Count; i++)
                    {
                        AccessorySaveEntry entry = data.accessories[i];
                        if (!IsValidEntry(entry) || !usedUids.Add(entry.uid))
                        {
                            ModLog.Warning("skip invalid/duplicate accessory entry on actor " + actor.data.id);
                            continue;
                        }

                        AccessoryRuntime.ReserveUid(entry.uid);
                        if (HasRuntimeUid(actor, entry.uid))
                        {
                            ModLog.Warning("skip accessory entry with existing uid " + entry.uid + " on actor " + actor.data.id);
                            continue;
                        }

                        AccessoryAsset asset = AccessoryAssetLibrary.instance.get(entry.asset);
                        AccessoryTypeAsset typeAsset = asset != null ? AccessoryTypeAssetLibrary.instance.get(asset.type) : null;
                        if (asset == null || typeAsset == null)
                        {
                            if (comp == null)
                            {
                                comp = AccessoryRuntime.GetComponentRaw(actor, true);
                            }

                            comp.sealed_list.Add(ToSealed(entry));
                            missingCount++;
                            firstMissing ??= entry.asset;
                            continue;
                        }

                        if (comp == null)
                        {
                            comp = AccessoryRuntime.GetComponentRaw(actor, true);
                        }

                        int slot = ResolveRestoredSlot(comp, asset.type, entry.slot);

                        if (slot < 0)
                        {
                            comp.sealed_list.Add(ToSealed(entry));
                            continue;
                        }

                        Accessory acc = CreateRestoredAccessory(asset, entry, actor, slot);
                        comp.Place(acc);
                    }
                }

                if (missingCount > 0)
                {
                    ModLog.Warning("sealed " + missingCount + " accessories on actor " + actor.data.id
                        + " due to missing asset or type (first asset=" + firstMissing + ")");
                }

                if (data.sealed_entries != null)
                {
                    for (int i = 0; i < data.sealed_entries.Count; i++)
                    {
                        AccessorySaveEntry entry = data.sealed_entries[i];
                        if (!IsValidEntry(entry) || !usedUids.Add(entry.uid))
                        {
                            ModLog.Warning("skip invalid/duplicate sealed entry on actor " + actor.data.id);
                            continue;
                        }

                        AccessoryRuntime.ReserveUid(entry.uid);
                        if (comp == null)
                        {
                            comp = AccessoryRuntime.GetComponentRaw(actor, true);
                        }

                        comp.sealed_list.Add(ToSealed(entry));
                    }
                }

                if (comp != null)
                {
                    // 依赖模组可能已在本次读档前恢复注册。
                    RecoverSealed(comp);
                    comp.InvalidateCache();
                }

                actor.setStatsDirty();
            }
            finally
            {
                _recovering = false;
            }
        }

        internal static bool HasRuntimeUid(Actor actor, long uid)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponentRaw(actor, false);
            if (comp == null)
            {
                return false;
            }

            var all = comp.RenderSnapshot;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].uid == uid)
                {
                    return true;
                }
            }

            for (int i = 0; i < comp.sealed_list.Count; i++)
            {
                if (comp.sealed_list[i].uid == uid)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsValidEntry(AccessorySaveEntry entry)
        {
            return entry != null && entry.uid > 0 && !string.IsNullOrEmpty(entry.asset);
        }

        private static SealedAccessory ToSealed(AccessorySaveEntry entry)
        {
            NoteReference(entry.asset);
            return new SealedAccessory
            {
                uid = entry.uid,
                asset_id = entry.asset,
                slot = entry.slot,
                durability = entry.durability,
                data = entry.data != null ? new Dictionary<string, string>(entry.data) : new Dictionary<string, string>()
            };
        }

        private static int ResolveRestoredSlot(AccessoryComponent comp, string typeId, int slot)
        {
            // 已佩戴记录先于属性合并恢复。即使暂时超限也保留原位，冲突时才按现有上限另找空位。
            return slot >= 0 && comp.GetAt(typeId, slot) == null ? slot : comp.FindFreeSlot(typeId);
        }

        private static Accessory CreateRestoredAccessory(AccessoryAsset asset, AccessorySaveEntry entry, Actor actor, int slot)
        {
            Accessory acc = new Accessory(asset, entry.uid, actor, slot);
            acc.RestoreDurability(entry.durability);
            if (entry.data != null)
            {
                foreach (KeyValuePair<string, string> kv in entry.data)
                {
                    if (kv.Key != null && kv.Value != null)
                    {
                        acc.custom_data[kv.Key] = kv.Value;
                    }
                }
            }

            if (acc.custom_data.Count > 0)
            {
                // 旧档中被过滤的空值不应让未修改的实例在首次存图时被重写。
                acc.SavedCustomData = acc.custom_data.Count == entry.data.Count
                    ? entry.data : new Dictionary<string, string>(acc.custom_data);
            }
            return acc;
        }

        // ---------- 存档 ----------

        internal static void FlushPending(Actor actor)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponentRaw(actor, false);
            if (comp == null || _recovering) return;

            // 移动、卸下最后一件等结构变化未必有字典差异。
            if (GetState(actor).pendingWrite)
            {
                Save(actor);
                return;
            }

            var all = comp.RenderSnapshot;
            for (int i = 0; i < all.Count; i++)
            {
                if (!all[i].HasCustomDataChanges()) continue;
                Save(actor);
                return;
            }
        }

        internal static bool Save(Actor actor, Accessory committing = null)
        {
            if (actor == null || actor.data == null || _recovering) return false;

            PersistState state = GetState(actor);
            if (state.locked) return false;
            state.restored = true;
            try
            {
                Write(actor, committing);
                state.pendingWrite = false;
                return true;
            }
            catch (Exception e)
            {
                state.pendingWrite = true;
                ModLog.Error("failed to save accessories for actor " + actor.data?.id + ": " + e);
                return false;
            }
        }

        private static void Write(Actor actor, Accessory committing)
        {
            AccessoryComponent comp = AccessoryRuntime.GetComponentRaw(actor, false);
            AccessorySaveData data = new AccessorySaveData
            {
                version = CURRENT_VERSION,
                next_uid = AccessoryRuntime.PeekNextUid()
            };

            bool hasContent = false;
            if (comp != null)
            {
                List<Accessory> all = comp.AllAccessories();
                for (int i = 0; i < all.Count; i++)
                {
                    Accessory acc = all[i];
                    // 佩戴回调可能嵌套保存；只有通过最终归属检查的这件才可随已佩戴件写入。
                    if (!acc.is_equipped || acc.asset == null || (acc.equipping && !ReferenceEquals(acc, committing)))
                    {
                        continue;
                    }

                    data.accessories.Add(new AccessorySaveEntry
                    {
                        source = acc,
                        uid = acc.uid,
                        asset = acc.asset.id,
                        slot = acc.slot,
                        durability = acc.durability,
                        data = new Dictionary<string, string>(acc.custom_data)
                    });
                }

                for (int i = 0; i < comp.sealed_list.Count; i++)
                {
                    SealedAccessory sealedAcc = comp.sealed_list[i];
                    data.sealed_entries.Add(new AccessorySaveEntry
                    {
                        uid = sealedAcc.uid,
                        asset = sealedAcc.asset_id,
                        slot = sealedAcc.slot,
                        durability = sealedAcc.durability,
                        data = new Dictionary<string, string>(sealedAcc.data)
                    });
                }

                List<KeyValuePair<string, KeyValuePair<string, int>>> bonus = new List<KeyValuePair<string, KeyValuePair<string, int>>>();
                comp.CopyBonusSlots(bonus);
                for (int i = 0; i < bonus.Count; i++)
                {
                    data.bonus_slots.Add(new SlotBonusSaveEntry
                    {
                        type = bonus[i].Key,
                        source = bonus[i].Value.Key,
                        delta = bonus[i].Value.Value
                    });
                }

                hasContent = data.accessories.Count > 0 || data.sealed_entries.Count > 0 || data.bonus_slots.Count > 0;
            }

            if (!hasContent)
            {
                actor.data.get(DATA_KEY, out string existing, "");
                if (!string.IsNullOrEmpty(existing))
                {
                    actor.data.set(DATA_KEY, "");
                }

                return;
            }

            actor.data.set(DATA_KEY, JsonConvert.SerializeObject(data, Formatting.None));
            // 只有写入成功才更新快照。
            foreach (var entry in data.accessories)
            {
                entry.source.SavedCustomData = entry.data.Count == 0 ? null : entry.data;
            }
        }

        // ---------- 封存记录 ----------

        internal static void PurgeSealed(Actor actor)
        {
            if (actor == null)
            {
                return;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null || comp.sealed_list.Count == 0)
            {
                return;
            }

            comp.sealed_list.Clear();
            Save(actor);
        }

        internal static bool IsSealed(Actor actor, long uid)
        {
            if (actor == null)
            {
                return false;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            if (comp == null)
            {
                return false;
            }

            for (int i = 0; i < comp.sealed_list.Count; i++)
            {
                if (comp.sealed_list[i].uid == uid)
                {
                    return true;
                }
            }

            return false;
        }

        internal static int GetSealedCount(Actor actor)
        {
            if (actor == null)
            {
                return 0;
            }

            AccessoryComponent comp = AccessoryRuntime.GetComponent(actor);
            return comp != null ? comp.sealed_list.Count : 0;
        }

        // ---------- 定义变更：移除即封存，重新注册尝试恢复 ----------

        // 只有实际佩戴过或从存档封存过的 ID 才可能需要同步。临时注册本身不加入集合。
        private static readonly HashSet<string> _referencedIds = new HashSet<string>();

        internal static void NoteReference(string id) => _referencedIds.Add(id);

        internal static void OnWorldCleared() => _referencedIds.Clear();

        internal static void OnAssetChanged(AccessoryAsset asset)
        {
            if (_referencedIds.Contains(asset.id))
            {
                OnDefinitionsChanged();
            }
            else if (asset.group_id != AccessoryAssetGroupLibrary.DEFAULT_GROUP_ID)
            {
                AccessoryUi.RefreshEditorsRebuild();
            }
        }

        internal static void OnDefinitionsChanged(bool reactivatedSlotStat = false)
        {
            if (_recovering || World.world == null || World.world.units == null)
            {
                return;
            }

            foreach (Actor actor in World.world.units)
            {
                if (actor == null)
                {
                    continue;
                }

                AccessoryComponent comp = AccessoryRuntime.GetComponentRaw(actor, false);
                bool changed = false;
                if (comp != null)
                {
                    changed = SealActiveWithMissingDefinitions(comp);
                    changed |= RecoverSealed(comp);
                    if (changed)
                    {
                        comp.InvalidateCache();
                        Save(actor);
                    }
                }

                // 仅重新启用时也标记无组件生物：其特质或状态可能在停用期重算过。
                if (changed || reactivatedSlotStat)
                {
                    actor.setStatsDirty();
                }
            }

            AccessoryUi.RefreshEditorsRebuild();
            AccessoryUi.RefreshAll();
        }

        private static bool SealActiveWithMissingDefinitions(AccessoryComponent comp)
        {
            IReadOnlyList<Accessory> all = comp.RenderSnapshot;
            bool changed = false;
            for (int i = 0; i < all.Count; i++)
            {
                Accessory acc = all[i];
                // 尚未完成的佩戴由外层回滚，不能再保留一份封存副本。
                if (acc.equipping || acc.asset == null)
                {
                    continue;
                }

                bool assetExists = AccessoryAssetLibrary.instance.contains(acc.asset.id);
                bool typeExists = AccessoryTypeAssetLibrary.instance.contains(acc.asset.type);
                if (assetExists && typeExists)
                {
                    continue;
                }

                comp.Remove(acc);
                acc.is_equipped = false;
                acc.wearer = null;
                comp.sealed_list.Add(new SealedAccessory
                {
                    uid = acc.uid,
                    asset_id = acc.asset.id,
                    slot = acc.slot,
                    durability = acc.durability,
                    data = new Dictionary<string, string>(acc.custom_data)
                });
                changed = true;
            }

            return changed;
        }

        private static bool RecoverSealed(AccessoryComponent comp)
        {
            if (comp.sealed_list.Count == 0)
            {
                return false;
            }

            bool changed = false;
            for (int i = 0; i < comp.sealed_list.Count; i++)
            {
                SealedAccessory sealedAcc = comp.sealed_list[i];
                AccessoryAsset asset = AccessoryAssetLibrary.instance.get(sealedAcc.asset_id);
                AccessoryTypeAsset typeAsset = asset != null ? AccessoryTypeAssetLibrary.instance.get(asset.type) : null;
                if (asset == null || typeAsset == null)
                {
                    continue;
                }

                int slot = ResolveRestoredSlot(comp, asset.type, sealedAcc.slot);

                if (slot < 0)
                {
                    continue;
                }

                AccessorySaveEntry entry = new AccessorySaveEntry
                {
                    uid = sealedAcc.uid,
                    asset = sealedAcc.asset_id,
                    slot = sealedAcc.slot,
                    durability = sealedAcc.durability,
                    data = sealedAcc.data
                };
                Accessory acc = CreateRestoredAccessory(asset, entry, comp.actor, slot);
                comp.Place(acc);
                comp.sealed_list.RemoveAt(i);
                i--;
                changed = true;
            }

            return changed;
        }
    }
}
