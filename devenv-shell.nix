{pkgs, ...}: let
  # 日志 tag 与仓库名（rimlog 用它过滤 [<ModName>] 行）
  modName = "PrisonerPanelRethemed";
  # Mods/ 下的文件夹名，显示名在 About/About.xml
  deployName = "PrisonerPanelRethemed";
  project = "Source/PrisonerPanelRethemed.csproj";
in {
  packages = [
    pkgs.dotnet-sdk_10
    pkgs.rsync
  ];

  env = {
    RIMWORLD_DIR = "/home/loss/.local/share/Steam/steamapps/common/RimWorld";
    RIMWORLD_WORKSHOP = "/home/loss/.steam/steam/steamapps/workshop/content/294100";
    RIMWORLD_MODS = "/home/loss/.local/share/Steam/steamapps/common/RimWorld/Mods";
    DOTNET_CLI_TELEMETRY_OPTOUT = "1";
    DOTNET_NOLOGO = "1";
    # 本机无 ICU，dotnet 起不来。
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = "1";
  };

  scripts."build-1.7".exec = ''
    dotnet build "$DEVENV_ROOT/${project}" -c Release -f net10.0 "$@"
  '';

  # build-all 是给外部脚本 / RimWorld MCP 的 build_mod 用的稳定名字。
  scripts."build-all".exec = ''
    dotnet build "$DEVENV_ROOT/${project}" -c Release "$@"
  '';

  # rimlog           本模组日志，实时跟
  # rimlog err       全部 ERROR / Exception / WARNING
  # rimlog all       原样跟全部
  # rimlog last [n]  不跟，打印本模组最近 n 行（默认 40）
  # rimlog path      打印日志路径
  scripts."rimlog".exec = ''
    LOG="''${RIMWORLD_PLAYER_LOG:-$HOME/.config/unity3d/Ludeon Studios/RimWorld by Ludeon Studios/Logs/Player.log}"
    TAG='\[${modName}\]'
    mode="''${1:-mod}"
    if [ ! -f "$LOG" ]; then
      echo "not found: $LOG" >&2
      exit 1
    fi
    case "$mode" in
      path) echo "$LOG" ;;
      last)
        n="''${2:-40}"
        grep -a -E "$TAG" "$LOG" | tail -n "$n" \
          | sed -E 's/^([0-9-]+ [0-9:.]+) (INFO|WARN|ERROR) \[[^]]*\] /\1 \2 /'
        ;;
      err)  tail -n 0 -F "$LOG" | grep -a --line-buffered -E 'ERROR|Exception|WARNING' ;;
      all)  tail -n 200 -F "$LOG" ;;
      mod|*) tail -n 200 -F "$LOG" | grep -a --line-buffered -E "$TAG|Exception|ERROR" ;;
    esac
  '';

  scripts."deploy-local".exec = ''
    set -eu
    dest="''${RIMWORLD_MODS:-/home/loss/.local/share/Steam/steamapps/common/RimWorld/Mods}/${deployName}"
    mkdir -p "$dest"
    rsync -a "$DEVENV_ROOT/About/" "$dest/About/"
    cp "$DEVENV_ROOT/LoadFolders.xml" "$dest/LoadFolders.xml"
    if [ -d "$DEVENV_ROOT/1.7" ]; then
      mkdir -p "$dest/1.7"
      rsync -a "$DEVENV_ROOT/1.7/" "$dest/1.7/"
    fi
    # 残留的旧版本目录会让 LoadFolders 找不到文件
    rm -rf "$dest/1.6"
    if [ -d "$DEVENV_ROOT/Common" ]; then
      mkdir -p "$dest/Common"
      rsync -a "$DEVENV_ROOT/Common/" "$dest/Common/"
    fi
    # 条件 compat（如 Compatibility/NiceHealthTab）也必须随部署同步，否则 LoadFolders 找不到目录。
    if [ -d "$DEVENV_ROOT/Compatibility" ]; then
      mkdir -p "$dest/Compatibility"
      rsync -a "$DEVENV_ROOT/Compatibility/" "$dest/Compatibility/"
    else
      rm -rf "$dest/Compatibility"
    fi
    echo "deployed -> $dest"
  '';
}
