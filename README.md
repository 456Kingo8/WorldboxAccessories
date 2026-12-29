# WorldboxAccessories

为 [WorldBox](https://worldboxgame.com/) 模组提供**通用饰品 API** 的 NeoModLoader 模组。灵感来自 Minecraft 的 Curios API，数据与事件模型参考原版 `ActorTrait` 体系。

其他模组可以通过本模组注册饰品种类、分组与饰品定义，把饰品佩戴到任意生物（`Actor`）身上，并接收战斗、回血、死亡、升级、击杀、耐久等时机的回调；本模组同时提供生物窗口饰品栏位展示与饰品编辑器。

## 特性

- **注册表体系**：`AccessoryTypeAssetLibrary`（饰品种类 / 槽位）、`AccessoryAssetGroupLibrary`（分组）、`AccessoryAssetLibrary`（饰品定义），结构与原版 `ActorTraitLibrary` 一致；`AccessoryType` 向所有模组开放注册。
- **槽位与佩戴**：按种类提供槽位，支持槽位加成/收缩、重复佩戴、指定槽位；`Accessory` 为佩戴实例。
- **事件回调**：攻击、受击、回血、死亡前（最低优先级，返回 `false` 可免疫死亡）、死亡、升级后、击杀后、耐久归零、周期效果、佩戴/卸下。
- **属性加成**：`AccessoryAsset.base_stats`（原版 `BaseStats`），通过 Harmony transpiler 在 `Actor.updateStats` 中于全部 trait 之后叠加，原版逻辑保持不变。
- **耐久度**：参考原版装备的耐久度，默认无限耐久；本模组不提供耐久损失方法，归零后触发 `action_durability_zero`（默认移除该饰品）。
- **死亡掉落**：`can_drop` 控制是否掉落，沿用原版装备掉落流程与拾取规则（transpiler 注入）。
- **配方与金币消耗**：`recipe` 使用 `List<(string resource_id, int count)>` 绑定任意多个资源数量，`gold_cost` 为金币消耗（本期仅提供数据与查询，不实现打造）。
- **UI**：生物窗口装备栏正下方显示饰品栏位（原版装备样式、分隔栏、全部/仅已佩戴切换、鼠标拖拽排序、允许自定义背景并回退原版）；`ActorAccessoryEditor` 与 `ActorAccessoryEditorButton` 实时查询游戏内注册的饰品与分组。
- **持久化**：随世界存档保存与恢复，缺失资产封存并在重新注册后自动恢复，异常隔离不坏档。

## 环境要求

- WorldBox 0.51.x
- [NeoModLoader](https://github.com/WorldBoxOpenMods/NeoModLoader)（NML）

## 安装

将本模组文件夹放在 `worldbox/Mods/WorldboxAccessories/` 下，通过 NeoModLoader 加载。

其他模组依赖本模组：在自身 `mod.json` 的 `Dependencies` 中加入 `"WorldboxAccessories"`，并引用 `WorldboxAccessories.dll` 中 `WorldboxAccessories` 命名空间的公开类型。

## 快速开始（模组开发者）

```csharp
using WorldboxAccessories;

// 1. 注册饰品种类（其他模组可注册自己的种类）
AccessoryAPI.RegisterType(new AccessoryTypeAsset {
    id = "mymod.ring",
    default_slots = 2
});

// 2. 注册分组
AccessoryAPI.RegisterGroup(new AccessoryAssetGroup {
    id = "mymod.rings",
    name = "mymod.group.rings"
});

// 3. 注册饰品定义
AccessoryAPI.RegisterAccessory(new AccessoryAsset {
    id = "mymod.fire_ring",
    type = "mymod.ring",
    group_id = "mymod.rings",
    name = "mymod.item.fire_ring",
    path_icon = "mymod/icons/fire_ring",

    base_stats = new BaseStats { [Stats.damage] = 3f },
    durability = 100,
    can_drop = true,
    recipe = new List<(string resource_id, int count)> { ("iron", 5), ("fire_crystal", 1) },
    gold_cost = 50,

    can_wear = (actor, asset) => actor.isAlive(),
    can_craft = (actor, asset) => actor.kingdom != null,

    action_before_death = (self, tile) => true, // 返回 false 可免疫此次死亡
    action_get_hit = (self, attacker, tile) => true,
    action_attack_target = (self, target, tile) => true,
    action_heal = (self, ref float amount, tile) => true,
    action_special_effect = (self, tile) => true,
    special_effect_interval = 5f,
    action_on_level_up = (actor, newLevel) => true,
    action_on_kill = (self, victim, tile) => true,
    action_durability_zero = (acc, actor) => acc.unequip()
});

// 4. 佩戴与查询
Accessory acc = actor.addAccessory("mymod.fire_ring");
int free = actor.getAccessoryFreeSlots("mymod.ring");

// 5. 槽位加成 / 调整
AccessoryAPI.addSlotBonus(actor, "mymod.ring", "mymod.trait_giant", 1);
actor.moveAccessoryToSlot(acc, 1);
```

主要接口：

| 类型 | 说明 |
| --- | --- |
| `AccessoryAPI` | 注册、查询、槽位加成、全局事件、版本（`ApiVersion`） |
| `AccessoryTypeAsset` / `AccessoryTypeAssetLibrary` | 饰品种类与默认槽位数 |
| `AccessoryAssetGroup` / `AccessoryAssetGroupLibrary` | 饰品分组 |
| `AccessoryAsset` / `AccessoryAssetLibrary` | 饰品定义、委托、属性/耐久/配方等数据 |
| `Accessory` | 佩戴实例（`uid`、`slot`、`durability`、`custom_data`） |
| `Actor` 扩展方法 | `addAccessory` / `removeAccessory` / `hasAccessory` / `getAccessories` / 槽位查询等 |
| `ActorAccessoryEditor` / `ActorAccessoryEditorButton` | 饰品编辑器与条目按钮 |

## 仓库结构

```
WorldboxAccessories/
├─ WorldboxAccessories.csproj  net48 类库工程（引用游戏 / NML / 0Harmony 程序集）
├─ Code/                       C# 源码（MIT License 适用范围）
├─ Locales/                    本地化文件（中英文）
├─ mod.json                    NML 模组声明（GUID: WorldboxAccessories）
├─ LICENSE                     Input 提供的 MIT License（仅 /Code 下文件适用）
└─ .gitignore                  忽略 IOFile/、bin/、obj/、IDE 与日志
```

> 需求文档与 NML 框架参考位于本地 `IOFile/Output/`，属于本地工作区，不纳入版本库。

## 构建

```bash
dotnet build WorldboxAccessories.csproj
```

- 默认按 `Mods/WorldboxAccessories/` 位置推断游戏根目录（上两级）；其他目录可用 `-p:GameDir=<游戏根目录>` 覆盖。
- 引用 `worldbox_Data/StreamingAssets/mods/NML/Assembly-CSharp-Publicized.dll`、`worldbox_Data/StreamingAssets/mods/NeoModLoader.dll`、`worldbox_Data/StreamingAssets/mods/NML/Assemblies/0Harmony.dll` 及 `worldbox_Data/Managed/` 下的 UnityEngine 程序集。
- 输出 `WorldboxAccessories.dll`；`IOFile/` 不参与编译。

## 项目状态

需求设计与仓库骨架已完成，功能实现进行中。

## 许可证

仅 `/Code` 目录下文件采用 MIT License，详见 [LICENSE](LICENSE)。
