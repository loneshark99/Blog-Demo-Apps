# Day 1 — Why Paimon exists

Blog post: <https://loneshark99.github.io/flink/system-design/2026/12/19/Apache-Paimon-Day-1-Why-Paimon-Exists.html>

One `orders` table, order `1001` updated three times
(`CREATED 49.99 → PAID 49.99 → SHIPPED 54.99`), and a batch read that returns
one logical row per key. That is the whole Day 1 idea: the table — not your
dedup job — knows which version is current.

Verified against Apache Paimon **2.1.1** (docs 2.1, checked 2026-12-19).
**Docs-checked, not run-tested** in the publishing environment (no Java/Flink
there) — run it and compare with the expected output below.

## Prerequisites

- A local Apache Flink cluster (see the Paimon 2.1 Flink quick start for the
  supported Flink versions and jar installation):
  <https://paimon.apache.org/docs/2.1/flink/quick-start/>
- The matching Paimon Flink bundled jar copied into `$FLINK_HOME/lib/`
  (per that quick start's Installation page).
- No C#/.NET: Paimon has no official .NET client. This is Flink SQL.

## Run

```bash
$FLINK_HOME/bin/start-cluster.sh
$FLINK_HOME/bin/sql-client.sh
```

Then paste [`orders.sql`](orders.sql) into the SQL client, statement by statement
(or run it as a script if your SQL client setup supports it). The warehouse is
`file:/tmp/paimon-day1` — delete that directory to start clean.

## Expected output

```text
1001, 501, SHIPPED, 54.99
1002, 502, CREATED, 19.99
```

Plus rows from ``orders$snapshots`` (one commit per insert batch) and
``orders$files`` (data files grouped by bucket and LSM level — exact file
names/sizes vary; that is Day 2 material).

## Practice (~30–45 min)

1. Re-run with `'bucket' = '1'`, then inspect ``orders$files``. What changed,
   what did not? When would 1 bucket hurt?
2. Insert order `1001` again with status `DELIVERED`, amount `54.99`. Predict
   the `SELECT` result before running it. Then check ``orders$snapshots`` —
   how many commits now?
3. Write, in 5 sentences, where the "latest row" logic lives in three designs
   for this same data: (a) Parquet files on HDFS + a nightly dedup job,
   (b) a batch-first table format with periodic MERGE, (c) this Paimon table.
   Name who pays the cost in each: writer, reader, or a background job.
