#!/usr/bin/env bash
# Export Assets/MarkdownUGUI as Build/MarkdownUGUI-<version>.unitypackage via Unity batch mode.
# Usage:
#   ./Tools/export_unitypackage.sh
#   UNITY_PATH="/path/to/Unity" ./Tools/export_unitypackage.sh
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNITY_BIN="${UNITY_PATH:-}"

if [ -z "$UNITY_BIN" ]; then
  for candidate in \
    "/c/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Unity.exe" \
    "C:/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Unity.exe" \
    "/Applications/Unity/Hub/Editor/2022.3.62f3/Unity.app/Contents/MacOS/Unity"; do
    if [ -f "$candidate" ] || [ -x "$candidate" ]; then
      UNITY_BIN="$candidate"
      break
    fi
  done
fi

if [ -z "$UNITY_BIN" ] || { [ ! -f "$UNITY_BIN" ] && [ ! -x "$UNITY_BIN" ]; }; then
  echo "Unity Editor not found. Set UNITY_PATH to a Unity 2022.2+ executable." >&2
  exit 1
fi

mkdir -p "$ROOT/Logs"
LOG_FILE="$ROOT/Logs/export-unitypackage.log"
"$UNITY_BIN" -batchmode -nographics -projectPath "$ROOT" \
  -executeMethod MarkdownUGUI.Packaging.PackageExporter.ExportFromCommandLine \
  -logFile "$LOG_FILE" -quit

if ! grep -q "MarkdownUGUI unitypackage exported" "$LOG_FILE"; then
  echo "Export failed; see $LOG_FILE" >&2
  tail -n 40 "$LOG_FILE" >&2 || true
  exit 1
fi

echo "Exported:"
ls -la "$ROOT/Build"/MarkdownUGUI-*.unitypackage
