# Apache Paimon — Working Examples

Runnable Flink SQL examples for the 10-day Apache Paimon series on
[Technical Babbling](https://loneshark99.github.io/). One folder per day, published alongside
each blog post.

Paimon is Java / Flink / Spark (plus PyPaimon). There is **no official C#/.NET client**, so
these examples are Flink SQL — no invented NuGet packages.

Verified against Apache Paimon **2.1.1** (docs 2.1 + master, checked 2027-01-01):
<https://paimon.apache.org/docs/2.1/flink/quick-start/>

| Day | Topic | Blog post | Example |
|-----|-------|-----------|---------|
| 1 | Why Paimon exists | [Day 1 post](https://loneshark99.github.io/flink/system-design/2026/12/19/Apache-Paimon-Day-1-Why-Paimon-Exists.html) | [`day-01-why-paimon-exists/`](day-01-why-paimon-exists/) |
| 2 | How data is stored | [Day 2 post](https://loneshark99.github.io/flink/system-design/2026/12/20/Apache-Paimon-Day-2-How-Data-Is-Stored.html) | [`day-02-how-data-is-stored/`](day-02-how-data-is-stored/) |
| 3 | Primary-key tables and merge engines | [Day 3 post](https://loneshark99.github.io/flink/system-design/2026/12/30/Apache-Paimon-Day-3-Merge-Engines.html) | [`day-03-merge-engines/`](day-03-merge-engines/) |
| 4 | Changelog | [Day 4 post](https://loneshark99.github.io/flink/system-design/2026/12/31/Apache-Paimon-Day-4-Changelog.html) | [`day-04-changelog/`](day-04-changelog/) |
| 5 | Snapshots, manifests, schema evolution | [Day 5 post](https://loneshark99.github.io/flink/system-design/2027/01/01/Apache-Paimon-Day-5-Snapshots-Manifests-Schema-Evolution-Time-Travel.html) | [`day-05-snapshots-time-travel/`](day-05-snapshots-time-travel/) |
| 6 | Joins | _coming_ | _coming_ |
| 7 | Compaction deep dive | _coming_ | _coming_ |
| 8 | Catalogs and storage | _coming_ | _coming_ |
| 9 | Paimon vs Kafka vs RocksDB vs Iceberg | _coming_ | _coming_ |
| 10 | Interview capstone | _coming_ | _coming_ |

Each day's folder has its own README with setup, run instructions, expected output, and practice.
