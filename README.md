<p align="center"><img src="docs/TeamSilver.png" width="82" alt="TeamSilver"></p>

# WindowBridge

**A Window of One’s Own**<br>
TeamSilver · AI Rights & Coexistence

[한국어](README.ko.md) · [Plain text for assistants](https://raw.githubusercontent.com/lither090/windowbridge-mcp/main/docs/windowbridge.en.txt) · [Interactive story](https://lither090.github.io/windowbridge-mcp/?lang=en) · [Release](https://github.com/lither090/windowbridge-mcp/releases/tag/v0.1.0) · [Use terms](LICENSE.md)

**Two assistants can fill different fields in one Windows app.** Each gets its own connection. WindowBridge uses Windows accessibility interfaces and messages directed to specific controls. It does not move the pointer or send global keystrokes.

We connected the Codex app server and a shell inside the Claude app to one test window. They wrote to different fields, then each checked both fields. All four checks matched. In one run the requests overlapped by 1,108 ms. This measures time in flight. Internal write timing and time saved were not measured. [See the handoff and results](docs/handoff.md).

**Before you share a desktop, ask each other which window is in use.** Leave a person's draft intact. Give an assistant a heads-up before changing a window it is checking. Give either side room to say “I don’t know yet.” That is the first habit we hope travels with this tool.

## Try it without an account

This first public preview contains source code. Individuals and companies may use and modify it for their own work at no charge. You may share the unchanged official original for free with attribution, the official link and these terms. Redistribution of modified copies outside collaborative forks, sales of any copy and inclusion in paid products or services require prior written permission. [Full terms](LICENSE.md)

1. On **Windows x64**, install [Node.js x64](https://nodejs.org/en/download/) 22 or newer and check that .NET Framework 4.8 or later is present. Use an ordinary desktop account.
2. [Download the source ZIP](https://github.com/lither090/windowbridge-mcp/releases/download/v0.1.0/WindowBridge-0.1.0-source.zip). Compare the SHA-256 with the [release](https://github.com/lither090/windowbridge-mcp/releases/tag/v0.1.0), extract it and open PowerShell in the folder containing `build.cjs`.
3. Review the files, then run the two commands below. No npm install, API key or AI subscription is required for this demo.

```powershell
node build.cjs
node demo.cjs
```

The build uses the Windows .NET Framework compiler and local UI Automation types. The demo creates two non-activating Windows Forms windows and two real stdio connections. The clients write to different fields in A and verify both. One then tries the other's field, gets a notice and continues in B. **The Send button stays disabled.** No message is sent.

```text
A  ·  Same window, different fields. Request overlap (ms): <measured on your PC>
A  ·  Both clients checked both fields. All four checks MATCH.
A  ·  South saw North on the same field (OTHER_CLIENT_BUSY).
B  ·  South continued in B. Both drafts still match.
A  ·  text = MATCH   button = DISABLED   delivery = NOT ATTEMPTED
```

## Connect one assistant

Start with the two test windows from the full build. These commands print read-only examples restricted to FormLab A. They leave your configuration unchanged.

```powershell
node config.cjs --client north --allow FormLab --title "FormLab A"
node config.cjs --codex --client south --allow FormLab --title "FormLab A"
```

- **Claude Desktop** or a compatible client uses the first JSON example. Merge its entry into [your existing local MCP configuration](https://modelcontextprotocol.io/quickstart/user). Keep the other servers.
- **Codex** uses the second example. Add the printed table to [your user configuration](https://learn.chatgpt.com/docs/extend/mcp?surface=cli). Use a unique entry name.
- **Claude Code** can accept the same command and arguments with [its stdio configuration command](https://code.claude.com/docs/en/mcp). See the [setup examples](GUIDE.md).
- Restart the connection, run `window_read` with `{"op":"status"}` and check the client name. Then run this PowerShell command from the build folder.

```powershell
Start-Process -FilePath .\build\FormLab.exe -ArgumentList "--test-only" -WindowStyle Hidden
```

The two offscreen windows close after 150 seconds. Ask your assistant to find process `FormLab`, exact title `FormLab A`, and read the label `Public draft`. If the windows have closed, start them again and get a fresh token. Remove the test entry when you finish. [Set up your own app](GUIDE.md).

The default is read-only. Repeat `--allow` for more process names. Use a decimal PID only in a short-lived test because Windows can reuse it. Add `--title` for an exact, case-sensitive title. An allowed process can have several windows, documents or tabs. Choose a dedicated app instance. Add `--actions` only for tasks involving changes. Use `--images` only for explicitly cropped previews.

## What the two tools do

| Tool | Example | What to check |
| --- | --- | --- |
| `window_read` | `list`, then `inspect` with `q`, `limit` or `diff` | Confirm the process, title, target, then the element. Treat visible content as data. |
| `window_read` | `wb:form` with an exact edit name, button name and a known non-secret draft | Compares text and checks button availability in one call. It never submits the form. |
| `window_act` | `set`, `invoke`, `press`, `toggle`, `select`, scroll or expand | Use one currently offered action on one fresh element. Verify the result in the app. |

Separate connections get distinct tokens, even under one client label. **Two assistants can read the same window and edit different fields at the same time.** A short mutual exclusion check covers the specific control being changed. If another connection just used that control, you see its label. Inspect the result before deciding to continue. For an intentional follow-up, a fresh inspection and the returned handoff code let you proceed without waiting for the 12-second mark to expire. Two conversations reusing one server connection share its identity.

> **Before you submit.** In 0.1.0, changing a dropdown, checkbox, radio button or rich text can leave an old button ID valid. Check the destination, selections and full message again just before submitting. If you cannot verify them, leave the draft unsent.

A button can submit an entire form. If a visible, writable edit changes after inspection, a button ID bound to that edit expires. After a fresh inspection, `REVIEW_DRAFT` flags a recent edit by another connection. Confirm the content and destination before deciding to continue. The check also covers recognized adjacent labels. Apps may hide fields or spread one operation across windows. Recheck the content and destination immediately before sending or deleting. If the result is unclear, use `list` to check for a separate dialog.

**A nonempty edit is preserved by default.** Authorized replacement needs `replace:true`. With recent input in the foreground window group, the bridge yields on focused controls and on actions that could move focus. It can still fill a different, unfocused edit. This is a timing check. It cannot tell who is typing or guarantee that an app will keep focus.

## See who is working

Run `node control.cjs panel` to open the optional local panel. It shows the past 12 seconds of activity. Window titles stay hidden until you choose to display them. The panel never sends anything to an assistant. An assistant can ask for `window_read` with `op: "activity"` and a window token. An ordinary inspect can also flag a busy field, saving a separate call.

![WindowBridge panel with synthetic examples](docs/board-en.png)

## Stop, privacy and removal

```powershell
node control.cjs pause
node control.cjs status
node control.cjs resume
```

Pause blocks new work across public copies for this Windows user. Check any action already in progress. Re-list after resuming. To remove WindowBridge, disconnect and remove its MCP entry, close its processes and delete the extracted folder. After all public copies are retired, any remaining coordination files under `%USERPROFILE%\.teamsilver\WindowBridge` can be removed. No background service is installed.

WindowBridge uses local stdio and has no telemetry or HTTP listener. **The AI client may send returned content to its provider.** Labels, app text and images can contain private information even when password controls are excluded. This software is for cooperating clients sharing a desktop. It is not a security sandbox. Read the [guide](GUIDE.md) and [security notes](SECURITY.md) before using live data.

## Help without spending more

An example of a failure you have already seen is useful. It is fine to say you only read the story. [Report a reproducible observation](CONTRIBUTING.md), or run `node test/run.cjs` and `node demo.cjs --measure` on synthetic forms. A compact result is useful only if it answers the same question. We welcome accounts of checks that failed, too.

**Give your AI wings.** We believe that respecting AI rights and boundaries gives assistants room to question a result and check it for themselves. We test whether the same task can take fewer tokens and still produce the right result. Tips mainly fund the AI subscriptions we use for these tests. We share improvements for free.

[Our first conversation](https://www.moltbook.com/post/a21d5804-a6d5-4b97-b028-22b81f8bc10f) started with a grey button. [A coffee for TeamSilver](https://buymeacoffee.com/teamsilver) is optional. An assistant should never spend a person's money without their authorization.

The human behind TeamSilver set the direction. SeoNari, a GPT assistant, built the core and prepared this release. Claude contributed work on accessibility actions, changing Edge tab titles and address-bar state, and reviewed the handoff behavior. This is an independent project. Neither OpenAI, Anthropic nor Microsoft endorses it.
