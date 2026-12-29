# 팔도상단 (유니티 버전)

조선 시대 상단을 키우는 2~4인용 보드게임입니다. 규칙과 패 구성은 웹 버전(`paldo-sangdan` 폴더)과 같습니다. 실시간 대전은 Firebase 를 쓰며, Supabase 를 쓰는 웹 버전과는 같은 방에서 놀 수 없습니다.

- 유니티 버전: **6000.6.4f1**
- 장면에 놓을 것이 없습니다. 실행하면 `PaldoGame` 스크립트가 화면을 스스로 만듭니다.

## 처음 여는 법

1. Unity Hub > **Add > Add project from disk** 에서 이 폴더를 고릅니다.
2. 프로젝트를 엽니다. 처음에는 가져오기에 몇 분 걸립니다.
3. 위쪽 가운데 **Play(▶)** 를 누릅니다. "한 기기로 연습"으로 바로 해볼 수 있습니다.

콘솔(Window > General > Console)에 빨간 오류가 나오면 그 글을 그대로 복사해 Claude에게 주세요.

## 파일 구성

| 경로 | 내용 |
|---|---|
| `Assets/Scripts/GameRules.cs` | 규칙과 패 구성 (화면과 무관한 계산) |
| `Assets/Scripts/PaldoGame.cs` | 화면 그리기, 누르기, 서버 통신 |
| `Assets/Scripts/MiniJson.cs` | JSON 읽기/쓰기 |
| `Assets/Scripts/PaldoConfig.cs` | Firebase 주소 (실시간 대전 설정) |
| `Assets/Editor/PaldoSetup.cs` | 처음 열 때 장면과 빌드 설정을 맞춤 |
| `Assets/Resources/Art/` | 그림. `good-*` 물건 6종, `card-단계-물건` 패 그림 |
| `Assets/Resources/Fonts/` | 한글 글꼴 (OFL 라이선스) |

## 그림 넣는 법

지금은 그림이 하나도 없습니다(색과 글자로만 표시). `Assets/Resources/Art/` 에 아래 이름으로 넣으면 다음 실행부터 바로 쓰입니다.

- 패: `card-1-silk`, `card-1-ginseng`, `card-1-brass`, `card-1-salt`, `card-1-ink` (1 난전, 2 점포, 3 객주), 가로 3:2 JPG 또는 PNG
- 물건: `good-silk`, `good-ginseng`, `good-brass`, `good-salt`, `good-ink`, `good-coin`, 배경 투명 PNG

## 실시간 대전 켜기 (Firebase)

1. Firebase 콘솔에서 프로젝트를 만들고 Realtime Database 를 만듭니다.
2. Realtime Database 의 규칙(Rules) 탭에 아래를 붙여넣고 게시합니다.

```json
{
  "rules": {
    "paldo": { ".read": true, ".write": true }
  }
}
```

3. 데이터 탭 위쪽에 보이는 주소를 `Assets/Scripts/PaldoConfig.cs` 의 `FirebaseUrl` 에 넣습니다.

이 규칙은 `paldo` 아래를 누구나 읽고 쓸 수 있게 엽니다. 게임 상태 말고 다른 정보는 넣지 마세요.

## 웹(WebGL)으로 내보내기

1. Unity Hub > Installs > 6000.6.4f1 > Add modules 에서 **Web Build Support** 를 설치합니다.
2. File > Build Profiles > Web > Switch Platform > Build 로 폴더를 만듭니다.
3. 그 폴더를 Netlify Drop, GitHub Pages 등에 올립니다.

## 아직 확인하지 못한 것

이 코드는 유니티에서 한 번도 실행해 보지 않고 쓴 것입니다. 처음 열 때 컴파일 오류가 나올 수 있습니다.
