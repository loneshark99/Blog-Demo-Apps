# Day 5 — Session and Context Providers

Blog post: [Microsoft Agent Framework Patterns, Day 5: Session and Context Providers](https://loneshark99.github.io/ai/system-design/2026/12/21/Microsoft-Agent-Framework-Patterns-Day-5-Session-And-Context-Providers.html)

The agent is stateless; the `AgentSession` holds everything a conversation
accumulates. Two providers plug into it:

1. **`ChatHistoryProvider`** (built-in `InMemoryChatHistoryProvider`, capped
   by a `MessageCountingChatReducer(20)`) — short-term memory, the
   transcript itself.
2. **`AIContextProvider`** (custom `UserProfileProvider`) — everything else:
   `ProvideAIContextAsync` injects known facts as instructions *before* each
   run, `StoreAIContextAsync` extracts new facts *after* each run.

The demo teaches session A a name and a preference, serializes the session
to JSON and restores it (the conversation survives a "restart"), then opens
a fresh session B which must know **nothing** — isolation is the point.

The rule that matters: one provider instance is shared across **all**
sessions, so per-user state must live in the session
(`ProviderSessionState<T>`), never in provider fields. State in fields is a
cross-user data leak.

## Setup

```bash
export OPENAI_API_KEY=...
export OPENAI_MODEL=gpt-4o-mini  # optional
# export OPENAI_BASE_URL=...     # optional, OpenAI-compatible endpoint
dotnet run
```

Packages are pinned: `Microsoft.Agents.AI.OpenAI` **1.29.0** (verified
against NuGet / Microsoft Learn on 2026-12-25; 1.29.0 is still the latest
stable). Docs-checked, not compile-tested in the authoring environment
(no .NET SDK there).

## Expected output (shape — wording varies)

```text
=== Session A, run 1: introduce yourself ===
[provider ->] injecting: You do not know the user's name yet.
[provider <-] remembered: name=Yash, preference=short answers
Hi Yash! Noted — I'll keep answers short.

=== Session A, run 2: does it remember? ===
[provider ->] injecting: The user's name is Yash. Address them by name. They prefer short answers.
You're Yash, and you prefer short answers.

[history] session A holds 4 message(s)

=== Restored session: same conversation, new object ===
[provider ->] injecting: The user's name is Yash. Address them by name. They prefer short answers.
You're Yash.

=== Session B (fresh): must NOT know the name ===
[provider ->] injecting: You do not know the user's name yet.
I don't know your name yet — what should I call you?
```

## Practice (30–45 min)

1. **Break isolation on purpose**: move `Name` into a plain field on
   `UserProfileProvider` instead of `ProviderSessionState`. Run session B.
   Watch it greet Yash — then explain in one sentence why that is a
   security bug in a multi-user service, and revert.
2. **Instructions vs Messages**: return the profile as a `ChatMessage` in
   `AIContext.Messages` instead of `Instructions`. Run three turns and
   print the history count each time. What is piling up, and what does it
   cost per run?
3. **Persist to disk**: write the serialized session JSON to a file, exit,
   and add a second mode that restores from the file on startup. You now
   have the skeleton of session storage — what would you key it by in a
   real service, and who is allowed to resume whose session?
