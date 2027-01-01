namespace WorldboxAccessories
{
    /// <summary>每种饰品一个原版加法属性。通过类型区分本模组和其他模组注册的同名属性。</summary>
    internal sealed class AccessorySlotStat : BaseStatAsset
    {
        internal const string DefaultIcon = "ui/Icons/iconEquipmentEditor";
        private string _typeName;
        private string _generatedLabel;

        internal static void RegisterAll(BaseStatsLibrary library)
        {
            foreach (AccessoryTypeAsset type in AccessoryTypeAssetLibrary.instance.list)
            {
                Register(type, library);
            }
        }

        // 返回是否重新启用了之前停用的属性，以便补算停用期间被忽略的加成。
        internal static bool Register(AccessoryTypeAsset type, BaseStatsLibrary library)
        {
            type.slotStat = null;
            if (library == null)
            {
                return false;
            }

            string key = "accessory_slots_" + type.id;
            library.dict.TryGetValue(key, out BaseStatAsset existing);
            if (existing != null && !(existing is AccessorySlotStat))
            {
                ModLog.Warning("slot stat already owned by another mod: " + key);
                return false;
            }

            bool reactivated = existing != null && existing.ignore;
            AccessorySlotStat stat = (AccessorySlotStat)existing ?? new AccessorySlotStat { id = key, translation_key = "accessory.slot_stat." + type.id };
            stat._typeName = type.name;
            stat.icon = string.IsNullOrEmpty(type.path_icon) ? DefaultIcon : type.path_icon;
            stat.ignore = false;
            stat.hidden = false;
            if (existing == null)
            {
                library.add(stat);
                library._array = null;
            }
            type.slotStat = stat;
            stat.RefreshLocale();
            return reactivated;
        }

        internal void Disable()
        {
            // 已有特质/状态仍保存属性 id。BaseStats.set 和 Tooltip 均直接解引用库中对象，不能硬删。
            hidden = true;
            ignore = true;
            var texts = LocalizedTextManager.instance?._localized_text;
            if (texts != null && texts.TryGetValue(translation_key, out string label) && label == _generatedLabel)
            {
                texts.Remove(translation_key);
            }
            _generatedLabel = null;
        }

        internal void RefreshLocale()
        {
            // 允许依赖模组提供完整词条；否则随语言和种类名变化更新自动生成的标签。
            var texts = LocalizedTextManager.instance?._localized_text;
            if (ignore || texts == null || (texts.TryGetValue(translation_key, out string current) && current != _generatedLabel))
            {
                return;
            }

            string name = texts.TryGetValue(_typeName, out string label) ? label : _typeName;
            string format = texts.TryGetValue("accessory.slot_stat", out string pattern) ? pattern : "{0} slots";
            _generatedLabel = format.Replace("{0}", name);
            if (current != _generatedLabel)
            {
                texts[translation_key] = _generatedLabel;
            }
        }
    }
}
