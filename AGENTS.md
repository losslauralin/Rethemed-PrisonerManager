# 项目约定

- 目标游戏版本：RimWorld 1.7（Waylith 移植版），只编译 `net10.0`。
- 改代码前先读游戏真实类型签名与继承链（游戏程序集在 `$RIMWORLD_DIR/Assembly-CSharp.dll`，
  必要时反编译 `ilspycmd` 或用 RimArcho MCP 的 `read_source`），不要凭记忆猜 API。
- 只改项目目录内的文件，不碰游戏安装目录和玩家存档。
- 构建：`direnv exec . build-all`（缺失时回退 `nix develop --no-pure-eval . --accept-flake-config -c build-all`）。
  编译不过先修到能过再交付。
- 部署：`direnv exec . deploy-local`；看日志：`direnv exec . rimlog [err|all|last N|path]`。
- 通用开发知识见 `docs/rimworld-mod-dev.md`。工具见 [RimArcho](https://github.com/ToumanLin/RimArcho)；是否需要接入 MCP 先问用户，不要擅自写配置。
- 补丁目标方法不存在时直接指出来并给替代方案；优先用 Def / workerClass / gizmo，必要时才用 Harmony。
