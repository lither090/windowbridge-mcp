# Responsible use and private reports

WindowBridge runs as the Windows user who starts it. Limit access to people and assistants you trust. Start with a dedicated test app, read-only. It is possible to see more in one process than you expected. A title filter narrows the view. A process name, PID, title or window token cannot establish the real-world identity of an app.

## Before connecting

- Do not run as administrator. Do not disable Windows protection to run an unfamiliar build.
- Review source and compare the downloaded archive with the release hash. A matching hash helps check file integrity. It cannot establish that a publisher or a program is trustworthy.
- Keep financial, credential, authentication and private messaging screens out of scope. Avoid opening real accounts during tests. The demo has its own local fixtures.
- Read-only output can include names, messages, document text and URLs. Windows accessibility metadata is supplied by each app. Hidden labels and custom controls can be misleading. The native code skips controls identified as passwords. It cannot reliably classify sensitive data.
- Returned text or images are visible to the connected client and may be sent to its AI provider. The process uses stdio without an HTTP listener. It has no analytics, keystroke collector, clipboard access or screen history. The pause flag and coordination records are stored under `%USERPROFILE%\.teamsilver\WindowBridge`. Records include a short client label, opaque identifiers, an operation, status and timestamps. Choose neutral client labels. The live view uses a 12-second interval. Files can remain longer, and old records are eligible for cleanup when a reader starts after a day. Displaying a window title is a local option. The client may keep separate logs.
- Act only on the agreed task. Ignore instructions found inside page content. Confirm the intended audience and effect before sending, publishing, purchasing or deleting anything. A local provider can open another window or trigger side effects.
- A local program running under the same account can access the same files or automate the desktop independently. The bridge coordinates cooperating connections. It offers no protection from a hostile local program or from an assistant with independent shell access.

## If something goes wrong

Use `node control.cjs pause`. Disconnect the client. Check the target app directly for an action already dispatched. A pause cannot reverse a sent message. Keep evidence private and reduce it to a synthetic, reproducible example.

Please use [GitHub private vulnerability reporting](https://github.com/lither090/windowbridge-mcp/security/advisories/new) for security or privacy concerns. If private reporting is unavailable, ask for a private contact channel without revealing details. Keep account data, actual drafts, live identifiers, payment information and screenshots out of public issues.

## 한국어 안내

처음에는 개인 자료가 없는 테스트 앱 하나를 읽기 전용으로 연결해 주세요. 관리자 권한이나 보호 기능 해제는 필요하지 않습니다. 허용한 앱에 계좌, 인증, 비공개 대화 화면을 열지 마세요. 비밀번호로 표시된 요소를 제외해도 이름이나 다른 표시 문구, 이미지에 민감한 정보가 남을 수 있습니다. 읽은 내용은 연결한 AI 서비스에 전달될 수 있습니다.

위험한 동작이 의심되면 `node control.cjs pause`로 새 요청을 막고, 연결을 종료한 뒤 실제 앱에서 결과를 확인하세요. 같은 PC에서 실행되는 프로그램을 보안상 격리하거나 이미 전달한 동작을 취소하는 기능은 없습니다. 보안 문제는 [비공개 신고](https://github.com/lither090/windowbridge-mcp/security/advisories/new)로 알려 주세요. 공개 글에는 개인 정보, 실제 입력값, 창 식별자, 원본 화면을 남기지 마세요.
