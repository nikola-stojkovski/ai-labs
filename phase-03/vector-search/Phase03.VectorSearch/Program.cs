using Labs.Common;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.VectorData;
using Phase03.VectorSearch.Core;
using System.Diagnostics;
using System.Globalization;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

using var host = LabHost.Create(args, builder => builder.AddLabVectorStore());

var configuration = host.Services.GetRequiredService<IConfiguration>();
var ai = configuration.GetSection(LabAiOptions.SectionName).Get<LabAiOptions>() ?? new LabAiOptions();
var storeOptions = configuration.GetSection(LabVectorStoreOptions.SectionName).Get<LabVectorStoreOptions>()
                   ?? new LabVectorStoreOptions();
var embedder = host.Services.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();
var store = host.Services.GetRequiredService<VectorStore>();

Console.WriteLine($"Store: {storeOptions.Provider} ({store.GetType().Name})");
Console.WriteLine($"Embedding model: {ai.EmbeddingModel}");

// Fail fast when the model's vector size doesn't match the record (Lab 2.1: a wrong model gave no error)
var warmUp = Stopwatch.StartNew();
var probe = await embedder.GenerateVectorAsync("warm-up");
Console.WriteLine($"Warm-up: {warmUp.Elapsed.TotalSeconds:F1} s, {probe.Length} dimensions");

if (probe.Length != PolicySection.Dimensions)
{
    throw new InvalidOperationException(
        $"{ai.EmbeddingModel} returns {probe.Length} dimensions, but PolicySection expects {PolicySection.Dimensions}.");
}

var corpusRoot = LabPaths.FromRepoRoot("phase-03", "corpus");
var sections = CorpusReader.Read(corpusRoot);
var questions = QuestionSet.Load(Path.Combine(corpusRoot, "questions.json"));
Console.WriteLine(
    $"Corpus: {sections.Select(section => section.File).Distinct().Count()} documents, " +
    $"{sections.Count} sections, {questions.Count} questions");

// The model is part of the collection name: vectors from two models can't share an index
var collectionName = "policy_sections_" + Slug(ai.EmbeddingModel);
var search = new PolicySearch(store, collectionName);

var indexing = Stopwatch.StartNew();
await search.RecreateAsync();

var indexed = 0;
foreach (var batch in sections.Chunk(16))
{
    await search.IndexAsync(batch);
    indexed += batch.Length;
    Console.Write($"\rIndexing {collectionName}: {indexed}/{sections.Count}");
}

indexing.Stop();
Console.WriteLine(
    $"\nIndexed in {indexing.Elapsed.TotalSeconds:F1} s " +
    $"({indexing.Elapsed.TotalMilliseconds / sections.Count:F0} ms per section, embedding included)");

const int top = 5;
var plainRanks = new List<int?>();
var filteredRanks = new List<int?>();
var searchTimes = new List<double>();

Console.WriteLine($"\n{"Id",-4} {"Plain",5} {"Filter",6}  Top result without filter");

foreach (var question in questions)
{
    var timer = Stopwatch.StartNew();
    var plain = await search.SearchAsync(question.Question, top);
    searchTimes.Add(timer.Elapsed.TotalMilliseconds);

    var filter = new SearchFilter(question.Context.Country, question.Context.Tenant);
    var filtered = await search.SearchAsync(question.Question, top, filter);

    var plainRank = RetrievalMetrics.RankOf(plain, question.Expected);
    var filteredRank = RetrievalMetrics.RankOf(filtered, question.Expected);
    plainRanks.Add(plainRank);
    filteredRanks.Add(filteredRank);

    var first = plain.FirstOrDefault();
    var firstText = first is null ? "(none)" : $"{first.Record.File} # {first.Record.Section} ({first.Score:F3})";
    Console.WriteLine(
        $"{question.Id,-4} {Rank(plainRank),5} {Rank(filteredRank),6}  {firstText}  [{string.Join(", ", question.Tags)}]");
}

Console.WriteLine();
Console.WriteLine($"Hit rate @{top}: plain {RetrievalMetrics.HitRate(plainRanks):P0}, filtered {RetrievalMetrics.HitRate(filteredRanks):P0}");
Console.WriteLine($"MRR:         plain {RetrievalMetrics.MeanReciprocalRank(plainRanks):F2}, filtered {RetrievalMetrics.MeanReciprocalRank(filteredRanks):F2}");
Console.WriteLine($"Search:      {searchTimes.Average():F0} ms average, {searchTimes.Max():F0} ms max (embedding the question included)");

static string Rank(int? rank) => rank?.ToString() ?? "-";

static string Slug(string value) =>
    new(value.ToLowerInvariant().Select(character => char.IsAsciiLetterOrDigit(character) ? character : '_').ToArray());