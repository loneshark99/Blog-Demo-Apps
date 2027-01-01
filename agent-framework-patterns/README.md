# Microsoft Agent Framework Patterns — Working Examples

Runnable C#/.NET examples for the 10-day Microsoft Agent Framework patterns series on
[Technical Babbling](https://loneshark99.github.io/). One folder per day, published alongside
each blog post. All examples are C# — no Python variants.

| Day | Pattern | Blog post | Example |
|-----|---------|-----------|---------|
| 1 | Single Agent vs Workflow | [Day 1 post](https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-1-Single-Agent-Vs-Workflow.html) | [`day-01-single-agent-vs-workflow/`](day-01-single-agent-vs-workflow/) |
| 2 | Orchestration Patterns | [Day 2 post](https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-2-Orchestration-Patterns.html) | [`day-02-orchestration-patterns/`](day-02-orchestration-patterns/) |
| 3 | Tools as a Contract | [Day 3 post](https://loneshark99.github.io/ai/system-design/2026/12/19/Microsoft-Agent-Framework-Patterns-Day-3-Tools-As-A-Contract.html) | [`day-03-tools-as-a-contract/`](day-03-tools-as-a-contract/) |
| 4 | Middleware Pipeline | [Day 4 post](https://loneshark99.github.io/ai/system-design/2026/12/20/Microsoft-Agent-Framework-Patterns-Day-4-Middleware-Pipeline.html) | [`day-04-middleware-pipeline/`](day-04-middleware-pipeline/) |
| 5 | Session and Context Providers | [Day 5 post](https://loneshark99.github.io/ai/system-design/2026/12/30/Microsoft-Agent-Framework-Patterns-Day-5-Session-And-Context-Providers.html) | [`day-05-session-and-context-providers/`](day-05-session-and-context-providers/) |
| 6 | Human-in-the-Loop Checkpointing | [Day 6 post](https://loneshark99.github.io/ai/system-design/2026/12/31/Microsoft-Agent-Framework-Patterns-Day-6-Human-In-The-Loop-Checkpointing.html) | [`day-06-human-in-the-loop-checkpointing/`](day-06-human-in-the-loop-checkpointing/) |
| 7 | Structured Output | [Day 7 post](https://loneshark99.github.io/ai/system-design/2027/01/01/Microsoft-Agent-Framework-Patterns-Day-7-Structured-Output.html) | [`day-07-structured-output/`](day-07-structured-output/) |
| 8 | Evaluation Gates | _coming_ | _coming_ |
| 9 | Observability | _coming_ | _coming_ |
| 10 | MCP and A2A | _coming_ | _coming_ |

Standalone examples (outside the day numbering):

- [`human-approval-checkpointing/`](human-approval-checkpointing/) — human-in-the-loop
  approval + checkpoint pause/persist/resume across process restarts (Guide Part 3
  material; no API key needed).

## Prerequisites

- .NET SDK 8 or later
- An OpenAI API key (or an OpenAI-compatible endpoint)

Each day's folder has its own README with setup, run instructions, and expected output.

## Conventions

- Packages are pinned (`Microsoft.Agents.AI.*` 1.29.0) so examples reproduce; upgrade deliberately.
- Keys come from environment variables only — never commit a key.
