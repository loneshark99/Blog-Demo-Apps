# Day 1: Single Agent vs Workflow

Working example for [Microsoft Agent Framework Patterns, Day 1: Single Agent vs Workflow](https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-1-Single-Agent-Vs-Workflow.html).

One program, two shapes of the same job — triaging a support ticket:

- **Part A — single agent:** one `AIAgent` with instructions and a `LookupRunbook` tool.
  The model decides to call the tool and writes Severity / Summary / Next action.
- **Part B — sequential workflow:** an extractor agent feeds a reviewer agent via
  `AgentWorkflowBuilder.BuildSequential(...)`, wrapped back into an `AIAgent` with
  `workflow.AsAIAgent(...)`. The review step is structural — it cannot be skipped.

## Setup

Requires the .NET SDK 8 or later and an OpenAI API key.

```bash
cd day-01-single-agent-vs-workflow
export OPENAI_API_KEY="sk-..."          # required
export OPENAI_MODEL="gpt-4o-mini"       # optional; this is the default
# export OPENAI_BASE_URL="https://..."  # optional; OpenAI-compatible endpoint
```

Windows PowerShell: `$env:OPENAI_API_KEY="sk-..."`

Packages are pinned in the `.csproj`: `Microsoft.Agents.AI.OpenAI` and
`Microsoft.Agents.AI.Workflows`, both 1.29.0. APIs verified against 1.29.0:
`AsAIAgent(...)` (not the preview-era `CreateAIAgent`), `AgentSession` via
`await agent.CreateSessionAsync()` (not `AgentThread`/`GetNewThread()`),
`AgentWorkflowBuilder.BuildSequential(name, agents)`, `workflow.AsAIAgent(...)`.

> Azure OpenAI instead? Build an `AzureOpenAIClient` with your endpoint and credential,
> call `GetChatClient(deploymentName)`, and the `AsAIAgent(...)` calls stay the same shape.

## Run

```bash
dotnet run
```

## Expected output

Exact wording is model-dependent; the shape should look like:

```text
=== Single agent ===
Severity: P1
Summary: EU customers cannot complete checkout; payment page times out since 09:40, ~40 reports.
Next action: Check the payment-gateway error rate; page payments on-call if checkout failures exceed 2% for 5 minutes.

=== Sequential workflow ===
[extractor] Affected area: payments/checkout (EU). Start: ~09:40. Impact: checkout
timeouts, ~40 reports. Evidence: "customers in the EU cannot complete checkout" ...
[reviewer] Severity: P1 — revenue path down for a whole region with growing reports.
Ungrounded claims: none
```

## Practice

1. Run it on the checkout ticket, then on two tickets you invent (try an auth ticket
   so the other runbook branch fires).
2. Compare the two parts: model calls, latency, and what the reviewer catches that
   the single agent could have skipped.
3. Break it on purpose: make the extractor also assign severity, and watch how the
   reviewer anchors on it instead of judging independently.
4. Say the model answer aloud in five sentences: start with one agent, name the pain
   that forces a split, split along that seam, and name the cost you just paid.
