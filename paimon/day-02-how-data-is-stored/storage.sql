-- Apache Paimon Day 2: How data is stored
-- Buckets, one LSM tree per bucket, memtable flush, levels, compaction,
-- and reading the layout back with $files / $snapshots.
-- Verified against Apache Paimon 2.1.1 / docs 2.1 + master (2026-12-20).
-- Run in the Flink SQL client with the matching Paimon Flink jar in $FLINK_HOME/lib.
-- NOTE: docs-checked, not run-tested in the publishing environment (no Java/Flink there).

SET 'execution.runtime-mode' = 'batch';
SET 'table.dml-sync' = 'true';
SET 'sql-client.execution.result-mode' = 'tableau';

CREATE CATALOG paimon_cat WITH (
    'type' = 'paimon',
    'warehouse' = 'file:/tmp/paimon-day2'
);

USE CATALOG paimon_cat;
USE `default`;

-- One fixed bucket on purpose: every version of order 1001 lands in the
-- SAME LSM tree, so $files is easy to read. This is a microscope, not a
-- production sizing choice. Parquet is Paimon's default file format;
-- it is spelled out here so you can see the knob ('file.format').
DROP TABLE IF EXISTS orders;

CREATE TABLE orders (
    order_id    BIGINT,
    customer_id BIGINT,
    status      STRING,
    amount      DECIMAL(12, 2),
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '1',
    'file.format' = 'parquet'
);

-- Same data as Day 1. Each INSERT is its own batch commit, so each one
-- buffers in the writer, flushes sorted data file(s), and publishes a
-- snapshot. Exact file counts can vary: flush and compaction timing
-- decide how many physical files you see, not the logical result.
INSERT INTO orders VALUES (1001, 501, 'CREATED', 49.99);
INSERT INTO orders VALUES (1002, 502, 'CREATED', 19.99);
INSERT INTO orders VALUES (1001, 501, 'PAID',    49.99);
INSERT INTO orders VALUES (1001, 501, 'SHIPPED', 54.99);

-- Logical rows: one per key, latest version (default deduplicate engine).
SELECT * FROM orders ORDER BY order_id;
-- Expected:
-- 1001, 501, SHIPPED, 54.99
-- 1002, 502, CREATED, 19.99

-- Physical truth #1: commits. One snapshot per successful commit
-- (plus possibly compaction commits). commit_kind tells you what kind.
SELECT snapshot_id, schema_id, commit_kind, commit_time,
       total_record_count, delta_record_count
FROM `orders$snapshots`
ORDER BY snapshot_id;

-- Physical truth #2: live files in the latest snapshot.
-- Read it as: which bucket, which LSM level, how many PHYSICAL records
-- (versions included -- record_count can exceed the logical row count).
-- Level 0 files are each their own sorted run; higher levels are runs
-- of non-overlapping files produced by compaction.
SELECT `partition`, bucket, file_path, level, record_count, file_size_in_bytes
FROM `orders$files`
ORDER BY bucket, level, file_path;

-- Force a full compaction of the table, then look again.
-- Logical result must not change; the file set / levels should.
CALL sys.compact('default.orders');

SELECT * FROM orders ORDER BY order_id;

SELECT snapshot_id, commit_kind, commit_time
FROM `orders$snapshots`
ORDER BY snapshot_id;

SELECT `partition`, bucket, file_path, level, record_count, file_size_in_bytes
FROM `orders$files`
ORDER BY bucket, level, file_path;

-- On disk (warehouse = file:/tmp/paimon-day2), simplified:
--   default.db/orders/
--     schema/schema-0
--     snapshot/snapshot-<id>          (+ EARLIEST / LATEST hints)
--     manifest/manifest-list-...      manifest-<uuid>
--     bucket-0/data-<uuid>.parquet    (+ index/ when indexes exist)
-- A partitioned table inserts dt=YYYYMMDD/ between table and bucket-0.
-- Readers resolve files through snapshot -> manifest list -> manifests,
-- they do not just list the bucket directory.
