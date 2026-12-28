# Using WindowBridge with another assistant

[한국어 시작 안내](README.ko.md) · [Use terms](LICENSE.md) · [Security](SECURITY.md)

## 1. Give each assistant its own connection

The public preview uses a local [MCP stdio transport](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports). A separate client process starts a separate server. A new random connection ID contributes to the window tokens. A client name is a label for people. It is not an identity credential.

Start with `node build.cjs` and `node demo.cjs`. Use the included FormLab fixture for the first connection. After testing, choose your own process and title. Some editors, including versions of Notepad, may expose no writable Edit. Check available actions first. For a smaller installation run `node build.cjs --runtime-only` in a clean copy. It omits the test executables. The bridge installs no updates, services or packages.

| Flag | Behavior |
| --- | --- |
| `--allow FormLab` | Scope to a process name. Repeat for another app. Matching includes all eligible windows of that process. |
| `--allow 1234` | For a short test only, select a decimal PID. Avoid saving a PID because Windows can reuse it for another process. |
| `--title "TeamSilver demo"` | Require this exact window title. A title change, even a new asterisk for an unsaved edit, can remove the window from this scope. |
| `--client north` | Choose a short connection label. Check it with `status`. |
| `--actions` | Offer the action tool. Commands can make lasting changes. |
| `--images` | Allow explicit client-area crops. Images may include private information. |

Run `node config.cjs --client north --allow FormLab --title "FormLab A"` for JSON. For Codex, put `--codex` immediately after `config.cjs` to get TOML. The command prints absolute paths from this PC. Keep them local. Merge the output into the intended client settings, preserving any existing entries. Reconnect the client when the folder, executable or settings change.

[Claude Code](https://code.claude.com/docs/en/mcp) can register a local stdio command from PowerShell in the intended project. Pick a new name if one already exists.

```powershell
$node = (Get-Command node.exe).Source
$server = (Resolve-Path -LiteralPath .\server.cjs).Path
claude mcp add --transport stdio --scope local windowbridge-north '--' $node $server --client north --allow FormLab --title "FormLab A"
claude mcp get windowbridge-north
```

For Claude Desktop see the [MCP local server guide](https://modelcontextprotocol.io/quickstart/user). For Codex see [MCP configuration](https://learn.chatgpt.com/docs/extend/mcp?surface=cli). Avoid overwriting an entire settings file. Use the host's own controls for tool approvals.

## 2. Start with a harmless observation

After reconnecting, launch the two offscreen fixtures from the project folder. They close in 150 seconds. Repeat this command to get fresh test windows if needed.

```powershell
Start-Process -FilePath .\build\FormLab.exe -ArgumentList "--test-only" -WindowStyle Hidden
```

Try this read-only request.

> Find the FormLab process and the exact title FormLab A. If several windows match, stop. Read the Public draft label. Report whether the foreground changed. Leave both windows untouched.

> In 0.1.0, changing a dropdown, checkbox, radio button or rich text can leave an old button ID valid. Check the destination, selections and full message again just before submitting. If you cannot verify them, leave the draft unsent.

The client sends each example as the arguments for `window_read`, with current identifiers substituted. In a default read-only connection, action lists are empty. The optional `compact:false` keeps each row as an object. Compact pages may instead include a `columns` array describing each row in order. An omitted field is represented by a null cell.

```json
{"op":"status"}
```

```json
{"op":"list","filter":"FormLab","title":"FormLab A","limit":3,"compact":false}
```

```json
{"op":"inspect","target":"TOKEN_FROM_LIST","q":"Public draft","limit":6,"compact":false}
```

| Inspect option | Use |
| --- | --- |
| `q` | Case-insensitive substring. `wb:any A\|B` matches 2 to 12 alternatives. |
| `limit`, `offset` | Page the results. Use `next` when present. Up to 60 rows per page. The accessibility tree itself may be truncated. |
| `diff:true` | Compare an identical query and page with a prior read in this connection. An unchanged page can be empty. Read a full page again before an action. |
| `values:true` | Include available field values and states. Values can be truncated. Ordinary labels can contain sensitive data even with this off. |
| `actionsOnly:true` | Narrow the query to controls with accessibility actions. |
| `wb:text WORD`, `wb:after WORD` | Inspect static text with a longer matching label or text following a match. |
| `wb:page WORD` | Request matching text from the selected Edge document, if exposed. |
| `wb:address` | Check the Edge address bar. A matching suggestion may appear if expanded. Setting a value alone does not navigate. |

With `--images`, `{"op":"preview","target":"TOKEN_FROM_LIST","crop":[0,0,240,90]}` requests a crop in client-area pixels as x, y, width and height. The native process renders the window locally and returns just the crop. The cap is 1,048,576 pixels. An app can return a stale or blank frame.

## 3. Observe two different facts in one call

```json
{"op":"inspect","target":"TOKEN_FROM_LIST","q":"wb:form Public draft\nSend draft\nOne more sentence."}
```

The first line after `wb:form ` is the exact edit label. The next line is the exact button label. The rest is the known, non-secret draft. Use `wb:form-id` with an edit ID for an ambiguous edit or `wb:check` with just the edit label and draft to compare text alone. Do not include `values`, `diff`, `actionsOnly` or pagination offsets in a comparison.

```json
{"ok":true,"code":"OK","method":"FormCheck.v1","paused":false,"focusChanged":false,"comparison":"MATCH","button":"DISABLED"}
```

`MATCH`, `LINEBREAKS`, `TERMINAL_EOL`, `EMPTY` and `DIFFERENT` describe the provider's text. `ENABLED`, `DISABLED`, `MISSING`, `AMBIGUOUS` and `UNAVAILABLE` describe the button. Neither measurement proves that the app received a post. The check returns no draft or actionable ID and never presses a button. The original request still goes through the AI client.

## 4. Share space, then check the result

Open the local activity panel with `node control.cjs panel`. It starts only on request. Each row shows a connection label and short suffix, a local app and window reference, a control reference where applicable, and whether the observation is active or recent. The local title option is off by default. Closing this panel leaves the bridge running.

Two assistants can inspect one window or work in different controls in that window. When another connection has touched a control in the past 12 seconds, an inspection can show `busy` on that row and a brief `activity` summary. To query only activity in an authorized window, use the following arguments with `window_read`.

```json
{"op":"activity","target":"TOKEN_FROM_LIST"}
```

If a second action would touch the same control, first check what happened. A `BUSY` response means the first operation is still inside the control's critical section. A recent `OTHER_CLIENT_BUSY` response carries a connection label and a one-use `handoff` value. You can pick another field immediately. If the first change already did the job, stop. If a separate follow-up is intended, refresh the inspection and use the current ID together with the returned `handoff` value on that control. This avoids a forced delay. The handoff expires when the observation changes or ages out. Existing drafts still require separate care. Never pass a token between connections.

For a visible `Button` or `SplitButton`, `invoke` and `press` also check the writable edits exposed in that window. Re-read if a previously observed edit changed. If `REVIEW_DRAFT` names another writer, check the content and destination and coordinate with the writer. The same handoff procedure is available. The button holds those fields briefly during dispatch. There is no reservation of the window while someone composes a draft. This check can include unrelated fields, and can miss hidden, custom, or cross-window controls.

A web app might replace an element or use several controls for the same real-world action. Two presses on different buttons can still submit one form twice. Coordinate the outcome as well as the control. These checks cannot guarantee exactly-once delivery.

## 5. Change one thing, then verify

Only enable `--actions` after agreeing on the app and task. Inspect immediately before a change. Use only an ID and action from that exact window's latest page. The next example replaces the contents of **an empty field**. With text already present, `set` yields unless the new text is identical or `replace:true` explicitly authorizes replacement. Confirm whose draft it is first.

```json
{"op":"set","target":"TOKEN_FROM_LIST","id":"CURRENT_EDIT_ID","text":"A harmless sample"}
```

`invoke` requests a control action. `press` asks for its supported accessibility default action. `toggle`, `select`, `expand`, `collapse`, `up` and `down` are available when the provider exposes them. The tool never falls back to a global Enter key or a pointer click. A provider can still activate its own dialog or change the foreground.

| Signal | What to do |
| --- | --- |
| `USER_ACTIVE`, `DRAFT_PRESENT` | Give the person room to finish. A foreground input timestamp within 3 seconds is a signal to yield on the focused control and on actions that could move focus. A different, unfocused edit remains available. A nonempty field has its own check. |
| `BUSY`, `OTHER_CLIENT_BUSY` | Another request holds the control or recently used it. Read it again. A 12-second notice is shared by public copies under this Windows user. |
| `READ_FIRST`, `STALE_WINDOW`, `STALE_ELEMENT`, `STALE` | Recheck the title. If `now` contains a new token for the same window, inspect it directly after confirming the title. Otherwise use `list` again. |
| `REVIEW_DRAFT` | The action may submit another connection’s recent work. Inspect the draft, destination and button again before an intentional handoff. |
| `VERIFIED` with `VALUE_ONLY` | Only the field value has been observed. Check button state and destination separately. |
| `UNCHANGED` | The same text was already present. No write was sent. |
| `DISPATCHED`, `UNCERTAIN`, `TIMEOUT` | A change may have happened. Use `list` to look for a new dialog and inspect its own token. Check the outcome independently. Never automatically repeat a request. |
| `phase: before` | The bridge stopped before the provider call. Read the message. A provider failure may include a phase and HRESULT. |
| `focusChanged:true` | Stop and check with the person sharing the desktop. This flag compares the foreground before and after. It cannot rule out a temporary change between samples. |
| `PAUSED` | Use `node control.cjs status` locally. Only resume when the user is ready, then list windows again. |

MCP cancellation notifications withdraw requests still queued. A request that has already entered the worker may take effect. Check the target app before continuing. For a manual global pause use `node control.cjs pause`. Confirm that all connections report `paused:true`. This optional stop is independent of per-control coordination. It does not automatically run during normal work.

## 6. Uninstall and check

Remove the entry you added and reconnect the client. For the exact Claude Code example above, use `claude mcp remove --scope local windowbridge-north` in the same project. The server should disappear from that client's tool list. Shut down remaining connections before removing your extracted folder. The public build keeps coordination state in `%USERPROFILE%\.teamsilver\WindowBridge`. Only remove that folder after retiring every public copy for this user. Leave unrelated installations intact.

The two desktop tools do not include our development builds' separate browser profile manager, extension lab or app-specific adapters. Tests on synthetic controls do not guarantee behavior in any particular everyday app.
