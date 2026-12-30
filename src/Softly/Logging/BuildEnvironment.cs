using System.Runtime.InteropServices;

namespace Softly.Logging;

/// <summary>Describes the build that runs a test, from the variables that CI systems set. It never reads a variable that can hold a secret.</summary>
internal sealed class BuildEnvironment
{
    private const string LocationLine = ":line ";
    private const string DeterministicRoot = "/_/";
    private static readonly object CustomLock = new();
    private static readonly List<KeyValuePair<string, string>> Custom = [];

    private string? System { get; init; }

    private string? Repository { get; init; }

    private string? Branch { get; init; }

    private string? Commit { get; init; }

    private string? BuildUrl { get; init; }

    private string? Root { get; init; }

    /// <summary>The address of the source at this commit, to which a path can be added.</summary>
    private string? SourceUrl { get; init; }

    public static void Set(string name, string? value)
    {
        lock (CustomLock)
        {
            Custom.RemoveAll(entry => entry.Key == name);
            if (value is not null)
            {
                Custom.Add(new KeyValuePair<string, string>(name, value));
            }
        }
    }

    public static BuildEnvironment Read()
    {
        if (Get("GITHUB_ACTIONS") is not null)
        {
            var repository = $"{Get("GITHUB_SERVER_URL")}/{Get("GITHUB_REPOSITORY")}";
            return new BuildEnvironment
            {
                System = "GitHub Actions",
                Repository = Get("GITHUB_REPOSITORY"),
                Branch = Get("GITHUB_HEAD_REF") ?? Get("GITHUB_REF_NAME"),
                Commit = Get("GITHUB_SHA"),
                BuildUrl = $"{repository}/actions/runs/{Get("GITHUB_RUN_ID")}",
                Root = Get("GITHUB_WORKSPACE"),
                SourceUrl = $"{repository}/blob/{Get("GITHUB_SHA")}/"
            };
        }

        if (Get("TF_BUILD") is not null)
        {
            return new BuildEnvironment
            {
                System = "Azure Pipelines",
                Repository = Get("BUILD_REPOSITORY_NAME"),
                Branch = Get("SYSTEM_PULLREQUEST_SOURCEBRANCH") ?? Get("BUILD_SOURCEBRANCHNAME"),
                Commit = Get("BUILD_SOURCEVERSION"),
                BuildUrl = $"{Get("SYSTEM_COLLECTIONURI")}{Uri.EscapeDataString(Get("SYSTEM_TEAMPROJECT") ?? string.Empty)}/_build/results?buildId={Get("BUILD_BUILDID")}",
                Root = Get("BUILD_SOURCESDIRECTORY")
            };
        }

        if (Get("GITLAB_CI") is not null)
        {
            return new BuildEnvironment
            {
                System = "GitLab CI",
                Repository = Get("CI_PROJECT_PATH"),
                Branch = Get("CI_COMMIT_REF_NAME"),
                Commit = Get("CI_COMMIT_SHA"),
                BuildUrl = Get("CI_JOB_URL"),
                Root = Get("CI_PROJECT_DIR"),
                SourceUrl = $"{Get("CI_PROJECT_URL")}/-/blob/{Get("CI_COMMIT_SHA")}/"
            };
        }

        return Get("JENKINS_URL") is null
            ? new BuildEnvironment()
            : new BuildEnvironment
            {
                System = "Jenkins",
                Branch = Get("BRANCH_NAME") ?? Get("GIT_BRANCH"),
                Commit = Get("GIT_COMMIT"),
                BuildUrl = Get("BUILD_URL"),
                Root = Get("WORKSPACE")
            };
    }

    public List<(string Name, string Value)> Describe()
    {
        var lines = new List<(string Name, string Value)>();
        lock (CustomLock)
        {
            lines.AddRange(Custom.Select(entry => (entry.Key, entry.Value)));
        }

        Add("Repository", Repository);
        Add("Branch", Branch);
        Add("Commit", Commit);
        Add("Build", BuildUrl is null ? null : $"{BuildUrl} ({System})");
        Add("System", $"{RuntimeInformation.OSDescription.Trim()}, {RuntimeInformation.ProcessArchitecture}");
        Add("Runtime", RuntimeInformation.FrameworkDescription);
        Add("Culture", $"{(CultureInfo.CurrentCulture.Name.Length == 0 ? "invariant" : CultureInfo.CurrentCulture.Name)}, time zone {TimeZoneInfo.Local.Id}");
        return lines;

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                lines.Add((name, value!));
            }
        }
    }

    /// <summary>
    /// Makes the path of a source line relative to the repository, and links it when the CI system says where the source is.
    /// Otherwise only the file name is kept, because a full path often contains the name of a person.
    /// </summary>
    public string DescribeLocation(string location)
    {
        var (path, line, relative) = Parse(location);
        var text = BugReport.Code(ShortenLocation(location));
        return path is null || relative is null || SourceUrl is null
            ? text
            : $"[{text}]({SourceUrl}{string.Join("/", relative.Split('/').Select(Uri.EscapeDataString))}#L{line})";
    }

    /// <summary>Leaves out the folders above the repository, or all folders when it is not known where the repository is.</summary>
    public string ShortenLocation(string location)
    {
        var (path, line, relative) = Parse(location);
        return path is null ? location : $"{relative ?? path.Substring(path.LastIndexOf('/') + 1)}:{line}";
    }

    private (string? Path, string Line, string? Relative) Parse(string location)
    {
        var separator = location.LastIndexOf(LocationLine, StringComparison.Ordinal);
        if (separator < 0)
        {
            return (null, string.Empty, null);
        }

        var path = location.Substring(0, separator).Replace('\\', '/');
        return (path, location.Substring(separator + LocationLine.Length), RelativePath(path));
    }

    private string? RelativePath(string path)
    {
        // A build with ContinuousIntegrationBuild replaces the root of the repository by "/_/".
        if (path.StartsWith(DeterministicRoot, StringComparison.Ordinal))
        {
            return path.Substring(DeterministicRoot.Length);
        }

        var root = (Root ?? FindRepository(path))?.Replace('\\', '/').TrimEnd('/');
        return !string.IsNullOrEmpty(root) && path.StartsWith($"{root}/", StringComparison.OrdinalIgnoreCase)
            ? path.Substring(root!.Length + 1)
            : null;
    }

    private static string? FindRepository(string path)
    {
        try
        {
            for (var folder = Path.GetDirectoryName(path); !string.IsNullOrEmpty(folder); folder = Path.GetDirectoryName(folder))
            {
                // It is a file in a worktree or a submodule.
                var git = Path.Combine(folder, ".git");
                if (Directory.Exists(git) || File.Exists(git))
                {
                    return folder;
                }
            }
        } catch (ArgumentException)
        {
            // The path belongs to another operating system.
        }

        return null;
    }

    private static string? Get(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
