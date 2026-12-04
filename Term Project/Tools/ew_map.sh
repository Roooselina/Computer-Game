#!/usr/bin/env bash
# 맵 하나 바꾼 뒤 확인: 씬 다시 만들기 -> EditMode (배치 검사 포함) -> 그 맵만 경계 테스트. 사용: Tools/ew_map.sh M24[,M25]
cd "$(dirname "$0")/.."
bash Tools/ew_setup.sh || exit 1
echo "$1" > Temp/EWBridge/boundary_only.txt
bash Tools/ew_test.sh editmode | grep "FAILED\|FINISHED" | cut -c1-500
bash Tools/ew_test.sh playmode MapBoundaryTests | grep "FAILED\|FINISHED" | cut -c1-700
grep -v "^  " Temp/EWBridge/boundary.txt | grep "걸은\|문제\|도입" ; grep "경계 밖\|떨어짐" Temp/EWBridge/boundary.txt | head
rm -f Temp/EWBridge/boundary_only.txt
