# Day 3 — Tools as a Contract

Blog post: [Microsoft Agent Framework Patterns, Day 3: Tools as a Contract](https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-3-Tools-As-A-Contract.html)

A support agent with one free read tool (`GetPaymentStatus`) and one
approval-gated write tool (`IssueRefund`, wrapped in
`ApprovalRequiredAIFunction`). The point: the model only ever sees the
contract — name, `[Description]` text, parameter types/schema, and the
strings your tool returns — so that is where correctness has to live.

Contract features to notice in `Program.cs`:

- Descriptions state when to call, what form arguments take, what the
  return means, and what `not_found` / `error:` results require.
- Validation inside the tool returns recoverable `error:` strings instead
  of throwing or silently doing the wrong thing.
- The write tool takes an **idempotency key**; a retried call returns
  `already_processed` instead of refunding twice.
- There is deliberately **no** delete/cancel tool. Least privilege is a
  contract decision: a tool the agent doesn't have can't be misused.
- Approval shows the human the exact tool name + arguments
  (`ToolApprovalRequestContent.ToolCall`) before anything executes, and
  the answer goes back in the **same `AgentSession`**.

## Setup

```bash
export OPENAI_API_KEY=...        # required
export OPENAI_MODEL=gpt-4o-mini  # optional
# export OPENAI_BASE_URL=...     # optional, OpenAI-compatible endpoint
dotnet run
```

Packages are pinned: `Microsoft.Agents.AI.OpenAI` **1.29.0** (verified
against NuGet / Microsoft Learn on 2026-12-19). Docs-checked, not
compile-tested in the authoring environment (no .NET SDK there) — if a
name has moved in a newer release, the blog post's rename notes are the
place to check first.

## Expected output (shape — wording varies by model)

```text
Approval required: IssueRefund
    orderId = ORD-1042
    amountEur = 89
    reason = damaged_item
    idempotencyKey = refund-ORD-1042-1
Approve this exact call? [y/N] y
    [tool] IssueRefund executed: ORD-1042, EUR 89, damaged_item, key=refund-ORD-1042-1

I've issued a full refund of EUR 89 for order ORD-1042 (refund RF-7781)...
```

Try answering `N`: nothing executes, and the agent must explain that
instead of claiming the refund happened.

## Practice (30–45 min)

1. Break the contract on purpose: delete the `[Description]` attributes
   and rename parameters to `a`, `b`, `c`, `d`. Run 3 times. Note which
   mistakes the model now makes — that list is what descriptions buy you.
2. Add a second write tool `CancelOrder` **without** approval, then ask
   the agent something ambiguous ("just sort out ORD-1042"). Observe,
   then wrap it in `ApprovalRequiredAIFunction` and repeat.
3. Make the model retry: after a successful refund, ask it to "make sure
   it went through, try again". Verify the idempotency key prevents a
   second refund — and what happens if the model invents a new key.
