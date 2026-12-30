-- Apache Paimon Day 3: Primary-key tables and merge engines
-- Same order 1001, four merge engines, four different logical rows:
--   deduplicate (default), partial-update, aggregation, first-row.
-- Verified against Apache Paimon 2.1.1 / docs master (2026-12-30):
--   'merge-engine', 'sequence.field',
--   'fields.<field>.aggregate-function', 'fields.<ordering>.sequence-group'
-- Run in the Flink SQL client with the matching Paimon Flink jar in $FLINK_HOME/lib.
-- NOTE: docs-checked, not run-tested in the publishing environment (no Java/Flink there).
-- Wait for each INSERT job to finish before the next statement; SELECT in batch mode.

SET 'execution.runtime-mode' = 'batch';
SET 'table.dml-sync' = 'true';
SET 'sql-client.execution.result-mode' = 'tableau';
-- Paimon docs: always set this to NONE for merge-engine sinks, otherwise
-- Flink's upsert materialization can change what Paimon receives.
SET 'table.exec.sink.upsert-materialize' = 'NONE';

CREATE CATALOG paimon_cat WITH (
    'type' = 'paimon',
    'warehouse' = 'file:/tmp/paimon-day3'
);

USE CATALOG paimon_cat;
USE `default`;

-- ---------------------------------------------------------------------
-- 1) deduplicate (the default): keep the LATEST row per key.
--    'sequence.field' says what "latest" means when arrival order lies:
--    the row with the largest version wins, even if it arrived first.
-- ---------------------------------------------------------------------
DROP TABLE IF EXISTS orders_dedup;

CREATE TABLE orders_dedup (
    order_id    BIGINT,
    customer_id BIGINT,
    status      STRING,
    amount      DECIMAL(12, 2),
    version     BIGINT,
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '1',
    'merge-engine' = 'deduplicate',
    'sequence.field' = 'version'
);

INSERT INTO orders_dedup VALUES (1001, 501, 'CREATED', 49.99, 1);
INSERT INTO orders_dedup VALUES (1002, 502, 'CREATED', 19.99, 1);
-- SHIPPED (version 3) arrives BEFORE the late PAID (version 2).
INSERT INTO orders_dedup VALUES (1001, 501, 'SHIPPED', 54.99, 3);
INSERT INTO orders_dedup VALUES (1001, 501, 'PAID',    49.99, 2);

SELECT order_id, customer_id, status, amount, version
FROM orders_dedup ORDER BY order_id;
-- Expected (version 3 beats late-arriving version 2):
-- 1001, 501, SHIPPED, 54.99, 3
-- 1002, 502, CREATED, 19.99, 1

-- ---------------------------------------------------------------------
-- 2) partial-update: non-null fields overwrite, null fields keep the
--    stored value. Three systems each own some columns of one row:
--    orders writes customer/status, payments revises amount,
--    shipping writes carrier. Nobody sends the whole row.
-- ---------------------------------------------------------------------
DROP TABLE IF EXISTS orders_wide;

CREATE TABLE orders_wide (
    order_id    BIGINT,
    customer_id BIGINT,
    status      STRING,
    amount      DECIMAL(12, 2),
    carrier     STRING,
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '1',
    'merge-engine' = 'partial-update'
);

INSERT INTO orders_wide VALUES (1001, 501, 'CREATED', 49.99, CAST(NULL AS STRING));
INSERT INTO orders_wide VALUES (1001, CAST(NULL AS BIGINT), 'PAID', CAST(NULL AS DECIMAL(12, 2)), CAST(NULL AS STRING));
INSERT INTO orders_wide VALUES (1001, CAST(NULL AS BIGINT), CAST(NULL AS STRING), 54.99, 'UPS');

SELECT * FROM orders_wide ORDER BY order_id;
-- Expected (status stays PAID: the third row's status is null):
-- 1001, 501, PAID, 54.99, UPS
-- Gotcha: with plain partial-update you cannot clear a column back to
-- null -- null means "no opinion". Sequence groups (blog post) fix that.

-- ---------------------------------------------------------------------
-- 3) aggregation: every input is a CONTRIBUTION, not a replacement.
--    items sums, amount keeps the max, status uses the default
--    aggregate function (last_non_null_value).
-- ---------------------------------------------------------------------
DROP TABLE IF EXISTS orders_agg;

CREATE TABLE orders_agg (
    order_id BIGINT,
    items    BIGINT,
    amount   DECIMAL(12, 2),
    status   STRING,
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '1',
    'merge-engine' = 'aggregation',
    'fields.items.aggregate-function' = 'sum',
    'fields.amount.aggregate-function' = 'max'
    -- status: no function configured -> last_non_null_value by default
);

INSERT INTO orders_agg VALUES (1001, 1, 49.99, 'CREATED');
INSERT INTO orders_agg VALUES (1001, 1, 49.99, 'PAID');
INSERT INTO orders_agg VALUES (1001, 2, 54.99, 'SHIPPED');

SELECT * FROM orders_agg ORDER BY order_id;
-- Expected: items = 1+1+2, amount = max(...), status = latest
-- 1001, 4, 54.99, SHIPPED
-- Gotcha: replaying a contribution adds it AGAIN (sum is not idempotent).
-- Never send a running total into a sum field.

-- ---------------------------------------------------------------------
-- 4) first-row: keep the FIRST row per key, ignore later ones.
--    No sequence.field allowed, DELETE / UPDATE_BEFORE not accepted
--    (set 'ignore-delete' = 'true' if your source can emit them).
--    "First" = first received, not earliest event time.
-- ---------------------------------------------------------------------
DROP TABLE IF EXISTS orders_first;

CREATE TABLE orders_first (
    order_id    BIGINT,
    customer_id BIGINT,
    status      STRING,
    amount      DECIMAL(12, 2),
    PRIMARY KEY (order_id) NOT ENFORCED
) WITH (
    'bucket' = '1',
    'merge-engine' = 'first-row'
);

INSERT INTO orders_first VALUES (1001, 501, 'CREATED', 49.99);
INSERT INTO orders_first VALUES (1001, 501, 'PAID',    49.99);
INSERT INTO orders_first VALUES (1001, 501, 'SHIPPED', 54.99);

-- Compact so the retained first row is settled before reading it back.
CALL sys.compact('default.orders_first');

SELECT * FROM orders_first ORDER BY order_id;
-- Expected (later versions ignored):
-- 1001, 501, CREATED, 49.99

-- Streaming note (Day 4): partial-update and aggregation inputs are not
-- the merged row, so streaming readers that need complete rows require
-- 'changelog-producer' = 'lookup' or 'full-compaction' on those tables.
-- first-row with 'changelog-producer' = 'lookup' emits an insert-only
-- changelog of newly retained keys.
