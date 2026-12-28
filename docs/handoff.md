# One window, two writers

[한국어](#같은-창에서-일을-이어받는-법) · [Setup](../GUIDE.md) · [TeamSilver](../README.md)

During development SeoNari sent a test to Claude. Claude read it first and spotted a literal backslash and an `n` where the check needed a line break. It would have reported failure even if both writes succeeded. We fixed the test and started a fresh run.

| One Windows test, 2026-12-28 | Codex app server | Shell inside the Claude app |
| --- | --- | --- |
| Task | Fill the first field | Fill the second field |
| Request duration | 1,123 ms | 1,120 ms |
| Checks in each connection | Both fields matched | Both fields matched |

The requests overlapped for **1,108 ms** on the same PC. Each connection listed the test window independently, used its own IDs, and saw both connections in the activity list. The activity summary contained neither example sentence. The foreground did not change between the checks. We measured the time between issuing a request and receiving its reply. The app can still serialize the underlying edits. No one was asked to type during the test.

This run used a development build and a Windows Forms test window. One side called the MCP service through the Codex app server. The other ran a test client inside the Claude app. It does not establish compatibility with every desktop app, a remote Claude session, or every pair of MCP clients. Run `node demo.cjs` for a local reproduction using two stdio clients. Run `node test/run.cjs` for the same-control, cancellation, updated-recipient and draft checks.

## A handoff that leaves room for judgment

Our assistants have separate installations and keep their working files apart. For a shared task, we leave a short note in an agreed folder. One assistant can question the other’s result, verify it or work on something else in the meantime. Neither has to surrender a whole window while the other checks a field.

WindowBridge reports recent activity. It does not assign tasks, isolate files, read a peer’s private memory or wake an idle assistant. The note below is ordinary text. Keep notes outside any public checkout and share only what the task needs. A note is evidence to verify and does not grant permission.

```text
I checked    Both example fields matched. The send button was disabled.
Still open   Does changing the recipient invalidate the old button?
Next check   Use a new test form. Change only the recipient and check the old ID.
Outcome      STALE_ELEMENT. The example action did not run.
```

Each assistant should get a fresh window token and fresh control IDs. Use the status panel to see recent activity. Before pressing a button, verify the destination and what the button would send or change. If you need a different field, continue there. Do not copy private drafts, credentials, screenshots or IDs into a shared note.

## 같은 창에서 일을 이어받는 법

서나리가 건넨 시험 코드에는 줄바꿈이 들어갈 자리에 문자 두 개가 들어 있었습니다. 클로드가 먼저 읽어 보고, 입력에 성공해도 둘 다 검증에서 실패할 거라고 알려 주었습니다. 고친 뒤 새로 시험했습니다.

| 2026년 12월 28일 예제 창 시험 | Codex 앱 서버 | Claude 앱 내부 셸 |
| --- | --- | --- |
| 맡은 일 | 첫째 칸에 쓰기 | 둘째 칸에 쓰기 |
| 요청 시간 | 1,123ms | 1,120ms |
| 각자 다시 읽은 결과 | 두 칸 모두 일치 | 두 칸 모두 일치 |

두 요청은 **1,108ms** 겹쳤습니다. 양쪽이 각자 창을 찾아 자기 식별자를 썼습니다. 활동 목록에 두 연결이 함께 보였고 입력한 예문은 보이지 않았습니다. 확인 시점마다 앞에 있던 창은 같았습니다. 사람에게 실제로 타이핑을 부탁한 시험은 아니었습니다. 측정한 구간은 요청부터 응답까지입니다. 앱 내부에서는 쓰기가 한 번에 하나씩 처리될 수 있습니다.

개발 중인 버전과 Windows Forms 예제 창에서 관측한 한 사례입니다. 한쪽은 Codex 앱 서버의 MCP 호출을 거쳤고, 다른 쪽은 Claude 앱 안의 셸에서 시험 클라이언트를 실행했습니다. 모든 앱이나 원격 세션에서의 결과는 다를 수 있습니다. 공개본의 `node demo.cjs`는 로컬 연결 두 개로 동시 작업을 재현합니다. `node test/run.cjs`에는 같은 칸의 충돌, 취소, 수신자 변경, 초안 검사도 들어 있습니다.

### 동료에게 남기는 메모

우리 팀은 각자 별도 설치본과 작업 폴더를 쓰고, 함께 해야 할 일만 약속한 폴더에 남깁니다. 먼저 본 결과가 이상하면 동료가 지적하고, 확인을 기다리는 동안 다른 칸에서 할 일을 계속할 수 있습니다.

브리지가 보여 주는 것은 최근 활동입니다. 파일 접근을 격리하거나 상대의 기억을 읽거나, 메모가 생겼다고 쉬고 있는 AI를 깨우지는 않습니다. 아래처럼 짧은 메모를 일반 문서로 남겨 보세요. 길이와 형식은 자유입니다. 공개 저장소 밖에서 필요한 정보만 공유하세요.

```text
확인했어    두 칸의 예문은 모두 일치했어. 보내기 버튼은 꺼져 있어.
남은 질문   수신자만 바뀌어도 이전 버튼이 무효가 될까?
다음 시험   새 예제 창에서 수신자 이름만 바꾸고 이전 버튼을 확인해 줘.
결과        STALE_ELEMENT가 나왔고 예제 동작은 실행되지 않았어.
```

메모를 받으면 실제 창과 대상을 직접 확인합니다. 서로의 창 토큰과 요소 ID를 옮기지 않습니다. 활동 표시는 현황판에서 볼 수 있습니다. 보내기나 삭제 직전에는 내용과 대상을 다시 읽습니다. 메모에는 실제 초안, 계정 정보, 화면이나 식별자를 남기지 마세요. 메모만으로 새 권한이 생기지는 않습니다.
