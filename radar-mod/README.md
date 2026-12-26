# Agent 64: Spies Never Die HUD 雷达 Mod

《Agent 64: Spies Never Die》（Unity 2020.3.49f1，IL2CPP x64）的 HUD 雷达 Mod，基于 BepInEx 6（IL2CPP，be.794）注入。

在 HUD 上实时指引**距离玩家最近的敌人**，按**任务顺序**逐步指引当前任务的关键地点/物品（同一任务有多个目标时同时标出；任务按游戏自身的难度过滤规则 `Objective.Difficulty <= Mission.ActiveDifficulty` 选取），并标出每关隐藏的**秘密收集物（Face 面具，紫色）**。

当前版本：**v1.1.0**

## 功能

- **红色标记 = 距离玩家最近的敌人**：方块 + `ENEMY xx m`，只标最近的一个。
- **黄色标记 = 当前任务的全部目标**：方块 + `xx m`。当前任务有几个目标就同时标几个（例如 Penthouse 第一个任务 “Destroy door locks” 的上下两个门锁同时标出）。
- **紫色标记 = 隐藏的秘密收集物 Face**：方块 + `FACE xx m`，每关一处，全部同时标出；击中/销毁后标记与雷达圆上的紫点自动消失。
- 左上角黄字：`TASK n/m: <目标文本>`（n = 当前任务序号，m = 当前难度下有效任务总数）；全部完成后显示绿色 `ALL TASKS COMPLETE`。
- 目标在画面内 → 直接画在目标位置；目标在屏幕外或背后 → 画在屏幕中央方向环上对应方位，距离数字始终可见。
- 右下角圆形雷达：白点 = 玩家（居中，朝向 = 相机水平前向），红点 = 最近敌人，黄点 = 当前任务目标，紫点 = Face；量程 60 m（可配），超出量程的点钉在圆边指示方向。
- **F8** 开关整个雷达（默认开启，写入配置持久化）。
- 每 0.25 秒检查一次任务完成状态；任务完成后自动跳到下一个有效任务，不会因为其他任务目标更近而改标。
- 适配高 DPI：本机 3840×2160 @150% 缩放下 `Screen.width/height` 报物理像素（3840×2160），而 IMGUI 实际画布是逻辑像素（2560×1440）。Mod 用 `GetDpiForSystem()` 自动按 `96/dpi` 换算；若仍有偏差可在配置中把 `HudScaleOverride` 设为手动系数（例如 `1`）。

## 顺序与难度规则

数据来源（反编译 + 实机内存读取验证）：

- 任务列表：全局 `Mission` 的 `ObjectiveSet`（有序 `List<Objective>`），每个 `Objective` 有 `Difficulty`、`Accomplished`、`Failed`、`OnlyIfAllOthersAccomplished`、`ObjectiveText` 字段。
- 任务状态：`Mission.ActiveDifficulty`（游戏在开始任务时写入）。
- 目标位置：场景中 `ModKit.Objective_Spawner` 生成的目标触发器（类的 il2cpp 名字被混淆成不可见 Unicode 字符，代码里按 `\u2006\u2057` 匹配），字段 `ObjectiveNumber`（int，@0x40）与 `done`（bool，@0x54）；世界坐标取该物体 `transform.position`。

判定逻辑：

1. **有效任务**：`Objective.Difficulty <= Mission.ActiveDifficulty`。
2. **当前任务**：有效任务中按 `ObjectiveSet` 顺序第一个 `Accomplished == false && Failed == false` 的任务。
3. **多目标同标**：当前任务对应 `ObjectiveNumber` 的全部未完成（`done == false`）且处于激活状态的触发器，一帧内全部标记。
4. **顺序推进**：当前任务 `Accomplished` 变为 true（或 `Failed`）后，0.25 秒内跳到下一个有效任务。
5. **互斥任务**：`OnlyIfAllOthersAccomplished == true` 的任务（一般是出口/撤离点）在其他有效任务全部完成前不会被选为当前任务。
6. 所有有效任务完成后 `TASK` 行变为 `ALL TASKS COMPLETE`，不再有黄色目标。

### 难度字段与关卡任务数

`Objective.Difficulty` 的含义（0 = 所有难度都有，1 = 中/高难度才出现，2 = 仅最高难度）。下表按 `ObjectiveSet` 中每个 Objective 的 `Difficulty` 字段统计（`probe_dump.txt` 中 Campaign 段）：

| # | 任务 | 场景 | Difficulty 列表 | 0 档 | 1 档 | 2 档 |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | Penthouse | snd_apartments | 0,0,1,0 | 3 | 4 | 4 |
| 1 | Tower | snd_office | 0,1,0,2,0 | 3 | 4 | 5 |
| 2 | Castle | snd_chateau2 | 2,0,1,0 | 2 | 3 | 4 |
| 3 | Mountain | snd_mountain | 1,2,0,0 | 2 | 3 | 4 |
| 4 | Complex | snd_complex | 2,1,0,0 | 2 | 3 | 4 |
| 5 | Helipad | snd_helipad | 0,0,0 | 3 | 3 | 3 |
| 6 | Museum | snd_museum | 0,0,0,2,1,0 | 4 | 5 | 6 |
| 7 | Nightclub | snd_nightclub | 0,0,2,1,0 | 3 | 4 | 5 |
| 8 | Catacombs | snd_catacombs | 0,0,2,1,0 | 3 | 4 | 5 |
| 9 | Temple | snd_temple | 1,1,0,2,0 | 2 | 4 | 5 |
| 10 | Vault | snd_lab | 0,0,2,0 | 3 | 3 | 4 |
| 11 | Elevator | snd_elevator | 2,0,0,2,1,0 | 3 | 4 | 6 |
| 12 | Moon | snd_moon | 1,2,0 | 1 | 2 | 3 |
| 13 | Sanctum | snd_moon | 0,0 | 2 | 2 | 2 |

（0 档 = 最低难度；2 档 = 最高难度。上表统计的是 `Difficulty <= 档位` 的 Objective 数量，即该难度下 `TASK n/m` 里的 m。）

## 秘密收集（Face 面具）

游戏内确实有秘密收集：**每关一个隐藏的 Face（紫色面具）**，击中并销毁它即可解锁该关的 contract（契约）模式，并给额外 Cypher。它在存档里存为 `StageData.Figurine`（bool）——注意游戏内部叫 Face，存档字段叫 Figurine。

雷达的识别与指引方式（实机验证）：

- 场景里 Face 是一个根物体 `Face`（`activeInHierarchy = true`），挂一个 MonoBehaviour；该类的 il2cpp 名字是**不可见 Unicode 字符 + 混淆名（长度 2）**，无法按名字匹配，代码按其方法名 **`FaceDestroy(EventProperties)`** 识别该类并缓存类名。
- `Face` 在世界中的位置取自该 MonoBehaviour 的 `transform.position`（Penthouse 实测 `(81.0, 2.9, -83.2)`）。
- 在扫描 `MonoBehaviour` 的同一趟里顺带收集全部 Face 实例（每关一组全部标出，不再按任务顺序），紫色方块 + `FACE xx m`，雷达圆上画紫点；屏幕外用方向箭头。
- 击中/销毁后对象被 Destroy；0.25 秒检查发现列表中有 `null` 就重新扫描一次，标记与紫点消失（`faces=0`）。

## 安装

本仓库不附带 BepInEx 6 运行库与 zip 安装包，只提供插件 `bin\Agent64Radar.dll` 与源码。

1. 给游戏根目录（`Agent 64 Spies Never Die.exe` 所在目录，例如 `G:\Agent 64 - Spies Never Die\`）安装 BepInEx 6.0.0-be.794（IL2CPP win-x64）：放入 `winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`dotnet\`、`BepInEx\core\`。
2. `BepInEx\config\BepInEx.cfg` 里设 `[Logging.Console] Enabled = false`（本机 BepInEx 开控制台会启动失败）。
3. 把 `bin\Agent64Radar.dll` 复制到 `BepInEx\plugins\`。
4. 启动一次游戏，等待 1–2 分钟生成 `BepInEx\interop\`（体积约 85 MB，自动生成，不属于仓库内容）。

### 本机已安装位置

- 插件：`G:\Agent 64 - Spies Never Die\BepInEx\plugins\Agent64Radar.dll`
- 配置：`G:\Agent 64 - Spies Never Die\BepInEx\config\com.gugu.agent64.radar.cfg`（首次加载自动生成）

### 注意

- 直接用 `Agent 64 Spies Never Die.exe` 启动（不要用 `start_protected_game.exe`）。该 exe 带 RUNASADMIN 兼容性标记；本机测试时用 `__COMPAT_LAYER=RunAsInvoker` 以普通权限启动也能工作。
- `BepInEx\config\BepInEx.cfg` 里 `[Logging.Console] Enabled = false` 必须设好（本机 BepInEx 开控制台会失败）。
- 卸载：删除 `BepInEx\plugins\Agent64Radar.dll` 即可停用；如果游戏目录原本没有 BepInEx，再删 `winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`dotnet\`、`BepInEx\`。

## 配置

`BepInEx\config\com.gugu.agent64.radar.cfg`：

| 键 | 类型 | 默认 | 说明 |
| --- | --- | --- | --- |
| `Enabled` | bool | true | 雷达总开关（F8 切换后写回这里） |
| `MarkNearestEnemy` | bool | true | 是否标记最近敌人 |
| `MarkCurrentObjective` | bool | true | 是否标记当前任务目标 |
| `MarkSecrets` | bool | true | 是否标记隐藏的 Face 收集物 |
| `RadarCircle` | bool | true | 是否画右下角圆形雷达 |
| `RadarRangeMeters` | float | 60 | 圆形雷达量程（米），超出量程的点钉在圆边 |
| `ToggleKey` | string | F8 | 开关按键（Unity `KeyCode` 名，如 `F8`、`F9`、`Insert`） |
| `HudScaleOverride` | float | 0 | 0 = 自动按系统 DPI 换算；如 4K/150% 下标记位置有偏移可手动设（例如 `1`） |

## 性能（v1.0.0 起已做的优化）

第一版在实机上会出现**周期性的顿卡**，原因与修复如下：

| 问题 | 原因 | 修复 |
| --- | --- | --- |
| 每 2 秒一次全场景扫描 | `FindObjectsOfType<Transform>(true)` + `FindObjectsOfType<MonoBehaviour>(true)`：任务场景有 4714 个根物体，每次扫描会枚举全部对象并创建大量 IL2CPP 包装对象，造成 2 秒一次的卡顿和 GC 压力 | 只在**切换场景**时全量扫描（用 `Scene.handle` 判断，不分配字符串）；之后只用缓存的 Transform 列表，每帧读 `activeInHierarchy` 过滤；玩家/相机/触发器缺失时每 1 秒重试 |
| `UpdateObjective()` 每帧跑 | 每帧读 `Mission.ObjectiveSet`、`ObjectiveText`（字符串分配）等 IL2CPP 对象 | 节流为每 0.25 秒一次，`TASK x/y: ...` 字符串只在节流里拼接并缓存 |
| `OnGUI` 每帧执行多次 | IMGUI 每个事件（Layout/Repaint 等）都会回调 OnGUI，整段逻辑（约 150+ 次 `DrawTexture`、50+ 次 interop 读位置、字符串拼接）每次都会跑 | 开头 `Event.current.type != EventType.Repaint` 直接返回；`GetDpiForSystem` 只算一次；敌人距离字符串只在整数变化时重建；雷达圆盘步长 4→5、圆环 100→80 段 |

调试用的 `Agent64Probe.dll` 已从 `BepInEx\plugins\` 移除（它会每 0.25 秒轮询文件，仅测试用，未随包分发）。

## 实机验证记录

> 本机合成键鼠输入（keybd_event / PostMessage / SendKeys / mouse_event）对游戏无效，也未能通过 `omni_device_use` 操作游戏窗口，所以无法从主菜单正常开始任务；验证方式是用临时调试插件 Probe 调用 `SceneManager.LoadScene("snd_apartments")` 直接加载 Penthouse 任务场景（标题菜单的 “Press Any Key” 覆盖层视觉残留，不影响雷达），并用 Probe 改 `Accomplished` / `ActiveDifficulty` 字段驱动雷达逻辑。

| 项目 | 结果 |
| --- | --- |
| 插件加载 / 扫描 | `[Radar] scan: player=Player 1 cam=CameraFPS(Clone) enemies=56 triggers=5`（Penthouse 场景）；触发器字段偏移 `objNum@0x40 done@0x54` 正确 |
| 触发器清单 | obj0 ×2（两个门锁 @ (30.8,0.2,-105.3) / (30.8,3.1,-105.3)）、obj1（@ (50.3,9.7,-90.5)）、obj2（@ (83.3,18.0,-117.2)）、obj3（@ (55.5,-6.0,-219.7)） |
| 多目标同标 | 当前任务 obj0 时 `targets=2`，两个门锁同时出黄色标记 |
| 顺序切换 | `setacc 0 1` → `idx=1 pos=2/4 Retrieve equipment case`；`setacc 1 1` → `idx=2 pos=3/4 Plant tracker on helicopter`；`setacc 2 1` → `idx=3 pos=4/4 Access service elevator`；`setacc 3 1` → `ALL TASKS COMPLETE`（截图 `02_task2_equipment_case.png`、`03_task4_elevator.png`） |
| 难度过滤 | `setaccall 4 0` + `setdiff 0` → `idx=0 pos=1/3 … activeDifficulty=0`；之后逐项完成显示 `2/3`、`3/3`，跳过 `Difficulty=1` 的 obj2 直接到 obj3 —— 证明 `Difficulty <= ActiveDifficulty` 过滤生效 |
| 高 DPI | 日志 `OnGUI first: screen=2560x1440 guiCanvas=2560x1440 k=0.667`；截图中标记/雷达位置正确（`01_gameplay_task1.png`） |
| 性能优化后回归 | 重编译后用同一流程复测：`scan`、`current objective` 顺序切换（1/4 → 2/4 → 3/4）与难度过滤（1/3）全部正常，HUD 绘制正确（`screenshots/01_gameplay_task1.png` 为优化后截图） |
| 秘密收集 Face（v1.1.0） | 日志 `[Radar] face class detected by method FaceDestroy (name length 2)`、`scan: … faces=1 faceCls=found … face pos=(81.0,2.9,-83.2) act=1`；截图 `05_face_marker.jpg` 可见紫色 `FACE 49m` 标记与雷达紫点 |
| Face 销毁后回归（v1.1.0） | 用 Probe `destroy Face` 模拟击中销毁 → 0.25 秒内检测到 null 并重扫；截图 `06_face_after_destroy.jpg` 中紫色标记与雷达紫点消失，敌人/目标标记不受影响 |

未验证 / 已知限制：

- **难度过滤与顺序规则是在直接加载场景 + 改字段的环境下验证的**，没有通过游戏菜单正常开始任务走完整流程。`ActiveDifficulty` 在直接加载场景时默认 2。
- **敌人存活判定只按 `gameObject.activeInHierarchy`**：未找到血量字段，也未能在实机中开枪验证敌人死亡后物体是否会被停用（若死亡后仍保持激活，可能误判为最近敌人）。
- **F8 物理按键**未自动化验证（合成键盘输入无效）；代码路径为 `Input.GetKeyDown(_key)` → 切换 `_on` 并写回 `CfgEnabled`。
- 开场/过场动画阶段相机不是玩家视角，HUD 仍会绘制，标记按当前相机与玩家位置计算，可能看起来偏移。
- HUD 文本为英文（IMGUI 默认字体无 CJK 字形，避免显示方块字）。
- 尝试直接加载 `snd_elevator` 会回到 Select Profile 菜单（该场景不能脱离任务上下文单独加载），未验证其他关卡；扫描逻辑与关卡无关，全部运行时获取，未硬编码任何关卡坐标。
- 任务场景对象极多（4714 个根物体），全量扫描只在切场景时执行一次。

## 重新编译

```powershell
# 需要游戏目录已安装 BepInEx 6 并至少启动过一次（生成 BepInEx\interop）
.\build.ps1              # 输出到 bin\Agent64Radar.dll
.\build.ps1 -Install     # 同时复制到 游戏目录\BepInEx\plugins\
```

依赖 Roslyn csc（`C:\Users\GUGU\AppData\Local\Doubao\User Data\Default\.doubao\agent_mode\workspace\tools\roslyn\tasks\net472\csc.exe`，可用 `-CscPath` 指定），引用 `BepInEx\core\*.dll`、`BepInEx\interop\*.dll`、`dotnet\*.dll` 与系统 `user32.dll`（`GetDpiForSystem`）。

## 文件结构

```
radar-mod\
├── src\Agent64Radar.cs        插件源码（单文件，约 560 行）
├── bin\Agent64Radar.dll       编译产物（v1.1.0）
├── screenshots\               实机截图（01–04 任务/敌人，05–06 Face 收集）
├── build.ps1                  编译脚本
├── preview.png                预览图
└── README.md
```

## 许可证

本项目原创的源码、二进制与文档采用 GNU General Public License v3.0（GPL-3.0-only），完整条款见仓库根目录 `LICENSE`。运行时依赖的 BepInEx 6 遵循其自身的 LGPL-2.1 许可，不包含在本仓库中。