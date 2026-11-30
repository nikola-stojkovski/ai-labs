using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Phase03.VectorSearch.Core;

/// <summary>Turns the corpus Markdown files into one PolicySection per "##" section.</summary>
public static class CorpusReader
{
    public static IReadOnlyList<PolicySection> Read(string corpusRoot)
    {
        var sections = new List<PolicySection>();
        var paths = Directory.EnumerateFiles(corpusRoot, "*.md", SearchOption.AllDirectories)
                             .Order(StringComparer.Ordinal);

        foreach (var path in paths)
        {
            var file = Path.GetRelativePath(corpusRoot, path).Replace('\\', '/');
            if (file == "README.md" || file == "NOTES.md")
            {
                continue;   // describes the corpus, isn't part of it
            }

            sections.AddRange(ParseDocument(file, File.ReadAllText(path)));
        }

        return sections;
    }

    public static IReadOnlyList<PolicySection> ParseDocument(string file, string markdown)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        var (meta, bodyStart) = ReadFrontMatter(lines);
        var title = meta.GetValueOrDefault("title") is { Length: > 0 } value ? value : file;

        var sections = new List<PolicySection>();
        string? heading = null;
        var body = new StringBuilder();

        for (var i = bodyStart; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("## ", StringComparison.Ordinal))
            {
                AddSection();
                heading = lines[i][3..].Trim();
                body.Clear();
            }
            else if (heading is not null)
            {
                body.AppendLine(lines[i]);   // lines before the first "##" (the "#" title) belong to no section
            }
        }

        AddSection();
        return sections;

        void AddSection()
        {
            if (heading is null)
            {
                return;
            }

            sections.Add(new PolicySection
            {
                Id = StableId(file, heading),
                File = file,
                Title = title,
                Section = heading,
                Country = meta.GetValueOrDefault("country", string.Empty),
                Tenant = meta.GetValueOrDefault("tenant", string.Empty),
                Type = meta.GetValueOrDefault("type", string.Empty),
                EffectiveFrom = ParseDate(meta.GetValueOrDefault("effective_from", string.Empty)) ?? DateOnly.MinValue,
                EffectiveTo = ParseDate(meta.GetValueOrDefault("effective_to", string.Empty)),
                // Title and heading go into the embedded text: "Overtime" alone doesn't say whose overtime rules these are
                Text = $"{title}\n{heading}\n\n{body.ToString().Trim()}",
            });
        }
    }

    private static (Dictionary<string, string> Meta, int BodyStart) ReadFrontMatter(string[] lines)
    {
        var meta = new Dictionary<string, string>(StringComparer.Ordinal);

        if (lines.Length == 0 || lines[0].Trim() != "---")
        {
            return (meta, 0);
        }

        for (var i = 1; i < lines.Length; i++)
        {
            if (lines[i].Trim() == "---")
            {
                return (meta, i + 1);
            }

            var colon = lines[i].IndexOf(':');
            if (colon > 0)
            {
                meta[lines[i][..colon].Trim()] = lines[i][(colon + 1)..].Trim();
            }
        }

        throw new FormatException("Front matter is not closed with '---'.");
    }

    private static DateOnly? ParseDate(string value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // Same file + heading = same key, so indexing again overwrites instead of adding duplicates
    private static Guid StableId(string file, string heading)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{file}#{heading}"));
        return new Guid(hash.AsSpan(0, 16));
    }
}