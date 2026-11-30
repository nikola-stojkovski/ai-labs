# Findings: Lab 3.1, same code, three stores

**Question:** does one search class work unchanged on InMemory, pgvector and Qdrant, and what does each store cost and change?

**Setup:** `qwen3-embedding:0.6b` (1024 dimensions) in Ollama on the CPU. 48 synthetic documents, one record per `##` section (174 records), embedded text = title + heading + body. Cosine similarity in every store, no `IndexKind` (each store's default). 30 questions from `corpus/questions.json`, top 5, each run plain and filtered by the asker's country or tenant. Stores in Docker: `pgvector/pgvector:pg17`, `qdrant/qdrant`. One run per store.

| Option | Result | Notes |
| --- | --- | --- |
| InMemory | Hit rate @5 100% / 100%, MRR 0.77 / 0.93 (plain / filtered). Indexing 71.7 s, search 137 ms average | Flat scan. Tests and quick experiments only |
| pgvector | Identical ranks and scores. Indexing 78.7 s, search 169 ms | Sequential scan (no vector index without `IndexKind`). Ordinary table: one column per property, `vector(1024)`, B-tree per `IsIndexed` field |
| Qdrant | Identical ranks and scores. Indexing 75.6 s, search 145 ms | 6 segments, all below the 10 MB HNSW threshold, so full scans. Keyword payload index per `IsIndexed` field. Keys must be `Guid` or `ulong` |

**What the run showed:**
- The abstraction held: only `--VectorStore:Provider` changed, and the Core project references no store assembly (test).
- At this size every store searches exactly, so results are identical. Time differences are within the noise of CPU embedding: about 0.4 s per section to index and about 130 ms per question, almost all of it the embedding model.
- The filter mattered more than the store: MRR 0.77 → 0.93. A filter is only as good as the context it gets: country without tenant let another company's payroll calendar outrank the law (q13), which in PayPilot would be a tenant leak.
- Near-identical rules are near-identical vectors (RS overtime 2025 vs 2026: cosine 0.986), so the version in force must come from a date filter, not from similarity.
- Dates in table rows match weakly ("Is 8 September a day off?": top score 0.49, rank 4 plain): a case for keyword or hybrid search.
- Gotcha: a console project that doesn't copy `appsettings.json` silently runs on defaults; the dimension check at startup caught the wrong model.

**Winner and why:** pgvector for PayPilot. Same quality as the others at this scale, and it lives in the Postgres that PayPilot already runs: tenant data, policy chunks and their metadata in one database, with SQL, joins, transactions and the existing backups. Qdrant's strengths (filter-aware HNSW, quantization, a dedicated service) matter at millions of chunks; PayPilot's legislation and policies are thousands. Moving later is a registration change plus re-indexing, which this lab showed.

**Goes into PayPilot?** Yes: pgvector through VectorData, tenant and country as mandatory filters, the date filter for the version in force. ADR 0005 in the Phase 3 increment.
