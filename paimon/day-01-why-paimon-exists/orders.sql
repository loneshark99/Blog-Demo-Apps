-- Apache Paimon Day 1: Why Paimon exists
-- Same orders data, three updates to order 1001, one logical row out.
-- Verified against Apache Paimon 2.1.1 / docs 2.1 (2026-12-19).
-- Run in the Flink SQL client with the matching Paimon Flink jar in $FLINK_HOME/lib.
-- NOTE: docs-checked, not run-tested in the publishing environment (no Java/Flink there).

SET 'execution.runtime-mode' = 'batch';
SET 'table.dml-sync' = 'true';
SET 'sql-client.execution.result-mode' = 'tableau';

CREATE CATALOG paimon_cat WITH (
    'type' = 'paimon',
    'warehouse' = 'file:/tmp/paimon-day1'
);

USE CATALOG paimon_cat;
USE `default`;

-- Primary-key table: one logical row per order_id.
-- 'bucket' = '4' = four fixed buckets; each bucket has its own LSM tree.
-- Default merge engine is deduplicate: latest version of a key wins.
DROP TABLE IF EXISTS orders;

CREATE TABLE orders (
    order_id    BIGINT,
    customer_id BIGINT,
    status      STRING,
    amount      DECIMAL(12, 2),
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '4'
);

-- The same order, three times. On plain HDFS these are just three rows in files;
-- somebody's dedup job has to decide which one is current. Here the table knows.
INSERT INTO orders VALUES (1001, 501, 'CREATED', 49.99);
INSERT INTO orders VALUES (1002, 502, 'CREATED', 19.99);
INSERT INTO orders VALUES (1001, 501, 'PAID',    49.99);
INSERT INTO orders VALUES (1001, 501, 'SHIPPED', 54.99);

-- Batch read: one logical row per key, latest version.
SELECT * FROM orders ORDER BY order_id;
-- Expected:
-- 1001, 501, SHIPPED, 54.99
-- 1002, 502, CREATED, 19.99

-- Look under the hood (system tables; Day 2 goes deep):
SELECT snapshot_id, commit_kind, commit_time FROM `orders$snapshots`;
SELECT bucket, file_path, file_size_in_bytes, level FROM `orders$files`;
