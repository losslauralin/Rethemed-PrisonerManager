# PrisonerPanelRethemed

RimWorld 1.7 模组 `loss.prisonerpanelrethemed`（仓库名 `PrisonerPanelRethemed`，Mods 下的文件夹
`PrisonerPanelRethemed`）。

## 布局

```
About/About.xml                    模组元数据
LoadFolders.xml                    只有 <v1.7>（不写 default，否则上传被拦）
Common/Defs/                       跨版本 Def
Common/Languages/                  Keyed 翻译 + DefInjected
Source/PrisonerPanelRethemed.csproj          net10.0，引用游戏程序集
Source/PrisonerPanelRethemedMod.cs           Mod 入口
1.7/Assemblies/                    构建产物，不进版本控制
devenv-shell.nix                   devenv 环境与 build/deploy/rimlog 脚本
docs/rimworld-mod-dev.md           RimWorld 模组开发知识
```

## 构建

需要 nix + devenv（`flake.nix` / `devenv-shell.nix`）。不要跑裸 `devenv shell`，统一走 flake 入口。

```bash
direnv exec . build-all                                  # 优先，复用 nix-direnv 缓存
nix develop --no-pure-eval . --accept-flake-config -c build-all   # 缓存缺失时
```

脚本：

| 脚本 | 作用 |
| --- | --- |
| `build-1.7` | `dotnet build -f net10.0`，输出到 `1.7/Assemblies/` |
| `build-all` | 同上，保留旧名字给外部脚本/MCP 用 |
| `deploy-local` | 同步到 `$RIMWORLD_MODS/PrisonerPanelRethemed`，清掉残留 `1.6/` |
| `rimlog` | 查看/跟随 `Player.log` 里 `[PrisonerPanelRethemed]` 的行 |

## 依赖

- RimWorld 1.7，`net10.0`。
- 需要加依赖时，csproj 里按现有格式加 `HintPath` + `Private=false`，并把 packageId 写进
  `About/About.xml` 的 `modDependencies` 和 `loadAfter`。
