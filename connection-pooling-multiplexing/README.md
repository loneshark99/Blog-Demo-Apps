# Connection Pooling vs Multiplexing (simulation)

Companion example for the Technical Babbling post
"Connection Pooling vs Multiplexing: How Can One Connection Be Shared?"

One C# console program, no external packages, two simulations:

- **Part 1 — pooling:** a pool of 2 fake DB connections, 6 concurrent
  callers. Each connection is checked out exclusively (one owner at a
  time), used for query -> full response, then returned clean. Extra
  callers queue on a semaphore — that queue is pool exhaustion in miniature.
- **Part 2 — multiplexing:** one fake TCP wire, 3 concurrent streams.
  Frames interleave on the wire, each tagged with a stream ID (odd IDs,
  like HTTP/2 client-initiated streams); the receiver reassembles each
  stream separately.

## Run

```bash
dotnet run
```

Expected output (ordering varies): in Part 1, at most 2 callers hold a
connection at once and `max simultaneous owners per connection = 1`;
in Part 2, frames from streams 1/3/5 interleave, yet each stream
reassembles to its original payload (`orders`, `users`, `metrics`).

## Practice

1. Set pool size to 1 and watch all 6 callers serialize. That is a
   pool of one — and why session state leaks become deterministic there.
2. Remove the `_wireLock` in Part 2 and add a deliberate mid-frame
   delay: frames can now corrupt each other. The lock models the rule
   "frames are atomic on the wire; streams are not."
3. Add a slow stream (long delay between frames) and observe that in
   Part 2 other streams keep flowing, while in Part 1 a slow query
   holds its connection hostage.

Status: written 2026-12-30, **not compile-tested** in the authoring
environment (no .NET SDK there). Targets net8.0, BCL only.
