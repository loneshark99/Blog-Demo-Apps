# Day 4 — Middleware Pipeline

Blog post: [Microsoft Agent Framework Patterns, Day 4: Middleware Pipeline](https://loneshark99.github.io/ai/system-design/2026/12/20/Microsoft-Agent-Framework-Patterns-Day-4-Middleware-Pipeline.html)

A support agent wrapped in an onion of middleware:

1. **Audit** (agent-run, outermost) — logs and times every run, including
   ones the guardrail refuses.
2. **Guardrail** (agent-run) — redacts email addresses before the model
   sees them, and short-circuits banned asks with a refusal and **zero
   model calls**.
3. **Tool policy** (function middleware) — logs and times every tool call;
   written once, applies to tools added later too.

The lesson is **ordering**: the first `Use(...)` is the outermost layer —
in registration order on the way in, reverse on the way out. Logging
inside the guardrail would make refused requests invisible; that one
ordering decision is the difference between an audit log and a blind spot.

Built-ins that slot into the same pipeline: `UseLogging(loggerFactory)`,
`UseOpenTelemetry(sourceName)`, `UseToolApproval(options)`. There is no
`UseContentFiltering()` — content filtering is custom middleware (like
the guardrail here) or a service such as Purview.

## Setup

```bash
export OPENAI_API_KEY=...
export OPENAI_MODEL=gpt-4o-mini  # optional
# export OPENAI_BASE_URL=...     # optional, OpenAI-compatible endpoint
dotnet run
```

Packages are pinned: `Microsoft.Agents.AI.OpenAI` **1.29.0** (verified
against NuGet / Microsoft Learn on 2026-12-20). Docs-checked, not
compile-tested in the authoring environment (no .NET SDK there).

## Expected output (shape — wording/timings vary)

```text
=== Run 1: normal question (email gets redacted) ===
[audit ->] run started, 1 input message(s)
[tool ->] GetOrderStatus
[tool <-] GetOrderStatus in 3 ms
[audit <-] run finished in 812 ms, 214 tokens
Order ORD-1042 has shipped and arrives Thursday.

=== Run 2: banned ask (refused, zero model calls) ===
[audit ->] run started, 1 input message(s)
[guardrail] refused before any model call
[audit <-] run finished in 1 ms, ? tokens
I can't help with that.
```

Notice Run 2 still appears in the audit log (audit is outermost) but
spends no tokens and adds nothing to the session history.

## Practice (30–45 min)

1. **Swap the order**: register the guardrail before the audit layer.
   Run the banned ask. What disappeared from the log, and why is that a
   production incident waiting to happen?
2. **Quota middleware**: add a third agent-run layer that counts runs per
   session and short-circuits after 2 with a polite refusal. Where in
   the onion does it belong — inside or outside the guardrail? Defend it.
3. **Block a tool**: in the function middleware, refuse `GetOrderStatus`
   for order ids not starting with `ORD-` by returning an `error:` string
   *without* calling `next(...)`. Ask about order `XYZ-9` and watch the
   model react to a tool result that never executed.
