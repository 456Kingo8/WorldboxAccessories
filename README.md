# WorldboxAccessories

为 [WorldBox](https://worldboxgame.com/) 模组提供**通用饰品 API** 的 NeoModLoader 模组。灵感来自 Minecraft 的 Curios API，数据与事件模型参考原版 `ActorTrait` 体系。

其他模组可以通过本模组注册饰品种类、分组与饰品定义，把饰品佩戴到任意生物（`Actor`）身上，并接收战斗、回血、死亡、升级、击杀、耐久等时机的回调；本模组同时提供生物窗口饰品栏位展示与饰品编辑器。

## 特性

- **注册表体系**：`AccessoryTypeAssetLibrary`（饰品种类 / 槽位）、`AccessoryAssetGroupLibrary`（分组）、`AccessoryAssetLibrary`（饰品定义），结构与原版 `ActorTraitLibrary` 一致；`AccessoryType` 向所有模组开放注册。
- **槽位与佩戴**：按种类提供槽位，支持槽位加成/收缩、重复佩戴、指定槽位；`Accessory` 为佩戴实例。
- **事件回调**：攻击、受击、回血、死亡前（最低优先级，返回 `false` 可免疫死亡）、死亡、升级后、击杀后、耐久归零、周期效果、佩戴/卸下。
- **属性加成**：`AccessoryAsset.base_stats`（原版 `BaseStats`），通过 Harmony transpiler 在 `Actor.updateStats` 中于全部 trait 之后叠加，原版逻辑保持不变。
- **耐久度**：参考原版装备的耐久度，默认无限耐久；本模组不提供耐久损失方法，归零后触发 `action_durability_zero`（默认移除该饰品）。
- **死亡掉落**：`can_drop` 控制是否掉落；死亡后击杀者优先尝试佩戴，无法佩戴时存入死亡格所在城市饰品仓库，并由城市在分配物品时分配给市民。
- **配方与金币消耗**：`recipe` 使用 `List<(string resource_id, int count)>` 绑定任意多个资源数量，`gold_cost` 为金币消耗（本期仅提供数据与查询，不实现打造）。
- **UI**：生物窗口主信息页签“概况”上方显示已佩戴饰品区块（20×20 原版按钮样式、每行 9 格自动换行、悬浮 tooltip 含属性/耐久/最大佩戴数、左键跳转编辑器、右键卸下、鼠标拖拽排序、允许自定义背景并回退原版）；饰品编辑器以窗口独立页签（`AccessoryTab`）按分组凹槽展示全部已注册饰品，支持凹槽拖拽排序、左键佩戴/右键卸下与传奇稀有度边框；城市窗口新增独立“饰品仓库”页签（`CityAccessoryTab`），按种类分槽位展示仓库饰品并支持原版凹槽拖拽排序；`ActorAccessoryEditor` 与 `ActorAccessoryEditorButton` 实时查询游戏内注册的饰品与分组。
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

### 动作回调返回值含义（`true` / `false`）

| 回调 | 返回 `true` | 返回 `false` | 备注 |
| --- | --- | --- | --- |
| `action_attack_target` | 放行，本次攻击正常造成伤害与后续流程 | **拦截**：取消本次攻击（目标不扣血、不触发击退/击杀等），并短路后续饰品的该事件 | 可拦截；返回 false 时仍会手动触发现有原版 trait 的 `action_attack_target` |
| `action_get_hit` | 放行，本次伤害正常结算 | **拦截**：取消本次伤害（伤害置 0、不扣血），短路后续饰品 | 可拦截；不跳过整个原版 `getHit`，原版荆棘/受击状态等 trait 仍会触发 |
| `action_heal` | 放行，`ref pHealAmount` 修改后的回血量生效 | **拦截**：取消本次回血（血量不变），短路后续饰品 | 可拦截；多个饰品按 uid 顺序修改 `ref` 叠加 |
| `action_before_death` | 放行，继续正常死亡流程（并继续后续饰品） | **拦截**：免疫此次死亡，生物存活且血量至少修正为 1，跳过 `action_death`，短路后续饰品 | 可拦截；仅真正将死时调用，最低优先级，无内置冷却 |
| `action_death` | 放行 | 仅记录结果，**不改变死亡事实**（死亡已确定） | 后置通知，不短路；每次死亡每实例仅触发一次 |
| `action_special_effect` | 本次视为已生效 | 本次视为未生效（仅记录，不影响后续周期调度） | 后置通知，不短路；受 `special_effect_interval` 与 `chance` 控制 |
| `action_on_level_up` | 放行（`null` 等价于返回 true） | 仅记录结果，不撤销已发生的升级 | 后置通知，不短路；异常按放行处理 |
| `action_on_kill` | 放行（`null` 等价于返回 true） | 仅记录结果，不撤销已发生的击杀 | 后置通知，不短路；仅击杀者为佩戴者时触发 |
| `action_on_equip` / `action_on_unequip` / `action_durability_zero` | 无返回值（`void`） | 无返回值（`void`） | 回调异常仅记录日志；`action_durability_zero` 为 `null` 时默认移除该饰品 |
| `can_wear` / `can_craft`（判定委托） | 允许佩戴 / 允许打造 | 拒绝佩戴（`CannotWear`）/ 不可打造 | `can_wear == null` 视为允许；`can_craft == null` 视为不可打造 |

> 可拦截事件（攻击、受击、回血、死亡前）中，多个饰品按 **`uid` 升序**依次调用，任一返回 `false` 立即短路；后置通知类全部依次调用。异常按放行处理并记录日志。详细规则见第 6 节。

## 仓库结构

```
WorldboxAccessories/
├─ WorldboxAccessories.csproj  net48 类库工程（引用游戏 / NML / 0Harmony 程序集）
├─ Code/                       C# 源码（MIT License 适用范围）
├─ Locales/                    本地化文件（简体中文 cz / 繁体中文 ch / 英文 en）
├─ mod.json                    NML 模组声明（GUID: WorldboxAccessories）
├─ LICENSE                     Input 提供的 MIT License（仅 /Code 下文件适用）
└─ .gitignore                  忽略 IOFile/、bin/、obj/、IDE 与日志
```

> 第一期需求文档已归档至本地 `IOFile/Archive/ver0.1.0/`，NML 框架参考与当前阶段文档位于 `IOFile/Output/`；`IOFile/` 属于本地工作区，不纳入版本库。

## 项目状态

第一期功能已实现并通过静态验证与实机自测（第二轮 Bug 修复复测全部通过），当前版本 v0.1.0。

### 1. 工程与 NML 接入

- [x] `mod.json`：`name` / `author` / `version`（`0.1.0`）/ `description` / `GUID`（`WorldboxAccessories`）/ `iconPath` / `tags` / `Dependencies` / `OptionalDependencies`
- [x] `icon.png` 模组图标
- [x] `Locales/` 中英文文案（`zh` / `en`）
- [x] `default_config.json`（本期无可配置项，暂不创建）
- [x] `Code/` 源码目录按模块划分（资产、实例、分发、持久化、UI、补丁）
- [x] 入口类 `BasicMod<...>`：`OnModLoad` 初始化顺序（注册表 → Harmony 补丁 → 事件分发 → UI 补丁）
- [x] 实现 `IReloadable` 且重载幂等（不重复注册资产、不重复打补丁、不重复挂事件）
- [x] 统一日志前缀 `[WorldboxAccessories]`
- [x] `AccessoryAPI.ApiVersion`（`0.1.0`）与 `AccessoryAPI.IsReady`

### 2. 数据资产与注册表

#### 2.1 注册表库公共规范

- [x] `list` / `dict` 结构与 `AssetLibrary<T>` 一致
- [x] `add / get / tryGet / contains / getAll / clone / remove`
- [x] 重复注册不覆盖并返回已有条目、记录错误日志
- [x] `remove` 后重新注册同 id 允许（封存记录的自动恢复随后续持久化阶段接入）
- [x] id 规范校验（非空、无空白、区分大小写、唯一）
- [x] 初始化顺序固定：种类库 → 分组库 → 饰品库

#### 2.2 AccessoryType

- [x] `AccessoryType` 运行期只读视图：`id` / `default_slots` / `asset` / `AccessoryType.of(id)`
- [x] `AccessoryTypeAsset`：`id` / `default_slots` / `name` / `color` / `path_icon` / `path_slot_background` / `order`
- [x] `AccessoryTypeAssetLibrary`：`getType(id)`、`remove(id)`（在用实例的封存行为随持久化阶段接入）
- [x] 开放注册：其他模组可注册自定义 `AccessoryType`（注册/移除在槽位、窗口与编辑器中的联动随后续阶段接入）
- [x] 默认分组（`accessory.default`）与回退告警

#### 2.3 AccessoryAssetGroup

- [x] `AccessoryAssetGroup` 字段：`id` / `name` / `color` / `path_icon` / `order`
- [x] `AccessoryAssetGroupLibrary` 接入初始化顺序

#### 2.4 AccessoryAsset

- [x] 基础字段：`id` / `type` / `group_id` / `name` / `description` / `path_icon` / `path_background` / `rarity` / `order`
- [x] 判定委托：`can_wear`（null 视为 true）、`can_craft`（null 视为 false）
- [x] 动作字段：`action_before_death` / `action_death` / `action_get_hit` / `action_attack_target` / `action_heal` / `action_special_effect` / `action_on_equip` / `action_on_unequip` / `action_on_level_up` / `action_on_kill` / `action_durability_zero`
- [x] 周期字段：`special_effect_interval` / `special_effect_chance`
- [x] 数据字段：`base_stats` / `durability` / `can_drop` / `recipe` / `gold_cost`
- [x] 注册校验：`type` 未注册拒绝；`group_id` 缺失回退；`recipe` 非法条目拒绝；各数值钳制规则
- [x] `clone(newId, fromId)`：深拷贝定义、委托引用共享

### 3. 运行期实例与槽位

- [x] `Accessory` 实例字段：`asset` / `uid` / `wearer` / `type_id` / `slot` / `is_equipped` / `durability` / `max_durability` / `is_infinite_durability` / `custom_data` / `unequip()`
- [x] `uid` 单调递增分配（世界级计数器随存档保存、读档不复用随持久化阶段接入）
- [x] `AccessoryComponent` 首次佩戴延迟创建：`slots` / `bonus_slots` / 周期计时器 / 分发缓存
- [x] 槽位上限：`max(0, default_slots + Σ bonus_slots)`
- [x] 自动选最小空槽 / 指定槽位 / 槽位收缩超限保留 / 扩容立即生效
- [x] 佩戴校验顺序与 `AccessoryEquipResult` 枚举（`Success` / `InvalidAsset` / `InvalidActor` / `InvalidType` / `CannotWear` / `SlotOutOfRange` / `SlotOccupied` / `NoFreeSlot`）
- [x] 佩戴流程：分配 uid → 占槽 → 计时器 → `action_on_equip` → `OnAccessoryEquipped`
- [x] 卸下流程：标记 → `action_on_unequip` → 移除槽位/计时器 → `OnAccessoryUnequipped` → `wearer = null`
- [x] 死亡生物不可佩戴、允许卸下；同定义允许重复佩戴
- [x] 槽位加成 API：`addSlotBonus` / `removeSlotBonus` / `getSlotBonus` / `getSlotBonusTotal`（`sourceKey` 幂等覆盖、可为负）
- [x] 槽位调整：`moveAccessoryToSlot` / `swapAccessorySlots`（同种类、超限槽规则、不改 uid/耐久、不触发回调、持久化）

### 4. 事件分发与生命周期

- [x] Harmony 挂接攻击、受击、回血、死亡前、死亡、升级、击杀调用点，与原版 trait 同时机且不改变其返回值
- [x] 可拦截事件按 `uid` 升序短路；后置事件全部依次调用
- [x] `action_before_death`：最低优先级（`Priority.Low` / `Last`）、仅真正将死时调用；返回 `false` 取消死亡（存活、血量至少 1）、短路、跳过 `action_death`；无内置冷却
- [x] `action_heal`：`ref pHealAmount` 修改按调用顺序生效；返回 `false` 取消本次回血
- [x] `action_on_level_up` / `action_on_kill`：默认 `return true`、不短路、不撤销、异常隔离
- [x] 周期效果：游戏时间计时、`interval <= 0` 禁用、`chance` 概率、使用 `Randy`
- [x] 耐久归零：`> 0 → 0` 触发一次、`0 → 0` 不重复、恢复后重新武装；`null` 默认移除；异常回退移除
- [x] 异常隔离：记录事件名/饰品 id/uid/生物 id，按放行继续
- [x] 分发快照与重入语义（中途卸下不再接收、新增不接收本次）
- [x] 分发缓存随佩戴/卸下/资产注册移除失效重建（封存恢复的联动随持久化阶段接入）
- [x] 死亡清理：`action_death` 一次死亡一次；生物 `Dispose` 释放组件（世界清空依赖弱引用表随生物释放）

### 5. 属性、耐久、掉落与配方

- [x] `base_stats`：`Actor.updateStats` 的 Harmony transpiler 注入，位于全部 trait 之后、原版后续逻辑之前；按 `uid` 升序叠加；并行 Job 仅读不可变快照
- [x] `can_drop`：`Actor.die` Postfix 触发；仅死亡成立且非免疫时触发；击杀者优先按正常流程佩戴，无法佩戴时存入死亡格所在城市饰品仓库并在 `City.giveItem` 分配时分配；携带 id/uid/耐久/`custom_data`；移除不触发卸下回调
- [x] 耐久：默认无限（`-1`）、实例 setter 夹紧 `[0, max]`；本模组不提供损失方法，使用/战斗/遗物不扣耐久
- [x] `recipe` / `gold_cost`：只读数据、`List` + 二元组任意多资源、`gold_cost` 负值钳制；不实现打造方法与 UI

### 6. 持久化与兼容

- [x] Actor 模组扩展数据 JSON（`version` / `accessories` / `sealed` / `bonus_slots`，含 `durability`）
- [x] 变更后即时序列化写入 Actor 扩展数据（随原版写档落盘）；只存基础类型
- [x] 读档校验恢复：槽位占用冲突取最小空槽；单条非法跳过并告警；恢复不触发回调与事件
- [x] 耐久恢复：有限耐久夹紧 `[1, max]`（0 按 1）、无限固定 `-1`、不触发归零回调
- [x] 封存记录：不占槽、不触发、资产重注册后自动恢复；`purgeSealed` / `isSealed` / `getSealedCount`
- [x] 损坏 JSON 保留备份键 `<key>.broken`；高版本数据原样保留；写入完整重写
- [x] 生物移除（`Actor.Dispose`）释放组件与状态；世界清空清理未拾取掉落物（组件弱引用随生物释放）

### 7. 对外 API（对应需求文档第 9 节）

- [x] `AccessoryAPI` 注册快捷方法（`RegisterType` / `RegisterGroup` / `RegisterAccessory` / `GetType` / `GetAccessory` / `GetGroup`）
- [x] `Actor` 扩展方法：佩戴、卸下、查询、槽位、槽位调整
- [x] `canWear` / `canCraft` / `getWearableAccessories` / `getCraftableAccessories`
- [x] 全局事件 `OnAccessoryEquipped` / `OnAccessoryUnequipped`（异常隔离、不持久化、读档不触发）
- [x] 管理接口与 `ApiVersion` / `IsReady`

### 8. UI

#### 8.1 生物窗口饰品区块（main_info）

- [x] 主信息页签“概况”（`ui_general:overview`）上方独立区块（标题 + 格子区），标题带原版同款阴影；随窗口滚动，不改动原版区块
- [x] 仅显示已佩戴饰品（含超限槽位实例），未佩戴时区块隐藏；封存记录不渲染
- [x] 槽位 20×20 原版按钮样式（已佩戴金色底 + 金色描边 + 图标内缩 2），每行 9 个自动换行
- [x] 原版 trait 风格 tooltip：名称、稀有度文本与星级、种类、描述、属性加成、空行、耐久度、最大佩戴数
- [x] 左键点击已佩戴槽位跳转编辑器并平滑滚动到对应条目；右键卸下该槽位饰品
- [x] 拖拽排序：同种类移动/交换（含超限槽规则）、跨种类或非法目标取消、不触发回调、持久化
- [x] 佩戴/卸下/槽位变化/注册表变化即时刷新；活动窗口缓存 + 页签轻量快速路径，不每帧重建、关窗无泄漏
- [x] 自定义背景：`path_background` / `path_slot_background` 加载、缓存与回退原版

#### 8.2 饰品编辑器

- [x] 独立窗口页签 `AccessoryTab`（克隆原版 trait 编辑器页签），页内容 `content_accessory_editor`（标题栏 + 说明 + 全部栏位区 + 分组列表）
- [x] 按 `AccessoryAssetGroup` 分组以凹槽展示全部已注册饰品（默认分组除外）；实时查询注册表，动态增删即时重建；空槽位按种类渲染
- [x] 凹槽使用原版 `windowInnerSliced` 浅色背景 + `GridLayoutGroupExtended` 9 列，组内条目支持原版 `DraggableLayoutElement` 拖拽排序（会话内保留顺序）
- [x] `ActorAccessoryEditorButton`：左键佩戴 1 件（支持重复与最大佩戴数限制）、右键卸下槽位最靠后实例；失败仅告警不产生半状态；未佩戴 0.7 灰度、已佩戴变亮
- [x] 传奇稀有度已佩戴时显示原版 `IconOutline` 边框（透明度 0.45）
- [x] 佩戴/卸下与注册表变化实时同步按钮状态；目标生物死亡时佩戴被拒、卸下可用

#### 8.3 城市饰品仓库页签

- [x] 城市窗口独立页签 `CityAccessoryTab`（克隆 Inventory 页签，初始位于家庭 Family 页签按钮下方）
- [x] 页签 `tab_elements` 包含原版 `header_top`（顶部村庄信息：年龄/声望/人口/战士/领土/忠诚度与篝火动画）与饰品仓库标题栏
- [x] 页内容按 `AccessoryType` 分完整槽位区块展示，凹槽背景使用原版 `ui/special/windowInnerSliced`，种类名以 10 号字 0.3 透明度作为背景文字
- [x] 槽位每行 9 个、20×20 无边框直接显示贴图，支持 `GridLayoutGroupExtended` + `DraggableLayoutElement` 原版凹槽拖拽排序
- [x] 仓库数据随城市 `custom_data_string` JSON 持久化；击杀者优先佩戴，无法佩戴时存入所在城市仓库，并在 `City.giveItem` 分配物品时分配饰品

#### 8.4 资源与本地化

- [x] 本模组不内置 UI 贴图，默认全部复用原版资源（`ui/special/button`、`windowInnerSliced`、`tooltips/tooltip_trait`）
- [x] 自定义素材路径字段缺失/加载失败/来源模组卸载时回退原版
- [x] 新增文案通过 `Locales`（cz 简体中文 / ch 繁体中文 / en 英文）加载

### 9. 验证与验收

- [x] 第一轮 + 第二轮实机自测完成：AC-05 / AC-06 / AC-09 / AC-25 / AC-26 / AC-30 复测全部通过；需临时测试项与二期验证项记录在 `IOFile/Archive/ver0.1.0/Output/第一期自测清单.md` 与 `IOFile/Output/测试需求.md`
- [x] `dotnet build WorldboxAccessories.csproj` 0 错误 0 警告
- [x] NML 实机加载与热重载无异常、无重复注册/补丁/事件（AC-24 通过）
- [x] 存档往返验证通过（AC-11）；缺失资产封存恢复、损坏数据与高版本场景需临时测试
- [ ] 性能：无饰品生物零额外开销；1000 生物 × 5 饰品无明显卡顿与持续 GC
- [x] 与原版 trait 共存验证通过（AC-06 原版荆棘反伤特质）；其他 Harmony 模组共存待二期验证
- [x] README 与实际实现保持一致

## 下一步计划

- [ ] **将自定义饰品栏位注册为 BaseStats 属性（可行性：可行）**
  - 现状：饰品槽位上限目前由 `AccessoryTypeAsset.default_slots` + 代码级槽位加成（`addSlotBonus/removeSlotBonus`）计算，特质/状态无法直接通过 `base_stats` 提供栏位。
  - 方案：模组加载时为每个 `AccessoryType` 在 `AssetManager.base_stats_library` 注册自定义 `BaseStatAsset`（如 `accessory_slots_ring`，附带本地化与图标）；`Actor.updateStats` 合并 trait/status/饰品 `base_stats` 后，`AccessoryComponent.GetMaxSlots(typeId)` 读取 `actor.stats.get(slotStatId)` 作为动态栏位加成，从而允许任意特质、状态、饰品通过 `base_stats` 添加特定饰品栏位。
  - 注意点：自定义 `BaseStatAsset` 需在 `BaseStats.set` 之前注册；槽位随 `updateStats` 变化，需要触发佩戴者 UI 刷新（`setStatsDirty` 后下一帧）；`BaseStatsHelper.showBaseStats` 会按注册的 translation_key/图标在 tooltip 中展示栏位加成；动态注册/移除 `AccessoryType` 时需同步注册/清理对应 `BaseStatAsset`；需验证与 `base_stats` 循环依赖（饰品自身 `base_stats` 增加自身种类栏位）及存档读档后刷新顺序。
- [ ] 打造/配方系统接入（本期仅提供 `recipe`、`gold_cost` 数据与 `can_craft` 委托）。
- [ ] 更丰富的自定义 UI 素材字段与饰品栏位拖拽之外的交互。

## 许可证

仅 `/Code` 目录下文件采用 MIT License，详见 [LICENSE](LICENSE)。

---

## 详细规格

> 以下内容整理自需求文档，按“概念 → 范围 → 数据 → 规则 → 事件 → 持久化 → API → UI → 示例 → 边界场景”重排。

### 1 术语

| 术语 | 含义 |
| --- | --- |
| 饰品定义 | `AccessoryAsset`，注册在 `AccessoryAssetLibrary` 中的“模板”，类似 `ActorTrait` |
| 饰品实例 | `Accessory`，某个生物实际佩戴的一件饰品，类似 `Actor` 身上的一个特质 |
| 饰品种类 | `AccessoryType` / `AccessoryTypeAsset`，如“戒指”“护符”，决定槽位数量 |
| 饰品分组 | `AccessoryAssetGroup`，用于归类展示，类似 `ActorTraitGroup` |
| 槽位 | 某个种类在某生物身上的一个佩戴位置，下标从 0 开始 |
| 佩戴者 | 携带饰品实例的 `Actor` |

### 2 与原版 ActorTrait 体系对照

| 原版 | 本模组 | 说明 |
| --- | --- | --- |
| `ActorTrait` | `AccessoryAsset` | 可注册的定义，含 id、分组、图标、稀有度、动作委托 |
| `ActorTraitLibrary` | `AccessoryAssetLibrary` | 定义注册表，`AssetLibrary<AccessoryAsset>` |
| `ActorTraitGroup` | `AccessoryAssetGroup` | 分组定义（id、名称、颜色） |
| `ActorTraitGroupLibrary` | `AccessoryAssetGroupLibrary` | 分组注册表，`AssetLibrary<AccessoryAssetGroup>` |
| （原版无） | `AccessoryType` / `AccessoryTypeAsset` / `AccessoryTypeAssetLibrary` | 新增的“饰品种类”层，管理槽位 |
| `Actor.hasTrait / addTrait / removeTrait` | `actor.hasAccessory / addAccessory / removeAccessory` | Actor 扩展方法 |
| `ActorTrait.action_attack_target` | `AccessoryAsset.action_attack_target` | 同签名、同调用时机 |
| `ActorTrait.action_get_hit` | `AccessoryAsset.action_get_hit` | 同签名、同调用时机 |
| `ActorTrait.action_death` | `AccessoryAsset.action_death` | 同签名、同调用时机 |
| （原版无） | `AccessoryAsset.action_before_death` | 新增：死亡结算前，返回 `false` 可免疫此次死亡（最低优先级） |
| `ActorTrait.action_special_effect` + `special_effect_interval` | `AccessoryAsset.action_special_effect` + `special_effect_interval` | 周期触发 |
| （原版无） | `AccessoryAsset.action_heal` | 新增：生物回血时 |
| （原版无） | `AccessoryAsset.action_on_equip / action_on_unequip` | 新增：佩戴 / 卸下后 |
| （原版无） | `AccessoryAsset.action_on_level_up / action_on_kill` | 新增：佩戴者升级后 / 击杀其他生物后 |
| （原版无） | `AccessoryAsset.action_durability_zero` | 新增：耐久归零后（默认移除该饰品） |
| `ActorTrait.base_stats` | `AccessoryAsset.base_stats` | 原版 `BaseStats`；`updateStats` 中在 trait 之后注入 |
| 原版装备耐久（`EquipmentAsset` / 物品 `durability`） | `AccessoryAsset.durability` + `Accessory.durability` | 默认无限耐久，不提供自动损失 |
| 原版装备掉落 | `AccessoryAsset.can_drop` + 击杀者优先佩戴 / 城市饰品仓库 | 控制死亡时是否掉落；击杀者优先佩戴，否则存入城市仓库并由城市分配（见 4.5.3 / 9.4） |
| 原版装备配方与金币消耗 | `AccessoryAsset.recipe`（`List` + 二元组）+ `gold_cost` | 支持任意多个资源，不限于原版最多两个 |
| 原版装备栏显示风格 | 生物窗口饰品栏位（含拖拽排序、自定义背景回退） | 见第 9 节 |
| `ActorTraitsEditor` / `ActorTraitEditorButton` | `ActorAccessoryEditor` / `ActorAccessoryEditorButton` | 新增：饰品编辑器与其条目按钮（见第 9 节） |
| 原版“概况”区块（`ui_general:overview`） | 生物窗口饰品栏位区块 | 新增：渲染在“概况”上方，仅显示已佩戴饰品（见第 9 节） |

分层结构：

```
资产层（Asset）      AccessoryTypeAsset   AccessoryAssetGroup   AccessoryAsset
                            |                    |                  |
注册表层（Library） AccessoryTypeAssetLibrary  AccessoryAssetGroupLibrary  AccessoryAssetLibrary
                            |                    |                  |
运行层（Runtime）      AccessoryType（只读视图）      Accessory（实例） + 佩戴者组件（槽位/加成/计时/缓存）
```

全部公开类型位于命名空间 `WorldboxAccessories`，以独立程序集 `WorldboxAccessories.dll` 提供给其他模组引用（NML 模组 GUID：`WorldboxAccessories`，版本 `0.1.0`）。注册表库在模组启动（`BasicMod.OnModLoad`）时完成初始化并接入游戏资产初始化流程，早于任何世界载入。

### 3 范围

#### 3.1 本期包含

- `AccessoryType` / `AccessoryTypeAsset` / `AccessoryTypeAssetLibrary`：饰品种类与槽位上限；
- `AccessoryAssetGroup` / `AccessoryAssetGroupLibrary`：饰品分组；
- `AccessoryAsset` / `AccessoryAssetLibrary`：饰品定义（属性、委托、动作）；
- `Accessory`：佩戴在生物身上的饰品实例；
- 佩戴者组件：槽位占用、额外槽位加成、事件分发缓存；
- 佩戴 / 卸下 / 槽位管理 / 可佩戴与可打造查询；
- 事件回调：死亡前、死亡、受击、攻击、回血、周期效果、佩戴、卸下、升级后、击杀后、耐久归零；
- 属性加成：`AccessoryAsset.base_stats`（`BaseStats`，`Actor.updateStats` 时在全部 trait 加成之后叠加，Harmony transpiler 注入，其余原版逻辑不变）；
- 耐久：参考原版装备的耐久度（默认无限耐久，本模组不提供耐久损失方法），归零后触发 action（默认移除）；
- 掉落：`can_drop` 控制死亡时是否掉落；死亡后击杀者优先尝试佩戴，无法佩戴时存入死亡格所在城市饰品仓库并在城市分配物品时分配（见 4.5.3 / 9.4）；
- 配方表与金币消耗：`List` + 二元组绑定任意多个资源与数量，另含金币消耗（本期仅数据与查询，不提供打造方法实现）；
- 栏位内鼠标拖拽排序（同种类槽位间移动 / 交换）；
- 允许其他模组提供自定义 UI 素材（如饰品背景），未提供时默认使用原版背景；
- 存档恢复、缺失资产封存与自动恢复；
- 面向其他模组的公开 C# API 与 API 版本号；
- 生物窗口饰品栏位展示（位于主信息页签“概况”上方，见第 9 节）；
- 饰品编辑器 `ActorAccessoryEditor` 与按钮 `ActorAccessoryEditorButton`（见第 9 节）；
- 城市饰品仓库独立页签与仓库分配（见第 9.4 节）；
- NeoModLoader 模组交付与框架接入（框架参考见本地 `IOFile/Output/NeoModLoader模组框架参考.md`）。

#### 3.2 本期不包含

- 饰品美术素材（图标/背景等由饰品定义方通过 `path_icon` / `path_background` / `path_slot_background` 引用原版或自有资源；本模组自身不提供额外 UI 贴图）；
- 打造方法实现、打造 UI、扣除资源与金币的执行逻辑（本期只提供 `can_craft` 委托、配方表 `recipe`、金币消耗 `gold_cost` 与查询接口）；
- 耐久自动损失（使用饰品、遗物使用、战斗均不扣耐久；本模组不提供耐久损失方法，仅由其他模组按需修改耐久字段）；
- 交易、强化、词条、随机属性；
- 网络同步（Worldbox 为单机，无需考虑）。

上述内容由其他模组或后续版本通过本模组 API 扩展。

### 4 数据结构设计

#### 4.1 角色总览

| 类 | 基类 / 形态 | 职责 |
| --- | --- | --- |
| `AccessoryType` | 运行期只读视图（值对象） | 种类 id 与默认槽位数，供运行时查询 |
| `AccessoryTypeAsset` | `Asset` 子类 | 种类的可注册定义 |
| `AccessoryTypeAssetLibrary` | `AssetLibrary<AccessoryTypeAsset>` | 种类注册表 |
| `AccessoryAssetGroup` | `Asset` 子类 | 分组定义 |
| `AccessoryAssetGroupLibrary` | `AssetLibrary<AccessoryAssetGroup>` | 分组注册表 |
| `AccessoryAsset` | `Asset` 子类 | 饰品定义（模板） |
| `AccessoryAssetLibrary` | `AssetLibrary<AccessoryAsset>` | 饰品定义注册表 |
| `Accessory` | 普通类（非 Asset） | 佩戴在生物身上的饰品实例 |

#### 4.2 注册表库共同规范

`AccessoryTypeAssetLibrary`、`AccessoryAssetGroupLibrary`、`AccessoryAssetLibrary` 三者遵循与 `ActorTraitLibrary` / `ActorTraitGroupLibrary` 一致的 `AssetLibrary<T>` 实现格式，并满足：

- 内部维护与游戏 `AssetLibrary<T>` 相同的 `list`（按注册顺序）与 `dict`（id → asset）；提供单实例入口（如 `AccessoryAssetLibrary.instance`）以及 `AccessoryAPI` 上的静态快捷方法。
- 提供方法：

| 方法 | 行为 |
| --- | --- |
| `add(T asset)` | 校验并加入注册表，返回注册表中实际生效的资产对象 |
| `get(string id)` | 按 id 查询，不存在返回 `null` |
| `tryGet(string id, out T asset)` | 查询，返回是否存在 |
| `contains(string id)` | 是否存在 |
| `getAll()` | 返回只读列表（注册顺序） |
| `clone(string newId, string fromId)` | 以已有资产为模板深拷贝出新定义，`id` 替换为 `newId`；委托引用原样共享；源不存在时记录错误并返回 `null` |
| `remove(string id)` | 从 `list` 与 `dict` 中移除，返回是否成功；仅用于来源模组卸载/动态回收 |

- **id 规范**：非空、无空白字符、区分大小写，库内唯一。推荐格式 `<模组前缀>.<名称>`（如 `mymod.fire_ring`）。同一局游戏内已注册的 id 不得被“替换成另一个定义”；如需改变定义应注册新 id。
- **重复注册**：同 id 再次 `add` 时**不覆盖**，记录错误日志并返回已存在的条目。
- **remove 后再 add 同 id**：视为来源模组重新提供该资产，允许；若此前有引用它的封存记录，应自动尝试恢复（见第 7 节）。
- **线程**：所有方法只允许在游戏主线程调用，不做加锁。
- 三个库的初始化顺序固定为：种类库 → 分组库 → 饰品库；其他模组在注册饰品前必须已注册其引用的种类（分组缺失允许回退，种类缺失则拒绝）。

#### 4.3 AccessoryType 与 AccessoryTypeAsset

##### AccessoryType（运行期视图）

| 成员 | 类型 | 说明 |
| --- | --- | --- |
| `id` | `string` | 种类 id（只读） |
| `default_slots` | `int` | 该种类默认提供的槽位数（只读，实时反映注册表当前值） |
| `asset` | `AccessoryTypeAsset` | 对应的注册资产（只读属性，按 id 实时解析） |
| `AccessoryType.of(string id)` | 静态方法 | 按 id 获取种类视图；不存在返回 `null` |

`AccessoryType` 不可自由构造、不单独注册，仅由注册表获得；相等性按 `id` 判断。其他模组用它对种类做只读查询（如 UI 展示、槽位计算）。

##### AccessoryTypeAsset（注册定义，`Asset` 子类）

| 字段 | 类型 | 默认值 | 必填 | 说明 |
| --- | --- | --- | --- | --- |
| `id` | `string` | — | 是 | 种类唯一 id（继承自 `Asset.id`） |
| `default_slots` | `int` | `1` | 否 | 该种类默认提供的槽位数；`< 0` 时按 0 处理。0 表示默认不提供槽位，只能通过槽位加成获得 |
| `name` | `string` | `id` | 否 | 显示名；支持本地化键，未命中时原样显示 |
| `color` | `string` | `"#FFFFFF"` | 否 | 十六进制颜色，格式同 `ActorTraitGroup.color`，用于 UI 着色 |
| `path_icon` | `string` | `""` | 否 | 图标资源路径，风格同 `ActorTrait.path_icon`；空表示无图标 |
| `path_slot_background` | `string` | `""` | 否 | 该种类（空）槽位的自定义背景图路径（由其他模组在自身 `GameResources` 中提供）；空或加载失败时使用原版默认槽位背景 |
| `order` | `int` | `0` | 否 | 展示排序权重，小在前，相同按注册顺序 |

`add` 校验规则：`id` 非空且唯一；`default_slots` 负数钳制为 0。`default_slots` 在注册后允许被持有引用的模组修改，修改立即对所有佩戴者生效（槽位收缩规则见第 5 节）。

##### AccessoryTypeAssetLibrary

字段与行为见 4.2；另外：

- **开放注册（种类可扩展）**：`AccessoryType` 不是封闭枚举，任何其他模组都可以在自身加载期间通过 `AccessoryAPI.RegisterType(...)` 或本库 `add(...)` 注册自定义的独特饰品种类（如“灵器”“外骨骼”），无需修改本模组。注册即生效：新种类立即出现在槽位计算、当前佩戴者的可用槽位、生物窗口饰品栏位与饰品编辑器中。
- **命名空间约束**：其他模组注册种类时 id 必须带有自身前缀（`<模组id>.<名称>`），避免不同模组重名；重复 id 按 4.2 拒绝并返回已有条目。
- **注册时机**：允许在模组加载期注册，也允许后续动态注册/移除；动态变化需通知 UI 与佩戴者组件刷新（见 9.1/9.2）。
- `getType(string id)` 返回 `AccessoryType` 视图（等价于 `AccessoryType.of(id)`）。
- `remove(id)` 移除种类后，仍佩戴该种类饰品的实例按“缺失资产”封存处理（不崩溃）；槽位加成记录保留，重新注册同 id 种类后恢复。
- 其他模组注册、修改或移除种类时须保持 `AccessoryTypeAsset` 字段约定；本模组不对第三方种类的展示字段做任何专有假设。

#### 4.4 AccessoryAssetGroup 与 AccessoryAssetGroupLibrary

##### AccessoryAssetGroup（`Asset` 子类，格式参照 `ActorTraitGroup`）

| 字段 | 类型 | 默认值 | 必填 | 说明 |
| --- | --- | --- | --- | --- |
| `id` | `string` | — | 是 | 分组唯一 id |
| `name` | `string` | `id` | 否 | 显示名，支持本地化键 |
| `color` | `string` | `"#FFFFFF"` | 否 | 十六进制颜色 |
| `path_icon` | `string` | `""` | 否 | 分组图标路径（可选） |
| `order` | `int` | `0` | 否 | 排序权重 |

##### AccessoryAssetGroupLibrary

字段与行为见 4.2。本库需预置一个默认分组（id 建议 `accessory.default`，名称本地化键由实现提供），用于 `group_id` 为空或指向未注册分组时的回退；回退时记录一次告警日志但不阻止注册。

#### 4.5 AccessoryAsset 与 AccessoryAssetLibrary

##### AccessoryAsset（`Asset` 子类，饰品定义）

属性字段：

| 字段 | 类型 | 默认值 | 必填 | 说明 |
| --- | --- | --- | --- | --- |
| `id` | `string` | — | 是 | 饰品唯一 id |
| `type` | `string` | — | 是 | 所属种类：必须是已注册的 `AccessoryTypeAsset.id`。未注册时**拒绝注册**（记录错误日志，`add` 返回 `null`） |
| `group_id` | `string` | `""` | 否 | 所属分组 id；空或未注册时回退到默认分组并告警 |
| `name` | `string` | `id` | 否 | 显示名，支持本地化键 |
| `description` | `string` | `""` | 否 | 描述文本，支持本地化键 |
| `path_icon` | `string` | `""` | 否 | 图标资源路径，风格同 `ActorTrait.path_icon` |
| `path_background` | `string` | `""` | 否 | 已佩戴槽位的自定义背景图路径（由其他模组在自身 `GameResources` 中提供）；空或加载失败时使用原版默认背景 |
| `rarity` | `Rarity` | 游戏默认稀有度 | 否 | 复用游戏 `Rarity` 枚举，与 `ActorTrait.rarity` 同格式 |
| `order` | `int` | `0` | 否 | 同组内排序权重 |
| `base_stats` | `BaseStats` | `null` | 否 | 原版属性加成，字段格式与用法同 `ActorTrait.base_stats`；`updateStats` 时在全部 trait 加成之后叠加（见 4.5.1） |
| `can_wear` | `AccessoryWearCheck` | `null` | 否 | 生物能否佩戴该饰品；`null` 等价于恒为 `true`（任意生物可佩戴） |
| `can_craft` | `AccessoryCraftCheck` | `null` | 否 | 生物能否打造该饰品；`null` 等价于恒为 `false`（默认不可打造） |
| `recipe` | `List<(string resource_id, int count)>` | 空列表 | 否 | 配方表：`List` + 二元组绑定资源 id 与数量，支持任意多个资源（不限于原版最多两个）；空表示无配方（见 4.5.4） |
| `gold_cost` | `int` | `0` | 否 | 打造的金币消耗，负值钳制为 0；本期仅数据与查询 |
| `can_drop` | `bool` | `true` | 否 | 佩戴者死亡时该饰品是否掉落（掉落流程参考原版装备，见 4.5.3） |
| `durability` | `int` | `-1` | 否 | 最大耐久度；`<= 0` 表示无限耐久（默认）；`> 0` 为最大耐久（参考原版装备，见 4.5.2） |
| `action_before_death` | `AccessoryBeforeDeathAction` | `null` | 否 | 佩戴者即将死亡、最终死亡结算之前调用；返回 `false` 可**免疫此次死亡**（最低优先级，详见 6.5） |
| `action_death` | `AccessoryDeathAction` | `null` | 否 | 佩戴者死亡时调用 |
| `action_get_hit` | `AccessoryHitAction` | `null` | 否 | 佩戴者受伤/受击时调用 |
| `action_attack_target` | `AccessoryAttackAction` | `null` | 否 | 佩戴者攻击其他生物时调用 |
| `action_heal` | `AccessoryHealAction` | `null` | 否 | 佩戴者回血时调用，可修改回血量 |
| `action_special_effect` | `AccessorySpecialEffectAction` | `null` | 否 | 周期触发（由 `special_effect_interval` 驱动） |
| `special_effect_interval` | `float` | `0f` | 否 | 周期触发间隔（秒，游戏时间，与 `ActorTrait.special_effect_interval` 同一计时基准）；`<= 0` 表示禁用，负值按 0 处理 |
| `special_effect_chance` | `float` | `1f` | 否 | 每次周期触发时的触发概率，钳制到 `[0, 1]` |
| `action_on_equip` | `AccessoryEquipAction` | `null` | 否 | 成功佩戴后调用 |
| `action_on_unequip` | `AccessoryEquipAction` | `null` | 否 | 卸下时调用（实例此时仍可读取） |
| `action_on_level_up` | `AccessoryLevelUpAction` | `null` | 否 | 佩戴者升级后调用；`null` 视为 `return true`（见 6.6） |
| `action_on_kill` | `AccessoryKillAction` | `null` | 否 | 佩戴者击杀其他生物后调用；`null` 视为 `return true`（见 6.6） |
| `action_durability_zero` | `AccessoryDurabilityZeroAction` | `null` | 否 | 有限耐久归零后调用；`null` 时执行默认行为：移除该饰品（见 6.6） |

校验规则（`AccessoryAssetLibrary.add`）：

1. `id` 非空且未重复；
2. `type` 存在且已注册，否则拒绝；
3. `group_id` 不存在时回退默认分组并告警，不拒绝；
4. `special_effect_interval`、`special_effect_chance` 按上表钳制；`gold_cost < 0` 钳制为 0；`durability` 按上表约定（正数为最大耐久，`<= 0` 为无限）；
5. `recipe` 中每条须满足 `resource_id` 非空且 `count > 0`，否则**拒绝注册**并记录错误；不强制校验资源当前已注册（允许对应资源模组稍后加载）；空列表合法；
6. 校验失败时返回 `null`（重复 id 除外，返回已存在条目，见 4.2）。

###### 4.5.1 属性加成（base_stats）

- 类型与格式：`BaseStats`，与 `ActorTrait.base_stats` 一致（属性 id → 数值）；`null` 表示无加成。
- 注入方式：使用 Harmony **transpiler** 向 `Actor.updateStats` 注入调用，位置为“原版完成全部 `ActorTrait` 的 `base_stats` 叠加之后、方法原有后续逻辑之前”；`updateStats` 其余代码逻辑保持原版不变，不整段替换、不改写原有指令语义。
- 注入逻辑：将当前 `Actor` 所有已佩戴饰品的 `base_stats` 依次叠加到该 Actor 的属性上；叠加语义（add / 覆盖规则）与 trait 的 `base_stats` 完全相同。
- 顺序：先全部 trait，再饰品；多件饰品之间按 `uid` 升序。
- 每次 `updateStats` 重新计算：卸下后下一次刷新即失去加成；无饰品时注入逻辑为空操作，结果与原版完全一致。
- 线程安全：`updateStats` 会在并行 Job 中执行，注入逻辑只能读取不可变的佩戴快照，不得写入共享可变结构。

###### 4.5.2 耐久度（durability）

- `AccessoryAsset.durability`：默认 `-1`（无限耐久）；`> 0` 时为最大耐久。
- 本模组**不提供耐久损失方法**，也不会因饰品被使用、遗物被使用、战斗或周期触发而扣减耐久；耐久只在外部（其他模组）直接修改 `Accessory.durability` 时变化。
- 实例 `Accessory.durability`（见 4.6）：有限耐久初始为最大耐久；外部写入被夹紧到 `[0, max]`；归零触发 `action_durability_zero`（见 6.6）；无限耐久写入无效并告警。
- 耐久写入存档，读档恢复规则见 7.2；UI tooltip 在有限耐久时显示“当前/最大”，复用原版装备 tooltip 的行样式。

###### 4.5.3 掉落（can_drop）

- `can_drop` 默认 `true`；`false` 时佩戴者死亡不进入掉落/仓库流转（饰品随佩戴者清理）。
- 触发：`Actor.die` 的 Harmony Postfix 触发（不依赖原版装备分支）；被封存的缺失资产实例不参与；`action_before_death` 免疫的死亡不触发。
- 行为：对每件 `can_drop == true` 的已佩戴实例，从佩戴者槽位移除并快照定义 id、实例 uid、当前耐久与 `custom_data`（不触发 `action_on_unequip` 与 `OnAccessoryUnequipped`）：
  1. **击杀者优先**：从 `Actor.die` 前缀捕获 `attackedBy`，若为存活 `Actor`，按正常佩戴校验（存活、`can_wear`、槽位、最大佩戴数）尝试佩戴；成功则触发 `action_on_equip`、全局事件、属性刷新与持久化；
  2. 击杀者无法佩戴或不存在：若死亡格所在城市存在，存入该城市饰品仓库（按 `AccessoryType` 分槽位栏位，单种类容量与城市 `status.maximum_items` 一致，随城市 `custom_data_string` JSON 持久化）；无城市或仓库已满时不再保留（对应原版无主装备最终清理）。
- 城市分配：在 `City.giveItem` 分配原版物品的同一调用位置插入饰品分配，尝试从该城市饰品仓库分配一件可佩戴饰品给该生物（校验 `understandsHowToUseItems`、`can_wear`、槽位、最大佩戴数），成功后走正常佩戴流程并保存城市与生物数据。
- 城市饰品仓库 UI 见 9.4；`action_death` 仍按死亡回调规则正常触发。

###### 4.5.4 配方与金币消耗（recipe / gold_cost）

- `recipe`：`List<(string resource_id, int count)>`，用 `List` + 二元组绑定任意多个资源与对应数量，不采用原版“最多两个资源”的限制；空列表表示无配方。
- `gold_cost`：`int`，默认 0，负值钳制为 0。
- 本期只提供数据字段与只读访问，**不提供打造方法实现**、不扣资源、不扣金币、不提供打造 UI；打造模组读取 `recipe`、`gold_cost` 并以 `AccessoryAPI.canCraft` 把关后自行实现打造逻辑。

##### 回调委托签名

```csharp
public delegate bool AccessoryWearCheck(Actor pActor, AccessoryAsset pAsset);
public delegate bool AccessoryCraftCheck(Actor pActor, AccessoryAsset pAsset);

public delegate bool AccessoryBeforeDeathAction(BaseSimObject pSelf, WorldTile pTile);
public delegate bool AccessoryDeathAction(BaseSimObject pSelf, WorldTile pTile);
public delegate bool AccessoryHitAction(BaseSimObject pSelf, BaseSimObject pAttacker, WorldTile pTile);
public delegate bool AccessoryAttackAction(BaseSimObject pSelf, BaseSimObject pTarget, WorldTile pTile);
public delegate bool AccessoryHealAction(BaseSimObject pSelf, ref float pHealAmount, WorldTile pTile);
public delegate bool AccessorySpecialEffectAction(BaseSimObject pSelf, WorldTile pTile);
public delegate bool AccessoryLevelUpAction(Actor pActor, int pNewLevel);
public delegate bool AccessoryKillAction(BaseSimObject pSelf, BaseSimObject pVictim, WorldTile pTile);

public delegate void AccessoryEquipAction(Accessory pAccessory, Actor pActor);
public delegate void AccessoryDurabilityZeroAction(Accessory pAccessory, Actor pActor);
```

- `pSelf` 为佩戴者（可能为 `BaseSimObject`，通过 `.a` 取 `Actor`），与原版 trait 动作保持一致，便于直接复用 trait 风格代码；
- `pTile` 与原版一致，可能为 `null`；
- 各 Bool 委托的返回值语义见第 6 节；`void` 委托无返回值。

##### AccessoryAssetLibrary

字段与行为见 4.2，另外：

- 注册/移除定义后，必须刷新所有佩戴者的分发缓存（见 6.8），保证新定义的回调立即生效、被移除定义的实例转入封存；
- 定义被移除后，已佩戴实例按“缺失资产”封存（见第 7 节），不触发任何回调。

#### 4.6 Accessory（饰品实例）

`Accessory` 是 `AccessoryAsset` 在某个生物身上的一次佩戴，非 `Asset`、不注册。

| 成员 | 类型 | 说明 |
| --- | --- | --- |
| `asset` | `AccessoryAsset`（只读） | 对应定义；封存记录无实例对象 |
| `uid` | `long`（只读） | 实例唯一编号，跨存档保持不变；用于事件排序与持久化 |
| `wearer` | `Actor`（只读） | 佩戴者；卸下后为 `null` |
| `type_id` | `string`（只读） | 种类 id，取自 `asset.type` |
| `slot` | `int`（只读） | 0 起始槽位下标 |
| `is_equipped` | `bool`（只读） | 是否仍处于佩戴状态 |
| `durability` | `int`（可读写属性） | 当前耐久：有限耐久时范围 `[0, max_durability]`，初始等于最大值，写入夹紧到范围；由 `> 0` 变为 `0` 时触发 `action_durability_zero`（每个归零事件一次，回到 `> 0` 后重新武装）；无限耐久时恒为 `-1`，写入无效并告警 |
| `max_durability` | `int`（只读） | 取自 `asset.durability`（`<= 0` 表示无限，此时值为 `-1`） |
| `is_infinite_durability` | `bool`（只读） | 是否无限耐久 |
| `custom_data` | `IDictionary<string, string>` | 第三方附加的字符串键值数据；键建议带模组前缀；随存档保存，容量单条 ≤ 256 字符、总键数 ≤ 16（超出时拒绝写入并告警） |
| `unequip()` | 方法 | 调用 `wearer.removeAccessory(this)` 并返回是否成功 |

- `uid` 由模组在创建实例时单调递增分配，计数器随存档保存，读档不复用旧号；
- 实例相等性按 `uid`；同一 `AccessoryAsset` 可被同一生物佩戴多份（受槽位限制），各自独立实例、独立 `uid`、独立回调计时、独立耐久。

#### 4.7 佩戴者内部组件（AccessoryComponent）

每个 `Actor` 逻辑上关联一个组件，**首次佩戴时延迟创建**，无饰品且无槽位加成的生物不占用额外内存。组件维护：

- `slots[typeId]`：有序槽位表，槽位下标 → `Accessory`（可存在空洞）；
- `bonus_slots[typeId][sourceKey] → int`：额外槽位加成；
- 周期计时器：按饰品实例记录累计时间；
- 分发缓存：按事件类型维护“定义了该回调的已佩戴实例”列表，佩戴/卸下/移除/恢复时失效重建。

组件不直接暴露给其他模组，通过第 8 节 API 访问。

### 5 槽位与佩戴规则

1. 某生物某种类的**槽位上限**：
   `max_slots(actor, typeId) = max(0, typeAsset.default_slots + Σ bonus_slots[typeId][*])`
   - 槽位下标范围 `[0, max_slots)`；
   - 槽位加成可正可负，`sourceKey` 非空，建议 `<模组前缀>.<来源>`；同一 `(typeId, sourceKey)` 重复设置时**覆盖**旧值（幂等），便于来源模组在 trait 增删、读档后重复上报。
2. **自动选槽**：`addAccessory(asset)` 从 0 开始取最小空槽位；无空位失败。
3. **指定槽位**：`addAccessory(asset, slot)` 要求 `0 <= slot < max_slots` 且该槽位空闲。
4. **槽位收缩**：`default_slots` 下调或负加成导致 `max_slots` 小于已占用槽位时，**已佩戴饰品保留在超限槽位**，不自动卸下、不丢失；只有卸下后才能腾出；新饰品只能进入 `[0, max_slots)` 内的空位。
5. **槽位扩容**立即生效，新槽位可立即使用。
6. **佩戴校验顺序**（先到先判，失败即返回对应结果）：
   1. 资产存在且有效 → 否则 `InvalidAsset`
   2. 生物非空且存活 → 否则 `InvalidActor`
   3. 资产 `type` 已注册 → 否则 `InvalidType`
   4. `can_wear(actor, asset)` 为真或为 `null` → 否则 `CannotWear`
   5. 自动选槽有空位 / 指定槽位合法且空闲 → 否则 `NoFreeSlot` / `SlotOutOfRange` / `SlotOccupied`
7. 佩戴成功后：分配 `uid` → 占用槽位 → 建立周期计时器 → 调用 `action_on_equip` → 触发全局 `OnAccessoryEquipped`。`action_on_equip` 抛异常只记录日志，**不回滚**佩戴。
8. 卸下流程：标记卸下 → 调用 `action_on_unequip`（此时实例与槽位仍可读）→ 移除槽位与计时器 → 触发全局 `OnAccessoryUnequipped` → `wearer` 置 `null`。`action_on_unequip` 异常同样只记录、不阻断卸下。
9. 死亡生物不可再佩戴（`InvalidActor`），但允许卸下；`removeAccessory` 对死亡生物正常生效。
10. 同一饰品定义允许无上限地重复佩戴，只要槽位充足；本期不提供“同 id 唯一”限制。
11. **槽位调整（拖拽排序底层）**：已佩戴实例可在**同一种类**的槽位间移动或交换：
    - `moveAccessoryToSlot(accessory, targetSlot)`：目标槽位为空时移动；目标被占用时失败返回 `false`；
    - `swapAccessorySlots(typeId, slotA, slotB)`：两槽互换（其中一槽为空时等价于移动）；任一槽位非法（`< 0` 或超出该种类已渲染槽位范围）返回 `false`；
    - 允许来源与目标为超限槽位（下标 `>= max_slots` 但已被占用）；不允许把饰品移入 `>= max_slots` 且为空的新槽位；
    - 调整只改变实例的 `slot` 下标，不改变 `uid`、耐久、`custom_data`，**不触发**佩戴/卸下回调与全局事件；标记脏并在存档时持久化；
    - 事件回调顺序仍按 `uid` 升序，不受槽位调整影响。

### 6 事件触发与生命周期

#### 6.1 触发时机（与原版 trait 保持一致）

所有触发由 Harmony 补丁挂接在**与原版 `ActorTrait` 对应动作相同的调用点**；补丁只负责分发，不改变原方法的原有逻辑，也不改变原版 trait 动作的返回值。

| 事件 | 游戏时机 | 调用回调 |
| --- | --- | --- |
| 攻击 | 佩戴者攻击其他生物，同 `ActorTrait.action_attack_target` | `action_attack_target` |
| 受击 | 佩戴者受到伤害，同 `ActorTrait.action_get_hit` | `action_get_hit` |
| 死亡前 | 佩戴者被判定将死亡、最终死亡结算之前（最低优先级，详见 6.5） | `action_before_death` |
| 死亡 | 佩戴者死亡结算时，同 `ActorTrait.action_death` | `action_death` |
| 回血 | 佩戴者获得治疗/血量实际增加时 | `action_heal` |
| 周期 | 佩戴者存活期间，按 `special_effect_interval` 累计 | `action_special_effect` |
| 升级后 | 佩戴者等级提升结算完成后 | `action_on_level_up` |
| 击杀后 | 佩戴者为击杀者、目标生物死亡结算完成后 | `action_on_kill` |
| 耐久归零后 | 有限耐久实例的 `durability` 由 `> 0` 变为 `0` 时 | `action_durability_zero`（`null` 时默认移除） |
| 佩戴 | `addAccessory` 成功后 | `action_on_equip`、全局 `OnAccessoryEquipped` |
| 卸下 | `removeAccessory` 成功后（见第 5 节顺序） | `action_on_unequip`、全局 `OnAccessoryUnequipped` |

#### 6.2 返回值语义

| 回调 | `true` | `false` |
| --- | --- | --- |
| `action_attack_target` | 放行，攻击正常继续 | 拦截：取消本次攻击（不造成伤害，短路后续饰品） |
| `action_get_hit` | 放行，伤害正常结算 | 拦截：取消本次伤害（伤害置 0、不扣血），保留原版受击回调/荆棘等流程 |
| `action_heal` | 放行（可经 `ref pHealAmount` 改写后生效） | 拦截：取消本次回血（血量不变） |
| `action_before_death` | 放行，继续正常死亡流程 | 拦截：**免疫此次死亡**（取消本次死亡结算，生物存活，生命值至少修正为 1；不触发 `action_death`，详见 6.5） |
| `action_death` | 放行 | 仅作为结果记录，**不改变死亡事实**（死亡已确定，回调用于掉落、爆炸、复仇等） |
| `action_special_effect` | 本次视为已生效 | 本次视为未生效（不影响后续调度） |
| `action_on_level_up` | 放行（默认，`null` 等价） | 仅作为结果记录，不撤销已发生的升级（见 6.6） |
| `action_on_kill` | 放行（默认，`null` 等价） | 仅作为结果记录，不撤销已发生的击杀（见 6.6） |
| `can_wear` / `can_craft` | 允许 | 不允许 |

- 可拦截事件（攻击、受击、回血、死亡前）中，多个饰品按 **`uid` 升序**依次调用；任一返回 `false` 立即**短路**，后续饰品不再收到该次事件，并拦截原流程。`action_heal` 的 `ref pHealAmount` 修改按调用顺序累积生效。
- 原版 trait 的动作始终先于本模组分发执行，且不受本模组拦截结果影响；本模组的拦截只作用于原版流程本身，与 trait 自身返回值取“任一拦截”逻辑协作（实现补丁需保证两者不互相覆盖）。
- 后置通知类（`action_special_effect`、`action_death`、`action_on_level_up`、`action_on_kill`）不短路，全部依次调用，其 `false` 调用结果仅记录日志，不改变已发生的结果。

#### 6.3 周期效果

- 计时基准与原版 `ActorTrait.special_effect_interval` 一致（游戏时间秒）；佩戴时计时器从 0 开始，累计到 `interval` 后触发一次并减去 `interval`（不累积欠账超过一个周期），未到周期的余量保留；
- `interval <= 0` 或 `action_special_effect == null` 时不参与周期调度；
- 触发前以 `special_effect_chance` 掷概率；随机数使用游戏自身的 `Randy`；
- 仅存活且已佩戴的实例参与；世界暂停/生物非活跃时随游戏自身更新节拍停止累计。

#### 6.4 死亡与清理

- `action_death` 对每个饰品实例在一次死亡过程中**仅触发一次**；若死亡结算被其他系统取消、生物重新存活，标记复位，下次死亡再次触发；被 `action_before_death` 免疫的死亡不触发 `action_death`；
- 生物死亡后饰品实例与其数据保留在生物身上（供其他模组读取，如掉落逻辑），不自动转移、不自动销毁；
- 当生物从世界中被彻底移除（尸体清理）时，销毁其组件并释放槽位、计时器与缓存，不允许泄漏；
- 世界清空 / 切换存档时，释放全部运行时组件与分发缓存。

#### 6.5 死亡前回调（action_before_death）

- **触发时机**：生物被判定将死亡时、最终死亡结算之前调用；覆盖与 `action_death` 相同的死亡入口。此时生物仍存活可读，血量可能已降至 0。
- **最低优先级**：
  1. 本模组用于该回调的 Harmony 补丁采用最低优先级（如 `Priority.Low` / `Last`），排在其他模组的死亡处理补丁之后执行；
  2. 仅当原版机制与更高优先级系统均未阻止本次死亡、生物确实将死亡时才调用；
  3. 多个饰品之间按 `uid` 升序依次调用：`uid` 越小优先级越高。
- **返回值**：
  - `true`：放行，继续正常死亡流程，并继续调用后续饰品；
  - `false`：**免疫此次死亡**——立即取消本次死亡结算，短路不再调用后续饰品的 `action_before_death`；生物保持存活（若生命值 `<= 0` 则修正为 `1`）；本次死亡不触发 `action_death`，`action_death` 的已触发标记不消耗，下次死亡事件可再次触发 `action_before_death`。
- 无回调或全部返回 `true`：正常死亡，随后按 6.4 触发 `action_death`。
- 异常按“放行”处理（等价返回 `true`）并记录错误，继续调用其他饰品。
- 免疫本身不会再次进入 `action_before_death`（无递归）；不内置冷却或次数限制，避免无限免死的平衡由饰品实现方自行负责。
- 快照与重入规则遵循 6.8；佩戴/卸下与资产移除的处理与其他事件一致。

#### 6.6 升级后、击杀后与耐久归零回调

**升级后（action_on_level_up）**

- 触发时机：佩戴者等级提升结算完成后（与游戏升级结算同一调用点，通过 Harmony 补丁挂接），仅针对存活佩戴者。
- 参数：`pActor` 为佩戴者，`pNewLevel` 为升级后的新等级。
- 调用：按 `uid` 升序全部调用，不短路；`null` 视为 `return true`。
- 返回值：`true` 放行；`false` 仅记录日志，不撤销已发生的升级。

**击杀后（action_on_kill）**

- 触发时机：佩戴者为击杀者、被击杀生物死亡结算完成时（与游戏击杀/经验结算同一调用点）。
- 参数：`pSelf` 为佩戴者、`pVictim` 为被击杀者、`pTile` 同原版可能为 `null`；击杀归属按游戏原版判定（无击杀者的环境/自然死亡不触发）。
- 调用：按 `uid` 升序全部调用，不短路；`null` 视为 `return true`。
- 返回值：`true` 放行；`false` 仅记录日志，不撤销已发生的击杀。
- 与死亡回调的关系：被击杀者若佩戴饰品，其 `action_before_death` / `action_death` 按 6.5 / 6.4 独立触发；击杀者的 `action_on_kill` 在被击杀者死亡结算完成后调用。

**耐久归零后（action_durability_zero）**

- 触发时机：有限耐久实例的 `Accessory.durability` 由 `> 0` 变为 `0` 时（由实例耐久属性的 setter 检测）。
- 每个归零事件只触发一次：`0 -> 0` 的重复写入不重复触发；耐久恢复到 `> 0` 后重新武装，再次归零可再次触发；无限耐久实例永不触发。
- 调用：`action_durability_zero(pAccessory, pActor)`（`void`）。
  - `null`（默认）：执行默认行为——自动移除该饰品（等价 `removeAccessory`，走正常卸下流程，触发 `action_on_unequip` / `OnAccessoryUnequipped`）；
  - 已设置回调：不自动移除，由回调自行决定是否调用 `pAccessory.unequip()`。
- 回调抛异常：记录错误并回退执行默认移除（避免耐久为 0 的饰品永久滞留）。
- 耐久归零本身不触发其他事件（如 `action_death`）。

#### 6.7 异常隔离

- 每次第三方委托调用（所有 action、`can_wear`、`can_craft`、全局事件订阅者）单独 `try/catch`；
- 捕获后记录错误日志（含模组前缀、事件名、饰品 id、实例 uid、生物 id、异常信息），并按“放行”处理（等价返回 `true`），继续调用其余饰品；
- 异常不导致卸载饰品、不导致本次流程失败、不写入存档。

#### 6.8 分发快照与重入

- 一次事件分发开始时对参与列表做快照：分发期间被卸下的饰品不再接收该事件剩余回调；分发期间新佩戴的饰品不接收本次事件；
- 回调中允许调用任意 API（造成伤害、加/卸饰品、杀死生物等），嵌套触发允许发生，但各事件相互独立快照；`action_death` 的“一次死亡只触发一次”保护覆盖嵌套场景；
- 分发缓存必须随佩戴、卸下、资产注册/移除、封存恢复而失效重建；无对应回调饰品的生物在该事件上零额外开销（不进入分发）。
- 资产注册/移除变化同时刷新分发缓存（5.5 中引用的分发规则即本节）。

### 7 持久化与兼容

#### 7.1 存储位置与格式

每个 `Actor` 的饰品数据以**本模组命名空间键**存入该 Actor 的模组持久化扩展数据（随原版 Actor 序列化，不改动原版字段布局；复制/迁移人物时随人物一起带走）。存储值为 UTF-8 JSON 字符串，结构示例：

```json
{
  "version": 1,
  "accessories": [
    { "uid": 9001, "asset": "mymod.fire_ring", "slot": 0, "durability": 42, "data": { "mymod.charge": "3" } }
  ],
  "sealed": [
    { "uid": 9002, "asset": "othermod.gone", "slot": 1, "durability": -1, "data": {} }
  ],
  "bonus_slots": [
    { "type": "ring", "source": "mymod.trait_giant", "delta": 1 }
  ]
}
```

- `uid` 全局计数器属于世界级模组数据，写入同一存档的模组区域，读档后从“存档值”与“当前已用最大 uid + 1”取较大者继续分配；
- 每次佩戴/卸下/数据变更/槽位加成变更/槽位调整/耐久变更后标记为脏，在游戏写档时统一序列化写入；不需即时落盘；
- 只存字符串/数字/布尔，不存对象引用；实例的运行时回调与计时器不持久化；
- 有限耐久实例保存当前 `durability`；无限耐久保存 `-1`；封存记录同样保留耐久值。

#### 7.2 读档恢复

1. Actor 载入后解析其饰品数据；
2. 对每条记录校验并恢复：
   - 资产存在、种类存在且未超限冲突：按原 `uid`、原 `slot` 恢复为活动实例；若原槽位已被占（数据被外部修改）则改取最小空槽；
   - 资产/种类缺失（来源模组未安装或已移除定义）：转入 `sealed` 封存记录；
   - 单条记录字段非法（缺字段、槽位越界、uid 重复等）：只跳过并告警该条，其余正常恢复；
   - 耐久恢复：有限耐久实例按存档值恢复并夹紧到 `[1, max_durability]`（存档为 0 视为异常，按 1 处理）；无限耐久固定为 `-1`；恢复耐久不触发 `action_durability_zero`；
3. 恢复 `bonus_slots`；来源模组读档后再次以同一 `sourceKey` 上报时按覆盖处理，不重复累加；
4. 恢复活动实例的周期计时器从 0 重新开始（不补触发离线期间的周期）；
5. 恢复过程不触发任何佩戴回调与全局事件（避免读档瞬间产生副作用），仅重建状态与分发缓存。

#### 7.3 封存记录（缺失资产）

- 封存记录保留 `uid`、资产 id、原槽位、`custom_data`，**不占用槽位**、不产生活动实例、不参与任何事件与计时；
- 当同 id 资产（及其种类）之后被重新注册（动态注册或重新载入模组）时，自动尝试恢复：优先原槽位，被占则取最小空槽，无空槽则保持封存；
- 封存记录随存档继续保存，不因一次读档而丢失；提供显式清理接口 `AccessoryAPI.purgeSealed(Actor)` 供管理系统丢弃；
- 资产定义只被 `remove` 移除时，对应的活动实例立即转为封存；重新注册后按上述规则恢复。

#### 7.4 数据损坏与版本

- JSON 整体解析失败：保留原始字符串（写入备份键 `<key>.broken` 并告警），当前按空数据初始化；不允许覆盖式清空原始内容后再写回；
- `version` 高于当前模组支持的版本：不解析、不修改该字符串，原样保留并告警，等更高版本模组处理；
- 写入前始终以当前版本完整重写；数据中未识别的多余字段忽略。

### 8 对外接口（API）清单

#### 8.1 注册表访问

三个库均提供（详见 4.2）：

```csharp
AccessoryTypeAssetLibrary.instance   // add / get / tryGet / contains / getAll / clone / remove
AccessoryAssetGroupLibrary.instance
AccessoryAssetLibrary.instance
```

`AccessoryAPI` 上的静态快捷方法（便于其他模组少写代码）：

```csharp
AccessoryTypeAsset RegisterType(AccessoryTypeAsset asset);
AccessoryAssetGroup RegisterGroup(AccessoryAssetGroup asset);
AccessoryAsset RegisterAccessory(AccessoryAsset asset);
AccessoryType GetType(string typeId);
AccessoryAsset GetAccessory(string assetId);
AccessoryAssetGroup GetGroup(string groupId);
```

#### 8.2 佩戴者扩展方法（`Actor`）

```csharp
// 佩戴
Accessory addAccessory(string assetId);                              // 自动选槽，失败返回 null
Accessory addAccessory(AccessoryAsset asset);
Accessory addAccessory(string assetId, int slot);                    // 指定槽位
AccessoryEquipResult tryAddAccessory(string assetId, out Accessory result);
AccessoryEquipResult tryAddAccessory(string assetId, int slot, out Accessory result);

// 卸下
bool removeAccessory(Accessory accessory);
bool removeAccessory(string assetId);                                // 卸下该定义第一个实例
bool removeAccessoryAt(string typeId, int slot);

// 查询
bool hasAccessory(string assetId);
bool hasAccessory(AccessoryAsset asset);
Accessory getAccessory(string assetId);                              // 首个实例或 null
Accessory getAccessoryAt(string typeId, int slot);
IReadOnlyList<Accessory> getAccessories();                           // 全部活动实例，按 uid 升序
IReadOnlyList<Accessory> getAccessories(string typeId);              // 指定种类，按槽位升序

// 槽位
int getAccessoryMaxSlots(string typeId);                             // max_slots
int getAccessoryUsedSlots(string typeId);
int getAccessoryFreeSlots(string typeId);

// 槽位调整（拖拽排序底层接口，规则见第 5 节第 11 条）
bool moveAccessoryToSlot(Accessory accessory, int targetSlot);       // 移到空槽；目标被占或非法返回 false
bool swapAccessorySlots(string typeId, int slotA, int slotB);         // 两槽互换/移动；非法返回 false
```

`AccessoryEquipResult` 枚举：`Success`、`InvalidAsset`、`InvalidActor`、`InvalidType`、`CannotWear`、`SlotOutOfRange`、`SlotOccupied`、`NoFreeSlot`。

槽位调整不触发佩戴/卸下回调与全局事件；失败时返回 `false` 并记录原因（槽位越界、类型不符、目标被占等），不产生部分修改。

#### 8.3 条件与打造查询

```csharp
bool AccessoryAPI.canWear(Actor actor, string assetId);
bool AccessoryAPI.canCraft(Actor actor, string assetId);            // 资产不存在或 can_craft 为 null 时返回 false
IReadOnlyList<AccessoryAsset> AccessoryAPI.getWearableAccessories(Actor actor);
IReadOnlyList<AccessoryAsset> AccessoryAPI.getCraftableAccessories(Actor actor);
```

- `canWear` 只判定 `can_wear` 委托（`null` 为 `true`），不含槽位判定；槽位由 `getAccessoryFreeSlots` 单独查询；`addAccessory` 内部组合两者。
- 本模组不实现打造；打造类模组在授予/生成饰品前调用 `canCraft` 把关。
- 配方与金币数据为只读公开字段：`AccessoryAsset.recipe`（`List<(string resource_id, int count)>`）与 `AccessoryAsset.gold_cost`；本模组不提供扣除资源、扣除金币或执行打造的方法（见 4.5.4）。

#### 8.4 槽位加成

```csharp
void AccessoryAPI.addSlotBonus(Actor actor, string typeId, string sourceKey, int delta);   // 幂等覆盖
void AccessoryAPI.removeSlotBonus(Actor actor, string typeId, string sourceKey);
int  AccessoryAPI.getSlotBonus(Actor actor, string typeId, string sourceKey);
int  AccessoryAPI.getSlotBonusTotal(Actor actor, string typeId);
```

`sourceKey` 必须非空；`typeId` 未注册时忽略并告警；`delta` 可为负；加成为 0 时等价于移除。

#### 8.5 全局事件

```csharp
event Action<Accessory> AccessoryAPI.OnAccessoryEquipped;   // 佩戴成功后
event Action<Accessory> AccessoryAPI.OnAccessoryUnequipped; // 卸下完成后（wearer 仍可读，随后置 null）
```

订阅者逐个隔离异常；不持久化，读档恢复不触发。

#### 8.6 版本与就绪

```csharp
string AccessoryAPI.ApiVersion;    // 语义化版本，如 "0.1.0"
bool   AccessoryAPI.IsReady;       // 注册表与补丁初始化完成后为 true
```

同一主版本内保证向后兼容（只增不改）；其他模组可据此在启动时检查依赖。

#### 8.7 管理接口

```csharp
void AccessoryAPI.purgeSealed(Actor actor);        // 丢弃该生物全部封存记录
bool AccessoryAPI.isSealed(Actor actor, long uid); // 查询是否封存
int  AccessoryAPI.getSealedCount(Actor actor);
```

### 9 UI 需求

### 9.1 生物窗口饰品栏位（UnitWindow）

**位置与结构**

- 挂载在原版生物窗口（WorldBox 0.51.2 为 `UnitWindow`）内容区（`Background/Scroll View/Viewport/Content`）中“概况”（本地化键 `ui_general:overview`）区块的**上方**，作为独立区块插入，随窗口原有滚动内容排布；不修改原版“概况”与装备区块的布局与行为。
- 区块标题使用本地化键 `accessory.window.title`（字体 9、居中、带与原版一致的文字阴影）。
- 仅在主信息页签处于激活状态且该生物佩戴了至少一件饰品时显示；未佩戴任何饰品时整个区块隐藏（不占窗口空间）；封存记录（缺失资产）不渲染。
- 已佩戴饰品槽位跨种类统一排列：种类按 `order` 升序、同 `order` 按注册顺序；同种类内按槽位下标升序；因槽位收缩超限的已佩戴实例仍渲染。

**槽位渲染**

- 每个槽位为 20×20 格子，每行 9 个自动换行（相邻格间隔 3 像素）；已佩戴槽位使用原版 `ui/special/button` 底色并叠加金色（1, 0.72, 0.1）与金色 `Outline` 描边，图标按 `AccessoryAsset.path_icon` 内缩 2 像素显示；已佩戴槽位优先使用 `AccessoryAsset.path_background`，空槽位（见 9.2 编辑器栏位区）优先使用所属种类的 `AccessoryTypeAsset.path_slot_background`，未设置或加载失败时回退原版默认背景（见 9.3）。
- 悬停槽位显示原版 trait 风格 tooltip（复用 `tooltips/tooltip_trait` 预制体格式）：饰品图标、名称（稀有度颜色）、稀有度文本与星级、种类名、描述、`base_stats` 加成、空行、耐久度（有限耐久显示“当前/最大”，无限耐久显示本地化“无限”）、最大佩戴数（“当前佩戴数/最大佩戴数”或“无限”）；空槽位 tooltip 显示所属种类名。

**点击与拖拽排序**

- 左键点击已佩戴饰品槽位：切换到饰品编辑器页签（AccessoryTab）并平滑滚动到编辑器内对应饰品条目；若当前已在饰品编辑器页签则直接滚动（不触发刷新/重建）。
- 右键点击已佩戴饰品槽位：卸下该槽位饰品。
- 已佩戴饰品槽位支持鼠标拖拽：按住并拖动到同一种类的另一槽位后释放；释放到空槽位 → 移动到该槽位，释放到已占用槽位 → 两者交换；释放到不同种类槽位或其他非法目标 → 取消拖拽，饰品回到原位（无任何状态变化）；空槽位不可作为拖拽源。
- 拖拽排序仅改变槽位下标（通过第 8.2 节 `moveAccessoryToSlot` / `swapAccessorySlots`），不触发佩戴/卸下回调与全局事件，不改变 `uid`、耐久与 `custom_data`；变更写入存档；拖拽成功后区块按新槽位顺序重排。

**刷新与性能**

- 窗口打开时按当前生物构建；窗口打开期间该生物发生佩戴、卸下、槽位加成/上限变化、种类或定义动态注册/移除时，即时刷新区块；
- 使用活动窗口缓存列表替代每次全局扫描窗口（`Resources.FindObjectsOfTypeAll`），页签与页内容建立后走轻量快速路径，避免重复克隆与重复绑定监听；
- 切换查看目标生物时按新生物重建；窗口关闭后从缓存中清理，不保留该窗口对象的引用；
- 不每帧重建；通过内部事件（佩戴/卸下/槽位变化/注册表变化）驱动刷新，实现方式不暴露为公开 API。

### 9.2 饰品编辑器 ActorAccessoryEditor 与 ActorAccessoryEditorButton

**打开入口**

- 参照原版特质编辑器页签，在生物窗口页签栏（`WindowMetaTabButtonsContainer`）克隆原版 trait 编辑器页签（`_button_trait_editor`）创建独立页签 `AccessoryTab`，标题为 `accessory.editor.title`，tooltip 为 `accessory.editor.title` / `accessory.editor.description`；页内容 `content_accessory_editor` 挂载在窗口 Content 下，随页签切换显示/隐藏。
- 也可由其他模组通过公开方法打开编辑器并指定目标生物（如 `ActorAccessoryEditor.Show(Actor actor)` / `Toggle`）。

**ActorAccessoryEditor**

- 参照原版 `ActorTraitsEditor`：标题栏与说明克隆自原版 `content_traits_editor`（`tab_title_container_counting` 隐藏计数、`Description`），使用原版窗口、滚动条、格子、按钮与本地化机制，不新增 UI 贴图。
- 页内容自上而下为：标题栏（214 宽）→ 说明（`accessory.editor.description`，210 宽）→ 饰品栏位区（渲染该生物所有种类全部槽位，含空槽位与超限槽位，20×20 每行 9 个，间距 3 像素）→ 分组列表。
- **实时查询**：每次打开与刷新时直接读取 `AccessoryAssetGroupLibrary` 与 `AccessoryAssetLibrary` 的当前注册表内容，不硬编码、不持久化列表；编辑器打开期间注册表发生新增/移除/字段变化（含其他模组动态注册饰品、分组、种类）时重建编辑器内容。游戏内注册的饰品与 Group 必须全部可见。
- 分组展示规则：按分组展示全部已注册饰品；分组按 `order` 升序、同 `order` 按注册顺序；组内饰品按 `order` 升序、同 `order` 按注册顺序；内部回退用默认分组（`accessory.default`）不展示；封存记录不作为可操作项显示。
- 分组样式：居中分组标题使用 `name` 与 `color`（字体 10，带原版文字阴影），下方为凹槽 `Groove_<groupId>`（206 宽，原版 `ui/special/windowInnerSliced` 浅色背景，`GridLayoutGroupExtended` 9 列 20×20 间距 2 像素），组内条目按钮放在凹槽中并支持原版 `DraggableLayoutElement` 拖拽排序（拖拽后的展示顺序在编辑器生命周期内保留）。

**ActorAccessoryEditorButton**

- 编辑器内每个已注册饰品对应一个条目按钮（20×20）：显示饰品图标（`path_icon`，缺失时仅显示透明底按钮）；悬停 tooltip 与主信息页签槽位一致（名称、描述、种类、稀有度、属性加成、耐久度、最大佩戴数）。
- 点击行为（作用于目标生物）：
  - 左键：调用佩戴接口尝试佩戴 1 件（遵循第 6 节校验：存活、`can_wear`、槽位、最大佩戴数限制），成功则进入“已佩戴”状态；支持同定义重复佩戴，连续左键可叠加；
  - 右键：卸下 1 件该定义的饰品（优先卸下槽位最靠后的已佩戴实例）；
  - 佩戴失败（槽位已满、`CannotWear`、生物死亡、达到最大佩戴数等）不改变状态，仅记录警告日志，不产生半状态。
- 按钮视觉状态实时反映目标生物是否佩戴该定义：未佩戴图标为 0.7 灰度，已佩戴变亮为白色；传奇稀有度（`R3_Legendary`）已佩戴时在图标后显示原版 `IconOutline` 边框（透明度 0.45，颜色取自 `RarityExtensions.getAsset` 的 `color_container`）。
- 目标生物死亡时佩戴操作按第 6 节被拒绝，卸下仍可用。
- 编辑器打开期间，目标生物佩戴状态从其他入口变化时同步刷新按钮状态。

### 9.3 UI 资源规范

- 全部界面元素（窗口、按钮、格子、滚动条、tooltip、字体、音效）默认复用 Worldbox 原版资源：通过原版预制体/组件、`SpriteTextureLoader` 已有路径、`LocalizedText`、`Tooltip` 机制取得（如 `ui/special/button`、`ui/special/windowInnerSliced`、`tooltips/tooltip_trait`）；本模组自身不内置任何 UI 图片资源（`icon.png` 仅为模组图标）。
- **其他模组的自定义 UI 素材**：允许饰品定义方通过资源路径字段提供自定义贴图（如饰品背景），由原版 `SpriteTextureLoader` 从其模组 `GameResources/` 加载：
  - `AccessoryAsset.path_icon`：饰品图标；
  - `AccessoryAsset.path_background`：已佩戴槽位的背景；
  - `AccessoryTypeAsset.path_slot_background`：该种类（空）槽位的背景。
  以上字段均可选；为空、资源不存在或加载失败时**回退原版默认资源/背景**（图标回退原版占位图标），不得报错或出现破图/空白；未提供任何自定义素材时界面仅使用原版背景。
- 自定义素材的加载结果按资源路径缓存，路径变更或重载时失效重建；资源来源模组卸载后回退原版资源。
- 新增文案（区块标题、tooltip、编辑器标题/说明、稀有度、耐久/最大佩戴数等）由本模组 `Locales/` 提供 `cz`（简体中文）、`ch`（繁体中文）、`en`（英文），经 NML 本地化加载；名称/描述字段支持游戏本地化键，未命中时原样显示。

### 9.4 城市饰品仓库（CityAccessoryTab）

- 独立页签：在城市窗口页签栏克隆原版 Inventory 页签按钮创建 `CityAccessoryTab`，初始位于 Family（家庭）页签按钮下方；`tab_elements` 包含原版 `header_top`（顶部村庄信息：年龄、声望、人口、战士、领土、忠诚度与篝火动画）、饰品仓库标题栏（本地化键 `accessory.city.warehouse`）与页内容 `content_city_accessories`；切换页签时遵循原版 `WindowMetaTab` 显隐逻辑。
- 页内容按 `AccessoryType` 分完整槽位区块展示（无库存饰品的种类也渲染槽位区块）；凹槽背景使用原版 `ui/special/windowInnerSliced`，种类名以该种类颜色、10 号字、0.3 透明度居中铺满凹槽作为背景文字，不单独占用一行。
- 槽位每行 9 个、20×20，不添加外边框直接显示 `path_icon` 贴图；使用原版 `GridLayoutGroupExtended` + `DraggableLayoutElement` 提供凹槽拖拽排序，顺序写回城市仓库存储并随城市存档持久化。
- 悬停槽位显示本模组饰品 tooltip（名称、描述、种类、稀有度、属性加成、耐久度、最大佩戴数）。


### 10 示例用法（示意）

```csharp
using WorldboxAccessories;

// 1. 注册种类与分组
AccessoryAPI.RegisterType(new AccessoryTypeAsset {
    id = "mymod.ring",
    default_slots = 2,
    name = "mymod.type.ring",
    color = "#FFD700",
    path_slot_background = "mymod/ui/slot_bg_ring"   // 可选；空则用原版空槽背景
});
AccessoryAPI.RegisterGroup(new AccessoryAssetGroup {
    id = "mymod.rings",
    name = "mymod.group.rings",
    color = "#FFD700"
});

// 2. 注册饰品定义
AccessoryAPI.RegisterAccessory(new AccessoryAsset {
    id = "mymod.fire_ring",
    type = "mymod.ring",
    group_id = "mymod.rings",
    name = "mymod.item.fire_ring",
    description = "mymod.item.fire_ring.desc",
    path_icon = "mymod/icons/fire_ring",
    path_background = "mymod/ui/bg_fire_ring",       // 可选；空则用原版槽位背景
    rarity = Rarity.R2_Epic,

    // 属性加成：与 ActorTrait.base_stats 同格式，updateStats 时在全部 trait 之后叠加
    base_stats = new BaseStats { [Stats.damage] = 3f, [Stats.max_health] = 20f },

    // 耐久：默认 -1 无限；>0 为最大耐久。本模组不提供耐久损失方法
    durability = 100,
    can_drop = true,                                  // 死亡时是否流转（击杀者优先佩戴/城市饰品仓库）

    // 配方表：List + 二元组，支持任意多个资源；本期只提供数据与查询
    recipe = new List<(string resource_id, int count)> {
        ("wood", 10),
        ("iron", 5),
        ("fire_crystal", 1),
    },
    gold_cost = 50,

    can_wear = (actor, asset) => actor.isAlive(),
    can_craft = (actor, asset) => actor.kingdom != null,

    action_before_death = (self, tile) => {
        // 佩戴者将死之前（最低优先级）：返回 false 可免疫此次死亡
        return true;
    },
    action_death = (self, tile) => {
        // 佩戴者死亡：周围引爆
        return true;
    },
    action_get_hit = (self, attacker, tile) => {
        // 受击：可返回 false 取消此次伤害
        return true;
    },
    action_attack_target = (self, target, tile) => {
        // 攻击：附加火焰效果
        return true;
    },
    action_heal = (self, ref float amount, tile) => {
        amount *= 1.5f; // 提高回血量
        return true;
    },
    action_special_effect = (self, tile) => {
        // 每 5 秒触发一次
        return true;
    },
    special_effect_interval = 5f,
    special_effect_chance = 1f,

    action_on_equip = (acc, actor) => { },
    action_on_unequip = (acc, actor) => { },

    action_on_level_up = (actor, newLevel) => {
        // 佩戴者升级后；默认 return true
        return true;
    },
    action_on_kill = (self, victim, tile) => {
        // 佩戴者击杀其他生物后；默认 return true
        return true;
    },
    action_durability_zero = (acc, actor) => {
        // 耐久归零后；不设置（null）时默认移除该饰品
        acc.unequip();
    }
});

// 3. 佩戴 / 查询
Actor actor = /* 任意存活生物 */;
AccessoryEquipResult result = actor.tryAddAccessory("mymod.fire_ring", out Accessory acc);
if (result == AccessoryEquipResult.Success) {
    int free = actor.getAccessoryFreeSlots("mymod.ring");
    Accessory first = actor.getAccessory("mymod.fire_ring");
    acc.custom_data["mymod.charge"] = "3";
    acc.durability = 99;                          // 其他模组自行调整耐久（本模组不提供损失方法）
}

// 4. 槽位加成（例如某特质提供额外戒指槽）
AccessoryAPI.addSlotBonus(actor, "mymod.ring", "mymod.trait_giant", 1);

// 5. 拖拽排序底层接口
actor.moveAccessoryToSlot(acc, 1);
actor.swapAccessorySlots("mymod.ring", 0, 1);

// 6. 监听全局事件
AccessoryAPI.OnAccessoryEquipped += a => { /* ... */ };
```

### 11 边界场景清单

| 场景 | 预期行为 |
| --- | --- |
| 注册饰品时 `type` 不存在 | 拒绝注册，返回 `null`，错误日志 |
| 注册重复 id | 不覆盖，返回已有条目，错误日志 |
| 注册时 `group_id` 为空或不存在 | 回退默认分组，告警，注册成功 |
| `default_slots = 0` 的种类 | 默认无槽位；加成为正后可佩戴，取消加成后已佩戴物保留但不可新增 |
| 槽位收缩到小于已占用数 | 已佩戴实例保留，不自动卸下，不丢失 |
| `can_wear` 为 `null` | 视为可佩戴 |
| `can_wear` 抛异常 | 视为不可佩戴（`CannotWear`），记录错误 |
| `can_craft` 为 `null` | 视为不可打造 |
| `action_*` 抛异常 | 视为放行，记录错误，不中断其他饰品 |
| `special_effect_interval <= 0` | 不参与周期调度 |
| 死亡生物佩戴 | 拒绝（`InvalidActor`）；卸下允许 |
| 载入后资产缺失 | 封存，不占槽位、不触发回调；资产重新注册后自动恢复 |
| 数据损坏/版本过高 | 见 7.4，不覆盖原始数据 |
| 回调中卸下自身饰品 | 快照语义：剩余回调不再对该实例调用；不报错 |
| 回调中杀死佩戴者 | 嵌套触发 `action_death`，每个实例只触发一次 |
| 卸下不存在的实例/槽位 | 返回 `false`，不报错 |
| `addSlotBonus` 同 `sourceKey` 重复调用 | 覆盖旧值，不累加 |
| 世界清空 / 切换存档 | 运行时状态全部释放，无跨档残留 |
| `action_before_death` 返回 `false` | 取消死亡，生物存活，生命值至少为 1，不触发 `action_death`，短路后续饰品 |
| `action_before_death` 抛异常 | 视为放行死亡，记录错误，继续其余饰品 |
| 其他系统（原版/更高优先级补丁）已阻止死亡 | 不调用 `action_before_death` |
| `action_before_death` 返回 `false` 后再次受到致命伤 | 可再次触发 `action_before_death`（无内置冷却） |
| 生物无任何可用槽位且无超限实例 | 生物窗口不显示饰品区块 |
| 编辑器打开期间动态注册新种类/分组/饰品 | 编辑器与生物窗口实时刷新并显示新内容 |
| 编辑器点击佩戴但槽位已满/不可佩戴 | 状态不变，原版可见反馈，无半状态 |
| 生物窗口打开期间佩戴/卸下饰品 | 区块即时刷新，不重建整窗 |
| 其他模组注册自定义 `AccessoryType` | 立即生效，可被饰品引用并在窗口与编辑器中显示 |
| NML 重载模组（`IReloadable`） | 不重复注册资产、不重复打补丁、不重复挂事件 |
| `base_stats` 为 `null` | 不提供属性加成，不影响原版 |
| 多件饰品与 trait 提供同名属性 | 先叠加全部 trait，再按 uid 升序叠加饰品，叠加规则与 trait 一致 |
| 无饰品生物属性刷新（`updateStats`） | 注入为空操作，结果与原版完全一致 |
| `can_drop = false` | 死亡不进入掉落/仓库流转，饰品随佩戴者清理 |
| 死亡被 `action_before_death` 免疫 | 不触发掉落 |
| 掉落导致的槽位移除 | 不触发 `action_on_unequip` / `OnAccessoryUnequipped` |
| 击杀者可佩戴死亡饰品 | 击杀者优先佩戴（保留 uid/耐久/`custom_data`，按正常佩戴流程触发回调与事件） |
| 击杀者不可佩戴（死亡/槽满/`can_wear` 拒绝/达最大佩戴数） | 若死亡格所在城市存在则存入城市饰品仓库；无城市或仓库已满时不保留，不报错 |
| 城市分配物品时存在可佩戴仓库饰品 | 在 `City.giveItem` 分配物品位置同时分配 1 件饰品，成功后从仓库移除并正常佩戴 |
| 无限耐久实例写入 `durability` | 写入无效并告警，值恒为 `-1` |
| 有限耐久写入超范围值 | 夹紧到 `[0, max_durability]` |
| 耐久由 `> 0` 变为 `0` | 触发一次 `action_durability_zero`；`null` 默认移除；回调抛异常回退默认移除；恢复到 `> 0` 后再归零可再次触发；`0 -> 0` 不重复 |
| 读档有限耐久存值为 0 | 夹紧为 1，不触发耐久归零回调 |
| `recipe` 含非法条目（空资源 id 或数量 `<= 0`） | 拒绝注册，返回 `null` |
| `recipe` 为空 | 视为无配方；是否可打造仍由 `can_craft` 决定 |
| `gold_cost < 0` | 钳制为 0 |
| 拖拽释放到不同种类槽位 / 窗口外 | 取消拖拽，状态不变，饰品回原位 |
| 同种类槽位拖拽 / 移动 / 交换 | 不触发佩戴卸下回调；`uid` 不变；新槽位持久化 |
| 自定义背景路径为空 / 加载失败 / 来源模组卸载 | 回退原版默认背景 |
| `action_on_level_up` / `action_on_kill` 返回 `false` | 仅记录，不撤销升级 / 击杀 |
| `action_on_level_up` / `action_on_kill` 抛异常 | 视为 `true`，记录错误，继续其余饰品 |
