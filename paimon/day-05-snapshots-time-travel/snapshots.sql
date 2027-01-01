-- Apache Paimon Day 5: Snapshots, manifests, schema evolution, time travel
-- Same order 1001: CREATED -> PAID -> SHIPPED, one INSERT (snapshot) at a
-- time, then read the table AS OF each snapshot, tag one snapshot, evolve
-- the schema, and see what expiration would take away.
-- Verified against Apache Paimon 2.1.1 (latest release 2026-11-25; docs
-- checked 2027-01-01):
--   scan.snapshot-id / scan.tag-name (Flink dynamic options),
--   CALL sys.create_tag, ALTER TABLE ... ADD (col type),
--   snapshot.time-retained (default 1 h), snapshot.num-retained.min (10)
-- Run in the Flink SQL client with the matching Paimon Flink jar in $FLINK_HOME/lib.
-- NOTE: docs-checked, not run-tested in the publishing environment (no Java/Flink there).
-- Wait for each INSERT job to finish before the next statement: each INSERT
-- is its own commit, and each commit publishes a new snapshot.

SET 'execution.runtime-mode' = 'batch';
SET 'table.dml-sync' = 'true';
SET 'sql-client.execution.result-mode' = 'tableau';
SET 'table.exec.sink.upsert-materialize' = 'NONE';

CREATE CATALOG paimon_cat WITH (
    'type' = 'paimon',
    'warehouse' = 'file:/tmp/paimon-day5'
);

USE CATALOG paimon_cat;
USE `default`;

-- ---------------------------------------------------------------------
-- 1) Three commits, three snapshots. Snapshot ids start at 1 and are
--    continuous. A snapshot is not a copy of the data: it is a small
--    JSON file pointing at a schema version and at manifest lists
--    (base + delta), whose manifests record ADD/DELETE of data files.
-- ---------------------------------------------------------------------
DROP TABLE IF EXISTS orders_snapshots;

CREATE TABLE orders_snapshots (
    order_id    BIGINT,
    customer_id BIGINT,
    status      STRING,
    amount      DECIMAL(12, 2),
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '1'
    -- Retention defaults, spelled out so you can experiment in Practice:
    -- 'snapshot.time-retained' = '1 h',
    -- 'snapshot.num-retained.min' = '10'
);

INSERT INTO orders_snapshots VALUES (1001, 501, 'CREATED', 49.99);  -- snapshot 1
INSERT INTO orders_snapshots VALUES (1002, 502, 'CREATED', 19.99);  -- snapshot 2
INSERT INTO orders_snapshots VALUES (1001, 501, 'PAID',    49.99);  -- snapshot 3
INSERT INTO orders_snapshots VALUES (1001, 501, 'SHIPPED', 54.99);  -- snapshot 4

-- The snapshot history itself, via the $snapshots system table.
SELECT snapshot_id, schema_id, commit_kind, commit_time
FROM `orders_snapshots$snapshots`
ORDER BY snapshot_id;
-- Expected: snapshot_id 1..4 (a compaction commit may add an extra one),
-- schema_id 0 for all four so far.

-- Which data files are live in the LATEST snapshot?
SELECT file_path, file_format, record_count, level
FROM `orders_snapshots$files`;
-- Expected: several small files for bucket 0 holding the versions of
-- 1001/1002 across levels; record_count summed exceeds 2 because old
-- versions still exist physically until compaction + expiration.

-- ---------------------------------------------------------------------
-- 2) Time travel: read the table AS OF an old snapshot.
--    This returns the whole table at that version, not just the delta.
-- ---------------------------------------------------------------------
SELECT order_id, customer_id, status, amount
FROM orders_snapshots /*+ OPTIONS('scan.snapshot-id' = '1') */
ORDER BY order_id;
-- Expected: only 1001, 501, CREATED, 49.99

SELECT order_id, customer_id, status, amount
FROM orders_snapshots /*+ OPTIONS('scan.snapshot-id' = '3') */
ORDER BY order_id;
-- Expected: 1001 PAID 49.99, 1002 CREATED 19.99
-- (SHIPPED / 54.99 has not happened yet at snapshot 3.)

SELECT order_id, customer_id, status, amount
FROM orders_snapshots ORDER BY order_id;
-- Expected (latest): 1001 SHIPPED 54.99, 1002 CREATED 19.99

-- ---------------------------------------------------------------------
-- 3) Tag a snapshot you must keep. Snapshots expire (default: keep at
--    least 10, retain about 1 h); a tag pins its snapshot's manifests
--    and data files past expiration. Tag names are labels, e.g. a date.
-- ---------------------------------------------------------------------
CALL sys.create_tag(`table` => 'default.orders_snapshots',
                    tag => 'before-shipping-fix',
                    snapshot_id => CAST(3 AS BIGINT));

SELECT order_id, customer_id, status, amount
FROM orders_snapshots /*+ OPTIONS('scan.tag-name' = 'before-shipping-fix') */
ORDER BY order_id;
-- Expected: same as snapshot 3 above, even after snapshot 3 itself
-- would have expired.

-- ---------------------------------------------------------------------
-- 4) Schema evolution: add a column. This creates schema-1; existing
--    data files were written under schema-0 and are NOT rewritten.
--    Readers map fields by field id, so old rows read coupon as NULL.
--    Primary keys and partition keys cannot be changed this way.
-- ---------------------------------------------------------------------
ALTER TABLE orders_snapshots ADD (coupon STRING);

INSERT INTO orders_snapshots VALUES (1001, 501, 'DELIVERED', 54.99, 'SAVE5');
-- snapshot 5, schema_id 1

SELECT order_id, customer_id, status, amount, coupon
FROM orders_snapshots ORDER BY order_id;
-- Expected:
-- 1001, 501, DELIVERED, 54.99, SAVE5
-- 1002, 502, CREATED,   19.99, NULL   <- written before coupon existed

SELECT snapshot_id, schema_id, commit_kind
FROM `orders_snapshots$snapshots`
ORDER BY snapshot_id;
-- Expected: schema_id flips 0 -> 1 at the last snapshot.

-- Time travel still works across the schema change: snapshot 3 has no
-- coupon column in its schema, so select only the original columns.
SELECT order_id, status, amount
FROM orders_snapshots /*+ OPTIONS('scan.snapshot-id' = '3') */
ORDER BY order_id;
-- Expected: 1001 PAID 49.99, 1002 CREATED 19.99

-- ---------------------------------------------------------------------
-- 5) Expiration is the other half of time travel (do NOT run blindly on
--    a real table): once a snapshot expires, files only it referenced
--    are physically deleted, and scan.snapshot-id for it fails.
--    Streaming consumers protect their position with consumer-id (Day 4);
--    batch/audit readers protect theirs with tags.
-- ---------------------------------------------------------------------
-- ALTER TABLE orders_snapshots SET (
--     'snapshot.time-retained' = '7 d',
--     'snapshot.num-retained.min' = '100'
-- );
