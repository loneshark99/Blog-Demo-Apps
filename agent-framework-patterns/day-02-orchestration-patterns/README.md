# Day 2 — Orchestration Patterns (one end-to-end scenario)

Blog post: [Microsoft Agent Framework Patterns, Day 2: Orchestration Patterns](https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-2-Orchestration-Patterns.html)

One customer message ("checkout timed out, two EUR 89 amounts, refund me, is
my order coming?") is handled by a main orchestrator agent delegating to three
sub-agents — billing, technical, policy — then combining their answers into
one reply. The console prints each task brief the orchestrator constructs, so
you can see exactly what context each sub-agent gets (the brief only, in a
fresh `AgentSession`) and what it never sees (the orchestrator's session,
sibling briefs/results, internal account notes).

## Setup

- .NET SDK 8 or later
- An OpenAI API key (or an OpenAI-compatible endpoint via `OPENAI_BASE_URL`)

Packages are pinned: `Microsoft.Agents.AI.OpenAI` and
`Microsoft.Agents.AI.Workflows` **1.29.0** (verified latest on NuGet,
Dec 18, 2026).

```bash
export OPENAI_API_KEY=sk-...
# optional: export OPENAI_MODEL=gpt-4o-mini
# optional: export OPENAI_BASE_URL=https://your-endpoint/v1
dotnet run
```

From scratch instead:

```bash
dotnet new console -n Day2OrchestrationPatterns
cd Day2OrchestrationPatterns
dotnet add package Microsoft.Agents.AI.OpenAI --version 1.29.0
dotnet add package Microsoft.Agents.AI.Workflows --version 1.29.0
# replace Program.cs with this folder's Program.cs, then:
dotnet run
```

## Expected output (shape — wording varies by model)

```text
=== Orchestrator run: delegate x3, then combine ===

--- delegating to billing-agent ---
    task brief (the sub-agent's whole context): Order ORD-1042: customer sees two EUR 89 amounts after a checkout timeout. What was captured vs only held?
--- billing-agent done ---
- Captured: EUR 89.00 once. Second EUR 89.00 is an authorization hold, not a charge...

--- delegating to technical-agent ---
    task brief ...: EU checkout timeout ~09:50, order ORD-1042. What broke, is it resolved, does the order exist?
--- technical-agent done ---
- Payment-gateway timeouts 09:40-10:15 CET, resolved. Order ORD-1042 exists...

--- delegating to policy-agent ---
    task brief ...: Keyword 'duplicate-charge': what may we promise about a refund today?
--- policy-agent done ---
- Do not promise a refund for a hold; explain 3-5 business day auto-release...

=== Final combined reply ===
You were not charged twice... your order is confirmed and coming...
```

Check three things in your run: (1) each brief is self-contained and contains
no email/internal notes, (2) no sub-agent mentions another sub-agent's facts,
(3) the final reply promises only what the policy agent allowed.

## Practice (30–45 min)

1. Break isolation on purpose: pass the orchestrator's full session history
   into one brief and watch the sub-agent start answering other specialists'
   questions. Revert.
2. Add a fourth sub-agent (shipping) with its own tool; update only the
   orchestrator instructions and tool list.
3. Make the billing tool return a duplicate *capture* instead of a hold and
   confirm the final reply flips to an immediate-refund promise — the policy
   brief is what carries that decision, not the orchestrator's opinion.

Note: this example was docs-checked against Microsoft.Agents.AI 1.29.0 but
not compile-tested in the publishing environment (no .NET SDK there). If a
name does not compile for you, check it against the 1.29.0 API before
assuming the pattern is wrong — and say so in the practice notes.
