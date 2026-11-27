# AGENTS.md — 开发与改动指南

本文件写给**任何接手这个仓库的开发者 / AI Agent**：读完就能构建、理解并安全地改动这个 mod。
先读 [README.md](README.md)（面向玩家），再读本文件（面向开发者）。

## 1. 项目是什么

- 游戏：**Probably Stolen / 深空当铺：可能是偷的**（Steam AppID 4348910，Unity 引擎，自带官方 Mod 系统）。
- 本 mod：**通缉人物状态重置（Wanted Character Reset）**——按人物单独把该角色的全部剧情状态（特殊日期、排期、事件队列、电话状态、静态标志）清回初始状态；已获得的赏金/声望不回退。
- 额外能力：到访追踪（区分"未出现/来过但未遇见/未举报"等 8 种状态）、F7 三列表格面板（开关窗、可改键）、全界面中英双语、「关于」页（复制仓库链接）。
- 技术约束（硬性）：
  - **不使用 Harmony**，全部走官方 Modding API；
  - manifest 只声明 **`files`** 一个 capability（用于重置前复制存档备份，见 §11）；**不得再引入其他任何 capability**；
  - 不修改任何游戏文件；文件操作只允许发生在 `Application.persistentDataPath`（存档目录）下。

## 2. 快速上手

### 2.1 构建

要求：已安装游戏、[.NET SDK](https://dotnet.microsoft.com/download) 6.0+、PowerShell。

```powershell
# 构建（-GameDir 指定游戏安装目录，默认标准 Steam 路径）
.\build.ps1 -GameDir "C:\userSoftWare\Steam\steamapps\common\Probably Stolen"

# 构建并直接安装到游戏 Mods 目录（覆盖 Mods\wanted_reset\）
.\build.ps1 -GameDir "C:\userSoftWare\Steam\steamapps\common\Probably Stolen" -Install
```

等价手工命令：

```bash
dotnet build WantedReset.csproj -c Release -p:ProbablyStolenDir="<游戏目录>"
# 产物：bin\Release\netstandard2.1\WantedReset.dll
```

### 2.2 安装与验证

1. 游戏目录 `Mods\wanted_reset\` 下放 `manifest.xml` + `WantedReset.dll`；
2. 游戏主菜单「模组」→ 激活 → **重启游戏**（任何 DLL/manifest 变更后都要 Review 并重启）；
3. 读档进店铺按 F7：面板出现即成功。排查问题：在游戏根目录建空文件 `dev.txt` → 重启 → F8 控制台看日志（`[通缉人物状态重置…]` / `[ModLoader]`）。

### 2.3 研究游戏代码（改逻辑前必读）

本仓库只含 mod 源码。研究游戏内部逻辑时，用 ilspycmd 反编译游戏程序集（只读操作）：

```powershell
dotnet tool install ilspycmd --tool-path .\tools
.\tools\ilspycmd.exe "<游戏目录>\Probably Stolen_Data\Managed\Assembly-CSharp.dll" -p -o .\decompiled
# 之后 grep 通缉相关：grep -r "wantedStatus\|arrestedClients\|SetWanted\|louArrestedDay" .\decompiled
```

官方 Modding 文档（必读）：<https://github.com/dragonpan2/probably-stolen-modding>（README + ModdingGuide：IMod 生命周期、ModHook 列表、能力表、扫描器规则、Harmony 规则）。

## 3. 目录结构与文件职责

| 文件 | 职责 | 改它时注意 |
|---|---|---|
| `WantedResetMod.cs` | **全部源码**（单文件，约 1200 行） | 结构见 §4 |
| `manifest.xml` | mod 清单：ID=`wanted_reset`（**勿改**，改了等于新 mod）、显示名（双语）、GameVersions（0.46D 覆盖旧版游戏、1.0.0 覆盖新版，勿删）、Assemblies、Capabilities（**仅 `files`**，勿增删） | manifest 变更 → 玩家需重新 Review |
| `WantedReset.csproj` | 构建工程。游戏目录经 `ProbablyStolenDir` 属性/`PROBABLY_STOLEN_DIR` 环境变量注入；引用清单见 §5 | 新增引用时先确认不触发 capability |
| `build.ps1` | 构建+可选安装脚本 | 保持与 csproj 同步 |
| `README.md` / `README.zh-CN.md` | 面向玩家/用户的双语文档 | 功能变更必须同步更新 |
| `LICENSE` | MIT © 2026 lzxinfp-iiii，仅覆盖 mod 原创代码 | — |
| `.gitignore` | 排除 bin/obj 等 | — |

## 4. 代码地图（WantedResetMod.cs）

按出现顺序：

| 区块 | 关键成员 | 说明 |
|---|---|---|
| 常量 | `MOD_ID`、`HOTKEY_BINDING_ID`、`WINDOW_ID`、`REPO_URL`、`MOD_VERSION` | 版本号显示在「关于」页 |
| `Character` 类 | `Id/DisplayName/PosterId/PoolId/ClientIds/EventIds/ResetFields/Extra` | 一个可重置人物的完整定义 |
| `Characters` 数组 | 15 个人物定义 | **新增人物从这里开始**（见 §6.1） |
| `ArrivalNotes` / `ArrivalNotesEn` | 每个人物"重置后的到来逻辑"说明（中/英） | 与人物一一对应 |
| `NameZh` / `NameEn` | 面板名称列的中/英文 | 语言切换用 |
| `useEnglishNames` / `T(zh, en)` | 全局语言开关 + 双语取词 | **所有新增 UI 文案必须走 T()** |
| `Init/OnEnable/OnDisable` | IMod 生命周期：注册热键、订阅钩子、创建常驻 GameObject | 钩子订阅：`OnShutterOpenedLate`（开门扫描）、`OnGameLoadedNormal`/`OnNewGameStarted`（旧档标记） |
| 到访追踪 | `TrackKey/MarkQueued/MarkMet/IsQueued/IsMet/ClearTracking` | 用 `ModHelper.Set/GetModDataInt` 持久化（随存档，键名 `track:<id>:queued|met`）；`IsMet` 含旧档字段补记 |
| 面板 | `OpenPanel(page)`（page = reset/info/about）、`GetStatusKey`、`StatusText`、`GetStatusDisplay`、`StatusColorByKey`、`GetTodayWantedList`、`FindCharacter` | UI 全在这里；`GetStatusDisplay` 为改造人追加当前威胁值显示 |
| 重置执行 | `ResetCharacter`、`ResetAll`、`ResetCharacterById` | 顺序：海报/池/追踪/队列/事件清理 → `ResetFields` → `ClearTracking` → `Extra` |
| 热键与捕获 | `IsPanelOpen/ClosePanel/CapturingHotkey/HandleCaptureInput` | 改键写入 `KeyBindHelper`（游戏按键系统） |
| 控制台命令 | `[Command("wanted-reset")] WantedResetCommand` | F8 可用（需 dev.txt）；QC 是否扫描到 mod 程序集取决于加载顺序，不保证，但无害 |
| `WantedResetBehavior` | 常驻 MonoBehaviour | 三件事：①观察 `currentClientInstance` 变化记录"已遇见"；②改键捕获；③热键开/关面板 |

**状态机**：`GetStatusKey` 返回状态键（`never/skipped/open/progress/reported/arrested/captured/dead/done/uncle/unknown`），`StatusText` 负责双语文案，`StatusColorByKey` 负责颜色。**新增状态 = 加键 + 两处映射**。

## 5. 使用的游戏 API 速查（都是官方 Modding API，无需 capability）

| API | 用途 |
|---|---|
| `IMod` | `Init(ModManifest)/OnEnable/OnDisable`；仅主菜单场景运行，读档后才碰游戏状态 |
| `ModLog` | `log.Log/Warning/Error`，自动带 mod 名前缀 |
| `ModHook` | 本 mod 用了 `OnShutterOpenedLate`（GenerateClient + 未来队列处理之后触发，扫 clientStack）、`OnGameLoadedNormal`、`OnNewGameStarted`；完整事件列表见官方 ModdingGuide |
| `ModHelper` | `AddDebugFunction`（F9 按钮）、`Set/Get/RemoveModDataInt`（到访追踪存储）、`GetConfig`（未用） |
| `ModReflect` | `SetStatic(typeof(LouOperativeHelper), "isRevealScheduled", false)`——访问游戏私有静态字段的唯一正道（**不要用 System.Reflection 自己反射**） |
| `CustomUIManager.Window(id, title, layer)` → `CustomUIBuilder` | 面板构建：`BeginRow/End`、`BeginScroll(height)/End`、`AddButton/AddLabel/AddWarning/AddSpace/AddFlexibleSpace`、`SetSize/Center/SetCloseOnEscape/SetDraggable`、`Last`（刚加的元素，可 SetFixedWidth/SetFlexible/SetTextColor/text.alignment）、`Handle`（CustomUIWindow，可 Close） |
| `KeyBindHelper` | `Bindings.Add`（注册热键，自动出现在游戏设置→按键）、`Get/Set/Save/KeyName/IsCapturing` |
| `StoreEventManager` | `RemoveAllEvent(id)`（撤销排队/激活中的事件，如 `Wanted3CapturedEvent`、`louAdmiralAssassinated`、`louWarehouseShootout`、`eleanorLeak`） |
| `StorylineSchedule` | `StartDay(id)`、`DebugReanchor(id, today)`（剧情起点重新锚定到 today+2 起、与其他锚点间隔 ≥4 天） |
| `SerpicoStoryline` | `ResetProgress()`（官方塞尔皮科重置配方）、`IsReported()`、`IsFed()` |
| `LouOperativeHelper` | `IsLouGamesStopped()` |
| 存档数据 | `PlayerStore.Instance.wantedStatus`（海报字典，值 1=已结案）、`storeClientManager.arrestedClients/possibleRandomWantedClient/clientStack`、`PlayerStore.storeClientData`（各人物字段，前缀命名：jamesBailey*/butcher*/lou*/liNext*/johnSmith*/eleanor*/serpico*/officerLun*） |

## 6. 常见改动配方

### 6.1 新增一个人物（完整流程）

1. **研究**：反编译游戏代码，找出该人物的：客户端标识符（`identifier = "..."`，含所有变体）、通缉海报 id、随机池条目、全部存档字段（`[ES3Serializable]`，含初始值）、排队事件 id、电话/静态状态；
2. **定义**：在 `Characters` 数组追加一个 `Character`（填 PosterId/PoolId/ClientIds/EventIds/ResetFields/Extra）；`ResetFields` 用 lambda 把所有字段写回初始值；
3. **名字**：`NameZh`/`NameEn` 各加一条；
4. **到来逻辑**：`ArrivalNotes`/`ArrivalNotesEn` 各加一条（重置后按什么排期上门）；
5. **状态**：如果该人物的状态序列与现有 switch 分支不同，在 `GetStatusKey` 加 case；
6. **文档**：README.md + README.zh-CN.md 的"支持的角色"表格加行；使用说明同步。
7. **验证**：`build.ps1 -Install` → 游戏内 Review + 重启 → F7 面板确认按钮/状态正确 → 实际重置一次验证字段回退。

### 6.2 修改某人物的重置范围

- 只改字段 → 改对应 `ResetFields` lambda；
- 加排队事件撤销 → `EventIds` 数组追加事件 id；
- 加电话/静态标志复位 → 改 `Extra` lambda（电话用 `store.PhoneClientDict.TryGetValue(号码, out var c)`；静态字段用 `ModReflect.SetStatic`）。

### 6.3 改状态显示

- 新增状态：`GetStatusKey` 返回新键 → `StatusText` 加中/英文案 → `StatusColorByKey` 加颜色（Color 为 0-1 浮点 RGB）。

### 6.4 改 UI

- 文案一律 `T("中文", "English")`；
- 布局用 `BeginRow/End` + `builder.Last.SetFixedWidth(...)`（注意英文更长，宽度按英文预留）；
- 新窗口/新页：`OpenPanel` 里加分支（page 参数），分页栏加按钮（当前页按钮 `SetInteractable(false)` 置灰）；
- 窗口 id 常量在文件顶部；同 id 重建会自动关闭旧窗口。

### 6.5 改热键/命令

- 默认键：`KeyBindHelper.Bindings.Add` 里的 `defaultKey`；
- 命令：`[Command("wanted-reset", "...", Platform.AllPlatforms, MonoTargetType.Single)]`（QFSW.QC 属性；参数默认值语法同游戏内 `serpico-test` 命令）。

## 7. 到访追踪的原理（改这块前必读）

- **排过队**：`OnShutterOpenedLate` 时扫 `clientStack`——此时 GenerateClient 和未来队列都已处理完，是当天确定性名单；
- **已遇见**：`WantedResetBehavior.Update` 观察 `PlayerStore.Instance.currentClientInstance` 引用变化（轮到号站上柜台即算遇见，即使立刻赶走）；
- **持久化**：`ModHelper.SetModDataInt(MOD_ID, "track:<id>:queued|met", 1)`——随存档走、新档自动清空；
- **旧档兼容**：`OnGameLoadedNormal` 写一次 `tracking_seeded` 标记；旧档（标记缺失）里没有见面日字段的人物显示「未知」，直到再次排队。有原版见面日字段的人物在 `IsMet` 里惰性补记；
- **重置联动**：`ResetCharacter` 调 `ClearTracking` 清两条记录（状态回"未出现"）。

## 8. 红线与扫描器规则（违反 = 激活被拒或 mod 被停）

1. **禁止**：`System.IO.*`、`System.Diagnostics.Process`、`System.Net.*`、`new Thread/Task.Run/Task.Delay`、`DllImport`、`Assembly.Load*`、任何 `Type.GetType`/字符串拼接反射。否则需要声明 capability（本 mod 只允许 `files` 一个 capability，且 `files` 的合法范围是 `Application.persistentDataPath` 下的读写——目前只用于 `BackupSave` 复制存档；新增其他能力需用户明确同意）；
2. **文件操作**请用 `ModHelper` 的 `*ModDataFile*`（mod 自有数据目录，免费）；**存档目录**下的读写（备份）用 `System.IO` 且必须有 `files` 声明；**延时**用 `ModHelper.Delay`；**反射**用 `ModReflect`；
3. **字符串常量**不得含：1024+ 连续 base64、浏览器配置/Steam 登录文件路径、钱包地址等（扫描器硬拒）；
4. 不得引用游戏加载器/信任相关类型（`ModLoader`、`ModTrust*`、`ModScanner`、`SteamManager`…）做补丁或反射；
5. 不带 `0Harmony.dll` 进 mod 目录（用游戏的）；
6. mod 目录里只放 manifest 列的 DLL；zip/exe/ps1 等会被拒；
7. 每个 `manifest.xml` 变更（含能力、版本、描述）都会让玩家重新 Review——**改动后记得在回复/PR 里提示**；
8. `GameVersions`：保留 `0.46D`（旧版游戏报 0.46D）与 `1.0.0`（覆盖 1.0.0.x）两条，勿删。

## 9. 调试与测试

- **dev.txt**：游戏根目录建空文件 → 重启 → F8 控制台 + F9 开发菜单（mod 在 F9 Command 列有两个按钮）。删掉文件恢复；
- **日志**：`%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log`；mod 消息带 `[通缉人物状态重置 / Wanted Character Reset]` 前缀；
- **mod-scan**：F8 里 `mod-scan wanted_reset` 看扫描结果（能力/红线）；
- **存档**：`...\Probably Stolen\save_*.es3`（明文 JSON，可直接 grep 字段验证重置结果）；测试前备份；
- **常见坑**：
  - 改了 DLL/manifest 忘了 Review+重启 → 变更不生效；
  - 游戏是旧版（报版本 0.46D）时 CustomUI 部分元素预制体缺失（如 separator），元素会被跳过但**不崩溃**，布局要经得起降级；
  - 面板高度固定 700、滚动区 400/500，加内容时注意溢出（用 `BeginScroll`）；
  - 剧情访问条件是"精确天数相等"（`day == 锚点+N`），错过一天即永久跳过——这正是本 mod 存在的原因，改排期逻辑时别引入 `>=` 误判。

## 10. 发布流程

1. `.\build.ps1 -GameDir "..."`（0 警告 0 错误为准）；
2. 人工回归：装进游戏 → 面板三页、双语切换、热键改键、每个重置按钮（至少抽查 3 个不同类型人物）、状态列刷新、今日通缉人物、控制台命令；
3. 更新 `MOD_VERSION` 常量 + `manifest.xml` 的 `<ModVersion>` + 两份 README（如涉及功能）；
4. 本地 git 提交（仓库未推送前用 `git commit --amend` 保持单提交干净）；确认 `git status` 干净；
5. 打包产物 = `manifest.xml` + `bin\Release\netstandard2.1\WantedReset.dll`（`build.ps1 -Install` 可自动放入游戏 Mods）。

## 11. 已知设计决策（勿"顺手修掉"）

- **重置前自动备份存档（files 权限）**：`BackupSave()` 把 `save_<槽位>.es3` 复制为 `backup_<时间戳>.es3`，再用游戏自带的 `SaveFiles.ImportFromFile`（标记 `[ModRestricted("files")]`，所以需要 files 权限）注册成新存档槽位，并把预览名设为「备份 <时间>」；「全部重置」只备份一次（`ResetCharacter(skipBackup:true)`）；备份失败会**取消**重置；备份文件命名以 `backup_` 开头（不带 `save_` 前缀），因此游戏的开机孤儿扫描不会重复导入它；
- **奥丁重置后次日重排**：原版开场硬编码第 2/10 天，天数过了无法自然重演，mod 用 `QueueFuturClient("wanted4", 1)` 替代（Extra 里）；
- **锚点 +2/+6/+10/+14**：单人物重置锚到 today+2；「全部重置」按塞尔皮科→埃莉诺→伦警官→乔治奥顺序锚到 +2/+6/+10/+14（`DebugReanchor` 保证各线间隔 ≥4 天）；
- **敲诈者重置恢复「敲诈」特性**：仅在 mod 追踪到曾涉及该线时恢复（避免给从未被敲诈的档凭空加特性）；
- **改造人重置直接重新武装**（isAugIntroduced=true、augPresence=15）：改造人线由霰弹枪解锁事件一次性武装，天数过了无法自然重演，重置即视为"刚解锁"，按原节奏继续上门。威胁值机制：处理掉一个改造人 `augPresence -= augKillPresenceDrop`、放走 `+= augLeftAlivePresenceRise`；清零且引入 50 天后安保结案（`IsAugAllClearDue`），达到 100 则游戏结束（视难度规则）。面板状态列通过 `GetStatusDisplay` 实时显示当前威胁值；
- **重置不清 daySinceWantedWasQueued/isTodayWantedQueued**：随机通缉节奏计数器属全局，不属于任何人物；
- **埃莉诺重置会复活**（清 `isEleanorDead`）：用户明确要求的"完整回退"；
- **实体道具不回收**（如卢的玩具箱炸弹）：只清标记，物理物品留在店里；
- **面板不自动关闭**：点重置按钮后窗口保持打开，用户点「刷新状态」更新状态列（用户明确要求）。
