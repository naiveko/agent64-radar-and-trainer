# Agent 64: Spies Never Die 雷达 Mod 与 Cheat Engine 修改器

本仓库包含《Agent 64: Spies Never Die》（Unity 2020.3.49f1，IL2CPP x64）的两个单机工具：

- **HUD 雷达 Mod（BepInEx 6 IL2CPP 注入）**：实时指引距离玩家最近的敌人；按游戏任务列表顺序指引当前任务的全部关键地点 / 目标（同一任务多目标同时标出，按难度过滤 `Objective.Difficulty <= Mission.ActiveDifficulty`）；并标出每关隐藏的秘密收集物 **Face**（紫色）。
- **Cheat Engine 修改器**：基于跨重启稳定的静态指针链，支持当前血量、血量上限、7 种弹药，以及「无限血量（锁定）」「弹药全满（999）」「消耗品补满（99）」一键脚本。

> 仅用于单人离线游戏与学习交流，请自备正版游戏。本仓库不包含游戏本体、`Assembly-CSharp.dll`、反编译源码或任何游戏资源文件。本项目与游戏开发商、发行商无关联。

## 仓库内容

| 路径 | 内容 |
| --- | --- |
| `radar-mod/` | HUD 雷达 Mod v1.1.0：源码、编译脚本、DLL、截图与详细说明 |
| `radar-mod/bin/Agent64Radar.dll` | 雷达 Mod 插件（BepInEx 6.0.0-be.794，IL2CPP），放入 `BepInEx\plugins\` |
| `radar-mod/README.md` | 雷达 Mod 功能、顺序与难度规则、Face 秘密收集、安装、配置、验证记录与已知限制 |
| `cheat-table/Agent 64 修改器.CT` | Cheat Engine 7.6 修改表（对应游戏画面 v1074） |
| `cheat-table/使用说明.md` | 修改器记录表、指针链、一键脚本、验证记录与已知限制 |
| `LICENSE` | GNU GPL-3.0 |

## 雷达 Mod

### 功能

- **红色标记 = 距离玩家最近的敌人**：方块 + `ENEMY xx m`，只标最近的一个。
- **黄色标记 = 当前任务的全部目标**：方块 + `xx m`；当前任务有几个目标就同时标几个。
- **紫色标记 = 隐藏的秘密收集物 Face**：方块 + `FACE xx m`，每关一处，全部同时标出；击中 / 销毁后标记与雷达点自动消失。
- 左上角黄字 `TASK n/m: <目标文本>`（n = 当前有效任务序号，m = 当前难度下有效任务总数）；全部完成后显示绿色 `ALL TASKS COMPLETE`。
- 目标在画面内画在目标位置；在屏幕外或背后画在屏幕中央方向环上对应方位，距离数字始终可见。
- 右下角圆形雷达（量程 60 m，可配）：白点 = 玩家，红点 = 最近敌人，黄点 = 当前任务目标，紫点 = Face。
- 按 **F8** 开关整个雷达（默认开启，写入配置持久化）；每 0.25 秒检查一次任务完成状态。
- 适配高 DPI：`GetDpiForSystem()` 自动按 `96/dpi` 换算，可用 `HudScaleOverride` 手动覆盖。

### 顺序与难度规则

- 任务列表：全局 `Mission.ObjectiveSet`（有序），每个 `Objective` 有 `Difficulty`、`Accomplished`、`Failed`、`OnlyIfAllOthersAccomplished`、`ObjectiveText`；当前难度在 `Mission.ActiveDifficulty`。
- 有效任务：`Objective.Difficulty <= Mission.ActiveDifficulty`（不同难度的任务数不同，14 关三档对照表见 `radar-mod/README.md`）。
- 当前任务：有效任务中按顺序第一个未完成且未失败的任务；`OnlyIfAllOthersAccomplished` 的撤离类任务在其他有效任务全部完成前不选。
- 同一 `ObjectiveNumber` 的全部未完成且激活的触发器同时标出；当前任务完成后自动跳到下一个有效任务，不会因别的目标更近而改标。
- 目标触发器类的 il2cpp 名被混淆成不可见 Unicode 字符（代码按 `\u2006\u2057` 匹配），字段 `ObjectiveNumber @0x40`、`done @0x54`。

### 秘密收集（Face 面具）

每关一个隐藏的 **Face（紫色面具）**，击中并销毁即可解锁该关的 contract（契约）模式。存档里存为 `StageData.Figurine`（bool）。场景中它是根物体 `Face` 上的 MonoBehaviour，真实 il2cpp 类名是 2 个不可见 Unicode 字符，无法按名字匹配，Mod 按方法名 `FaceDestroy(EventProperties)` 识别并缓存该类，扫描 MonoBehaviour 的同一趟全部收集；被销毁后 0.25 秒内检测到 `null` 并重扫一次，标记消失（Penthouse 实测坐标 `(81.0, 2.9, -83.2)`）。

### 安装

本仓库不附带 BepInEx 6 运行库与 zip 安装包，只提供插件 DLL 与源码：

1. 给游戏根目录安装 BepInEx 6.0.0-be.794（IL2CPP win-x64）：放入 `winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`dotnet\`、`BepInEx\core\`。
2. `BepInEx\config\BepInEx.cfg` 里设 `[Logging.Console] Enabled = false`。
3. 把 `radar-mod/bin/Agent64Radar.dll` 复制到 `BepInEx\plugins\`。
4. 直接用 `Agent 64 Spies Never Die.exe` 启动（首次启动会用 1–2 分钟生成 `BepInEx\interop\`）。

配置项（`BepInEx\config\com.gugu.agent64.radar.cfg`）：`Enabled`、`MarkNearestEnemy`、`MarkCurrentObjective`、`MarkSecrets`、`RadarCircle`、`RadarRangeMeters`、`ToggleKey`（默认 `F8`）、`HudScaleOverride`，说明见 [`radar-mod/README.md`](radar-mod/README.md)。

### 截图

Penthouse 任务 1：最近敌人红标 + 当前任务两个门锁黄标 + 圆形雷达：

![Penthouse 任务 1](radar-mod/screenshots/01_gameplay_task1.png)

秘密收集 Face（紫色 `FACE 49m` + 雷达紫点）：

![Face 标记](radar-mod/screenshots/05_face_marker.jpg)

更多判定规则、性能优化与验证记录见 [`radar-mod/README.md`](radar-mod/README.md)。

## Cheat Engine 修改器

对应文件：`cheat-table/Agent 64 修改器.CT`，适用于 Cheat Engine 7.6（表版本 46）、游戏画面显示 v1074 的 `Agent 64 Spies Never Die.exe`。

### 使用步骤

1. 启动游戏，**进入关卡**（大厅 / 主菜单时静态指针链尚未填充，地址会显示 `??`）。
2. 打开 Cheat Engine 7.6 → 加载 `cheat-table/Agent 64 修改器.CT` → 选择进程 `Agent 64 Spies Never Die.exe`。
3. 等地址列解析出数值（例如当前血量 = 25）后即可使用；游戏和 CE 用同一权限启动。

### 功能

- **玩家状态**：当前血量（Float）、血量上限（Float），可直接改值；`"GameAssembly.dll"+2AF1FF0 → [+C78] → [+20] → [+D8] → +A4 / +A8`。
- **7 种弹药**（4 字节整数）：标准弹、马格南弹、高速弹、霰弹、R7 弹、火箭弹、等离子弹，各一条记录经 `Agent` 的弹药字典读取。
- **★ 无限血量（锁定）**：先把当前血量写回上限值，再冻结当前血量；取消勾选停止锁定。
- **★ 弹药全满（999）**：按 key 遍历弹药字典，把 key≠0 的弹药全部写 999（不依赖 entries 下标）。
- **★ 消耗品补满（99）**：遍历物品字典（`Agent+0x38`），所有条目写 99。

完整记录、指针链与实测记录见 [`cheat-table/使用说明.md`](cheat-table/使用说明.md)。

### 已知限制

- 弹药 / 消耗品单条记录走 entries 下标，换关或重开若字典重建、下标顺序可能变化，此时请用「★ 弹药全满 / ★ 消耗品补满」两个按 key 遍历的脚本。
- 血量改为 0 不会触发死亡；死后的 Debrief 界面里改数值无效。
- **未包含「关卡用时」修改**：Debrief 的 `Time: mm:ss.mmm` 不是 `d6StateManager` 的 +0x28/+0x38/+0x40 字段直接驱动，写入后 Debrief 仍显示自然计时，真源尚未定位，未加入表。
- 未包含秘密收集相关功能（那是雷达 Mod 的范围）。

## 验证状态

**雷达 Mod**

- 已验证（Penthouse / `snd_apartments`，Probe 直接加载场景 + 改字段驱动）：插件加载与扫描（玩家 / 相机 / 敌人 56 / 触发器 5）、多目标同标（2 个门锁）、顺序推进（`setacc` 1/4 → 2/4 → 3/4 → 4/4 → ALL TASKS COMPLETE）、难度过滤（`setdiff 0` 后 `1/3`、`2/3`、`3/3` 并跳过 `Difficulty=1` 的任务）、高 DPI（`k=0.667`）、秘密收集 Face 标记（`FACE 49m` + 紫点）与销毁后标记消失（Probe `destroy Face`）、性能优化后回归。
- 未验证 / 已知限制：未通过游戏菜单正常开始任务走完整流程；敌人存活只按 `activeInHierarchy` 判定（未找到血量字段，未验证敌人死亡后的行为）；F8 物理按键未自动化验证；过场动画期间 HUD 仍绘制；HUD 文本为英文；其他关卡未逐一验证（直接加载 `snd_elevator` 会回到 Select Profile 菜单）；Face 只在 Penthouse 验证了 1 个，其他关卡位置未逐一核对。

**Cheat Engine 修改器**

- 已验证（本机 CE 7.6 自动化，2026-12-27）：加载表后 4 个进程解析一致（当前血量 25、血量上限 25、标准弹 112）；指针链已在 3 个独立进程（血量 25→10→5→0 伤害采样）验证；「★ 无限血量（锁定）」激活后写 5 被回写 25，取消后写 12 生效；「★ 弹药全满（999）」激活后 7 条记录与进程内存 8 个 key（1..8）= 999；「★ 消耗品补满（99）」激活后 9 个 key 全部 = 99。
- 未完成：关卡用时（Debrief Time）真源未定位，未加入 `.CT`；其他血量、弹药以外的玩家数值未单列进表。

## 目录结构

```text
agent64-radar-and-trainer/
├─ README.md
├─ LICENSE                         # GNU GPL-3.0
├─ radar-mod/
│  ├─ README.md
│  ├─ build.ps1
│  ├─ preview.png
│  ├─ src/Agent64Radar.cs
│  ├─ bin/Agent64Radar.dll
│  └─ screenshots/
└─ cheat-table/
   ├─ 使用说明.md
   └─ Agent 64 修改器.CT
```

## 许可协议

本项目原创的雷达 Mod 源码与二进制、Cheat Engine 表与文档均采用 **GNU General Public License v3.0（GPL-3.0-only）**，完整条款见 [`LICENSE`](LICENSE)。雷达 Mod 运行时依赖的 BepInEx 6 不包含在本仓库中，遵循其自身的 LGPL-2.1 许可。

## 免责声明

- 本项目仅供单人离线游戏与学习交流使用，请勿用于联机、绕过 DRM 或侵犯他人权益的场景。
- 使用修改器可能影响游戏成就、存档或体验，请自行承担风险。
- 游戏名称与相关商标、版权归其各自权利人所有；本项目与官方无关。