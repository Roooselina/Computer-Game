#!/usr/bin/env bash
# 개발 다리로 컴파일 확인 후 씬 다시 만들기 (EW > Setup). 사용: Tools/ew_setup.sh
# 컴파일 오류가 있으면 종료 코드 1. 씬 만들기 결과 줄을 출력한다.
cd "$(dirname "$0")/.."
B=Temp/EWBridge
echo refresh > $B/cmd.txt; sleep 10
for i in $(seq 1 40); do echo ping > $B/cmd.txt; sleep 4; L=$(tail -1 $B/result.txt); case "$L" in *pong*compiling=False*) break;; esac; done
E=$(tac $B/result.txt | awk '/CMD refresh/{exit} {print}' | grep -A3 "COMPILE ERRORS")
if [ -n "$E" ]; then echo "$E"; exit 1; fi
n0=$(wc -l < $B/result.txt)
echo setup > $B/cmd.txt
for i in $(seq 1 120); do sleep 3; if tail -n +$((n0+1)) $B/result.txt | grep -q "RunSetup =>"; then break; fi; done
tail -n +$((n0+1)) $B/result.txt | grep "RunSetup\|rror" | cut -c1-400
