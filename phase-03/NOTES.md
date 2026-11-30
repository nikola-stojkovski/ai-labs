# Phase 3 notes

## Why this phase
- Phase 2 gave PayPilot data through tools (payslips, employees, calculations). Questions like "How is overtime paid?" or "Can I carry unused leave into next year?" need documents, not rows. Phase 3 builds the searchable index; Phase 4 (RAG) answers from it.
- Bad retrieval can't be fixed by a better prompt in Phase 4, so this phase is about measuring retrieval: hit rate in the top 5, rank of the first correct chunk.

## Local setup (instead of the cloud parts of the course doc)
| Course doc | Local version | Cloud version moves to |
| --- | --- | --- |
| Azure AI Search as the third store | Qdrant in a Docker container | Phase 9 |
| Azure Document Intelligence for scans | PdfPig (text PDFs) vs Tesseract (OCR) vs `qwen3-vl:2b-instruct` | Phase 9, optional |
| Cloud embedding model | Ollama embedding model on CPU | - |

- Default embedder: `qwen3-embedding:0.6b` (639 MB, up to 32K tokens of input, 32 to 1024 dimensions, multilingual).
- Comparison embedder (Lab 3.2): `nomic-embed-text` (274 MB, 768 dimensions). It expects task prefixes: `search_document: ` on documents, `search_query: ` on queries. Without them quality drops silently, with no error.

## Concepts: embeddings
- An embedding model turns text into a fixed-length vector. Texts with similar meaning get vectors that point in similar directions.
- Cosine similarity = the angle between two vectors, from -1 to 1. Most stores report it as a distance (1 - similarity), so lower is closer: check which one a store returns before comparing scores.
- Scores are only comparable within one model. Vectors from two models can't be mixed in one index.
- Dimensions vs cost vs quality: more dimensions = more storage and slower search, usually better quality. Matryoshka (MRL) models put the most important information in the first dimensions, so a vector can be cut short (e.g. 1024 → 256) and keep most of its quality.
- An embedding model has its own input limit. Text past the limit is cut off without an error, which is one more reason to chunk.

## Concepts: Microsoft.Extensions.VectorData
- `Microsoft.Extensions.VectorData.Abstractions` = one API over many vector stores, same idea as `IChatClient` over many model providers.
- Provider packages moved in 2026: the old `Microsoft.SemanticKernel.Connectors.*` packages are deprecated (last version 1.74.0-preview) and continue as `CommunityToolkit.VectorData.*` (InMemory, PgVector, Qdrant, ...), v1 stable, no Semantic Kernel dependency. Namespaces changed the same way (`CommunityToolkit.VectorData.InMemory`). Older docs and samples still show the old names.
- Model-first: a C# record class with attributes.
  - `[VectorStoreKey]`: the unique id of the record.
  - `[VectorStoreData]`: metadata you store and can filter on (`IsIndexed = true` for filters, `IsFullTextIndexed = true` for keyword search).
  - `[VectorStoreVector(dimensions, DistanceFunction, IndexKind)]`: the embedding.
- The vector property can be declared as `string`: with an `IEmbeddingGenerator` configured on the store or the collection, the library embeds the text automatically on upsert and on search. The alternative is `ReadOnlyMemory<float>` and generating embeddings yourself.
- A schema can also come from a `VectorStoreCollectionDefinition` built at runtime instead of attributes.
- Main operations: get a collection, `EnsureCollectionExistsAsync`, `UpsertAsync`, `GetAsync`, `DeleteAsync`, `SearchAsync(query, top, options)` with a filter expression in the options.

## Concepts: stores
| Store | Good for | Watch out for |
| --- | --- | --- |
| InMemory | Tests, quick experiments | Gone on restart; not for real data |
| PostgreSQL + pgvector | One database for app data and vectors; cheap; SQL, transactions and backups you already know | You tune the indexes (HNSW / IVFFlat) and run the database yourself |
| Qdrant | Dedicated vector database; fast filtered search; payload indexes | One more service to run, back up and secure |
| Azure AI Search (Phase 9) | Hybrid search and a semantic ranker built in, fully managed | Price per tier and replica; data leaves your database |

## Concepts: indexes
- Flat (exact): compares the query with every vector. Always correct, slow on large sets. Fine for a few thousand chunks.
- HNSW: a graph of neighbours searched from the top down. Fast and approximate; more memory; parameters trade speed for recall.
- IVFFlat (pgvector): splits vectors into lists and searches the nearest lists. Needs data before the index is built, and less memory than HNSW.
- With the corpus here (hundreds of chunks) flat search is fast enough. Index choice matters from tens of thousands of chunks.

## Concepts: Microsoft.Extensions.DataIngestion
- Still preview (10.x-preview). Pipeline building blocks: reader → document processors → chunker → chunk processors → writer.
  - Readers (`IngestionDocumentReader`): Markdig (Markdown), MarkItDown (many formats through the MarkItDown tool).
  - Chunkers (`IngestionChunker<T>`): by header, by section, semantic. Sizes are counted in tokens using `Microsoft.ML.Tokenizers` (`MaxTokensPerChunk`, `OverlapTokens`).
  - Enrichers: an LLM adds a summary, keywords, a classification or alt text for images. Every enricher is one model call per chunk or document: slow on a CPU.
  - Writer: `VectorStoreWriter<T>` writes chunks to any VectorData store and generates the embeddings.
- `IngestionPipeline<T>.ProcessAsync` returns a result per document and allows partial success: the caller decides whether to retry or stop on the first failure.
- In the labs the chunkers are written by hand first, so each strategy is understood before the library version is used in PayPilot.

## Concepts: chunking
- Why chunk: an embedding of a whole document averages many topics into one vector; a small chunk matches a specific question better and fits the embedder's limit.
- Fixed size: every N tokens, with overlap so a sentence cut at a border appears in both chunks. Simple; cuts tables and sections in the middle.
- Recursive: split on paragraphs, then sentences, then words, until pieces fit the size.
- By heading: one chunk per section, the heading path kept in the chunk. Long sections still have to be split.
- Semantic: split where the meaning changes, found by comparing embeddings of consecutive sentences. Costs an embedding per sentence.
- Tables: a row means nothing without its header row; repeat the header (or the table's heading) in every chunk that holds rows.
- PDFs: text comes out in visual order, with page headers, footers and broken columns mixed in. Scanned PDFs have no text at all until OCR. (Lab 3.3)
- Context in the chunk: adding the document title and heading path to the chunk text (or to the text that gets embedded) often helps more than changing the size.

## Concepts: metadata, filters and hybrid search
- Store metadata next to each chunk: tenant, country, document type, effective-from/to, source file, heading path.
- Filters are code, not similarity: "which country" and "which version is in force" are exact rules. Same split as Labs 2.3 and 2.4: the model (here the embedder) handles language, code handles rules.
- Tenant isolation is a filter applied on every query, never something the query text decides. (Phase 4)
- Hybrid search = vector search + keyword (BM25) search, results merged. Keywords win on exact terms (codes, amounts, "PPP-PD"); vectors win on paraphrases. (Phase 4)

## Concepts: re-embedding
- Changing the embedding model (or its dimensions, or its prefixes) means embedding every chunk again into a new collection, then switching over. Old and new vectors can't be compared.
- Store the embedding model name with the collection (or in its name), so a mismatch is detected instead of returning nonsense.

## Design rules for this phase
- No personal data in the index. Only policies and law go in; payslips stay behind the tools, where tenant and employee checks already exist (Phase 2). That avoids leaks between tenants and deletion requests that can't be served.
- Every chunk carries the metadata needed to filter it: tenant (empty = law, applies to every tenant), country (empty = every country of that tenant), effective dates.

## Corpus
- `phase-03/corpus/`: 48 synthetic documents (14 MK law, 15 RS law, 19 tenant policies for acme, globex and initech), YAML front matter with country, tenant, type and effective dates. Rates match `SyntheticPayroll` (10% tax, 28% contributions). Invented rules, not real law.
- `questions.json`: 30 questions with the expected file and `##` section, the answer, the asker's context (country, tenant, date) and a tag for the difficulty they test.
- Built-in difficulties: versions of the same rule (minimum wage 2025/2026 in both countries, RS overtime 26% → 30%), same topic in two countries, law vs company policy, tables, long sections, and a section whose rate sentence never repeats its heading (MK night work).
- A hit = a retrieved chunk from the expected file that contains the expected section's text.

## Lab 3.1: same code, three stores
- Setup: `phase-03/vector-search`. Core (`PolicySection`, `CorpusReader`, `PolicySearch`, `RetrievalMetrics`) references only `Microsoft.Extensions.VectorData.Abstractions`; the store is chosen in `Labs.Common` (`AddLabVectorStore`, config section `VectorStore`). One record per `##` section; embedded text = title + heading + body; key = hash of file + heading; cosine similarity in every store; no `IndexKind`, so each store uses its default.
- Every question runs twice: plain (similarity only) and filtered (the asker's country or tenant; an empty Country/Tenant on a record = applies to everyone).
- Packages: `CommunityToolkit.VectorData.InMemory` 1.0.1, `.PgVector` 1.0.2, `.Qdrant` 1.0.1, `Microsoft.Extensions.VectorData.Abstractions` 10.11.1.
- Gotcha: the first run used `nomic-embed-text` (768 dimensions) because the console csproj didn't copy `appsettings.json` to `bin`. The host treats the file as optional, so the defaults in `LabAiOptions` were used without an error. The dimension check at startup stopped it in a second. Same kind of silent failure as Lab 2.1.

### Step 2: InMemory, `qwen3-embedding:0.6b`
| Metric | Plain | Filtered |
| --- | --- | --- |
| Hit rate @5 | 100% | 100% |
| MRR | 0.77 | 0.93 |

- Corpus: 48 documents, 174 sections. Warm-up 3.3 s.
- Indexing: 71.7 s, 412 ms per section. That is all embedding on the CPU; inserting 174 records into memory is negligible.
- Search: 137 ms average, 206 ms max, almost all of it embedding the question. A flat scan over 174 vectors takes microseconds.
- Scores of the top result: 0.49 to 0.85. Correct and wrong top results overlap in that range, so a fixed score threshold can't tell a good match from a bad one.

| Question | Plain | Filtered | Top result without filter | Why |
| --- | --- | --- | --- | --- |
| q01 contributions (MK) | 2 | 1 | RS contributions | Same topic in the other country; the country filter fixes it |
| q05 22:00-06:00 (MK) | 3 | 1 | RS 2025 night work | Same; the heading-only section was found once RS was filtered out |
| q07 carry-over (acme) | 2 | 2 | MK law, carry-over | The tenant filter keeps all law (tenant empty), so MK law still ranks above Acme's rule. The Acme policy also says the law applies when it is more generous, so a correct answer needs both sections |
| q09 full sick pay (globex) | 4 | 4 | RS law, sick pay table | Tenant-only context keeps both countries' sick-pay law; the question never says "top-up" |
| q13 salary deadline (MK) | 3 | 2 | Globex payroll calendar | Country-only context keeps every tenant's policies (country empty), so another company's payment date beats the law |
| q17 is 8 September a day off (MK) | 4 | 2 | RS religious holidays (0.49) | A date in a table row: the embedding matches "holiday" in general, not "8 September". Lowest top score of the run. Keyword search would match the exact date (hybrid search, Phase 4) |

- Near-duplicates (q02-q04) were rank 1 even without a filter, but the 2025 and 2026 versions differ by a few words. Which one wins is not something to rely on: the date filter (`asOf` against EffectiveFrom/To) has to decide, not similarity.
- 100% hit rate @5 says little with 174 sections: the top 5 is 3% of the corpus. MRR is the more useful number here, and the hit rate will matter more as the corpus and the chunks grow (Lab 3.2).
- Main finding: filters only help as far as the context they get. A filter missing the tenant lets other companies' policies in (q13); in PayPilot that is a tenant leak, not just a lower score. Tenant and country are always known for a logged-in employee, so PayPilot applies both on every query, as mandatory parameters rather than optional ones.

## Phase 3 plan
- [ ] Lab 3.1: same code, three stores (InMemory → pgvector → Qdrant), only the registration changes. InMemory done.
- [ ] Lab 3.2: chunking experiment (fixed size, by heading, semantic) on the 30 questions; winner re-run with `nomic-embed-text`.
- [ ] Lab 3.3: scanned payslips: PdfPig vs Tesseract vs `qwen3-vl:2b-instruct`, checked by code (gross - deductions = net).
- [ ] PayPilot increment: ingestion worker into pgvector with metadata and content hashes; ADR for store and embedder.
- [ ] Checkpoint: pgvector or Azure AI Search for a 20-tenant SaaS?
