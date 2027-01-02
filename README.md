# WorldboxAccessories

**v0.2.2** · [WorldBox](https://worldboxgame.com/) 0.51.x（实测 0.51.2）· [NeoModLoader](https://github.com/WorldBoxOpenMods/NeoModLoader)（NML）

WorldboxAccessories 为生物提供独立于原版装备的饰品栏位、编辑器和城市饰品仓库。**本模组提供框架，具体饰品由其他模组注册。** 框架不附带示例或测试饰品。

- [升级说明](#升级说明)
- [安装与操作](#安装与操作)
- [开发者接入](#开发者接入)
- [栏位与佩戴](#栏位与佩戴)
- [图标与佩戴外观](#图标与佩戴外观)
- [事件与优先级](#事件与优先级)
- [耐久、掉落与存档](#耐久掉落与存档)
- [接口索引](#接口索引)
- [构建与许可](#构建与许可)

## 升级说明

**从 v0.2.0 或 v0.2.1 升级到 v0.2.2 无需重开世界。** 先备份存档，退出游戏后替换旧版框架，只保留一份 GUID 为 `WorldboxAccessories` 的模组。人物和城市的饰品存档格式仍为 `1`。

**v0.2.2 更新**

- **悬停提示**：可按饰品设置[窗口宽度和最小高度](#自定义悬停提示)，未配置时沿用原版布局。
- **城市仓库**：修复新村继承已毁村庄库存的问题。已误存的物品不会自动删除。拖拽松手即保存发放顺序，交接写入失败时保留原库存。
- **存档与攻击**：保留 `custom_data` 中的特殊键名和日期字符串。取消对当前目标的攻击不再消耗命中名额，仍执行原版特质动作。

**从 v0.2.0 升级时还需注意**

- **存档与仓库**：读档时修复人物、封存记录和城市库存之间的实例编号冲突。只改 `custom_data` 也能随世界保存。城市发放失败时保留原件，仓库每次刷新只统计一次同款数量。详见[耐久、掉落与存档](#耐久掉落与存档)。
- **死亡效果**：`action_death` 改为确认死亡后才通知。依赖此回调救人的内容模组应改用 `action_before_death` 并返回 `false`。详见[免死与死亡通知的调用顺序](#免死与死亡通知的调用顺序)。
- **装卸与效果**：[装卸回调中不能再次卸下同一件饰品](#栏位与佩戴)。周期效果按游戏秒计时，支持小于一秒的间隔；回血回调报错或写入非有限值时，只撤销该件的改动。详见[事件与优先级](#事件与优先级)。

## 安装与操作

先安装 NML，再将本模组放入 `worldbox/Mods/WorldboxAccessories/`。确认该目录直接包含 `mod.json`、`Code/` 和 `Locales/`，不要多嵌套一层文件夹。安装提供饰品的内容模组后启动游戏。

| 界面 | 操作 |
| --- | --- |
| 人物主信息页 | 只显示已佩戴的饰品。左键跳转到编辑器，右键卸下所点实例，拖拽调整同类饰品顺序。 |
| 饰品编辑器 · 佩戴槽 | 左键定位饰品，右键卸下。拖到同类空槽可移动，拖到已占用槽可交换。淡显的种类图标表示空槽。 |
| 饰品编辑器 · 全部饰品 | 左键尝试佩戴，失败时提示原因。右键卸下同款中槽位编号最大的一件。拖拽列表只改变排序。 |
| 城市饰品仓库 | 按种类查看，拖拽结束时提交同类发放顺序，无需重开窗口。悬停可查看同款库存、单个生物的佩戴上限及当前实例的耐久。 |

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

- **种类**决定使用哪组槽位，未知种类会导致注册失败。**分组**决定在编辑器中的归类。未填写 `group_id` 或找不到对应分组时，饰品会归入内部默认组 `accessory.default`，**不在编辑器的“全部饰品”列表中显示**，但仍可通过 API 佩戴。要让玩家直接选择，请先注册自定义分组，再把该组 ID 填入 `group_id`。
- `AccessoryAsset` 是同款饰品共享的定义；`Accessory` 是单件实例。每件的耐久、槽位和自定义数据应写到实例上。
- 注册前设好事件回调。佩戴后才把空回调换成新委托，已有的事件列表可能不会刷新。不要直接修改已佩戴定义的 `type`，框架不会自动迁移槽位。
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

`canWear` 只检查佩戴条件，不检查生物是否存活、栏位是否可用、是否已达限戴数或存档是否可写。`can_wear` 为空时默认允许；`can_craft` 为空时默认不可打造。

## 栏位与佩戴

每个种类单独计算栏位，编号从 `0` 开始。上限由 `default_slots`、手动加成和生物属性加成共同决定。`max_repeat_count` 限制单个生物佩戴同款饰品的数量，默认 `-1` 表示不限，仍受槽位限制。

| 需要 | 调用示例 |
| --- | --- |
| 指定第二格佩戴 | `actor.tryAddAccessory("mymod.guard_ring", 1, out Accessory item)` |
| 查询上限、已用、空闲 | `actor.getAccessoryMaxSlots(typeId)`、`actor.getAccessoryUsedSlots(typeId)`、`actor.getAccessoryFreeSlots(typeId)` |
| 查找实例 | `actor.getAccessory(assetId)`、`actor.getAccessoryAt(typeId, slot)`、`actor.getAccessories(typeId)` |
| 移动或交换 | `actor.moveAccessoryToSlot(item, targetSlot)`、`actor.swapAccessorySlots(typeId, slotA, slotB)` |
| 精确卸下 | `item.unequip()`、`actor.removeAccessory(item)`、`actor.removeAccessoryAt(typeId, slot)` |

`tryAddAccessory` 成功返回 `Success`，失败时输出实例为 `null`。城市发放时，接收失败不扣除该件库存。

| 失败原因 | `AccessoryEquipResult` |
| --- | --- |
| 生物、饰品或种类无效 | `InvalidActor`、`InvalidAsset`、`InvalidType` |
| 佩戴条件不符或同款已达上限 | `CannotWear`、`RepeatLimitReached` |
| 指定槽越界、已占用或没有空槽 | `SlotOutOfRange`、`SlotOccupied`、`NoFreeSlot` |
| 人物数据尚不可用（`actor.data == null`）、框架正在恢复饰品数据，或该人物的饰品存档格式版本过高 | `SaveLocked`。前两种情况可待数据就绪后重试；格式版本过高时保留原数据并禁止写入。 |
| 条件或佩戴回调期间失去归属、定义失效，或交接写入失败 | `EquipInterrupted`。撤销试戴，保留原库存；已执行的回调副作用不会撤销。存图补写不会重放回调。 |

佩戴、卸下回调和对应的全局通知执行期间，再次卸下**正在处理的同一件**会返回 `false`，不会排队重试。仍可联动操作其他实例，包括同款饰品。`action_on_unequip` 可读取旧槽；`OnAccessoryUnequipped` 时已离槽，但仍可读取原 `wearer`。

### 两种加槽方式

**按来源手动调整**：同一生物、种类和 `sourceKey` 重复设置时覆盖旧值，不同来源相加。负数收缩栏位，设为 `0` 只移除该来源。生物为空、种类未注册或所需的 `sourceKey` 为空时，增删不生效，查询返回 `0`。人物数据不可用、恢复中或有高版本写锁时也不增删加成。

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

人物页、饰品编辑器和城市仓库共用以下尺寸设置，单位为游戏 UI 单位。宽高可以单独设置，不依赖 `tooltip_stats`。省略或设为非正值时，宽度沿用原版，高度随内容变化。`tooltip_height` 是最小高度，长文本换行后可继续撑高窗口。

```csharp
asset.tooltip_width = 180f;
asset.tooltip_height = 140f;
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
| `action_attack_target` | 返回 `false` 取消对当前目标的攻击并停止本次饰品分发，保留原版特质动作。返回原版 `Continue`，不计命中、不消耗命中名额，仍可检查其他目标。 |
| `action_get_hit` | 原版减伤前。可修改 `ref float pDamage`；返回 `false` 取消伤害并停止后续饰品受击回调，保留原版受击流程。 |
| `action_heal` | 回血前。可修改 `ref float pHealAmount`；抛错或写入非有限值时仅撤销该件的修改。返回 `false` 取消回血并停止分发。最终按非负整数截断，并限制上限以避免加法溢出。 |
| `action_before_death` | `Actor.checkCallbacksOnDeath` 执行前。返回 `false` 拦截此次濒死反应，生命值至少恢复到 1。 |
| `action_death` | `Actor.die` 首次执行完 `setAlive(false)` 后、原版死亡清理和饰品掉落前通知。此时 `isAlive()` 已为 `false`，仍可读取原佩戴者的饰品。 |
| `action_on_level_up` | 升级后通知。 |
| `action_on_kill` | 击杀者的 `Actor.newKillAction` 返回后通知。常规战死时早于死者的 `action_death`。 |
| `action_special_effect` | 每件从佩戴或读档恢复时独立计时。`special_effect_interval` 以游戏秒计，支持 `0.25f` 等亚秒间隔，非正值停用；`special_effect_chance` 默认 1。在到期后的首次更新判定，跨过多个周期只判定一次，不补发，保留不足一周期的余量。 |

后四类通知不会因返回 `false` 而中断其他饰品。`action_on_equip`、`action_on_unequip` 和 `action_durability_zero` 是单件实例的 `void` 回调，不参与排序。完整参数见 [AccessoryDelegates.cs](Code/Assets/AccessoryDelegates.cs)。

**受击顺序会改变结果。** 输入伤害为 10 时，先加 4 再减半得到 7，反过来得到 9。写入 0 后返回 `true` 仍允许后续饰品增伤；要直接取消请返回 `false`。受击回调抛异常或写入非有限值时，仅撤销该次修改。原始伤害和最终伤害均为 0 时，原版仍可能结算最低 1 点伤害。

### 免死与死亡通知的调用顺序

常规战死时，顺序为：死者的 `action_before_death` → 原版死亡反应和批次判死 → 击杀奖励及击杀者的 `action_on_kill`（有有效击杀者时）→ 死者的 `action_death` → 原版清理 → 饰品掉落。事件优先级只调整同一事件内的顺序。

- **免死**请在 `action_before_death` 返回 `false`。仅降到 0 血不算死亡；若原人物在批次判死前获救，不发死亡通知，也不掉落。以后真正死亡时仍可触发。
- **死亡效果**请用 `action_death`。确认死亡时，每件仍佩戴且配置了该回调的饰品各触发一次，`can_drop = false` 不影响通知。此时回血或返回 `false` 都不能撤销死亡，也不会中断后续通知；轮到某件前若已卸下，则跳过该件。
- 老死、直接调用 `die`、转化为新生物时，只要原人物在 `die` 内首次由活变死，就为原人物分发死亡通知，不要求计入原版死亡统计。直接死亡可能绕过 `action_before_death`。死亡动画重复销毁、换图清理或仅调用 `Dispose` 不补发。

### 补丁兼容性排查

若启动或重载时出现下列警告，请核对游戏版本及其他修改同一方法的模组：

- `Actor.die` 无法唯一定位 `setAlive(false)`：框架停用饰品死亡通知与掉落，不会改在濒死时提前通知。
- `Actor.updateStats` 未找到特质合并后的注入点：饰品的 `base_stats` 不会生效。

## 耐久、掉落与存档

- **耐久**：定义的 `durability` 为上限，非正值表示无限。框架不自动扣耐久，内容模组可写入实例的 `durability`。有限耐久从正数降至 0 时默认卸下；若此时正在佩戴，则中止本次佩戴并返回 `EquipInterrupted`，不扣源库存。配置 `action_durability_zero` 可替换默认行为。读档恢复佩戴、击杀者接收或城市发放时，有限耐久会限制在 `1` 到当前上限之间。若归零回调保留了零耐久实例，此时耐久会恢复到 `1`，不重放归零回调。
- **掉落**：`can_drop` 默认 `true`。存活的击杀者优先尝试佩戴，否则尝试存入**死亡格所在城市**的仓库，而非按死者所属城市入库。当地无城、仓库已满或不可写时，未被接收的饰品会丢失。城市可将库存分给市民。转交时沿用原件的 `custom_data` 和 `uid`，若接收方已有相同编号，则为转入件重新编号。
- **存档**：实例的 `uid`、槽位、耐久和 `custom_data` 随世界保存。`custom_data` 是字符串键值表，建议为键添加模组前缀。单独新增、修改、删除键或清空字典后，直接存图即可，无需重新装卸或改动耐久。
- **封存**：缺少定义的实例暂不占用有效槽位，恢复定义后可解封，不重放佩戴回调。`purgeSealed` 会清除封存记录，不要在依赖临时缺失时调用。
- **编号冲突**：读档时检查可读取的佩戴、封存和城市库存记录。不同实例共用同一 `uid` 时，保留先读到的编号，给后续冲突实例重新编号。修复前将原始数据备份到对应扩展键的 `.uid_backup`，不覆盖已有备份。
- **格式保护**：整段损坏的数据备份到对应的 `.broken` 键，非法单条记录可跳过。若人物或城市的饰品数据 `version` 高于 `1`，框架保留该段原始数据，禁止写入。这里比较的是存档格式版本，不是模组版本号。
- **配方**：`recipe` 为资源 ID 与正整数数量组成的列表，`gold_cost` 的负值会归零。框架只提供数据和条件查询，不执行打造、扣除资源或金币，也不提供打造界面。

## 接口索引

运行时请用 `AccessoryAPI.ApiVersion` 查询实际加载的框架版本。直接引用常量 `AccessoryAPI.VERSION` 时，编译器可能将旧版本号写入内容模组的程序集。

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
