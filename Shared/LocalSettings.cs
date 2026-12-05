namespace DdbtLab2.Configuration;

internal static class LocalSettings
{
    public static string? Get(string key)
    {
        // Explicit environment variables take precedence.
        var value = Environment.GetEnvironmentVariable(key);
        if (!string.IsNullOrEmpty(value))
            return value;

        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (DirectoryInfo? directory = new DirectoryInfo(start);
                 directory is not null;
                 directory = directory.Parent)
            {
                // Only read a .env file belonging to this lab solution.
                if (!File.Exists(Path.Combine(directory.FullName, "DdbtLab2.slnx")))
                    continue;

                var path = Path.Combine(directory.FullName, ".env");
                if (!File.Exists(path))
                    break;

                foreach (var line in File.ReadLines(path))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith('#'))
                        continue;
                    var separator = trimmed.IndexOf('=');
                    if (separator < 0 || trimmed[..separator].Trim() != key)
                        continue;

                    var setting = trimmed[(separator + 1)..].Trim();
                    if (setting.Length >= 2 &&
                        ((setting[0] == '"' && setting[^1] == '"') ||
                         (setting[0] == '\'' && setting[^1] == '\'')))
                        setting = setting[1..^1];

                    return setting;
                }
                break;
            }
        }
        return null;
    }
}
