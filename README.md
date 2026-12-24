# PaletteNudge

Clip Studio Paint(CSP)에서 자주 쓰는 서브툴과 기능을 키 하나나 원형 메뉴로 고르는 Windows 앱입니다.

## 할 수 있는 일

- **슬롯 8개**: 서브툴, 그룹, CSP의 기능을 슬롯에 넣고 키(처음에는 F1~F8)로 바로 실행합니다.
- **원형 퀵슬롯**: 퀵슬롯 키를 누르면 마우스 자리에 원이 열립니다. 조각을 골라 실행하고, 가운데에서 그리기색을 고릅니다.
- **세트**: 슬롯 구성을 여러 벌 만들어 두고 마우스 휠로 바꿉니다. 파일로 내보내고 가져올 수 있습니다.
- **화면 설정**: 색 테마 2개, 퀵슬롯 크기, 슬롯을 화면에 띄워 두는 오버레이를 고릅니다.

## 필요한 것

- Windows 10 이상 64비트
- Clip Studio Paint 1.x. 설치한 뒤 한 번은 실행해야 앱이 찾을 수 있습니다. 다른 버전에서는 지원을 확인하지 않았습니다.

## 설치와 실행

1. 배포용 zip을 내려받아 **모두 풉니다**. .NET은 따로 설치하지 않아도 됩니다.
2. `PaletteNudge.exe`를 실행합니다. "Windows의 PC 보호" 창이 뜨면 "추가 정보"를 누르고 "실행"을 누릅니다. 아직 서명하지 않은 앱이라 뜨는 창입니다.
3. 첫 설정 도움을 따라 서브툴을 고를 때 쓸 기준 키와 색 고르기에 쓸 화면색 추출 단축키를 CSP에 지정합니다. 이미 화면색 추출 단축키가 있으면 그대로 씁니다.

창을 닫아도 앱은 작업 표시줄 오른쪽 알림 영역에서 계속 동작합니다. 끝내려면 아이콘을 오른쪽 클릭하고 "종료"를 누릅니다.

## 알아 둘 점

- 첫 설정 도움은 확인을 받은 뒤 CSP의 단축키 설정 파일을 고칩니다. 고치기 전 파일은 `%APPDATA%\paletteNudge\backups`에 백업합니다.
- 정보 화면의 "CSP 단축키를 처음 상태로 복원"으로 앱을 처음 실행했을 때의 단축키로 되돌릴 수 있습니다.
- 앱이 켜져 있고 CSP가 활성 창인 동안에는 슬롯 키와 퀵슬롯 키가 CSP로 가지 않습니다.
- 설정은 `%APPDATA%\paletteNudge`에, 동작 로그는 그 안의 `logs`에 저장합니다. 로그는 이 PC에만 남습니다.
- Clip Studio Paint는 CELSYS의 제품이며, 이 앱은 CELSYS와 관계없는 개인 프로젝트입니다.

## 직접 빌드

.NET 10 SDK가 필요합니다.

```bash
dotnet run --project src/PaletteNudge
dotnet publish src/PaletteNudge -p:PublishProfile=release -o publish
```

## 라이선스

[MIT](LICENSE). 함께 배포하는 소프트웨어의 라이선스는 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)에 있습니다.
