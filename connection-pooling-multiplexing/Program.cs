// Connection pooling vs multiplexing, simulated in one file.
//
// Part 1 (pooling): a pool of 2 fake DB connections, 6 concurrent callers.
//   Each connection is checked out EXCLUSIVELY: one owner at a time,
//   query -> full response -> return clean. Callers queue when pool is empty.
// Part 2 (multiplexing): ONE fake TCP connection, 3 concurrent streams.
//   Frames from different streams interleave on the wire, each tagged with
//   a stream ID; the receiver reassembles per-stream. Nobody waits for a
//   whole response before another stream's frames can flow.
//
// No external packages. Run: dotnet run
using System.Collections.Concurrent;

Console.WriteLine("=== Part 1: connection POOLING (exclusive checkout) ===");
var pool = new FakeConnectionPool(size: 2);
var poolTasks = Enumerable.Range(1, 6).Select(async caller =>
{
    await using var lease = await pool.BorrowAsync();
    Console.WriteLine($"caller {caller}: borrowed connection {lease.ConnectionId}");
    string result = await lease.QueryAsync($"SELECT caller_{caller}");
    Console.WriteLine($"caller {caller}: got '{result}' on connection {lease.ConnectionId}, returning it");
}).ToArray();
await Task.WhenAll(poolTasks);
Console.WriteLine($"pool stats: max simultaneous owners per connection = {pool.MaxOwnersObserved} (must be 1)");
Console.WriteLine();

Console.WriteLine("=== Part 2: MULTIPLEXING (one connection, tagged streams) ===");
var wire = new MultiplexedWire();
var streams = new[] { "orders", "users", "metrics" };
var muxTasks = streams.Select((name, i) => wire.SendStreamAsync(streamId: (i + 1) * 2 - 1, payload: name)).ToArray();
await Task.WhenAll(muxTasks);
foreach (var (streamId, message) in wire.Reassembled.OrderBy(kv => kv.Key))
    Console.WriteLine($"stream {streamId}: reassembled '{message}'");
Console.WriteLine("Frames interleaved on one wire; stream IDs kept them apart.");

// ---------- Part 1 machinery ----------
sealed class FakeConnectionPool
{
    private readonly SemaphoreSlim _slots;
    private readonly ConcurrentQueue<int> _idle = new();
    private readonly ConcurrentDictionary<int, int> _owners = new();
    public int MaxOwnersObserved { get; private set; }

    public FakeConnectionPool(int size)
    {
        _slots = new SemaphoreSlim(size, size);
        for (int id = 1; id <= size; id++) _idle.Enqueue(id);
    }

    public async Task<Lease> BorrowAsync()
    {
        await _slots.WaitAsync();               // queue here when pool is empty
        _idle.TryDequeue(out int id);
        int owners = _owners.AddOrUpdate(id, 1, (_, n) => n + 1);
        MaxOwnersObserved = Math.Max(MaxOwnersObserved, owners);
        return new Lease(this, id);
    }

    private void Return(int id)
    {
        _owners.AddOrUpdate(id, 0, (_, n) => n - 1);
        _idle.Enqueue(id);                      // returned clean, ready for next borrower
        _slots.Release();
    }

    public sealed class Lease(FakeConnectionPool pool, int connectionId) : IAsyncDisposable
    {
        public int ConnectionId { get; } = connectionId;

        public async Task<string> QueryAsync(string sql)
        {
            await Task.Delay(Random.Shared.Next(50, 200)); // wire + server time
            return $"rows for [{sql}]";
        }

        public ValueTask DisposeAsync()
        {
            pool.Return(ConnectionId);
            return ValueTask.CompletedTask;
        }
    }
}

// ---------- Part 2 machinery ----------
sealed class MultiplexedWire
{
    private readonly SemaphoreSlim _wireLock = new(1, 1); // one frame at a time ON THE WIRE
    private readonly ConcurrentDictionary<int, List<string>> _buffers = new();
    public IReadOnlyDictionary<int, string> Reassembled =>
        _buffers.ToDictionary(kv => kv.Key, kv => string.Concat(kv.Value));

    public async Task SendStreamAsync(int streamId, string payload)
    {
        // Split the message into 2-char frames, like HTTP/2 DATA frames.
        for (int i = 0; i < payload.Length; i += 2)
        {
            string chunk = payload.Substring(i, Math.Min(2, payload.Length - i));
            await _wireLock.WaitAsync();
            try
            {
                Console.WriteLine($"  wire frame: stream={streamId} data='{chunk}'");
                _buffers.GetOrAdd(streamId, _ => new List<string>()).Add(chunk);
            }
            finally { _wireLock.Release(); }
            await Task.Delay(Random.Shared.Next(10, 60)); // let other streams interleave
        }
    }
}
