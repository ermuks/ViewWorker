# Pixel Workers

작업표시줄 위에 사는 픽셀 캐릭터가 Codex, Claude, Antigravity 프로젝트의 상태를 보여줍니다.
캐릭터 하나가 프로젝트 하나입니다. 누가 어떤 앱을 맡을지는 설정에서 27종 중에 고릅니다. (처음에는 로봇 Codex, 곰 Claude, 우주인 Antigravity)

- 설치: [최신 릴리스](https://github.com/ermuks/ViewWorker/releases/latest)의 `PixelWorkers.zip`을 풀고 `PixelWorkers.exe` 실행 (따로 설치할 것 없음)
- 업데이트: 새 버전이 나오면 다운로드 표지판을 든 쥐가 나타납니다. 더블클릭하면 바로 업데이트됩니다
- 더블클릭: 그 프로젝트의 대화를 엽니다 (Antigravity는 앱 창까지만)
- 드래그: 들어서 옮기고, 던지면 날아가다 낙하산을 펴고 내려옵니다. 내려놓은 자리는 기억해서 그 근처에만 머뭅니다
- 확성기: 답을 기다리거나, 마지막 답변이 질문으로 끝난 프로젝트
- 톱니바퀴: 더블클릭하면 설정이 말풍선으로 열립니다
- 오른쪽 끝 원: 요금제의 남은 사용량. 5분마다 갱신하고, 30분 넘게 갱신되지 않은 값은 흐리게 보입니다. 연결이 안 된 도구는 설정의 카드에서 `연결하기`를 누르면 공식 CLI 설치와 로그인으로 이어집니다
- 메뉴: 작업표시줄 오른쪽 알림 영역의 톱니바퀴 아이콘을 우클릭 (설정, 숨기기, 종료)
- 다시 빌드: 앱을 종료한 뒤 `dotnet publish -c Release -o app`

## 상태를 읽는 곳 (모두 읽기 전용)

| 도구 | 위치 | 신호 |
|---|---|---|
| Codex | `~/.codex/state_5.sqlite`, `thread_history_1.sqlite` | 마지막 턴이 `inProgress`이고 앱 시작 이후의 것 |
| Claude | `~/.claude/sessions/*.json` | `status`: `busy`, `waiting`, `idle` |
| Antigravity | `~/.gemini/antigravity/*.db` | 대화 상태와 마지막 단계의 상태 |

남은 사용량은 공식 명령줄 도구에 물어봅니다. 로그인은 각 도구가 관리하고, 이 앱은 비밀번호나 토큰을 읽지 않습니다.

| 도구 | 묻는 방법 | 답이 없을 때 |
|---|---|---|
| Codex | `codex app-server`의 `account/rateLimits/read` | 대화 기록의 `rate_limits` |
| Claude | `claude -p /usage` | Claude Desktop의 `plan-usage-history.json` |
| Antigravity | `agy usage --json` (1.5.22 이상) | 없음 |

설정은 `%LOCALAPPDATA%\PixelWorkers\settings.json`에 저장됩니다.

공식 API가 아니라서 도구가 업데이트되면 `src/Probes.cs`를 고쳐야 할 수 있습니다.
30초 넘게 읽지 못하면 마우스를 올렸을 때 "상태를 읽지 못함"으로 표시됩니다.

## 새 버전 내기

버전 태그를 올리면 GitHub Actions가 빌드해서 릴리스를 만듭니다.

```
git tag v1.0.1
git push origin main v1.0.1
```
