#!/bin/bash
# tools/unity.sh의 성공 판정을 가짜 Unity로 확인한다. Unity 없이 몇 초면 끝난다.
# TestResults의 EditMode 결과와 로그를 덮어쓰므로, 끝난 뒤 진짜 테스트를 다시 돌린다.
set -u

cd "$(dirname "$0")/.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# 가짜 Unity: FAKE_XML을 -testResults 경로에 쓰고(비어 있으면 쓰지 않는다) FAKE_CODE로 끝난다
cat > "$work/fake-unity" <<'FAKE'
#!/bin/bash
while [ $# -gt 0 ]; do
  case "$1" in
    -testResults) shift; [ -n "${FAKE_XML:-}" ] && printf '%s' "$FAKE_XML" > "$1" ;;
    -logFile) shift; : > "$1" ;;
  esac
  shift
done
exit "${FAKE_CODE:-0}"
FAKE
chmod +x "$work/fake-unity"

failures=0

build_result_xml() {
  printf '<test-run total="%s" passed="%s" failed="%s" skipped="%s"></test-run>' "$@"
}

check_verdict() {
  local name=$1 expected=$2 code=$3 xml=$4
  FAKE_CODE=$code FAKE_XML=$xml UNITY_EDITOR="$work/fake-unity" tools/unity.sh test EditMode > "$work/out" 2>&1
  local actual=$?
  if [ "$actual" -eq "$expected" ]; then
    echo "ok   $name"
  else
    echo "FAIL $name (종료 코드 $actual, 기대 $expected)"
    sed 's/^/     /' "$work/out"
    failures=$((failures + 1))
  fi
}

check_verdict "한 개 통과" 0 0 "$(build_result_xml 1 1 0 0)"
check_verdict "전부 건너뜀" 1 0 "$(build_result_xml 1 0 0 1)"
check_verdict "한 개 실패" 1 2 "$(build_result_xml 1 0 1 0)"
check_verdict "테스트 없음" 1 0 "$(build_result_xml 0 0 0 0)"
check_verdict "결과 파일 없음" 1 1 ""

exit $failures
