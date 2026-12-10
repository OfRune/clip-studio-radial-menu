#!/usr/bin/env bats
# scripts/codex-review.sh 의 판단 로직 테스트 (NoteLink scripts/tests/codex-review.bats와 같은 방식)
#   실행: npx --yes bats@1.13.0 scripts/tests
# codex 호출은 함수로 바꿔치기하고, 저장소는 테스트마다 임시 git 저장소를 새로 만듭니다.

setup() {
  # shellcheck source=../codex-review.sh
  source "$BATS_TEST_DIRNAME/../codex-review.sh"
  TMP="$BATS_TEST_TMPDIR"
}

# bats에서 `! cmd` 한 줄은 실패해도 테스트를 실패시키지 않으므로 대신 씀
not() { if "$@"; then return 1; fi; }

# 임시 저장소: base.txt를 커밋한 뒤, 커밋 안 된 수정 · 새 파일 · 빼야 할 파일을 만든다
make_repo() {
  R="$TMP/repo"
  git init -q -b main "$R"
  git -C "$R" config user.email t@t
  git -C "$R" config user.name t
  git -C "$R" config core.autocrlf false
  printf 'base\n' > "$R/base.txt"
  git -C "$R" add . && git -C "$R" commit -qm base
  cd "$R"
  printf 'base\nchanged\n' > base.txt        # 추적 파일 수정
  printf 'small\n' > a.txt                   # 새 파일
  seq 1 50 > big.txt                         # 큰 새 파일
  printf 'b\n' > b.txt                       # 새 파일
  echo "SECRET=1" > .env                     # 비밀값
  echo '{}' > package-lock.json
  mkdir -p docs .kiro .codex-review
  echo xlsx > docs/sheet.txt                 # 문서 담당 영역
  echo steer > .kiro/docs.md
  echo state > .codex-review/round
}

# 변경이 하나도 없는 임시 저장소
make_clean_repo() {
  R="$TMP/clean"
  git init -q -b main "$R"
  git -C "$R" config user.email t@t
  git -C "$R" config user.name t
  printf 'x\n' > "$R/x.txt"
  git -C "$R" add . && git -C "$R" commit -qm x
  cd "$R"
}

# 가짜 codex: 받은 프롬프트를 $TMP/prompt.seen에 남기고, FAKE_REVIEW를 결과 파일에 쓴 뒤 FAKE_STATUS로 끝남
fake_codex() {
  codex() {
    local out=""
    while [ $# -gt 0 ]; do
      [ "$1" = "--output-last-message" ] && out="$2"
      shift
    done
    cat > "$TMP/prompt.seen"
    if [ -n "${FAKE_REVIEW:-}" ] && [ -n "$out" ]; then printf '%s\n' "$FAKE_REVIEW" > "$out"; fi
    return "${FAKE_STATUS:-0}"
  }
}

REVIEW_FAIL=$'## 치명적 문제\n발견된 코드 레벨 차단 이슈는 없습니다.\n## 중요\n- a.txt 테스트 없음\n## 제안\n없습니다.\n## 좋았던 점\n- 작음\n## 권장 조치\n- 테스트 추가\n\n판정: 수정 필요'
REVIEW_PASS=$'## 치명적 문제\n발견된 코드 레벨 차단 이슈는 없습니다.\n## 중요\n없습니다.\n## 제안\n없습니다.\n## 좋았던 점\n- 작음\n## 권장 조치\n없습니다.\n\n판정: 통과'

# ---------- parse_verdict ----------

@test "parse_verdict: 통과와 수정 필요를 읽는다" {
  printf '본문\n\n판정: 통과\n' > "$TMP/r.md"
  [ "$(parse_verdict "$TMP/r.md")" = "통과" ]
  printf '본문\n\n판정: 수정 필요\n' > "$TMP/r.md"
  [ "$(parse_verdict "$TMP/r.md")" = "수정 필요" ]
}

@test "parse_verdict: 굵은 글씨(**판정: 통과**)도 읽는다" {
  printf '**판정: 통과**\n' > "$TMP/r.md"
  [ "$(parse_verdict "$TMP/r.md")" = "통과" ]
}

@test "parse_verdict: 판정 줄이 여러 개면 마지막 것을 쓴다" {
  printf '판정: 통과\n...\n판정: 수정 필요\n' > "$TMP/r.md"
  [ "$(parse_verdict "$TMP/r.md")" = "수정 필요" ]
}

@test "parse_verdict: 문장 속 '판정'이나 판정 줄이 없으면 빈 값" {
  printf '판정: 통과 여부는 사람이 정한다\n그냥 본문\n' > "$TMP/r.md"
  [ -z "$(parse_verdict "$TMP/r.md")" ]
}

# ---------- changed_files · file_diff ----------

@test "changed_files: 커밋 안 된 수정과 새 파일을 모은다" {
  make_repo
  run bash -c "source '$BATS_TEST_DIRNAME/../codex-review.sh'; changed_files HEAD | tr '\0' '\n'"
  [[ "$output" == *"base.txt"* ]]
  [[ "$output" == *"a.txt"* ]]
  [[ "$output" == *"big.txt"* ]]
}

@test "changed_files: .env · package-lock.json · docs/ · .kiro/ · .codex-review/는 뺀다" {
  make_repo
  out=$(changed_files HEAD | tr '\0' '\n')
  [[ "$out" != *".env"* ]]
  [[ "$out" != *"package-lock.json"* ]]
  [[ "$out" != *"docs/"* ]]
  [[ "$out" != *".kiro/"* ]]
  [[ "$out" != *".codex-review/"* ]]
}

@test "file_diff: 새 파일은 /dev/null과 비교한 디프를 낸다" {
  make_repo
  out=$(file_diff HEAD a.txt)
  [[ "$out" == *"new file mode"* ]]
  [[ "$out" == *"+small"* ]]
}

@test "file_diff: 추적 파일은 base와 비교한 디프를 낸다" {
  make_repo
  out=$(file_diff HEAD base.txt)
  [[ "$out" == *"+changed"* ]]
  [[ "$out" != *"new file mode"* ]]
}

# ---------- build_diff · omitted_note ----------

@test "build_diff: 한도 안이면 모든 파일이 들어가고 빠진 파일이 없다" {
  make_repo
  MAX_DIFF_LINES=1000
  build_diff HEAD "$TMP/all.diff"
  grep -q "b/a.txt" "$TMP/all.diff"
  grep -q "b/big.txt" "$TMP/all.diff"
  grep -q "b/base.txt" "$TMP/all.diff"
  [ ! -s "$TMP/all.diff.omitted" ]
  [ -z "$(omitted_note HEAD "$TMP/all.diff")" ]
}

@test "build_diff: 한도를 넘는 파일은 중간에서 자르지 않고 통째로 빼서 목록에 남긴다" {
  make_repo
  MAX_DIFF_LINES=30
  build_diff HEAD "$TMP/all.diff"
  # big.txt(약 56줄)는 통째로 빠지고, 작은 파일은 들어간다
  not grep -q "big.txt" "$TMP/all.diff"
  grep -q "b/a.txt" "$TMP/all.diff"
  grep -q "b/b.txt" "$TMP/all.diff"
  [ "$(cut -f 1 "$TMP/all.diff.omitted")" = "big.txt" ]
  run omitted_note HEAD "$TMP/all.diff"
  [[ "$output" == *"빠진 파일"* ]]
  [[ "$output" == *"git diff HEAD -- 'big.txt'"* ]]
}

@test "build_diff: 비밀값과 문서 영역은 리뷰 입력에 들어가지 않는다" {
  make_repo
  MAX_DIFF_LINES=1000
  build_diff HEAD "$TMP/all.diff"
  not grep -q "SECRET" "$TMP/all.diff"
  not grep -q "package-lock.json" "$TMP/all.diff"
  not grep -q "steer" "$TMP/all.diff"
  not grep -q "xlsx" "$TMP/all.diff"
}

# ---------- snapshot · changed_since (재리뷰 지문) ----------

@test "changed_since: 그대로면 빈 출력" {
  make_repo
  snapshot HEAD > "$TMP/s1.tsv"
  snapshot HEAD > "$TMP/s2.tsv"
  [ -z "$(changed_since "$TMP/s1.tsv" "$TMP/s2.tsv")" ]
}

@test "changed_since: 고친 파일과 새로 생긴 파일만 고른다" {
  make_repo
  snapshot HEAD > "$TMP/s1.tsv"
  printf 'small\nmore\n' > a.txt
  printf 'new\n' > c.txt
  snapshot HEAD > "$TMP/s2.tsv"
  out=$(changed_since "$TMP/s1.tsv" "$TMP/s2.tsv" | sort)
  [ "$out" = $'a.txt\nc.txt' ]
}

@test "changed_since: 변경을 되돌려 목록에서 사라진 파일은 '변경 취소됨'으로 표시한다" {
  make_repo
  snapshot HEAD > "$TMP/s1.tsv"
  git checkout -q -- base.txt
  snapshot HEAD > "$TMP/s2.tsv"
  [ "$(changed_since "$TMP/s1.tsv" "$TMP/s2.tsv")" = "base.txt (변경 취소됨)" ]
}

@test "snapshot: 지운 추적 파일은 deleted로 적는다" {
  make_repo
  rm base.txt
  grep -q $'^base.txt\tdeleted$' <(snapshot HEAD)
}

# ---------- strip_prefix · strip_root ----------

@test "strip_prefix: 역슬래시가 든 Windows 경로를 지운다" {
  out=$(printf '%s\n' 'P1 — C:\Users\a\lastPj\scripts\x.sh:3' | strip_prefix 'C:\Users\a\lastPj\')
  [ "$out" = 'P1 — scripts\x.sh:3' ]
}

@test "strip_prefix: 접두어가 비어 있으면 그대로 둔다" {
  [ "$(echo 'a/b' | strip_prefix '')" = "a/b" ]
}

@test "strip_root: 저장소 절대 경로(POSIX)를 지운다" {
  [ "$(echo '/x/repo/src/a.ts:1' | strip_root /x/repo)" = "src/a.ts:1" ]
}

# ---------- main (가짜 codex) ----------

@test "main: 변경이 없으면 종료 코드 2" {
  make_clean_repo
  fake_codex
  run main
  [ "$status" -eq 2 ]
  [[ "$output" == *"리뷰할 변경이 없습니다"* ]]
}

@test "main: 잘못된 --base는 오류(1)로 멈춘다" {
  make_repo
  fake_codex
  run main --base nosuchref --dry-run
  [ "$status" -eq 1 ]
  [[ "$output" == *"nosuchref"* ]]
}

@test "main: 알 수 없는 옵션은 사용법을 보여 주고 1" {
  make_repo
  run main --what
  [ "$status" -eq 1 ]
  [[ "$output" == *"사용법"* ]]
}

@test "main --dry-run: 1차 프롬프트만 보여 주고 상태를 남기지 않는다" {
  make_repo
  rm -rf .codex-review
  fake_codex
  run main --dry-run --summary "요약 문장"
  [ "$status" -eq 0 ]
  [[ "$output" == *"(dry-run)"* ]]
  [[ "$output" == *"리뷰 차수: 1차"* ]]
  [[ "$output" == *"코더의 변경 요약: 요약 문장"* ]]
  [[ "$output" == *"## 치명적 문제"* ]]
  [[ "$output" != *"이전 리뷰 반영 확인"* ]]
  [ ! -e "$TMP/prompt.seen" ]
  [ ! -e .codex-review/round ]
}

@test "main: 수정 필요면 10으로 끝나고 지난 리뷰 · 차수 · 지문을 남긴다" {
  make_repo
  rm -rf .codex-review
  fake_codex
  FAKE_REVIEW="$REVIEW_FAIL"
  run main
  [ "$status" -eq 10 ]
  [[ "$output" == *"판정: 수정 필요 (1차)"* ]]
  [ "$(cat .codex-review/round)" = "1" ]
  grep -q "a.txt 테스트 없음" .codex-review/last-review.md
  [ -s .codex-review/last-snapshot.tsv ]
  ls .codex-review/history/*-round1.md
}

@test "main: 재리뷰는 바뀐 파일이 없으면 2로 끝나고, 고치면 2차 프롬프트에 지난 리뷰를 넣는다" {
  make_repo
  rm -rf .codex-review
  fake_codex
  FAKE_REVIEW="$REVIEW_FAIL"
  run main
  [ "$status" -eq 10 ]

  run main
  [ "$status" -eq 2 ]
  [[ "$output" == *"바뀐 파일이 없습니다"* ]]

  printf 'small\nfixed\n' > a.txt
  run main
  [ "$status" -eq 10 ]
  [[ "$output" == *"재리뷰 (2차)"* ]]
  grep -q "## 이전 리뷰 반영 확인" "$TMP/prompt.seen"
  grep -q "## 지난 리뷰 (1차)" "$TMP/prompt.seen"
  grep -q "a.txt 테스트 없음" "$TMP/prompt.seen"
  grep -q "^- a.txt$" "$TMP/prompt.seen"
  [ "$(cat .codex-review/round)" = "2" ]
}

@test "main: 통과면 0으로 끝나고 리뷰 묶음을 지우되 기록은 남긴다" {
  make_repo
  rm -rf .codex-review
  fake_codex
  FAKE_REVIEW="$REVIEW_FAIL"
  run main
  printf 'small\nfixed\n' > a.txt
  FAKE_REVIEW="$REVIEW_PASS"
  run main
  [ "$status" -eq 0 ]
  [[ "$output" == *"판정: 통과 (2차)"* ]]
  [ ! -e .codex-review/round ]
  [ ! -e .codex-review/last-review.md ]
  [ "$(ls .codex-review/history | wc -l)" -eq 2 ]
}

@test "main: 판정 줄이 없으면 수정 필요(10)로 본다" {
  make_repo
  rm -rf .codex-review
  fake_codex
  FAKE_REVIEW="## 치명적 문제"$'\n'"없음"
  run main
  [ "$status" -eq 10 ]
  [[ "$output" == *"판정 줄을 찾지 못해"* ]]
}

@test "main: codex가 결과 없이 실패하면 1" {
  make_repo
  rm -rf .codex-review
  fake_codex
  FAKE_REVIEW=""
  FAKE_STATUS=1
  run main
  [ "$status" -eq 1 ]
  [[ "$output" == *"codex 실행 실패"* ]]
  [ ! -e .codex-review/round ]
}

@test "main: codex가 실패했는데 결과 파일을 남겨도 리뷰로 받지 않고 1" {
  make_repo
  rm -rf .codex-review
  fake_codex
  FAKE_REVIEW="$REVIEW_PASS"
  FAKE_STATUS=3
  run main
  [ "$status" -eq 1 ]
  [[ "$output" == *"종료 코드 3"* ]]
  [ ! -d .codex-review/history ] || [ -z "$(ls .codex-review/history)" ]
}

@test "main --reset: 진행 중인 리뷰 묶음을 지운다" {
  make_repo
  rm -rf .codex-review
  fake_codex
  FAKE_REVIEW="$REVIEW_FAIL"
  run main
  [ -e .codex-review/round ]
  run main --reset
  [ "$status" -eq 0 ]
  [ ! -e .codex-review/round ]
  [ ! -e .codex-review/last-review.md ]
}
