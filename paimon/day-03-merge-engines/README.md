# Day 3 — Primary-key tables and merge engines

Blog post: _link added after the Day 3 post is verified live._

Same order `1001` from Days 1–2, fed to four primary-key tables that
differ only in `'merge-engine'`: `deduplicate` (default, with
`'sequence.field'` so a late `PAID` cannot overwrite `SHIPPED`),
`partial-update` (null = "no opinion", three systems own different
columns), `aggregation` (inputs are contributions: `sum`/`max`), and
`first-row` (first received wins, later versions ignored).

Verified against Apache Paimon **2.1.1** (docs master, checked
2026-12-30): <https://paimon.apache.org/docs/master/primary-key-table/merge-engine/partial-update/>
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

Then paste [`merge-engines.sql`](merge-engines.sql) into the SQL client,
statement by statement, waiting for each `INSERT` job to finish. The
warehouse is `file:/tmp/paimon-day3` — delete that directory to start
clean.

## Expected output

```text
orders_dedup:  1001, 501, SHIPPED, 54.99, 3   (version 3 beats late version 2)
               1002, 502, CREATED, 19.99, 1
orders_wide:   1001, 501, PAID, 54.99, UPS     (nulls keep stored values)
orders_agg:    1001, 4, 54.99, SHIPPED        (items 1+1+2, amount max)
orders_first:  1001, 501, CREATED, 49.99      (later versions ignored)
```

## Practice (~30–45 min)

1. Predict, then run: in `orders_dedup`, insert
   `(1001, 501, 'DELIVERED', 54.99, 2)`. Does `DELIVERED` win? Why not?
   Now insert it with version `4`. What changed — arrival order or
   sequence order?
2. In `orders_wide`, try to clear `carrier` back to null with a plain
   partial update. What happens, and why is that by design? (Fix:
   sequence groups — see the blog post.)
3. Re-run the last `orders_agg` insert. What is `items` now? Explain
   why `aggregation` + `sum` makes replay/duplicates a correctness
   issue, not just wasted work. What would you change upstream?
4. Swap the insert order in `orders_first` so `SHIPPED` arrives first.
   What is retained? State the rule precisely: first by what clock?
5. Pick the engine for each, one sentence each: (a) CDC replica of a
   Postgres `orders` table, (b) wide user profile assembled from three
   streams, (c) per-product units-sold counter, (d) first-login-per-day
   dedup. Name the gotcha you would check before shipping each.
