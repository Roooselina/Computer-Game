#!/usr/bin/env bash
# 개발 다리로 컴파일 확인 후 테스트 실행. 사용: Tools/ew_test.sh "[editmode] [playmode]" [필터]
# 테스트가 0개로 보고되면 (러너 상태 문제) 테스트 파일을 건드려 다시 컴파일한 뒤 한 번 더 돌린다. 실패가 있으면 종료 코드 1.
cd "$(dirname "$0")/.."
B=Temp/EWBridge
compile() {
  echo refresh > $B/cmd.txt; sleep 10
  for i in $(seq 1 40); do echo ping > $B/cmd.txt; sleep 4; L=$(tail -1 $B/result.txt); case "$L" in *pong*compiling=False*) break;; esac; done
  E=$(tac $B/result.txt | awk '/CMD refresh/{exit} {print}' | grep -A3 "COMPILE ERRORS")
  if [ -n "$E" ]; then echo "$E"; exit 1; fi
}
runone() {
  # 보낸 뒤에 새로 쓰인 줄만 본다 (앞 실행의 결과나 뒤에 붙는 'bridge loaded' 줄에 속지 않게)
  local n0=$(wc -l < $B/result.txt)
  echo "test $1 $2" > $B/cmd.txt
  for i in $(seq 1 900); do sleep 5; if tail -n +$((n0+1)) $B/result.txt | grep -q "TESTS FINISHED"; then break; fi; done
  OUT=$(tail -n +$((n0+1)) $B/result.txt | grep "FAILED\|TESTS FINISHED" | sort -u | cut -c1-600)
}
compile
rc=0
for mode in ${1:-editmode playmode}; do
  runone $mode "$2"
  if echo "$OUT" | grep -q "pass=0 fail=0"; then
    printf 'namespace EW.Tests { static class RunnerKick { public const string At = "%s"; } }
' "$(date +%s)" > Assets/Game/Tests/PlayMode/RunnerKick.cs; compile
    runone $mode "$2"
  fi
  echo "$OUT"
  echo "$OUT" | grep -q "fail=0" || rc=1
  echo "$OUT" | grep -q "pass=0 fail=0" && rc=1
done
exit $rc
