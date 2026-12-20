#!/bin/bash
# 게임 화면 캡처: 일시정지 → 캡처 → 재개. 사용법: bash tools/shot.sh <이름>  → tools/shots/<이름>.png
# (호출 하나에 실제 시간 약 2.5초가 걸리니 타이밍을 맞출 때 감안)
export PATH="$HOME/AppData/Local/Unity/bin:$PATH"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "$ROOT/tools/shots"
OUT="$(cygpath -m "$ROOT/tools/shots/$1.png" 2>/dev/null || echo "$ROOT/tools/shots/$1.png")"
cd "$ROOT/parry-to-carry-unity"
unity command script eval --caller plugin --skill unity-pipeline 'UnityEditor.EditorApplication.isPaused=true; return "p";' >/dev/null 2>&1
unity command capture game_view --output-path "$OUT" 2>&1 | tail -1
unity command script eval --caller plugin --skill unity-pipeline 'UnityEditor.EditorApplication.isPaused=false; return "u";' >/dev/null 2>&1
