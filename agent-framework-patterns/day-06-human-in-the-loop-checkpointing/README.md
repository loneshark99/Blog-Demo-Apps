# Day 6 — Human-in-the-Loop Checkpointing

Blog post: linked from the [series README](../README.md) table (Day 6 row)
once the post is live.

A workflow prepares a vendor payment; moving money needs a human. The
principle: **a human wait is not a thread wait.** The workflow stops at a
`RequestPort`, checkpoints its full state to disk
(`FileSystemJsonCheckpointStore` + `CheckpointManager.CreateJson`), and the
process **exits**. A later process resumes from the checkpoint
(`InProcessExecution.ResumeStreamingAsync`), the pending approval request is
re-emitted as a `RequestInfoEvent`, and only then does the human approve or
reject (`run.SendResponseAsync(request.CreateResponse(decision))`).

No model/API key needed — the steps are plain executors so pause/persist/
resume is deterministic. In production the prepare step is typically an
agent, and a sensitive tool inside an agent is wrapped in
`ApprovalRequiredAIFunction` (the run surfaces a
`ToolApprovalRequestContent` instead of executing the tool).

## Setup

```bash
dotnet run -- start            # pauses at approval, checkpoint on disk, exits
dotnet run -- resume approve   # new process: resumes, pays, updates ledger
# or, after a fresh start:
dotnet run -- resume reject    # new process: resumes, does NOT pay
```

Packages are pinned: `Microsoft.Agents.AI.Workflows` **1.29.0** (verified
against NuGet / Microsoft Learn on 2026-12-31; 1.29.0 is still the latest
stable). Docs-checked, not compile-tested in the authoring environment
(no .NET SDK there).

## Expected output (shape)

```text
$ dotnet run -- start
[start] fresh run: previous checkpoint and ledger cleared.
[checkpoint] saved: <id>
[approval needed] PAY Contoso Supplies $12,450.00 for INV-2042 — Invoice matched PO...
[start] checkpoint is on disk; process exits now. Nothing is kept in memory.
[start] Next: dotnet run -- resume approve   (or: resume reject)
[start] run status: PendingRequests (PendingRequests = paused at approval port)

$ dotnet run -- resume approve
[resume] resuming from checkpoint <id>
[approval needed] PAY Contoso Supplies $12,450.00 for INV-2042 — ...
[output] APPROVED by <you>: payment for INV-2042 sent, ledger updated.
[resume] done; checkpoints cleaned up.
```

## Practice (30–45 min)

1. **Kill it while waiting:** run `start`, then reboot/restart anything you
   like — the approval is on disk, not in memory. Resume and approve. Then
   rename the `payment-approval` port id, try to resume an old checkpoint,
   and write one sentence on why executor/port ids are a persisted schema.
2. **Double-approve:** after a successful approve, hand-edit a checkpoint
   back (or re-run resume against a saved copy) so `execute-payment` runs
   twice. The ledger check must make the second run a no-op. What is the
   idempotency key here, and where would it live in a real payments system?
3. **Expiry:** add a `RequestedAtUtc` to `PaymentRequest` and make resume
   auto-reject approvals older than, say, 7 days. Who should be notified,
   and should expiry be a rejection or a re-request?
