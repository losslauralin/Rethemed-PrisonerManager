# RimWorld 模组开发知识

与具体模组无关的开发经验。所有路径以本机为准：
NixOS，游戏在 `$RIMWORLD_DIR`，创意工坊在 `$RIMWORLD_WORKSHOP`。

## 1. 目标版本与工具链

- 只做 **RimWorld 1.7**。游戏是 Waylith 移植版，目标框架 `net10.0`。
- 游戏程序集直接在安装根目录：`$RIMWORLD_DIR/Assembly-CSharp.dll`、`$RIMWORLD_DIR/UnityStubs.dll`。
- 不要再用 `Krafs.Rimworld.Ref`，也不需要 `net472` 目标。
- 工具链：Nix + devenv + `dotnet-sdk_10`。本机没有 ICU，devenv 里必须设置
  `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`，否则 dotnet 起不来。
- 不要改用户全局 `nix profile`，不要往 `~/.local/bin` 装脚本；工具脚本一律写进
  `devenv-shell.nix`。

## 2. 目录布局

```
About/About.xml                  packageId、版本、依赖
LoadFolders.xml                  版本分支 -> 目录列表
Common/                          各版本共用：Defs、Languages
1.7/                             1.7 专属：Assemblies、Patches、Defs
Source/<Mod>.csproj              必须放在 Source/ 下
Source/*.cs
```

- **csproj 必须在 `Source/`**：RimWorld MCP 的 `build_mod` 只找 `<mod>/Source/*.csproj`；
  放到 `1.6/`、`1.7/`、`Sub/` 都会识别不到，只能按 xml-only 处理。
- `LoadFolders.xml` 里每个版本列出 `/`、`Common`、`1.7`。
- **不要写 `<default>`**：`Verse.ModLoadFolders.GetIssueList` 会报 `ModLoadFolderDefaultDeprecated`
  （上传按钮直接拦下，中文弹窗写作「不推荐在加载文件中使用默认格式的版本目录…」——它说的是 `default`
  这个标签，不是文件夹名）。只写 `<v1.7>`；游戏找文件夹的顺序是：精确版本 → 不高于当前版本的最高
  `<vX.Y>` → `default`，所以去掉 `default` 后，将来 1.8 玩家会落到 1.7 的那份，不会加载失败。
- 其余会让上传被拦的规则（同样在 `GetIssueList` 里）：文本必须是 `Major.Minor`、同一版本内不能重复列
  同一个目录、列出的目录必须存在、版本必须按升序写、`<vX.Y>` 必须在 `About.xml` 的
  `supportedVersions` 里。改完跑一遍 `check-loadfolders` 比在游戏里点上传快。
- 构建产物（`*.dll` / `*.pdb` / `*.deps.json`）不要进版本控制。

## 3. csproj 约定

- 单个 `net10.0` 目标，`OutputPath` 指向 `../1.7/Assemblies/`。
- `ImplicitUsings=disable`、`Nullable=disable`（与游戏代码风格一致）。
- 引用游戏程序集时 `Private=false`，避免把 `Assembly-CSharp.dll` 复制进产物。
- Release 下 `GenerateDependencyFile=false`、`DebugType=none`：产物不带 `deps.json` 和 pdb。
- 依赖其它模组时，用 `$(WorkshopDir)/<workshopId>/...` 形式的 `HintPath`，并把
  `<Private>false</Private>` 一起写上。

## 4. 构建 / 部署 / 日志

只在 devenv shell 里执行：

```bash
direnv exec . build-all       # 缓存命中时毫秒级
direnv exec . deploy-local    # rsync 到 $RIMWORLD_MODS/<DeployName>
direnv exec . rimlog          # 跟随本模组日志行
direnv exec . rimlog err      # 全部 ERROR/Exception/WARNING
direnv exec . rimlog last 40  # 本模组最近 40 行
```

- 缓存缺失或失效时回退：
  `nix develop --no-pure-eval . --accept-flake-config -c build-all`。
- 所有 nix 命令都加 `timeout`；卡住时先看进程树和 fetcher 锁，不要并发再起一个 nix 命令。
- 日志里带固定 tag（例如 `[ModName]`），`rimlog` 和 MCP 的 `analyze_log` 都靠它过滤。
- 部署只同步 `About/`、`LoadFolders.xml`、`1.7/`、`Common/`，绝不碰 `ModsConfig.xml`。

## 5. 入口与 UI

- 需要常驻入口时，用 XML 定义 `MainButtonDef`，把 `workerClass` 指到自己的
  `MainButtonWorker`；在 `Activate()` 里开关自定义 `Window`。这样不依赖 Harmony。
- `Window` 的常用字段：`doCloseX`、`absorbInputAroundWindow`、`draggable`、`resizeable`、
  `preventCameraMotion`；尺寸在 `InitialSize` 里给。
- `Find.WindowStack.WindowOfType<T>()` 判断窗口是否已开；`WindowStack.Add` 会自动移除同类型旧窗口。
- 选中/跳转用 `Find.Selector.Select(pawn)`、`CameraJumper.TryJump(target)`，
  不要自己维护一套选中状态。
- 绘制尺寸、行高、截断规则在「测量」和「绘制」两趟里必须完全一致。更稳的做法是先生成
  带高度的行列表，再统一画。
- 窄面板一律用截断文本（`Text.Truncate` / `Widgets.Label` 配好宽度），数值列留右边距。
- 不要硬编码别人写死的列宽；必须自适应时按屏幕宽度算，并保证同一帧内多处用的是同一份数值。
- 搜索框优先用游戏自带的 `QuickSearchWidget`，滚动用 `Widgets.BeginScrollView`。

## 6. Harmony 接入规则

优先不打 patch；能靠 Def、`workerClass`、`MainButtonDef`、gizmo 解决的就不打。必须打时：

- 只接管尽可能窄的方法。能 patch 单个绘制函数，就不要 `Prefix → false` 接管整个
  `FillTab` / 整个窗口，否则原版的按钮、拖拽、悬停全要自己重画。
- prefix 的参数名必须与方法真实参数名一致。无参方法（例如 `ITab.FillTab()`）只能写
  `__instance`，写成 `ITab tab` 会直接抛 `Parameter "tab" not found`。
- `protected` 成员用 `AccessTools.Property/Method` 取，不要直接访问。
- `ITab` 没有 `OnOpen` / `OnClose`；可用的成员只有 `CloseTab`、`AllSelObjects`、
  `InspectPane`、`PaneTopY`、`SelObject`、`SelPawn`、`SelThing`、`StillValid`。
- 反编译工具列出的成员**不报可见性**。照着 `list_symbols` 抄 private 字段会 CS1061；
  用之前必须看反编译源码确认 `public/private`。
- 需要派生数值时，用游戏已有的公开方法或缓存（统计缓存、`GetDamageAmount` 之类），
  不要自己拿私有字段拼；更不要自己发明「单发伤害 × 连发」这种公式。

## 7. 数据来源

- 地图上的 pawn：`Find.CurrentMap.mapPawns.AllPawnsSpawned`（只读列表）。
- 特性：`pawn.story?.traits`（`TraitSet`），注意 `story` 可能为 null。
  `TraitSet.allTraits` 里包含被基因抑制的 trait，用 `Trait.Suppressed` 过滤。
- 特性定义：`TraitDef`，显示名用 `Trait.LabelCap`（带等级），匹配用 `trait.def`。
- 阵营/身份：`pawn.Faction`、`pawn.IsColonist`、`pawn.IsPrisonerOfColony`、
  `pawn.IsSlaveOfColony`、`pawn.HostileTo(Faction.OfPlayer)`。
- 缓存类数据（分类树、统计等）如果是静态缓存，用之前确认是否需要先 Refresh；
  否则所有地图/对象会共用第一份缓存。

## 8. 工具

- [RimArcho](https://github.com/ToumanLin/RimArcho)（含 `archo mcp`、`rimworld-probe` 技能）

## 9. 常见坑速查

1. 构建脚本重复定义/路径写死，换机器就断；路径一律从 `$RIMWORLD_DIR` /
   `$RIMWORLD_WORKSHOP` / `$RIMWORLD_MODS` 派生。
2. 部署后旧版本目录（如 `1.6/`）残留，`LoadFolders` 找不到文件；部署脚本要清掉。
3. 日志 tag 不统一，`rimlog` 和 `analyze_log` 都筛不出来。
4. 窗口里同时维护「测量行高」和「绘制行高」两份逻辑，必然错位；合并成一份。
5. 自己算原版已经算好的东西（分类、属性、伤害），结果和原版对不上。
6. patch 范围过大，接管后原版交互全部消失。
7. 私有字段/方法照抄签名，编译期才发现不可见。
8. 静态缓存不刷新，所有对象显示同一份数据。
