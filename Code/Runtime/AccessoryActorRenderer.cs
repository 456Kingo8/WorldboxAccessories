using System.Collections.Generic;
using UnityEngine;

namespace WorldboxAccessories
{
    internal static class AccessoryActorRenderer
    {
        private const string DrawId = "WorldboxAccessories.draw_accessories";
        private static bool _reportedMissing;
        // 主线程逐个处理可见生物，复用临时列表，不在组件中缓存开关或贴图。
        private static readonly List<(Sprite sprite, Bounds bounds, bool front, bool fallback)> Icons = new List<(Sprite, Bounds, bool, bool)>();

        internal static void EnsureRegistered()
        {
            QuantumSpriteLibrary library = AssetManager.quantum_sprites;
            if (library == null || library.has(DrawId) || !HasEnabledIcons()
                || !library.dict.TryGetValue("draw_units", out QuantumSpriteAsset units))
            {
                return;
            }

            // 此时原版 createSystems 已完成；先建好独立池再加入本帧的绘制列表。
            var asset = new QuantumSpriteAsset
            {
                id = DrawId,
                id_prefab = units.id_prefab,
                create_object = units.create_object,
                turn_off_renderer = units.turn_off_renderer,
                draw_call = Draw,
                default_amount = 0,
                render_gameplay = true,
                render_map = false,
                add_camera_zoom_multiplier = false
            };
            var group = new GameObject().AddComponent<QuantumSpriteGroupSystem>();
            group.create(asset);
            group.turn_off_renderer = asset.turn_off_renderer;
            asset.group_system = group;
            library.add(asset);
            library._array = null;
        }

        private static bool HasEnabledIcons()
        {
            foreach (AccessoryAsset asset in AccessoryAssetLibrary.instance.list)
            {
                if (asset.render_on_actor && (!string.IsNullOrWhiteSpace(asset.path_on_actor)
                    || !string.IsNullOrWhiteSpace(asset.path_icon)))
                {
                    return true;
                }
            }
            return false;
        }

        private static void Draw(QuantumSpriteAsset asset)
        {
            if (!HasEnabledIcons())
            {
                return;
            }

            var units = World.world.units;
            var visible = units.visible_units;
            ActorRenderData data = units.render_data;
            for (int i = 0; i < visible.count; i++)
            {
                if (!data.has_normal_render[i])
                {
                    continue;
                }

                Actor actor = visible.array[i];
                AccessoryComponent component = AccessoryRuntime.GetComponentRaw(actor, false);
                if (component == null || !actor.isAlive() || data.main_sprite_colored[i] == null)
                {
                    continue;
                }

                int fallbackCount = 0;
                IReadOnlyList<Accessory> worn = component.RenderSnapshot;
                for (int j = 0; j < worn.Count; j++)
                {
                    Accessory item = worn[j];
                    if (!item.is_equipped || !item.asset.render_on_actor)
                    {
                        continue;
                    }

                    bool fallback = !TryGetSprite(item.asset.path_on_actor, out Sprite sprite, out Bounds bounds);
                    if (!fallback || TryGetSprite(item.asset.path_icon, out sprite, out bounds))
                    {
                        Icons.Add((sprite, bounds, item.asset.render_in_front, fallback));
                        if (fallback) fallbackCount++;
                    }
                    else if (!_reportedMissing)
                    {
                        _reportedMissing = true;
                        ModLog.Info("[RENDER] missing sprite asset=" + item.asset.id);
                    }
                }

                if (Icons.Count > 0)
                {
                    DrawIcons(asset.group_system, data, i, fallbackCount);
                    Icons.Clear();
                }
            }
        }

        private static bool TryGetSprite(string path, out Sprite sprite, out Bounds bounds)
        {
            sprite = string.IsNullOrWhiteSpace(path) ? null : AccessoryUiCore.GetCustomSprite(path);
            bounds = sprite != null ? sprite.bounds : default;
            return bounds.size.x > 0f && bounds.size.y > 0f;
        }

        private static void DrawIcons(QuantumSpriteGroupSystem group, ActorRenderData data, int index, int fallbackCount)
        {
            Bounds body = data.main_sprite_colored[index].bounds;
            int fallbackIndex = 0;
            int columns = fallbackCount == 0 ? 1 : Mathf.CeilToInt(Mathf.Sqrt(fallbackCount));
            int rows = (fallbackCount + columns - 1) / columns;
            // 原版基础缩放为 0.1，按 10 个局部单位布局。实际体型由 current_scale 统一应用，不随动画帧宽高改变。
            const float referenceHeight = 10f;
            float step = referenceHeight * Mathf.Min(0.5f, 0.85f / columns);
            float size = referenceHeight * 1.5f / columns;
            Vector3 scale = data.scales[index];
            Quaternion rotation = Quaternion.Euler(data.rotations[index]);
            for (int j = 0; j < Icons.Count; j++)
            {
                (Sprite icon, Bounds bounds, bool front, bool fallback) = Icons[j];
                // 专用贴图的轴心与像素单位已由 NML 应用，只对回退图标重新居中和缩放。
                float factor = 1f;
                Vector3 offset = body.center;
                if (fallback)
                {
                    factor = size / Mathf.Max(bounds.size.x, bounds.size.y);
                    int row = fallbackIndex / columns;
                    int rowSize = Mathf.Min(columns, fallbackCount - row * columns);
                    offset -= bounds.center * factor;
                    offset.x += (fallbackIndex % columns - (rowSize - 1) * 0.5f) * step;
                    offset.y += ((rows - 1) * 0.5f - row) * step;
                    fallbackIndex++;
                }

                // 保持原版场景排序，用旋转后的高度差补偿深度，前后偏移只相对佩戴者。
                Vector3 delta = rotation * Vector3.Scale(offset, scale);
                Vector3 position = data.positions[index] + delta;
                position.z = data.positions[index].z + delta.y + (front ? 0.01f : -0.01f);
                QuantumSprite sprite = group.getNext();
                sprite.sprite_renderer.sortingOrder = 0;
                sprite.sprite_renderer.sprite = icon;
                sprite.sprite_renderer.color = data.colors[index];
                sprite.m_transform.position = position;
                sprite.m_transform.localScale = scale * factor;
                sprite.m_transform.rotation = rotation;
            }
        }
    }
}
