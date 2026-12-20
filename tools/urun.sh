#!/bin/bash
# 봇 테스트: 플레이 종료 → 다시 컴파일 → 플레이 + 봇 켜기 → N초 기다림 → PTC_ 로그 · 오류 출력
# 사용법: bash tools/urun.sh <기다릴 초> <로그 줄 수> <시작 층(1 = 1-1, 6 = 1-6 보스)>
export PATH="$HOME/AppData/Local/Unity/bin:$PATH"
cd "$(dirname "$0")/../parry-to-carry-unity"
WAIT=${1:-40}
unity command editor.playmode stop >/dev/null 2>&1
sleep 2
unity command script recompile >/dev/null 2>&1
for i in $(seq 1 40); do sleep 3; s=$(unity command script recompile_status --format json 2>&1); echo "$s" | grep -q '"completed"\|"up_to_date"\|failed' && break; done
echo "$s" | grep -o '"failed":[a-z]*\|"errors":\[[^]]*\]' | head -5
CUR=$(unity command console status --format json 2>&1 | grep -o "\"cursor\":[0-9]*" | head -1 | cut -d: -f2)
unity command editor.playmode start >/dev/null 2>&1
sleep 5
unity command script eval --caller plugin --skill unity-pipeline "Ptc.GameMain.I.botOn = true; if (${3:-1} > 1) Ptc.GameMain.I.StartRun(${3:-1}); return \"bot on\";" 2>&1 | tail -1
sleep $WAIT
unity command console get --level log --format json --tail 500 --since ${CUR:-0} 2>&1 | grep -o 'PTC_[A-Z]*[^"]*' | tail -${2:-60}
unity command console status --format json 2>&1 | grep -o '"consoleErrors":[0-9]*'
unity command console get --level error --format json --tail 200 --since ${CUR:-0} 2>&1 | grep -o "\"message\":\"[^\"]*\|at Assets[^)]*)" | sort | uniq -c | sort -rn | head -8
