#!/usr/bin/env bash
# 로컬 변경을 Codex로 리뷰합니다. (NoteLink scripts/codex-review.sh의 로컬판)
#
#   scripts/codex-review.sh [--summary "변경 요약"] [--base <커밋>] [--dry-run] [--reset]
#
# - 처음 실행: base(기본 HEAD) 이후의 모든 변경(커밋 안 된 수정 + 새 파일)을 리뷰합니다
#   (치명적 문제 / 중요 / 제안 / 좋았던 점 / 권장 조치).
# - 다시 실행: 지난 리뷰를 함께 넘겨, 이전 지적이 반영됐는지 먼저 확인합니다(재리뷰).
#   지난 리뷰 이후 다시 바뀐 파일 목록도 함께 넘깁니다.
# - 판정이 "통과"면 이번 리뷰 묶음을 끝내고(기록은 history에 남김) 다음 실행은 1차 리뷰가 됩니다.
# - --dry-run: Codex를 돌리지 않고 Codex에 넘길 프롬프트만 보여 줍니다.
# - --reset: 진행 중인 리뷰 묶음(차수 · 지난 리뷰)을 지우고 끝냅니다.
#
# 종료 코드: 0 통과 · 10 수정 필요 · 2 리뷰할 변경 없음 · 1 실행 오류
#
# 필요한 것: Git Bash, git, codex(로그인, ~/.codex/config.toml에 [windows] sandbox 설정).
# Codex는 --sandbox read-only로 돌아 파일을 고칠 수 없고, 저장소 파일을 열어 맥락만 확인합니다.
# 리뷰 기준은 AGENTS.md의 Code Review Rules입니다.
# 상태와 기록은 .codex-review/에 남깁니다(.gitignore에 포함).
#
# 테스트: scripts/tests/codex-review.bats (source하면 main은 실행되지 않습니다)
#   npx --yes bats@1.13.0 scripts/tests

MAX_DIFF_LINES="${MAX_DIFF_LINES:-4000}"
EX=( ':(exclude).env' ':(exclude).env.*' ':(exclude)**/.env' ':(exclude)**/.env.*'
     ':(exclude)package-lock.json' ':(exclude)**/package-lock.json'
     ':(exclude)docs/**' ':(exclude).kiro/**' ':(exclude).codex-review/**' )
STATE_DIR=".codex-review"

# Windows(core.autocrlf)에서 파일마다 나오는 "LF will be replaced by CRLF" 경고를 끔
git() { command git -c core.safecrlf=false "$@"; }
EMPTY_TREE="4b825dc642cb6eb9a060e54bf8d69288fbee4904"

# 리뷰 대상 파일 목록 (NUL 구분): base 이후 바뀐 추적 파일 + 새 파일(추적 안 됨)
changed_files() {  # $1 = base
  { git diff -z --name-only "$1" -- . "${EX[@]}"
    git ls-files -z --others --exclude-standard -- . "${EX[@]}"; } | sort -zu
}

# 파일 하나의 디프 (새 파일은 /dev/null과 비교)
file_diff() {  # $1 = base, $2 = 경로
  if git ls-files --error-unmatch -- "$2" > /dev/null 2>&1; then
    git diff "$1" -- "$2"
  else
    git diff --no-index -- /dev/null "$2" || true
  fi
}

# 파일 단위로 디프를 모읍니다. 줄 수 한도(MAX_DIFF_LINES)를 넘는 파일은 중간에 자르지 않고
# 통째로 빼서 "$2.omitted"에 적고, Codex가 직접 열어 보도록 프롬프트에 목록으로 넘깁니다.
build_diff() {  # $1 = base, $2 = 출력 파일
  : > "$2"; : > "$2.omitted"
  local used=0 f part n
  while IFS= read -r -d '' f; do
    part=$(file_diff "$1" "$f")
    n=$(printf '%s\n' "$part" | wc -l | tr -d ' ')
    if [ $(( used + n )) -le "$MAX_DIFF_LINES" ]; then
      printf '%s\n' "$part" >> "$2"
      used=$(( used + n ))
    else
      printf '%s\t%s\n' "$f" "$n" >> "$2.omitted"
    fi
  done < <(changed_files "$1")
}

omitted_note() {  # $1 = base, $2 = 디프 파일
  [ -s "$2.omitted" ] || return 0
  echo
  echo "**분량 때문에 위 디프에서 빠진 파일 — 반드시 직접 열어 리뷰하세요:**"
  local f n
  while IFS=$'\t' read -r f n; do
    echo "- \`$f\` (${n}줄) → \`git diff $1 -- '$f'\` (새 파일이면 파일을 직접 엽니다)"
  done < "$2.omitted"
}

# 변경 요약: 추적 파일은 diff --stat, 새 파일은 줄 수
build_stat() {  # $1 = base
  git diff --stat "$1" -- . "${EX[@]}" || true
  local f
  while IFS= read -r -d '' f; do
    printf ' %s (새 파일, %s줄)\n' "$f" "$(wc -l < "$f" | tr -d ' ')"
  done < <(git ls-files -z --others --exclude-standard -- . "${EX[@]}")
}

# 파일 내용 지문: "경로<TAB>해시" (지워진 파일은 deleted)
snapshot() {  # $1 = base
  local f
  while IFS= read -r -d '' f; do
    if [ -e "$f" ]; then printf '%s\t%s\n' "$f" "$(git hash-object -- "$f")"
    else printf '%s\tdeleted\n' "$f"; fi
  done < <(changed_files "$1")
}

# 지난 지문과 비교해 다시 바뀐 파일만 출력
changed_since() {  # $1 = 지난 지문 파일, $2 = 이번 지문 파일
  awk -F '\t' 'NR == FNR { prev[$1] = $2; next } !($1 in prev) || prev[$1] != $2 { print $1 } { seen[$1] = 1 }
               END { for (p in prev) if (!(p in seen)) print p " (변경 취소됨)" }' "$1" "$2"
}

# 결과에 저장소 절대 경로가 섞이면 저장소 기준 경로로 바꾸기
strip_prefix() {
  # -v는 역슬래시를 이스케이프로 읽어 Windows 경로가 깨지므로 환경 변수로 넘김
  P="$1" awk 'BEGIN { p = ENVIRON["P"] } p != "" { while ((i = index($0, p)) > 0) $0 = substr($0, 1, i - 1) substr($0, i + length(p)) } { print }'
}
strip_root() {
  local root="$1" win mixed
  win=$(cygpath -w "$root" 2> /dev/null || true)
  mixed=$(cygpath -m "$root" 2> /dev/null || true)
  strip_prefix "${win:+$win\\}" | strip_prefix "${mixed:+$mixed/}" | strip_prefix "$root/"
}

# 마지막 "판정:" 줄에서 통과 / 수정 필요를 꺼냄 (없으면 빈 출력)
parse_verdict() {  # $1 = 리뷰 파일
  sed -n 's/^[[:space:]]*\**판정[[:space:]]*:[[:space:]]*\(통과\|수정 필요\)\**[[:space:]]*$/\1/p' "$1" | tail -n 1
}

main() {
  set -euo pipefail

  SUMMARY=""; BASE="HEAD"; DRY_RUN=false; RESET=false
  while [ $# -gt 0 ]; do
    case "$1" in
      --summary) SUMMARY="${2:-}"; shift 2 ;;
      --base) BASE="${2:-}"; shift 2 ;;
      --dry-run) DRY_RUN=true; shift ;;
      --reset) RESET=true; shift ;;
      *) echo "사용법: scripts/codex-review.sh [--summary \"변경 요약\"] [--base <커밋>] [--dry-run] [--reset]" >&2; exit 1 ;;
    esac
  done

  ROOT="$(git rev-parse --show-toplevel)"
  cd "$ROOT"
  mkdir -p "$STATE_DIR/history"

  if $RESET; then
    rm -f "$STATE_DIR/round" "$STATE_DIR/last-review.md" "$STATE_DIR/last-snapshot.tsv"
    echo "진행 중인 리뷰 묶음을 지웠습니다. 다음 실행은 1차 리뷰입니다."
    exit 0
  fi

  if ! git rev-parse --verify -q "$BASE^{commit}" > /dev/null; then
    # 커밋이 하나도 없는 저장소에서 기본값(HEAD)일 때만 빈 트리와 비교. 직접 준 base가 틀리면 멈춤
    if [ "$BASE" = "HEAD" ] && ! git rev-parse --verify -q HEAD > /dev/null; then
      BASE="$EMPTY_TREE"
    else
      echo "base '$BASE' 를 커밋으로 찾을 수 없습니다." >&2
      exit 1
    fi
  fi
  BASE_LABEL=$([ "$BASE" = "$EMPTY_TREE" ] && echo "(빈 저장소)" || git rev-parse --short "$BASE")
  BRANCH=$(git rev-parse --abbrev-ref HEAD 2> /dev/null || echo "-")

  # ---------- 지난 리뷰 ----------
  ROUND=1; PREV_BODY=""
  if [ -s "$STATE_DIR/last-review.md" ]; then
    PREV_BODY=$(cat "$STATE_DIR/last-review.md")
    ROUND=$(( $(cat "$STATE_DIR/round" 2> /dev/null || echo 1) + 1 ))
  fi

  WORK=$(mktemp -d)
  trap 'rm -rf "$WORK"' EXIT

  # ---------- diff 준비 ----------
  snapshot "$BASE" > "$WORK/snapshot.tsv"
  if [ ! -s "$WORK/snapshot.tsv" ]; then
    echo "리뷰할 변경이 없습니다(base $BASE_LABEL 이후 바뀐 파일 없음)."
    exit 2
  fi
  build_stat "$BASE" > "$WORK/stat.txt"
  build_diff "$BASE" "$WORK/all.diff"
  : > "$WORK/since.txt"
  if [ -n "$PREV_BODY" ] && [ -s "$STATE_DIR/last-snapshot.tsv" ]; then
    changed_since "$STATE_DIR/last-snapshot.tsv" "$WORK/snapshot.tsv" > "$WORK/since.txt"
    if [ ! -s "$WORK/since.txt" ]; then
      echo "지난 리뷰(${ROUND}차 전) 이후 바뀐 파일이 없습니다. 고친 뒤 다시 실행하세요."
      exit 2
    fi
  fi

  # ---------- Codex 입력 ----------
  PROMPT="$WORK/prompt.md"
  {
    cat <<'EOF'
# 역할
당신은 이 저장소(lastPj)를 잘 아는 시니어 코드 리뷰어입니다. 코드는 Claude(Opus 5.5)가 작성했습니다.
아래 변경 디프를 근거로 한국어로 리뷰하세요. 코드 품질·설계·보안·경계조건 위주로 봅니다.
read-only 권한으로 저장소 파일을 열어 맥락을 확인해도 됩니다. 파일은 고치지 않습니다.
디프 아래에 "빠진 파일" 목록이 있으면, 그 파일들을 모두 직접 열어 리뷰에 포함하세요.
리뷰 기준은 저장소 루트 AGENTS.md의 "Code Review Rules"입니다.

# 출력 규칙 (반드시)
EOF
    if [ -n "$PREV_BODY" ]; then
      cat <<'EOF'
- 이번은 재리뷰입니다. 아래 6개 섹션 제목을 정확히 이 순서·문구로. 다른 상위 제목/서문/맺음말 금지.
- 각 섹션에 내용이 없으면 한 줄로 명시("발견된 코드 레벨 차단 이슈는 없습니다." / "없습니다.").
- 추측 금지. 디프에 실제로 있는 근거만, 파일경로/함수명을 구체적으로 인용. 간결하게(각 항목 한두 문장).

## 이전 리뷰 반영 확인
아래 "지난 리뷰"의 치명적 문제·중요·제안·권장 조치 항목을 하나씩 "✅ 해결됨 / ⚠️ 부분 해결 / ❌ 미해결"로 표시하고 근거(파일경로/함수명)를 한 문장으로. 지난 리뷰에 지적이 없었으면: "지난 리뷰에 지적 사항이 없었습니다."
## 치명적 문제
이번 변경에서 새로 생겼거나 아직 남아 있는, 머지를 막아야 하는 문제(크래시, 데이터 손상, 보안 취약점, 명백한 버그). 없으면: "발견된 코드 레벨 차단 이슈는 없습니다."
EOF
    else
      cat <<'EOF'
- 아래 5개 섹션 제목을 정확히 이 순서·문구로. 다른 상위 제목/서문/맺음말 금지.
- 각 섹션에 내용이 없으면 한 줄로 명시("발견된 코드 레벨 차단 이슈는 없습니다." / "없습니다.").
- 추측 금지. 디프에 실제로 있는 근거만, 파일경로/함수명을 구체적으로 인용. 간결하게(각 항목 한두 문장).

## 치명적 문제
머지를 막아야 하는 문제(크래시, 데이터 손상, 보안 취약점, 명백한 버그). 없으면: "발견된 코드 레벨 차단 이슈는 없습니다."
EOF
    fi
    cat <<'EOF'
## 중요
당장 머지를 막진 않지만 곧 고쳐야 할 것. 없으면: "없습니다."
## 제안
선택적 개선. 없으면: "없습니다."
## 좋았던 점
이 변경에서 잘한 부분 2~4가지.
## 권장 조치
구체적인 다음 행동. 없으면: "없습니다."

- 맨 마지막 줄에는 정확히 다음 둘 중 하나만 씁니다.
  "판정: 통과"      — 치명적 문제와 중요가 모두 없을 때
  "판정: 수정 필요" — 치명적 문제나 중요가 하나라도 있을 때
EOF
    echo
    echo "---"
    echo "## 변경 메타"
    echo "- 저장소: lastPj (로컬, 커밋 안 된 변경 포함)"
    echo "- 브랜치: $BRANCH"
    echo "- base: $BASE_LABEL"
    echo "- 리뷰 차수: ${ROUND}차"
    if [ -n "$SUMMARY" ]; then
      echo "- 코더의 변경 요약: $SUMMARY"
    fi
    if [ -n "$PREV_BODY" ]; then
      echo
      echo "## 지난 리뷰 ($(( ROUND - 1 ))차)"
      printf '%s\n' "$PREV_BODY"
      echo
      echo "## 지난 리뷰 이후 다시 바뀐 파일"
      sed 's/^/- /' "$WORK/since.txt"
    fi
    echo
    echo "## 변경 요약 (diff --stat)"
    echo '```'; cat "$WORK/stat.txt"; echo '```'
    echo
    echo "## 전체 변경 디프 (base...작업 폴더)"
    echo '```diff'; cat "$WORK/all.diff"; echo '```'
    omitted_note "$BASE_LABEL" "$WORK/all.diff"
  } > "$PROMPT"

  if $DRY_RUN; then
    echo "----- (dry-run) Codex에 넘길 프롬프트 (${ROUND}차) -----"
    cat "$PROMPT"
    exit 0
  fi

  echo "▶ Codex 리뷰 중... ($( [ "$ROUND" -eq 1 ] && echo 1차 || echo "${ROUND}차 재리뷰" ))" >&2
  REVIEW="$WORK/review.md"
  CODEX_STATUS=0
  codex exec --sandbox read-only --output-last-message "$REVIEW" - < "$PROMPT" > "$WORK/codex.log" 2>&1 || CODEX_STATUS=$?
  if [ "$CODEX_STATUS" -ne 0 ] || [ ! -s "$REVIEW" ]; then
    echo "codex 실행 실패(종료 코드 $CODEX_STATUS). 로그 마지막 부분:" >&2
    tail -n 20 "$WORK/codex.log" >&2
    exit 1
  fi
  strip_root "$ROOT" < "$REVIEW" > "$WORK/review.clean.md"

  STAMP=$(date +%Y%m%d-%H%M%S)
  OUT="$STATE_DIR/history/$STAMP-round$ROUND.md"
  {
    if [ "$ROUND" -eq 1 ]; then echo "### 🤖 Codex 리뷰 · 1차"
    else echo "### 🤖 Codex 재리뷰 (${ROUND}차)"; fi
    echo
    echo "- base: $BASE_LABEL · 브랜치: $BRANCH · $(date '+%Y-%m-%d %H:%M')"
    echo
    echo "---"
    echo
    cat "$WORK/review.clean.md"
  } > "$OUT"
  cat "$OUT"

  VERDICT=$(parse_verdict "$WORK/review.clean.md")
  echo
  case "$VERDICT" in
    통과)
      rm -f "$STATE_DIR/round" "$STATE_DIR/last-review.md" "$STATE_DIR/last-snapshot.tsv"
      echo "✔ 판정: 통과 (${ROUND}차). 리뷰 묶음을 끝냈습니다. 기록: $OUT"
      exit 0 ;;
    *)
      cp "$WORK/review.clean.md" "$STATE_DIR/last-review.md"
      cp "$WORK/snapshot.tsv" "$STATE_DIR/last-snapshot.tsv"
      echo "$ROUND" > "$STATE_DIR/round"
      if [ -z "$VERDICT" ]; then
        echo "⚠ 판정 줄을 찾지 못해 '수정 필요'로 봅니다. 기록: $OUT"
      else
        echo "✘ 판정: 수정 필요 (${ROUND}차). 고친 뒤 다시 실행하면 재리뷰합니다. 기록: $OUT"
      fi
      exit 10 ;;
  esac
}

if [[ "${BASH_SOURCE[0]}" == "$0" ]]; then
  main "$@"
fi
