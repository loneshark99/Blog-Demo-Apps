# Day 2 — How data is stored

Blog post: <https://loneshark99.github.io/flink/system-design/2026/12/20/Apache-Paimon-Day-2-How-Data-Is-Stored.html>

Same `orders` data as Day 1, but now look underneath: one fixed bucket,
one LSM tree, versions of order `1001` as physical records in sorted
files, then `orders$files` / `orders$snapshots` before and after a
forced compaction (`CALL sys.compact(...)`).

Verified against Apache Paimon **2.1.1** (docs 2.1 + master, checked
2026-12-20). **Docs-checked, not run-tested** in the publishing
environment (no Java/Flink there) — run it and compare with the
expected output below.

## Prerequisites

- A local Apache Flink cluster with the matching Paimon Flink bundled
  jar in `$FLINK_HOME/lib/` (see the Paimon 2.1 Flink quick start):
  <https://paimon.apache.org/docs/2.1/flink/quick-start/>
- No C#/.NET: Paimon has no official .NET client. This is Flink SQL.

## Run

```bash
$FLINK_HOME/bin/start-cluster.sh
$FLINK_HOME/bin/sql-client.sh
```

Then paste [`storage.sql`](storage.sql) into the SQL client, statement
by statement. The warehouse is `file:/tmp/paimon-day2` — delete that
directory to start clean. Afterwards, walk it:

```bash
find /tmp/paimon-day2 -type f | sort
```

You should see `schema/`, `snapshot/`, `manifest/`, and
`bucket-0/data-*.parquet` under `default.db/orders/` (exact names and
counts vary with flush/compaction timing).

## Expected output

Logical rows, before and after compaction — identical:

```text
1001, 501, SHIPPED, 54.99
1002, 502, CREATED, 19.99
```

Plus:

- `orders$snapshots`: one row per commit, with `commit_kind`
  (append vs compact) and record counts.
- `orders$files` before compaction: live data file(s) in bucket 0,
  with LSM `level` and physical `record_count` (versions included, so
  it can exceed 2). Level-0 files are each their own sorted run.
- `orders$files` after `CALL sys.compact('default.orders')`: a
  compacted file set, typically at a higher level. Compaction may
  replace files or promote a file's level via metadata; it need not
  rewrite every file.

Exact file counts are **not** promised: flush/compaction timing
decides them. The logical result and the before/after direction are
the point.

## Practice (~30–45 min)

1. Run `storage.sql`. Before the `CALL sys.compact`, write down from
   `orders$files`: how many live files, which levels, and the sum of
   `record_count`. Why can that sum exceed the 2 logical rows? Repeat
   after compaction. What changed, what must never change?
2. Re-run from a clean warehouse with `'bucket' = '4'`. Which buckets
   hold files now? Did the `SELECT` result change? Explain using
   `hash(order_id) -> bucket`, and when 1 bucket vs 4 buckets hurts.
3. Insert `1001, 501, 'DELIVERED', 54.99` as a separate statement.
   Predict, before running: logical result, new snapshot row
   (`commit_kind`?), and whether a new file appears in `$files` or an
   old file is edited in place. Check yourself. (Hint: data files are
   immutable; updates are new versions merged at read/compaction.)
4. In 5 sentences, map Paimon to RocksDB: write buffer / memtable,
   flush, sorted runs / levels, compaction — and name two places the
   analogy breaks (where files live; what makes a write visible).
