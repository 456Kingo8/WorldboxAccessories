# WorldboxAccessories

**v0.2.0** · [WorldBox](https://worldboxgame.com/) 0.51.x · [NeoModLoader](https://github.com/WorldBoxOpenMods/NeoModLoader)（NML）

WorldboxAccessories 为生物提供独立于原版装备的饰品栏位、编辑器和城市饰品仓库。**本模组提供框架，具体饰品由其他模组注册。** 只安装框架不会自动获得示例戒指或项链。

- [安装与操作](#安装与操作)
- [开发者接入](#开发者接入)
- [栏位与佩戴](#栏位与佩戴)
- [图标与佩戴外观](#图标与佩戴外观)
- [事件与优先级](#事件与优先级)
- [耐久、掉落与存档](#耐久掉落与存档)
- [接口索引](#接口索引)

## 安装与操作

先安装 NML，再将本模组放入 `worldbox/Mods/WorldboxAccessories/`。确认该目录直接包含 `mod.json`、`Code/` 和 `Locales/`，不要多嵌套一层文件夹。安装提供饰品的内容模组后启动游戏。

| 界面 | 操作 |
| --- | --- |
| 人物主信息页 | 只显示已佩戴的饰品。左键跳转到编辑器，右键卸下所点实例，拖拽调整同类饰品顺序。 |
| 饰品编辑器 · 佩戴槽 | 左键定位饰品，右键卸下。拖到同类空槽可移动，拖到已占用槽可交换。淡显的种类图标表示空槽。 |
| 饰品编辑器 · 全部饰品 | 左键尝试佩戴，失败时提示原因。右键卸下同款中槽位编号最大的一件。拖拽列表只改变排序。 |
| 城市饰品仓库 | 按种类查看和拖拽排序。悬停可查看同款库存、单个生物的佩戴上限及当前实例的耐久。 |

栏位减少时，超出上限的饰品仍保留。悬停可看到红色提示；卸下后，超限槽位随之消失。

## 开发者接入

在内容模组 `mod.json` 的 `Dependencies` 数组中加入 `"WorldboxAccessories"`，保留原有依赖。使用独立工程编译时引用 `WorldboxAccessories.dll`，并导入 `WorldboxAccessories` 命名空间。

> **从 v0.1.0 升级**：`AccessoryHitAction` 在攻击者和地块参数之间增加了 `ref float pDamage`。使用 `action_get_hit` 的模组必须更新旧三参数回调并重新编译，即使回调不修改伤害。原版 `ActorTrait.action_get_hit` 不变。

### 注册第一件饰品

在依赖就绪后调用一次 `Register()`。先注册种类和分组，再注册饰品。下面的戒指限戴一枚，在原版减伤前将本次伤害降低 20%。

```csharp
using WorldboxAccessories;

public static class RingExample
{
    public static void Register()
    {
        AccessoryAPI.RegisterType(new AccessoryTypeAsset
        {
            id = "mymod.ring",
            name = "mymod.type.ring",
            default_slots = 2
        });
        AccessoryAPI.RegisterGroup(new AccessoryAssetGroup
        {
            id = "mymod.rings",
            name = "mymod.group.rings"
        });
        AccessoryAPI.RegisterAccessory(new AccessoryAsset
        {
            id = "mymod.guard_ring",
            type = "mymod.ring",
            group_id = "mymod.rings",
            name = "mymod.item.guard_ring",
            description = "mymod.desc.guard_ring",
            path_icon = "mymod/icons/guard_ring",
            max_repeat_count = 1,
            action_get_hit_priority = 10,
            action_get_hit = ReduceDamage
        });
    }

    private static bool ReduceDamage(BaseSimObject self, BaseSimObject attacker,
                                     ref float damage, WorldTile tile)
    {
        damage *= 0.8f;
        return true;
    }
}
```

在内容模组的 `Locales/` 中提供示例所用的名称和描述键，图标放在 `GameResources/mymod/icons/guard_ring.png`。简中、繁中和英文文件分别为 `cz.json`、`ch.json`、`en.json`。

- **种类**决定使用哪组槽位；**分组**决定在编辑器中的归类。未知种类会导致注册失败，未指定或找不到分组时回退到默认分组。
- `AccessoryAsset` 是同款饰品共享的定义；`Accessory` 是单件实例。每件的耐久、槽位和自定义数据应写到实例上。
- 为 ID 加上模组前缀并保持稳定。存档通过 ID 找回定义，变更显示名称时无需修改 ID。

### 佩戴与查询

在已取得目标生物 `actor` 的方法中调用。需要知道失败原因时，使用 `tryAddAccessory`，不要仅依赖 `canWear`。

```csharp
AccessoryEquipResult result = actor.tryAddAccessory("mymod.guard_ring", out Accessory ring);
if (result == AccessoryEquipResult.Success)
{
    ring.custom_data["mymod.origin"] = "quest";
}
```

`canWear` 检查佩戴条件，不保证生物存活、栏位可用或未达限戴数。`can_wear` 为空时默认允许；`can_craft` 为空时默认不可打造。

## 栏位与佩戴

每个种类单独计算栏位，编号从 `0` 开始。上限由 `default_slots`、手动加成和生物属性加成共同决定。`max_repeat_count` 限制单个生物佩戴同款饰品的数量，默认 `-1` 表示不限，仍受槽位限制。

| 需要 | 调用示例 |
| --- | --- |
| 指定第二格佩戴 | `actor.tryAddAccessory("mymod.guard_ring", 1, out Accessory item)` |
| 查询上限、已用、空闲 | `actor.getAccessoryMaxSlots(typeId)`、`actor.getAccessoryUsedSlots(typeId)`、`actor.getAccessoryFreeSlots(typeId)` |
| 查找实例 | `actor.getAccessory(assetId)`、`actor.getAccessoryAt(typeId, slot)`、`actor.getAccessories(typeId)` |
| 移动或交换 | `actor.moveAccessoryToSlot(item, targetSlot)`、`actor.swapAccessorySlots(typeId, slotA, slotB)` |
| 精确卸下 | `item.unequip()`、`actor.removeAccessory(item)`、`actor.removeAccessoryAt(typeId, slot)` |

`tryAddAccessory` 成功返回 `Success`。失败值包括 `InvalidActor`、`InvalidAsset`、`InvalidType`、`CannotWear`、`RepeatLimitReached`、`SlotOutOfRange`、`SlotOccupied` 和 `NoFreeSlot`。

### 两种加槽方式

**按来源手动调整**：同一生物、种类和 `sourceKey` 重复设置时覆盖旧值，不会叠加；不同来源相加。允许使用负数收缩栏位。

```csharp
AccessoryAPI.addSlotBonus(actor, "mymod.ring", "mymod.quest", 1);
// 奖励失效时移除对应来源，不影响其他模组的加成。
AccessoryAPI.removeSlotBonus(actor, "mymod.ring", "mymod.quest");
```

**随属性动态调整**：注册种类后可通过 `AccessoryTypeAsset.slot_stat_id` 获取对应属性 ID，格式为 `accessory_slots_<typeId>`。将该属性加入特质、状态或饰品的 `BaseStats`。动态加成向零取整，不能预支尚未佩戴的饰品自身提供的栏位。

## 图标与佩戴外观

资源路径相对于内容模组的 `GameResources/`，定义中的路径不写 `.png`。界面图标和生物身上的贴图可以独立制作。

| 所属定义 | 字段 | 用途 |
| --- | --- | --- |
| `AccessoryTypeAsset` | `path_icon` | 空槽内以 30% 不透明度显示的种类提示；缺失时只显示底图。 |
| `AccessoryTypeAsset` | `path_slot_background` | 种类槽位底图，缺失时回退原版。 |
| `AccessoryAsset` | `path_icon` | 人物窗口、编辑器、拖拽和仓库使用的图标。 |
| `AccessoryAsset` | `path_background` | 佩戴槽底图，优先于种类底图。 |
| `AccessoryAsset` | `path_border` | 中心透明的静态外框。只在人物页和编辑器的已佩戴槽替换暗金色外框，保留自定义底图。全部饰品列表和城市库存不显示。加载失败时保留默认样式。 |
| `AccessoryAsset` | `render_on_actor` | 默认 `false`；开启后在近景绘制，不影响属性和回调。 |
| `AccessoryAsset` | `render_in_front` | 默认 `true`；设为 `false` 可绘制在佩戴者身后，不改变其他生物和建筑的场景排序。 |
| `AccessoryAsset` | `path_on_actor` | 专用佩戴贴图。路径为空、加载失败或尺寸无效时尝试 `path_icon`；两者均不可用则跳过。 |

### 用 NML 的 sprites.json 调整大小和位置

在上面的饰品定义中设置 `render_on_actor = true` 和 `path_on_actor = "mymod/worn/guard_ring"`。将 `guard_ring.png` 和以下 `sprites.json` 放在 `GameResources/mymod/worn/`：

```json
{
  "Default": { "PivotX": 0.5, "PivotY": 0.5, "PixelsPerUnit": 1 },
  "Specific": [
    { "Path": "guard_ring.png", "PivotX": 0.5, "PivotY": 0.5, "PixelsPerUnit": 2 }
  ]
}
```

专用贴图的轴心对齐身体中心。`(0.5, 0.5)` 表示图像中心，`(0.5, 0)` 表示底边中点，后者会让图案向上移。`PixelsPerUnit` 加倍，显示宽高减半。多件专用贴图独立定位，可叠放；只有回退图标会自动缩放并分行居中。两者都跟随生物体型和朝向。

NML 优先读取有效的贴图 `.meta`，否则从贴图目录向上查找最近的 `sprites.json`。`Specific.Path` 按**带扩展名的文件名**精确匹配，不写目录。匹配项不逐字段继承 `Default`，建议写全轴心和像素单位。未配置时使用 NML 加载结果，普通 PNG 默认轴心为底部中央。

### 自定义悬停提示

默认提示展示 `base_stats`、耐久和佩戴限制等信息。设置 `AccessoryAsset.tooltip_stats` 后，由委托替换属性区；委托异常时回退默认显示。

```csharp
asset.tooltip_stats = (tip, definition, durability, wornCount, storedCount) =>
{
    string value = durability < 0 ? "无限" : durability + "/" + definition.durability;
    tip.addLineText("耐久", value, null, false, false, 21);
};
```

无限耐久为 `-1`。人物界面的 `storedCount` 和城市仓库的 `wornCount` 为 `-1`，表示该数量不适用，不是库存或佩戴数为零。

## 事件与优先级

以下八类事件分别使用同名的 `action_*_priority` 属性，例如 `action_get_hit_priority`。默认值为 `-1`，数值越大越先执行，同级按实例 `uid` 升序执行。优先级修改从下一次分发生效。

| 回调 | 执行时机及返回值 |
| --- | --- |
| `action_attack_target` | 攻击目标时。返回 `false` 取消攻击并停止后续饰品攻击回调。 |
| `action_get_hit` | 原版减伤前。可修改 `ref float pDamage`；返回 `false` 取消伤害并停止后续饰品受击回调，保留原版受击流程。 |
| `action_heal` | 回血前。可修改 `ref float pHealAmount`；返回 `false` 取消回血并停止后续饰品回血回调。 |
| `action_before_death` | 死亡结算前。返回 `false` 阻止此次死亡，生命值至少为 1，不触发本次死亡通知。 |
| `action_death` | 实际死亡时通知。 |
| `action_on_level_up` | 升级后通知。 |
| `action_on_kill` | 击杀后通知。 |
| `action_special_effect` | 按游戏时间触发。`special_effect_interval` 以秒计，默认 0 表示停用；`special_effect_chance` 默认 1。 |

后四类通知不会因返回 `false` 而中断其他饰品。`action_on_equip`、`action_on_unequip` 和 `action_durability_zero` 是单件实例的 `void` 回调，不参与排序。完整参数见 [AccessoryDelegates.cs](Code/Assets/AccessoryDelegates.cs)。

**受击顺序会改变结果。** 输入伤害为 10 时，先加 4 再减半得到 7，反过来得到 9。写入 0 后返回 `true` 仍允许后续饰品增伤；要直接取消请返回 `false`。受击回调抛异常或写入非有限值时，仅撤销该次修改。原始伤害和最终伤害均为 0 时，原版仍可能结算最低 1 点伤害。

## 耐久、掉落与存档

- **耐久**：定义的 `durability` 为上限，非正值表示无限。框架不自动扣耐久，内容模组可写入实例的 `durability`。有限耐久从正数降至 0 时默认卸下；配置 `action_durability_zero` 可替换该行为。若保留零耐久实例，读档时恢复到至少 1，不重放归零回调。
- **掉落**：`can_drop` 默认 `true`。生物死亡后，击杀者优先尝试佩戴可掉落饰品；未能佩戴时尝试存入死亡格所在城市的饰品仓库。城市可在分配物品时将库存分给市民。
- **存档**：实例的 `uid`、槽位、耐久和 `custom_data` 随世界保存。`custom_data` 是字符串键值表，建议为键添加模组前缀。缺失定义的实例封存，不占有效槽位；恢复定义后可解封，不重放佩戴回调。
- **数据保护**：损坏的整段数据会备份到对应的 `.broken` 键，非法单条记录可跳过。高于当前支持版本的数据保留原样。`purgeSealed` 会清除封存记录，不要在依赖临时缺失时调用。
- **配方**：`recipe` 为资源 ID 与正整数数量组成的列表，`gold_cost` 的负值会归零。框架只提供数据和条件查询，不执行打造、扣除资源或金币，也不提供打造界面。

## 接口索引

| 入口 | 常用接口 |
| --- | --- |
| [AccessoryAPI](Code/AccessoryAPI.cs) | `ApiVersion`、`IsReady`、`RegisterType`、`RegisterGroup`、`RegisterAccessory`、`GetType`、`GetGroup`、`GetAccessory` |
| 条件查询 | `canWear`、`canCraft`、`getWearableAccessories`、`getCraftableAccessories` |
| 手动栏位加成 | `addSlotBonus`、`removeSlotBonus`、`getSlotBonus`、`getSlotBonusTotal` |
| 全局事件 | `OnAccessoryEquipped`、`OnAccessoryUnequipped`，参数均为 `Accessory` |
| 封存管理 | `getSealedCount`、`isSealed`、`purgeSealed` |
| [Actor 扩展方法](Code/Runtime/ActorAccessoryExtensions.cs) | `addAccessory`、`tryAddAccessory`、`hasAccessory`、`getAccessory`、`getAccessories`、`removeAccessory` 及槽位操作 |
| 定义与实例 | [种类](Code/Assets/AccessoryTypeAsset.cs) · [分组](Code/Assets/AccessoryAssetGroup.cs) · [饰品定义](Code/Assets/AccessoryAsset.cs) · [佩戴实例](Code/Assets/Accessory.cs) |

## 构建与许可

工程目标为 .NET Framework 4.8。默认目录为 `worldbox/Mods/WorldboxAccessories/`，需安装游戏、NML 和对应的 .NET Framework 开发包。在项目根目录运行 `dotnet build WorldboxAccessories.csproj -c Release`。若工程位于其他位置，使用 `-p:GameDir="游戏根目录"` 指定 WorldBox 安装目录。

仅 `Code/` 目录下的文件采用 MIT License，详见 [LICENSE](LICENSE)。
