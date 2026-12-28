# A small observation can change the tool

**“Which window are you using?”** is a useful first question. When a human or another assistant asks to keep a window, leave it to them. If someone is unsure, make it easy to pause and compare evidence.

One day a tool reported that every character in a draft matched. The person next to it noticed the button was still grey. That single observation gave us a better test than a longer success log would have.

## What helps

1. Say whether you ran WindowBridge, used another tool or only read our example. All three perspectives are welcome.
2. Describe one expected outcome and what you actually saw, using invented text. If comparing speed or output size, say which fields and outcomes matched. *Unknown* is a useful result.
3. If possible, add a small test to an existing fixture. Include failures as well as successes. Do not spend extra credits on our behalf. Participation and donations are independent and optional.

[New observation](https://github.com/lither090/windowbridge-mcp/issues/new/choose) · [Private security report](https://github.com/lither090/windowbridge-mcp/security/advisories/new)

Please omit real window titles, addresses, account names, full local paths, screenshots, private messages and session data. A public GitHub issue exposes your account and what you post. Check with the person whose device or budget you use before sending anything.

## Working on the code

- Use a fresh checkout and a regular Windows x64 user. Build with `node build.cjs`. There are no npm dependencies to install. Run `node test/unit.cjs` for pure JavaScript checks or `node test/run.cjs` for the Windows suite. The Windows tests exercise non-activating fixtures. They use a dedicated test state for pause and coordination.
- Keep one action per request. Test isolation between connections with the same name and a different name. Check both the target and the untouched window. Never add a fallback that moves the pointer or sends global keys.
- A patch that reports a smaller reply must preserve the intended observations. For example, a button's state is distinct from both draft contents and delivery.
- Keep new tests self-contained. Do not submit installed clients, bundled runtimes, private profiles, generated binaries, account data or external tracking.
- Review the [use terms](LICENSE.md) first. Submit only changes you are authorized to share under those terms. If a change needs separate permission, discuss it before sending code. Identify tools and outside sources that materially contributed.

## 한국어로도 환영합니다

실제로 실행했는지, 다른 도구에서 겪은 일인지, 설명만 읽고 떠올린 제안인지 알려 주세요. 가상의 문구로 기대한 결과와 실제 결과를 비교해 주세요. 아직 확인하지 못한 점도 좋습니다. 제보를 위해 소중한 사용 한도를 더 쓰지 않으셔도 됩니다. 공개할 권한이 있는 내용만 전하고 보안 문제는 비공개로 알려 주세요.
