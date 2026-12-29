using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace WorldboxAccessories
{
    /// <summary>
    /// 饰品分组注册表，结构与原版 ActorTraitGroupLibrary 一致（AssetLibrary&lt;T&gt;）。
    /// </summary>
    public class AccessoryAssetGroupLibrary : AssetLibrary<AccessoryAssetGroup>
    {
        /// <summary>默认分组 id，用于 group_id 为空或指向未注册分组时的回退。</summary>
        public const string DEFAULT_GROUP_ID = "accessory.default";

        /// <summary>默认分组名称的本地化键。</summary>
        public const string DEFAULT_GROUP_NAME_KEY = "accessory.group.default";

        public static AccessoryAssetGroupLibrary instance { get; private set; }

        static AccessoryAssetGroupLibrary()
        {
            instance = new AccessoryAssetGroupLibrary();
            instance.EnsureDefaults();
        }

        public AccessoryAssetGroupLibrary()
        {
            id = "accessory_groups";
        }

        private void EnsureDefaults()
        {
            if (!dict.ContainsKey(DEFAULT_GROUP_ID))
            {
                add(new AccessoryAssetGroup
                {
                    id = DEFAULT_GROUP_ID,
                    name = DEFAULT_GROUP_NAME_KEY,
                    color = "#FFFFFF"
                });
            }
        }

        public override AccessoryAssetGroup add(AccessoryAssetGroup pAsset)
        {
            if (pAsset == null)
            {
                ModLog.Error("AccessoryAssetGroupLibrary.add: asset is null");
                return null;
            }

            if (!AccessoryId.IsValid(pAsset.id))
            {
                ModLog.Error("AccessoryAssetGroupLibrary.add: invalid group id");
                return null;
            }

            if (dict.TryGetValue(pAsset.id, out AccessoryAssetGroup existing))
            {
                ModLog.Error("AccessoryAssetGroupLibrary.add: duplicate group id '" + pAsset.id + "'");
                return existing;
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

            AccessoryAssetGroup result = base.add(pAsset);
            AccessoryRuntime.NotifyDefinitionsChanged();
            AccessoryPersistence.OnDefinitionsChanged();
            return result;
        }

        public new AccessoryAssetGroup get(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            if (dict.TryGetValue(id, out AccessoryAssetGroup asset))
            {
                return asset;
            }

            return null;
        }

        public bool tryGet(string id, out AccessoryAssetGroup asset)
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

        public IReadOnlyList<AccessoryAssetGroup> getAll()
        {
            return new ReadOnlyCollection<AccessoryAssetGroup>(list);
        }

        public new AccessoryAssetGroup clone(string newId, string fromId)
        {
            if (!AccessoryId.IsValid(newId))
            {
                ModLog.Error("AccessoryAssetGroupLibrary.clone: invalid new id");
                return null;
            }

            AccessoryAssetGroup source = get(fromId);
            if (source == null)
            {
                ModLog.Error("AccessoryAssetGroupLibrary.clone: source group '" + fromId + "' not found");
                return null;
            }

            if (dict.TryGetValue(newId, out AccessoryAssetGroup existing))
            {
                ModLog.Error("AccessoryAssetGroupLibrary.clone: duplicate group id '" + newId + "'");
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

            if (!dict.TryGetValue(id, out AccessoryAssetGroup asset))
            {
                return false;
            }

            dict.Remove(id);
            list.Remove(asset);
            AccessoryRuntime.NotifyDefinitionsChanged();
            AccessoryPersistence.OnDefinitionsChanged();
            return true;
        }

        /// <summary>查询分组；不存在或为空时回退默认分组。</summary>
        public AccessoryAssetGroup getOrDefault(string id)
        {
            AccessoryAssetGroup group = get(id);
            return group != null ? group : get(DEFAULT_GROUP_ID);
        }
    }
}
