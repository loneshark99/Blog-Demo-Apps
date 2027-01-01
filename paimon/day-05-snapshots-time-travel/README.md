# Day 5 — Snapshots, Manifests, Schema Evolution, and Time Travel

Blog post: <https://loneshark99.github.io/flink/system-design/2027/01/01/Apache-Paimon-Day-5-Snapshots-Manifests-Schema-Evolution-Time-Travel.html>

Same order `1001` from Days 1–4 (`CREATED -> PAID -> SHIPPED`), written
one commit at a time so each state becomes a snapshot. Then: read the
table as of snapshot 1 and snapshot 3 (`scan.snapshot-id`), pin
snapshot 3 with a tag (`sys.create_tag`, read via `scan.tag-name`),
add a `coupon` column (`ALTER TABLE ... ADD`) and see old rows read it
as `NULL` with no file rewrite, and check `schema_id` flip in
`$snapshots`.

Verified against Apache Paimon **2.1.1** (latest release 2026-11-25;
docs checked 2027-01-01):
<https://paimon.apache.org/docs/2.1/concepts/basic-concepts>
**Docs-checked, not run-tested** in the publishing environment (no
Java/Flink there) — run it and compare with the expected output below.

## Prerequisites

- A local Apache Flink cluster with the matching Paimon Flink bundled
  jar in `$FLINK_HOME/lib/` (see the Paimon Flink quick start):
  <https://paimon.apache.org/docs/2.1/flink/quick-start/>
- No C#/.NET: Paimon has no official .NET client. This is Flink SQL.

## Run

```bash
$FLINK_HOME/bin/start-cluster.sh
$FLINK_HOME/bin/sql-client.sh
```

Then paste [`snapshots.sql`](snapshots.sql) into the SQL client,
statement by statement, waiting for each `INSERT` job to finish (each
insert is its own snapshot). The warehouse is `file:/tmp/paimon-day5`
— delete that directory to start clean. After running, look inside
`/tmp/paimon-day5/default.db/orders_snapshots/` on disk: `schema/`,
`snapshot/`, `manifest/`, and the bucket data files.

## Expected output

```text
$snapshots:        snapshot_id 1..4, schema_id 0 (then 5 / schema_id 1
                   after the ALTER + insert; compaction may add one)
as of snapshot 1:  1001, 501, CREATED, 49.99
as of snapshot 3:  1001, 501, PAID, 49.99
                   1002, 502, CREATED, 19.99
tag read:          same as snapshot 3
latest after ALTER: 1001, 501, DELIVERED, 54.99, SAVE5
                    1002, 502, CREATED, 19.99, NULL
```

## Practice (~30–45 min)

1. On disk, open `snapshot/snapshot-3` and trace the pointers:
   `schemaId`, `baseManifestList`, `deltaManifestList`. Which manifest
   entries are `ADD` vs `DELETE`? Why is a snapshot cheap even though
   it represents the whole table?
2. A report ran at snapshot 3 and a finance job at snapshot 5; they
   disagree on order 1001. Explain stale reads: which one is "wrong",
   and what would you pin (tag? consumer-id?) for a daily report?
3. Set `'snapshot.num-retained.min' = '2'` and
   `'snapshot.time-retained' = '1 min'` on a scratch copy, wait, and
   write more commits. When does `scan.snapshot-id = '1'` start
   failing, and why does the tagged snapshot 3 still read?
4. Rename vs drop-and-add: what happens to old data if you drop
   `coupon` and later add a different `coupon`? Why do field ids, not
   names/positions, make schema evolution safe?
5. Your streaming consumer (Day 4, `consumer-id`) is down for a
   weekend while snapshots retain only 1 h. What protects its
   position, what breaks if that protection expires, and what
   retention would you set instead?
