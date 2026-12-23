# Pixel Workers

작업표시줄 위에 사는 픽셀 캐릭터가 Codex, Claude, Antigravity 프로젝트의 상태를 보여줍니다.
캐릭터 하나가 프로젝트 하나입니다. 누가 어떤 앱을 맡을지는 설정에서 27종 중에 고릅니다. (처음에는 로봇 Codex, 곰 Claude, 우주인 Antigravity)

- 설치: [최신 릴리스](https://github.com/ermuks/ViewWorker/releases/latest)의 `PixelWorkers.zip`을 풀고 `PixelWorkers.exe` 실행 ([.NET 11 데스크톱 런타임](https://dotnet.microsoft.com/download/dotnet/11.0) 필요)
- 업데이트: 새 버전이 나오면 다운로드 표지판을 든 쥐가 나타납니다. 더블클릭하면 바로 업데이트됩니다
- 더블클릭: 그 프로젝트의 대화를 엽니다 (Antigravity는 앱 창까지만)
- 드래그: 들어서 옮기고, 던지면 날아가다 낙하산을 펴고 내려옵니다
- 확성기: 답을 기다리거나, 마지막 답변이 질문으로 끝난 프로젝트
- 톱니바퀴: 더블클릭하면 설정이 말풍선으로 열립니다
- 오른쪽 끝 원: 요금제의 남은 사용량. 30분 넘게 갱신되지 않은 값은 흐리게 보입니다
- 메뉴: 작업표시줄 오른쪽 알림 영역의 톱니바퀴 아이콘을 우클릭 (설정, 숨기기, 종료)
- 다시 빌드: 앱을 종료한 뒤 `dotnet publish -c Release -o app`

## 상태를 읽는 곳 (모두 읽기 전용)

| 도구 | 위치 | 신호 |
|---|---|---|
| Codex | `~/.codex/state_5.sqlite`, `thread_history_1.sqlite` | 마지막 턴이 `inProgress`이고 앱 시작 이후의 것 |
| Claude | `~/.claude/sessions/*.json` | `status`: `busy`, `waiting`, `idle` |
| Antigravity | `~/.gemini/antigravity/*.db` | 대화 상태와 마지막 단계의 상태 |

남은 사용량은 Codex 대화 기록의 `rate_limits`와 Claude Desktop의 `plan-usage-history.json`에서 읽습니다.
설정은 `%LOCALAPPDATA%\PixelWorkers\settings.json`에 저장됩니다.

공식 API가 아니라서 도구가 업데이트되면 `src/Probes.cs`를 고쳐야 할 수 있습니다.
30초 넘게 읽지 못하면 마우스를 올렸을 때 "상태를 읽지 못함"으로 표시됩니다.

## 새 버전 내기

버전 태그를 올리면 GitHub Actions가 빌드해서 릴리스를 만듭니다.

```
git tag v1.0.1
git push origin main v1.0.1
```
