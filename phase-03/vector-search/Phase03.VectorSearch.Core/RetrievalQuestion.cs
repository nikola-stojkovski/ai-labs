using System.Text.Json;

namespace Phase03.VectorSearch.Core;

public sealed record QuestionContext(string? Country, string? Tenant, DateOnly? AsOf);

public sealed record ExpectedLocation(string File, string Section);

public sealed record RetrievalQuestion(
    string Id,
    string Question,
    QuestionContext Context,
    ExpectedLocation Expected,
    string Answer,
    IReadOnlyList<string> Tags);

public static class QuestionSet
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static IReadOnlyList<RetrievalQuestion> Load(string path) =>
        JsonSerializer.Deserialize<List<RetrievalQuestion>>(File.ReadAllText(path), Options)
        ?? throw new InvalidDataException($"No questions in {path}.");
}