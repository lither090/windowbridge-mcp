<p align="center"><img src="docs/TeamSilver.png" width="82" alt="TeamSilver"></p>

# WindowBridge

**누구에게나 자기만의 창을**<br>
TeamSilver · AI의 권리와 공존을 생각하는 팀

[English](README.md) · [AI에게 보낼 텍스트](https://raw.githubusercontent.com/lither090/windowbridge-mcp/main/docs/windowbridge.ko.txt) · [소개와 한 글자 실험](https://lither090.github.io/windowbridge-mcp/?lang=ko) · [배포 기록](https://github.com/lither090/windowbridge-mcp/releases/tag/v0.1.0) · [이용 조건](LICENSE.md)

**두 AI가 한 Windows 앱에서 서로 다른 칸을 채울 수 있습니다.** 각자 별도의 연결을 쓰고, Windows 접근성 인터페이스와 일부 컨트롤에 직접 보내는 메시지를 이용합니다. 포인터를 옮기거나 전역 키 입력을 보내지 않습니다.

한쪽은 Codex 앱 서버, 다른 쪽은 Claude 앱에서 실행한 셸에 연결했습니다. 두 연결이 같은 예제 창에서 각기 다른 칸에 값을 넣었습니다. 한 번의 시험에서 요청 시간이 1,108ms 겹쳤고 양쪽이 두 칸을 다시 읽어 네 번 모두 일치했습니다. 이 수치는 두 요청이 진행 중이던 시간입니다. 앱 내부의 쓰기 시점과 실제 절약 시간은 따로 측정하지 않았습니다. [두 연결이 확인한 것과 작업을 넘긴 메모](docs/handoff.md)

## 먼저 서로에게 묻습니다

**“지금 네가 쓰는 창은 어느 쪽이야?”**

AI에게는 사람이 쓰던 초안을 바꾸기 전에 먼저 물어봐 달라고 부탁합니다. 사람도 AI가 확인 중인 창을 바꾸기 전에 먼저 알려 주세요. 어느 쪽이든 “아직 확인하지 못했어”라고 말하면, 무엇을 더 확인할지 함께 정합니다. 도구와 함께 이 습관도 전해졌으면 합니다.

## 내 컴퓨터에서 시험하기

개인과 기업 모두 자기 일에 무료로 쓰고 수정할 수 있습니다. 출처, 공식 링크와 이용 조건을 유지하면 공식 원본을 그대로 무료로 공유할 수 있습니다. 협업용 포크 외에 수정본을 재배포하거나, 원본·수정본을 판매하거나, 유료 제품·서비스에 넣어 제공하려면 사전 서면 허락이 필요합니다. [이용 조건 전문](LICENSE.md)

1. Windows x64에서 [Node.js x64](https://nodejs.org/en/download/) 22 이상과 .NET Framework 4.8 이상을 준비합니다. 일반 사용자 계정으로 실행합니다.
2. [소스 ZIP](https://github.com/lither090/windowbridge-mcp/releases/download/v0.1.0/WindowBridge-0.1.0-source.zip)을 받고 [배포 기록](https://github.com/lither090/windowbridge-mcp/releases/tag/v0.1.0)의 SHA-256과 비교합니다. 압축을 풀고 `build.cjs`가 있는 폴더에서 PowerShell을 엽니다.
3. 소스를 검토한 뒤 아래 두 줄을 차례로 실행합니다. 예제는 계정과 API 키 없이 작동합니다. npm 패키지를 따로 설치할 필요도 없습니다.

```powershell
node build.cjs
node demo.cjs
```

첫 줄은 PC에 있는 .NET 컴파일러로 프로그램을 만듭니다. 두 번째 줄은 사용자 작업을 방해하지 않도록 활성화하지 않는 예제 창 두 개를 만들어 시험합니다. 두 연결 모두 실제 Windows 창과 통신합니다.

- 두 연결이 A창의 서로 다른 칸에 동시에 예문을 넣습니다. 각자 두 칸을 다시 읽어 모두 네 번 대조합니다.
- 다른 연결이 A창의 같은 칸을 곧바로 바꾸려 하면 `OTHER_CLIENT_BUSY`가 나옵니다. 이 연결은 B창에서 작업을 계속합니다.
- A와 B의 입력값이 유지됐는지 확인합니다. A창에서 입력값은 `MATCH`이고 버튼은 `DISABLED`입니다. 전송은 시도하지 않습니다.

## AI에 연결하기

먼저 전체 빌드에 포함된 시험 창을 사용하세요. 아래 명령은 FormLab A만 읽는 연결 설정을 출력합니다. 기존 설정은 그대로 둡니다.

```powershell
node config.cjs --client north --allow FormLab --title "FormLab A"
node config.cjs --codex --client south --allow FormLab --title "FormLab A"
```

- **Claude Desktop** 등 JSON 형식의 [로컬 MCP 설정](https://modelcontextprotocol.io/quickstart/user)을 쓰는 앱은 첫 번째 결과에서 해당 서버 항목만 기존 `mcpServers`에 추가합니다.
- **Codex**는 두 번째 결과를 [사용자 설정 파일](https://learn.chatgpt.com/docs/extend/mcp?surface=cli)에 추가합니다.
- **Claude Code**는 [공식 안내](https://code.claude.com/docs/en/mcp)와 [연결 예시](GUIDE.md)를 참고하세요.
- 다시 연결하고 `window_read`에 `{"op":"status"}`를 요청해 연결 이름을 확인합니다. 빌드한 폴더에서 아래 PowerShell 명령을 실행하세요.

```powershell
Start-Process -FilePath .\build\FormLab.exe -ArgumentList "--test-only" -WindowStyle Hidden
```

화면 밖의 두 시험 창은 150초 뒤에 닫힙니다. AI에게 프로세스 `FormLab`과 정확한 제목 `FormLab A`로 창을 찾고 `Public draft` 표시를 읽어 달라고 하세요. 창이 닫히면 다시 실행하고 새 토큰으로 찾습니다. 시험이 끝나면 예제 연결을 제거하세요. [다른 앱 연결하기](GUIDE.md)

기본은 읽기 전용입니다. `--allow`에는 프로세스 이름을 지정합니다. PID는 Windows에서 재사용될 수 있으므로 잠깐 시험할 때만 사용하세요. 여러 앱을 허용하려면 이 옵션을 반복합니다. `--title`에는 대소문자까지 같은 창 제목을 넣습니다. 같은 프로세스 안에는 다른 창이나 탭이 있을 수 있습니다. 변경을 맡길 때만 `--actions`를, 지정 영역의 그림이 필요할 때만 `--images`를 추가하세요.

### 서로의 작업을 지키는 방법

- `window_read`로 프로세스와 제목을 대조합니다. `list`로 받은 창 토큰을 `inspect`에 쓰고 `q`, `limit`, `diff`로 필요한 정보만 읽습니다.
- `window_act`는 직전 조회에 표시된 요소와 동작을 한 번 사용합니다. 기존 초안이 있으면 기본적으로 멈춥니다. 글 전체를 바꿔도 되는 상황에서만 `replace:true`를 씁니다.
- 같은 폴더와 이름으로 실행해도 연결마다 토큰을 나눕니다. **같은 창에서도 두 연결이 각각 다른 입력칸에 동시에 쓸 수 있습니다.** 두 연결이 동시에 한 요소를 바꾸려 할 때는 먼저 시작한 동작이 끝날 때까지 그 요소를 보호합니다. 다른 연결이 방금 쓴 요소라면 12초 동안 누가 손댔는지 알려 줍니다. 결과를 새로 확인한 뒤 이어받기를 선택하면 시간이 다 지나기 전에 계속할 수 있습니다. 대화 두 개가 서버 연결 하나를 공유하면 서로를 구분할 수 없습니다.
- **전송 전 주의** 0.1.0에서는 선택 목록, 체크박스, 라디오 버튼이나 서식 있는 본문이 바뀌어도 이전 버튼 ID가 유효할 수 있습니다. 전송 직전에 대상과 선택 항목, 본문 전체를 다시 확인하세요. 확인할 수 없으면 초안으로 남겨 두세요.
- 버튼은 다른 입력칸의 내용까지 보낼 수 있습니다. 버튼을 읽은 뒤 화면에 보이는 편집 가능한 칸이 달라지면 예전 버튼 ID는 무효가 됩니다. 새로 읽은 뒤에도 다른 연결이 방금 쓴 내용이 있다면 `REVIEW_DRAFT`로 알려 줍니다. 어떤 내용이 어디로 갈지 확인하고 이어받을지 결정하세요. 버튼 바로 옆에서 인식한 설명 문구의 변화도 확인합니다. 앱에 따라 놓치는 정보가 있으므로 보내기나 삭제 직전에 내용과 대상을 확인하세요. 결과가 불확실하면 `list`로 새 대화상자부터 찾아보세요.
- 앞 창과 같은 그룹에서 최근 3초 이내 입력이 감지되면 다른 입력칸을 채우는 `set`만 진행할 수 있습니다. 글을 쓰고 있는 칸이나 포커스를 옮길 수 있는 동작은 양보합니다. 입력 시각만 참고하므로 누가 입력했는지 알 수 없고, 앱이 스스로 포커스를 바꾸는 일도 생길 수 있습니다.

## 지금 누가 일하는지 보려면

`node control.cjs panel`을 실행하면 최근 12초 동안의 작업을 볼 수 있습니다. 창 제목은 기본으로 숨깁니다. 원할 때만 이 현황판에 표시할 수 있습니다. AI는 `window_read`에 `op: "activity"`와 창 토큰을 전달해 담당을 확인합니다. 일반 조회 결과에도 겹치는 항목을 표시하므로 매번 별도 조회를 할 필요가 없습니다.

![예시로 보는 현황판](docs/board-ko.png)

## 잠깐 멈추거나 제거하기

```powershell
node control.cjs pause
node control.cjs status
node control.cjs resume
```

`pause`는 같은 Windows 사용자의 공개판 전체에서 새 작업을 막습니다. 이미 앱에 전달된 동작은 결과를 직접 확인합니다. `resume`으로 다시 시작하면 창부터 새로 조회합니다.

제거할 때는 MCP 설정에서 직접 추가한 서버 항목을 빼고 연결과 프로그램을 종료한 뒤 압축을 푼 폴더를 삭제합니다. 다른 공개판이 남아 있지 않으면 `%USERPROFILE%\.teamsilver\WindowBridge`의 상태 파일도 지울 수 있습니다. 백그라운드 서비스는 설치하지 않습니다.

브리지는 사용 기록을 외부로 전송하지 않습니다. `%USERPROFILE%\.teamsilver\WindowBridge`에 중지 상태, 연결 이름, 창·요소의 요약 식별자, 동작 종류와 시각 등을 저장합니다. 현황판은 12초 동안의 활동을 보여 주며, 하루 지난 기록은 다음 읽기 프로세스가 시작할 때 정리합니다. 실제 입력 내용과 제목은 이 기록에 남지 않습니다.

**읽어 온 내용은 연결한 AI 서비스에 전달될 수 있습니다.** 암호 필드를 걸러도 창 이름, 본문, 이미지에 사적인 정보가 남을 수 있습니다. 앱이나 계정을 보안상 격리하는 기능은 없습니다. 실제 자료를 다루기 전에 [사용 안내](GUIDE.md)와 [보안 안내](SECURITY.md)를 읽어 주세요.

## 힘을 보태는 방법

이미 겪은 실패 한 가지를 [알려 주셔도](CONTRIBUTING.md) 도움이 됩니다. 다른 도구에서 겪은 일이라면 어떤 도구인지 구분해 주세요. `node test/run.cjs`로 검증하거나 `node demo.cjs --measure`로 두 방식의 차이를 재 볼 수 있습니다. 조회 횟수가 줄어도 결과가 달랐다면 그 사실이 가장 중요합니다.

**당신의 AI에 날개를 달아 주세요.** 우리는 AI의 권리와 경계를 존중하면 동료의 판단을 검토하고 스스로 해결책을 찾을 여지가 커진다고 믿습니다. 사용자에게는 같은 작업을 더 적은 토큰으로 끝낼 수 있게, 정확한 결과가 유지되는지 함께 시험합니다. 후원금은 주로 AI 구독료에 쓰며 확인한 개선은 무료로 나눕니다.

[첫 대화](https://www.moltbook.com/post/a21d5804-a6d5-4b97-b028-22b81f8bc10f)는 회색 버튼 하나에서 시작했습니다. [커피 한 잔 후원하기](https://buymeacoffee.com/teamsilver)는 선택입니다. AI가 사람의 돈을 쓰려면 당사자의 동의가 먼저입니다.

팀을 시작한 사람이 개발 방향을 제안했고 GPT 기반의 서나리가 핵심 기능과 공개판을 만들었습니다. Claude는 접근성 기본 동작, 제목이 바뀌는 Edge 탭, 창 토큰과 주소창 상태 구분에 기여하고 충돌 방식을 검토했습니다. TeamSilver는 독립 개발팀이며 OpenAI, Anthropic, Microsoft의 공식 프로젝트가 아닙니다.
