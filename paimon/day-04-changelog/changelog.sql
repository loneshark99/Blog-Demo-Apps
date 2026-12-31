-- Apache Paimon Day 4: Changelog
-- Same order 1001: CREATED -> PAID -> SHIPPED, then read the changes back
-- as a complete changelog (+I / -U / +U) through the $audit_log system table.
-- Verified against Apache Paimon 2.1.1 (latest release 2026-11-25; docs
-- checked 2026-12-31):
--   'changelog-producer' = 'lookup', $audit_log rowkind (+I/-U/+U/-D),
--   'scan.mode' = 'latest', 'consumer-id'
-- Run in the Flink SQL client with the matching Paimon Flink jar in $FLINK_HOME/lib.
-- NOTE: docs-checked, not run-tested in the publishing environment (no Java/Flink there).
-- Wait for each INSERT job to finish before the next statement: each INSERT
-- is its own snapshot, which is what lets lookup emit one -U/+U pair per change.

SET 'execution.runtime-mode' = 'batch';
SET 'table.dml-sync' = 'true';
SET 'sql-client.execution.result-mode' = 'tableau';
SET 'table.exec.sink.upsert-materialize' = 'NONE';

CREATE CATALOG paimon_cat WITH (
    'type' = 'paimon',
    'warehouse' = 'file:/tmp/paimon-day4'
);

USE CATALOG paimon_cat;
USE `default`;

-- ---------------------------------------------------------------------
-- 1) A primary-key table that PRODUCES a complete changelog.
--    Input here is plain upserts (no old row), so 'input' would be a lie:
--    the writer does not have -U. 'lookup' makes Paimon fetch the old
--    row before commit and generate -U/+U itself.
-- ---------------------------------------------------------------------
DROP TABLE IF EXISTS orders_changelog;

CREATE TABLE orders_changelog (
    order_id    BIGINT,
    customer_id BIGINT,
    status      STRING,
    amount      DECIMAL(12, 2),
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '1',
    'changelog-producer' = 'lookup'
);

INSERT INTO orders_changelog VALUES (1001, 501, 'CREATED', 49.99);
INSERT INTO orders_changelog VALUES (1002, 502, 'CREATED', 19.99);
INSERT INTO orders_changelog VALUES (1001, 501, 'PAID',    49.99);
INSERT INTO orders_changelog VALUES (1001, 501, 'SHIPPED', 54.99);

-- Current state (batch read merges versions; one logical row per key):
SELECT order_id, customer_id, status, amount
FROM orders_changelog ORDER BY order_id;
-- Expected:
-- 1001, 501, SHIPPED, 54.99
-- 1002, 502, CREATED, 19.99

-- The changelog itself, via the audit_log system table.
-- rowkind: +I insert, -U update-before (old row), +U update-after, -D delete.
SELECT rowkind, order_id, customer_id, status, amount
FROM `orders_changelog$audit_log`;
-- Expected (order across snapshots; 1002 may interleave by snapshot):
-- +I, 1001, 501, CREATED, 49.99
-- +I, 1002, 502, CREATED, 19.99
-- -U, 1001, 501, CREATED, 49.99
-- +U, 1001, 501, PAID,    49.99
-- -U, 1001, 501, PAID,    49.99
-- +U, 1001, 501, SHIPPED, 54.99
--
-- The -U rows are the point: a downstream SUM(amount) can apply
-- -49.99 + 54.99 = +5.00 instead of guessing the old value.

-- ---------------------------------------------------------------------
-- 2) Contrast: the default, 'changelog-producer' = 'none'.
--    Same writes, no changelog files. A streaming reader sees merged
--    changes across snapshots (new values, removed keys) but NOT the
--    old values; Flink then needs its stateful normalize operator to
--    reconstruct -U/+U downstream.
-- ---------------------------------------------------------------------
DROP TABLE IF EXISTS orders_none;

CREATE TABLE orders_none (
    order_id    BIGINT,
    customer_id BIGINT,
    status      STRING,
    amount      DECIMAL(12, 2),
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '1'
    -- 'changelog-producer' defaults to 'none'
);

INSERT INTO orders_none VALUES (1001, 501, 'CREATED', 49.99);
INSERT INTO orders_none VALUES (1001, 501, 'SHIPPED', 54.99);

SELECT order_id, customer_id, status, amount FROM orders_none;
-- Expected: 1001, 501, SHIPPED, 54.99  (batch state is identical;
-- only the streaming change feed differs)

-- ---------------------------------------------------------------------
-- 3) Consuming as a Flink streaming source (run in a SEPARATE session;
--    it is unbounded -- cancel the job when done observing).
--    'scan.mode' = 'latest'      : only new changes, no initial snapshot.
--    default / 'latest-full'     : latest snapshot first, then changes.
--    'consumer-id'               : Paimon records the next snapshot id
--                                  for this consumer -- the table-format
--                                  analogue of a Kafka offset, at snapshot
--                                  granularity, and it protects that
--                                  position from snapshot expiration.
-- ---------------------------------------------------------------------
-- SET 'execution.runtime-mode' = 'streaming';
-- SELECT * FROM orders_changelog
--   /*+ OPTIONS('scan.mode' = 'latest', 'consumer-id' = 'day4-reader') */;
-- Then, in another session, INSERT a DELIVERED update and watch the
-- streaming SELECT emit the -U/+U pair.
