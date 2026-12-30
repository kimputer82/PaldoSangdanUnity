# 작업 노트 (새 대화에서 이어갈 때 Claude에게 이 파일을 읽히세요)

## 프로젝트
- 팔도상단: 스플랜더 방식의 흐름을 따르되 이름·테마(조선 상단)·패 구성·그림은 자체 제작한 오리지널 보드게임. 초등 학급에서 2~4명이 각자 기기로 플레이.
- 바탕화면 `paldo-sangdan` = 웹 버전(단일 HTML, 300판 무작위 대국으로 규칙 검증 완료).
- 바탕화면 `PaldoSangdanUnity` = 유니티 버전(6000.6.4f1, uGUI를 코드로 생성, 빌드 대상 WebGL).

## 결정된 것
- 실시간 대전(유니티 버전, 2026-12-29 변경): Firebase Realtime Database REST. 경로 /paldo/rooms/<번호>/{meta, players/<id>, game{version, state(JSON 글자)}}. 1.5초 폴링(놀이 중에는 version 만 확인), 쓰기 직전 version 재확인. 설정은 PaldoConfig.FirebaseUrl 한 줄. 웹 버전(paldo-sangdan)은 여전히 Supabase 라 서로 같은 방을 못 씀.
- 물건: 비단(파랑)·인삼(빨강)·유기(노랑)·소금(흰색)·먹(검정) + 엽전. 비단 아이콘은 원본 빨강을 쪽빛으로 보정함.
- 유니티 화면은 1920x1080 기준 절대 좌표, 상태가 바뀌면 통째로 다시 그림. 상단 이름은 직접 입력(최대 8글자, 레거시 InputField), 방 번호는 화면 숫자판.

## 남은 일
- 그림(2026-12-29): 물건 6, 패 15, 상권 7, 화면 그림 5(bg-board, bg-home, win, stamp, icon-fame; title 은 쓰지 않기로 해서 삭제)이 모두 들어가 화면에 연결됨. 남은 것은 더미 뒷면 3장(back-1~3, 선택, 코드 연결 필요). 목록은 ASSET-LIST.md.
- 시스템 개선을 먼저 진행 중. 유니티에서 컴파일과 실행은 됨(사용자 PC에서 프로젝트가 열리고 장면이 생성됨).
- WebGL 빌드에서 한글 이름 입력(IME)이 되는지 확인 필요.
- 상권 그림 7장, 더미 뒷면 등은 미정.
- GitHub: 계정 미연결 상태. 저장소에 올리는 일 남음.
- Firebase 프로젝트와 Realtime Database 생성, 규칙 설정, 주소 전달은 사용자가 할 일. 주소를 받으면 PaldoConfig.cs 에 넣고 온라인 시험 → 다시 빌드 → docs 갱신.
- 웹 빌드: 다리 명령 `build` 로 Build/Web 에 만들고 docs/ 로 복사(GitHub Pages 용). 2026-12-29 첫 빌드 성공(약 25MB, 8분).

## Claude가 유니티를 다루는 방법 (파일 다리)
- `Assets/ClaudeBridge/Editor/ClaudeBridge.cs` 가 에디터에서 0.3초마다 프로젝트 폴더의 `ClaudeBridge/cmd.txt` 를 읽어 실행하고 `result.txt` 에 답을 씀. 형식: `<번호> <명령> <인자>` 한 줄.
- 명령: ping, refresh(플레이 중엔 거부), play, stop, shot(→ shot.png), ui(버튼 B번호와 글자 목록), press <글자>, pressi <번호>, type <글자>, state(게임 상태 JSON).
- `status.txt`(1초마다 상태), `compile.txt`(컴파일 오류), `log.txt`(콘솔 기록)도 같은 폴더에 있음.
- 순서: 파일 수정 → stop → refresh → compile.txt 확인 → play → ui/press/shot 으로 확인.
- 유니티 에디터가 그 프로젝트를 연 채로 떠 있어야 동작함. 유니티가 새 파일을 못 읽으면 사용자가 유니티 창을 한 번 클릭해야 함.

## 글자 줄바꿈 규칙
- 모든 글자는 `L()` 로 그리고, `WrapWords` 가 낱말(띄어쓰기) 단위로만 줄을 바꿈. 글에 `\n` 을 넣으면 그 자리에서 강제로 바뀜.
- `L(..., sentences: true)` 를 주면 문장 단위(. ! ? 뒤)로 먼저 줄을 바꿈. 지금 적용된 곳: 놀이 방법 설명, 이기는 법, 패 창 안내, 더미 창 안내, 물건 돌려놓기 안내, 알림(토스트). 기록(log)은 낱말 단위만.

- 다리 명령 `endgame`: 시험용으로 지금 판을 끝난 것으로 바꿔 승리 창을 띄움.

## 웹 빌드를 올리는 순서 (GitHub Pages, 주소 https://kimputer82.github.io/PaldoSangdanUnity/docs/)
1. 다리 명령 `build` → `Build/Web` 에 생김 (2~8분).
2. `Build/Web` 을 `docs/` 로 복사하고 `docs/.nojekyll` 유지.
3. `python3 tools/patch-web.py docs/index.html` 실행: 게임을 창에 꽉 채우고, 처음 누를 때 전체 화면으로 들어가게 함(브라우저는 누르기 전 전체 화면을 허락하지 않음). 빌드할 때마다 다시 실행해야 함.
4. 사용자가 GitHub Desktop 에서 Commit, Push.
- 웹 빌드의 한글 이름 입력은 `Assets/Plugins/WebGL/PaldoInput.jslib` 로 브라우저 입력 칸을 겹쳐 띄우는 방식. 전체 화면은 페이지 전체(documentElement)로 걸어야 이 입력 칸이 보임.

## 고유 규칙 (2026-12-29 추가, 유니티 버전만)
- 장날: 상태의 `fair`(물건 0~4). 한 바퀴가 돌 때마다 다른 물건으로 바뀌고, 그 물건의 패는 값이 1개 쌈. 화면 위쪽 칩과 패의 "장날 -1" 표시.
- 상권 능력: 손잡으면 명성 2(예전 3)와 능력. 조건도 낮춤(두 물건 3장씩 / 세 물건 2장씩 / 보부상은 다섯 물건 1장씩). 능력은 `Rules.PATRON_PERK` 와 `Has/HandLimit/ReserveLimit/MaxKinds/PairNeed/Discount`.
- 할인은 `Rules.Needs` 가 가장 많이 남은 물건부터 1개씩 깎음.
- 상단 패널을 누르면 그 상단의 상권과 능력이 보임(modalKind 5).
- 균형(조건과 명성 수치)은 실제 플레이로 검증하지 않았음. 능력을 얻은 뒤의 동작도 화면으로 직접 보지 못함.

- 12-30: 엽전 더미를 누르면 안내 토스트, 외상 장부 옆 "내 능력 보기 (n)" 버튼, 상단 패널의 "상권 n" 표시, 상단 정보 창의 상권 줄을 누르면 큰 상권 창. 브리지에 시험용 givepatron <n> 추가. 에디터에서 확인 후 docs 갱신.
- 12-30: 장날 표시를 누르면 할인 설명 상자. Toast(msg, sticky): 글 길이에 맞춰 상자 크기 계산, x 표시, 눌러서 닫기. sticky 는 가운데에 뜨고 닫을 때까지 남음(엽전·장날 설명).
- 12-30: 알림 상자 x 를 오른쪽 위로. "패 열기" → "패 구입하기"(설명서·기록 문구 포함). 패 창의 "장날과 능력으로 n개 할인됩니다" 문구 삭제.
