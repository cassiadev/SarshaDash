#!/bin/bash
# Unity를 배치 모드로 실행해 테스트나 에디터 메서드를 돌린다.
# Unity 에디터가 이 프로젝트를 열고 있으면 실행할 수 없으니 먼저 닫는다.
set -uo pipefail

cd "$(dirname "$0")/.."
version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)
unity="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
mkdir -p TestResults

show_log_errors() {
  local log=$1
  grep -E "error CS[0-9]+" "$log" | sort -u
  if grep -q "another Unity instance" "$log"; then
    echo "Unity 에디터를 닫고 다시 실행하세요."
  fi
}

case "${1:-}" in
  test)
    platform=${2:?EditMode 또는 PlayMode를 적어 주세요}
    xml="TestResults/$platform.xml"
    log="TestResults/$platform.log"
    # 이전 실행의 결과를 이번 결과로 잘못 읽지 않게 먼저 지운다
    rm -f "$xml" "$log"
    # -runTests는 끝나면 스스로 종료한다. -quit를 붙이면 테스트가 돌기 전에 끝난다
    "$unity" -batchmode -projectPath . -runTests -testPlatform "$platform" \
      -assemblyNames "Game.Tests.$platform" -testResults "$xml" -logFile "$log"
    code=$?
    if [ ! -f "$xml" ]; then
      echo "결과 파일이 없습니다(Unity 종료 코드 $code)."
      show_log_errors "$log"
      exit 1
    fi
    python3 - "$xml" "$code" <<'PY'
import sys
import xml.etree.ElementTree as ET

root = ET.parse(sys.argv[1]).getroot()
code = int(sys.argv[2])
for case in root.iter("test-case"):
    if case.get("result") == "Failed":
        message = case.findtext("failure/message", "").strip()
        print(f"FAILED {case.get('fullname')}: {message}")
total, passed, failed, skipped = (int(root.get(key, 0)) for key in ("total", "passed", "failed", "skipped"))
print(f"total={total} passed={passed} failed={failed} skipped={skipped}")
# 성공은 종료 코드 0, 통과한 테스트 1개 이상, 실패 0을 모두 만족할 때뿐이다.
# total에는 건너뛴 테스트도 들어가서, total만 보면 아무것도 확인하지 않은 실행도 성공이 된다
sys.exit(0 if code == 0 and passed >= 1 and failed == 0 else 1)
PY
    ;;
  run)
    method=${2:?실행할 메서드(네임스페이스.클래스.메서드)를 적어 주세요}
    log="TestResults/run.log"
    rm -f "$log"
    "$unity" -batchmode -projectPath . -executeMethod "$method" -quit -logFile "$log"
    code=$?
    if [ "$code" -ne 0 ]; then
      show_log_errors "$log"
      grep -E "Exception|Error" "$log" | grep -v "error CS" | head -20
    fi
    exit "$code"
    ;;
  *)
    echo "사용법: tools/unity.sh test <EditMode|PlayMode>"
    echo "        tools/unity.sh run <네임스페이스.클래스.메서드>"
    exit 2
    ;;
esac
