using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品种类注册表，结构与原版 ActorTraitGroupLibrary 一致（AssetLibrary&lt;T&gt;）。
    /// </summary>
    public class AccessoryTypeAssetLibrary : AssetLibrary<AccessoryTypeAsset>
    {
        public static AccessoryTypeAssetLibrary instance { get; private set; }

        static AccessoryTypeAssetLibrary()
        {
            instance = new AccessoryTypeAssetLibrary();
        }

        public AccessoryTypeAssetLibrary()
        {
            id = "accessory_types";
        }

        public override AccessoryTypeAsset add(AccessoryTypeAsset pAsset)
        {
            if (pAsset == null)
            {
                ModLog.Error("AccessoryTypeAssetLibrary.add: asset is null");
                return null;
            }

            if (!AccessoryId.IsValid(pAsset.id))
            {
                ModLog.Error("AccessoryTypeAssetLibrary.add: invalid type id");
                return null;
            }

            if (dict.TryGetValue(pAsset.id, out AccessoryTypeAsset existing))
            {
                ModLog.Error("AccessoryTypeAssetLibrary.add: duplicate type id '" + pAsset.id + "'");
                return existing;
            }

            if (pAsset.default_slots < 0)
            {
                pAsset.default_slots = 0;
            }

            if (string.IsNullOrEmpty(pAsset.name))
            {
                pAsset.name = pAsset.id;
            }

            if (string.IsNullOrEmpty(pAsset.color))
            {
                pAsset.color = "#FFFFFF";
            }

            if (pAsset.path_icon == null)
            {
                pAsset.path_icon = "";
            }

            if (pAsset.path_slot_background == null)
            {
                pAsset.path_slot_background = "";
            }

            AccessoryTypeAsset result = base.add(pAsset);
            _array = null;
            bool reactivated = AccessorySlotStat.Register(result, AssetManager.base_stats_library);
            AccessoryRuntime.NotifyDefinitionsChanged();
            AccessoryPersistence.OnDefinitionsChanged(reactivated);
            return result;
        }

        public new AccessoryTypeAsset get(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            if (dict.TryGetValue(id, out AccessoryTypeAsset asset))
            {
                return asset;
            }

            return null;
        }

        public bool tryGet(string id, out AccessoryTypeAsset asset)
        {
            asset = null;
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            return dict.TryGetValue(id, out asset);
        }

        public override bool has(string pID)
        {
            return contains(pID);
        }

        public bool contains(string id)
        {
            return !string.IsNullOrEmpty(id) && dict.ContainsKey(id);
        }

        public IReadOnlyList<AccessoryTypeAsset> getAll()
        {
            return new ReadOnlyCollection<AccessoryTypeAsset>(list);
        }

        public new AccessoryTypeAsset clone(string newId, string fromId)
        {
            if (!AccessoryId.IsValid(newId))
            {
                ModLog.Error("AccessoryTypeAssetLibrary.clone: invalid new id");
                return null;
            }

            AccessoryTypeAsset source = get(fromId);
            if (source == null)
            {
                ModLog.Error("AccessoryTypeAssetLibrary.clone: source type '" + fromId + "' not found");
                return null;
            }

            if (dict.TryGetValue(newId, out AccessoryTypeAsset existing))
            {
                ModLog.Error("AccessoryTypeAssetLibrary.clone: duplicate type id '" + newId + "'");
                return existing;
            }

            return add(source.CloneWithId(newId));
        }

        public bool remove(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            if (!dict.TryGetValue(id, out AccessoryTypeAsset asset))
            {
                return false;
            }

            dict.Remove(id);
            list.Remove(asset);
            _array = null;
            asset.slotStat?.Disable();
            asset.slotStat = null;
            AccessoryRuntime.NotifyDefinitionsChanged();
            AccessoryPersistence.OnDefinitionsChanged();
            return true;
        }

        /// <summary>返回种类视图；不存在返回 null。</summary>
        public AccessoryType getType(string id)
        {
            return AccessoryType.of(id);
        }
    }
}
