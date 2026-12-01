namespace KerbKeys.Paths;

public static class EnvPath
{
    public static string Expand(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }

        return Environment.ExpandEnvironmentVariables(path);
    }
}
