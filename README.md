# PaletteNudge

한국어 | [English](README.en.md)

클립스튜디오에서 키를 누르면 커서 옆에 원형 메뉴가 뜨는 Windows 프로그램입니다. 브러시 바꾸려고 팔레트까지 갔다 오지 않아도 됩니다.

<p align="center">
  <img src="assets/ring-draw.png" width="360" alt="F1을 누르면 뜨는 그리기 세트">
  <img src="assets/ring-edit.png" width="360" alt="F2를 누르면 뜨는 편집 세트">
</p>

[**다운로드**](https://github.com/OfRune/clip-studio-radial-menu/releases/latest) (Windows 10 이상 64비트, 클립스튜디오 페인트 1.x~5.x)

아직 미완성이고 계속 고치는 중입니다. 이상한 점이 있으면 [이슈](https://github.com/OfRune/clip-studio-radial-menu/issues)에 남겨 주세요.

## 설치

1. zip을 받아서 전부 압축을 풀고 `PaletteNudge.exe`를 실행합니다. 서명을 안 한 프로그램이라 "Windows의 PC 보호" 창이 뜨면 "추가 정보" → "실행"을 누르면 됩니다.
2. 처음 켜면 나오는 "첫 설정 도움"대로 진행합니다. 클립스튜디오에 단축키 몇 개를 넣는 과정이라 중간에 클립스튜디오를 한 번 꺼야 합니다.
3. 클립스튜디오를 다시 켜고 캔버스에서 <kbd>F1</kbd>을 누릅니다.

클립스튜디오를 방금 설치했다면 한 번 켰다가 끈 다음에 하세요. 그 전에는 설정 파일이 없어서 찾지 못합니다.

## 사용법

<kbd>F1</kbd>은 그리기, <kbd>F2</kbd>는 편집 세트입니다. 누른 채로 원하는 칸 쪽으로 움직였다가 떼면 바로 실행됩니다. 짧게 누르면 원이 떠 있으니 클릭해서 골라도 됩니다. 가운데에서는 색을 고릅니다.

칸에 넣을 브러시나 기능, 여는 키는 설정 창에서 바꿉니다. 세트는 20개까지 만들 수 있습니다.

![설정 창](assets/settings.png)

자주 쓰는 것 하나만 바로 부르고 싶으면 "바로 실행 키"에 등록하세요. 원을 띄우지 않고 실행됩니다.

펜 버튼으로 열려면 타블렛 드라이버에서 펜 버튼에 <kbd>F1</kbd> 같은 세트 키를 넣으면 됩니다. 테스트는 거의 마우스로 해서, 타블렛에서 안 되는 게 있으면 알려 주세요.

## 알아 둘 것

- 켜져 있는 동안 클립스튜디오의 원래 F1(도움말), F2(잘라내기)는 안 먹습니다. 불편하면 세트 키를 바꾸세요.
- 클립스튜디오의 단축키 설정 파일을 고칩니다. 고치기 전에 뭘 바꾸는지 보여 주고 `%APPDATA%\paletteNudge\backups`에 백업합니다. 되돌리려면 정보 화면의 "CSP 단축키를 처음 상태로 복원"을 누르세요.
- 기능은 단축키를 대신 눌러서 실행합니다. 그래서 단축키가 없는 기능은 클립스튜디오에서 단축키를 먼저 지정해야 고를 수 있습니다.
- 창을 닫아도 트레이에 남아 있습니다. 끄려면 트레이 아이콘을 오른쪽 클릭해서 "종료"를 누르세요.
- 설정과 로그는 `%APPDATA%\paletteNudge`에만 저장하고 밖으로 보내지 않습니다.

## 빌드

.NET 10 SDK가 필요합니다.

```bash
dotnet run --project src/PaletteNudge
```

## 라이선스

[MIT](LICENSE) / 같이 들어 있는 라이브러리는 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)

CELSYS와 관계없는 개인 프로젝트입니다.
