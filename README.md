# paletteNudge

Clip Studio Paint(CSP)용 Windows 보조 앱입니다. 슬롯 키 5개에 서브툴 선택이나 자동 동작을 연결해 두고, 키 하나로 실행합니다.

> **현재 상태**: 테스트 앱을 만드는 단계입니다. 지금은 CSP 설치 위치와 버전, 설정 폴더를 찾아 보여 주고, 직접 지정할 수 있습니다. 직접 지정한 위치는 다음 실행에도 유지됩니다. CSP의 도구, 그룹, 서브툴 목록도 읽어서 보여 줍니다. 처음 실행하면 서브툴을 고를 때 쓸 기준 키(F13~F24)를 CSP에 지정하는 화면이 열립니다. 바뀔 내용을 확인한 뒤에만 CSP의 도구 파일을 고치고, 고치기 전의 도구 폴더는 `%APPDATA%\paletteNudge\backups`에 백업합니다. 동작 로그는 이 PC의 `%APPDATA%\paletteNudge\logs`에만 저장합니다. 목록에서 고른 서브툴의 키 순서를 CSP로 보내는 시험도 할 수 있고, 1~100번 반복하거나 도중에 취소할 수 있습니다. CSP가 관리자 권한으로 실행 중이라 키를 받지 못하면 해결 방법을 알려 줍니다. 슬롯 1~5에 쓸 키도 정해서 저장할 수 있고(처음 실행하면 F5~F9가 들어갑니다), CSP가 수정키 없이 이미 쓰는 키를 정하면 앱이 켜져 있는 동안 그 CSP 단축키를 쓸 수 없다고 알립니다. CSP가 활성 창인 동안에는 앱이 슬롯 키를 대신 받습니다. 슬롯에 서브툴을 연결하면 슬롯 키로 그 서브툴을 고를 수 있고, `Ctrl+Z` 같은 키 조합을 연결해 CSP의 기능을 실행할 수도 있습니다.

## 기술 스택

C# · .NET 10 (LTS) · WPF · Windows 10 이상 64비트

## 실행

.NET 10 SDK가 필요합니다.

```bash
dotnet run --project src/PaletteNudge
dotnet test
```

### 이름

- 타입 · 메서드 · 속성 `PascalCase`, 지역 변수 · 매개변수 `camelCase`, 비공개 필드 `_camelCase`
- C# 파일은 타입 이름과 같은 `PascalCase`, 그 밖의 파일은 `kebab-case`

### Git

- 브랜치: `main` ← `develop` ← `feature/FR-번호-설명` (버그 수정은 `fix/`, 설정은 `chore/`)
- **요구사항 순서대로 작은 PR 하나씩** 만듭니다. 최신 `origin/develop`에서 브랜치를 만들고, 앞 PR이 병합된 뒤 다음 PR을 시작합니다. 병합되지 않은 브랜치 위에 작업을 쌓지 않습니다.
- **독립 병합**: PR은 단독으로 `develop`에 합쳐도 빌드 · 테스트가 통과해야 합니다.
- 커밋: `feat(relay): 슬롯 키 대행 전송 추가 (FR-006)`
- 작업은 이슈부터 만듭니다. PR 본문은 템플릿을 채우고 `Closes #이슈`로 연결합니다. `develop`으로 가는 PR은 이슈가 자동으로 닫히지 않으니 병합 후 직접 닫습니다.
- `develop` · `main`에는 직접 push하지 않고 PR로 병합합니다. 강제 push를 하지 않습니다.
- `develop`으로 가는 PR은 **Squash and merge**로 병합해 PR 하나를 커밋 하나로 남깁니다.

### 병합 조건

1. `CI 결과`가 통과합니다(`.github/workflows/ci.yml`).
2. Codex 리뷰가 "판정: 통과"입니다. 개발 PC에서 아래 명령으로 돌리고, 결과를 PR 댓글로 남깁니다. 기준은 개발 PC에만 두는 `AGENTS.md`의 "Code Review Rules"입니다. 저장소를 새로 받은 PC에는 이 파일이 없으므로, 저장소 관리자가 쓰던 `AGENTS.md`를 저장소 루트에 복사한 뒤 돌립니다.

   ```bash
   git fetch origin
   bash scripts/codex-review.sh --base "$(git merge-base origin/develop HEAD)" --summary "<변경 요약>"
   ```

3. 저장소 관리자가 직접 병합합니다.

영역 라벨(앱 · CI·설정 · 문서)은 바뀐 경로를 보고 자동으로 붙고, 작업 종류 라벨(`enhancement` / `bug`)은 직접 붙입니다.

### 버전 · 보안

- 패키지는 정확한 버전으로 고정합니다.
- 비밀값과 `.env`는 커밋하지 않습니다.
- 에이전트 설정과 설계 문서(`.claude/`, `.kiro/`, `CLAUDE.md`, `AGENTS.md`)는 로컬에서만 관리하고 커밋하지 않습니다.

## 라이선스

[MIT](LICENSE). 함께 배포하는 소프트웨어의 라이선스는 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)에 있습니다.
