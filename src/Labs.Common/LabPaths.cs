namespace Labs.Common;

public static class LabPaths
{
    // Walks up from the build output to the folder that holds AiLabs.slnx
    public static string FromRepoRoot(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AiLabs.slnx")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new DirectoryNotFoundException($"AiLabs.slnx not found above {AppContext.BaseDirectory}.");
        }

        return Path.Combine(new[] { directory.FullName }.Concat(parts).ToArray());
    }
}