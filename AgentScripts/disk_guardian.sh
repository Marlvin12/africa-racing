#!/bin/bash
# disk_guardian.sh - re-run the Tier-1 regenerable-cache cleanup (idempotent, safe).
# Usage: AgentScripts/disk_guardian.sh [--dry-run]
# Only touches caches that apps rebuild on demand. Never touches the Unity project,
# Unity Editor/Hub, git repos, user media, ms-playwright, codex-runtimes or mongodb-binaries.
# No sudo, no process kills. Prints free space before/after.

DRY=0
[ "$1" = "--dry-run" ] && DRY=1

VOL=/System/Volumes/Data
free_gb() { df -k "$VOL" | awk 'NR==2{printf "%.2f", $4/1048576}'; }
START=$(free_gb)
echo "disk_guardian $(date '+%Y-%m-%d %H:%M') dry_run=$DRY free_before=${START}G"

is_running() { pgrep -f "$1" >/dev/null 2>&1; }

# Remove one exact path (dir or file). Prints its size.
del() {
  local p="$1"
  [ -e "$p" ] || return 0
  local s; s=$(du -sh "$p" 2>/dev/null | cut -f1)
  if [ $DRY -eq 1 ]; then echo "  would delete [$s] $p"; else rm -rf "$p" && echo "  deleted [$s] $p"; fi
}

# Run a cleanup command if the tool exists.
run() {
  command -v "$1" >/dev/null 2>&1 || return 0
  if [ $DRY -eq 1 ]; then echo "  would run: $*"; else echo "  run: $*"; "$@" >/dev/null 2>&1 || echo "    (exit $?)"; fi
}

echo "== ~/Library/Caches (skip Unity, ms-playwright, Homebrew handled by brew)"
for d in "$HOME/Library/Caches"/*; do
  n=$(basename "$d")
  case "$n" in
    ms-playwright|Unity*|unity*|com.unity3d.*|Homebrew|com.apple.*|com.anthropic.*|com.microsoft.VSCode*|openclaw|net.whatsapp.*|locks) continue ;;
  esac
  del "$d"
done
# A few safe Apple caches with real size
for n in com.apple.parsecd com.apple.helpd com.apple.cds; do del "$HOME/Library/Caches/$n"; done

echo "== ~/.cache (skip codex-runtimes, mongodb-binaries)"
for d in "$HOME/.cache"/*; do
  case "$(basename "$d")" in codex-runtimes|mongodb-binaries|p10k-*|gitstatus) continue ;; esac
  del "$d"
done

echo "== App caches"
del "$HOME/Library/Application Support/Google/GoogleUpdater/crx_cache"
is_running CapCut || del "$HOME/Movies/CapCut/User Data/Cache"
for c in "$HOME"/Library/Containers/200968A7-*/Data/Library/UnityCache; do  # Assoluto Racing (re-downloads)
  [ -e "$c" ] && ! pgrep -if assoluto >/dev/null 2>&1 && del "$c"
done
T="$HOME/Library/Containers/com.apple.mediaanalysisd/Data/tmp/TemporaryItems"
if [ -d "$T" ]; then
  n=$(find "$T" -type f -mtime +1 2>/dev/null | wc -l | tr -d ' ')
  if [ $DRY -eq 1 ]; then echo "  would delete $n mediaanalysisd temp files older than 1 day"
  else find "$T" -type f -mtime +1 -delete 2>/dev/null; find "$T" -mindepth 1 -type d -empty -delete 2>/dev/null; echo "  deleted $n mediaanalysisd temp files (>1 day)"; fi
fi

echo "== Xcode"
for d in "$HOME/Library/Developer/Xcode/DerivedData"/*; do del "$d"; done
run xcrun simctl delete unavailable

echo "== Android"
for d in "$HOME/Library/Android/sdk/.temp"/*; do del "$d"; done

echo "== Claude Code old versions (keep newest 2)"
V="$HOME/.local/share/claude/versions"
if [ -d "$V" ]; then
  ls -1 "$V" | sort -t. -k1,1n -k2,2n -k3,3n | awk '{a[NR]=$0} END{for(i=1;i<=NR-2;i++) print a[i]}' | while read -r v; do
    [ -n "$v" ] && del "$V/$v"
  done
fi

echo "== VS Code"
WS="$HOME/Library/Application Support/Code/User/workspaceStorage"
[ -d "$WS" ] && find "$WS" -path '*GitHub.copilot-chat/workspace-chunks*' -size +50M 2>/dev/null | while read -r f; do del "$f"; done
EXT="$HOME/.vscode/extensions"
if [ -d "$EXT" ]; then
  # for each extension id with >1 version, delete all but the newest
  ls -1 "$EXT" | grep -E -- '-[0-9]+\.[0-9]+\.[0-9]+' | sed -E 's/^(.*)-([0-9]+\.[0-9]+\.[0-9]+.*)$/\1 \2/' \
    | sort -k1,1 -k2,2V | awk '{ if ($1==prev) print prevfull; prev=$1; prevfull=$1"-"$2 }' | while read -r old; do
      del "$EXT/$old"
    done
fi

echo "== Package managers"
run npm cache clean --force
run pnpm store prune
command -v yarn >/dev/null 2>&1 && run yarn cache clean
command -v pip3 >/dev/null 2>&1 && run pip3 cache purge
run brew cleanup -s --prune=all
run brew autoremove

END=$(free_gb)
echo "free_after=${END}G (freed $(awk -v a="$END" -v b="$START" 'BEGIN{printf "%.2f", a-b}')G)"
