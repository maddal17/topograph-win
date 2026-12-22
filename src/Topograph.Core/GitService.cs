using System.Diagnostics;
using System.Text;

namespace Topograph.Core;

public enum GitChangeStatus
{
    Modified,
    Added,
    Deleted,
    Renamed,
    Untracked,
    Conflicted
}

public static class GitChangeStatusExtensions
{
    public static string BadgeLetter(this GitChangeStatus status) => status switch
    {
        GitChangeStatus.Modified => "M",
        GitChangeStatus.Added => "A",
        GitChangeStatus.Deleted => "D",
        GitChangeStatus.Renamed => "R",
        GitChangeStatus.Untracked => "U",
        GitChangeStatus.Conflicted => "!",
        _ => "?"
    };

    public static string DisplayName(this GitChangeStatus status) => status switch
    {
        GitChangeStatus.Modified => "Modified",
        GitChangeStatus.Added => "Added",
        GitChangeStatus.Deleted => "Deleted",
        GitChangeStatus.Renamed => "Renamed",
        GitChangeStatus.Untracked => "Untracked",
        GitChangeStatus.Conflicted => "Conflicted",
        _ => "Changed"
    };
}

public sealed record GitChangedFile(
    string RelativePath,
    string? OriginalRelativePath,
    string FullPath,
    string CanonicalPath,
    GitChangeStatus? StagedStatus,
    GitChangeStatus? UnstagedStatus,
    GitChangeStatus EffectiveStatus,
    bool IsPlantUmlFile,
    bool IsBpmnFile,
    bool IsWhiteboardFile = false)
{
    public string Id => CanonicalPath;
    public bool IsStaged => StagedStatus is not null;
    public bool IsDiagramFile => IsPlantUmlFile || IsBpmnFile || IsWhiteboardFile;
    public string FileName => Path.GetFileName(RelativePath);
    public string DirectoryPath
    {
        get
        {
            var idx = RelativePath.LastIndexOf('/');
            return idx > 0 ? RelativePath[..idx] : string.Empty;
        }
    }
}

public sealed record GitCommitEntry(
    string Hash,
    string ShortHash,
    string AuthorName,
    long Timestamp,
    string RelativeDate,
    string Subject,
    IReadOnlyList<string> Refs)
{
    public string Id => Hash;
}

public sealed record GitCommitFileChange(
    GitChangeStatus Status,
    string RelativePath,
    string? OriginalRelativePath,
    string FullPath,
    bool IsPlantUmlFile,
    bool IsBpmnFile,
    bool IsWhiteboardFile = false)
{
    public string Id => $"{Status}:{RelativePath}";
    public bool IsDiagramFile => IsPlantUmlFile || IsBpmnFile || IsWhiteboardFile;
    public string FileName => Path.GetFileName(RelativePath);
    public string DirectoryPath
    {
        get
        {
            var idx = RelativePath.LastIndexOf('/');
            return idx > 0 ? RelativePath[..idx] : string.Empty;
        }
    }
}

public sealed record GitFileLastCommit(
    long Timestamp,
    string RelativeDate,
    string Subject);

public sealed record GitCommandResult(
    bool Succeeded,
    int ExitCode,
    string Stdout,
    string Stderr)
{
    public string DisplayMessage
    {
        get
        {
            var err = (Stderr ?? string.Empty).Trim();
            if (err.Length > 0) return err;
            var outText = (Stdout ?? string.Empty).Trim();
            if (outText.Length > 0) return outText;
            return Succeeded ? "Completed" : $"Git exited with code {ExitCode}";
        }
    }
}

public sealed record GitRepositorySnapshot(
    bool IsGitRepo,
    string? RepoRootPath,
    string BranchName,
    bool IsDetachedHead,
    int AheadCount,
    int BehindCount,
    bool HasUpstream,
    bool HasRemote,
    IReadOnlyList<string> LocalBranches,
    IReadOnlyList<GitChangedFile> Changes,
    IReadOnlyDictionary<string, GitChangeStatus> StatusByCanonicalPath,
    IReadOnlyList<GitCommitEntry> RecentCommits,
    IReadOnlyDictionary<string, GitFileLastCommit>? FileLastCommitByCanonicalPath = null)
{
    public static readonly GitRepositorySnapshot NotAGitRepo = new(
        IsGitRepo: false,
        RepoRootPath: null,
        BranchName: string.Empty,
        IsDetachedHead: false,
        AheadCount: 0,
        BehindCount: 0,
        HasUpstream: false,
        HasRemote: false,
        LocalBranches: [],
        Changes: [],
        StatusByCanonicalPath: new Dictionary<string, GitChangeStatus>(StringComparer.Ordinal),
        RecentCommits: [],
        FileLastCommitByCanonicalPath: new Dictionary<string, GitFileLastCommit>(StringComparer.OrdinalIgnoreCase));
}

public static class GitService
{
    private const string LogFormat = "%H%x1f%h%x1f%an%x1f%at%x1f%ar%x1f%D%x1f%s";

    public static GitRepositorySnapshot InspectRepository(string workspacePath, int maxCommits = 40)
    {
        if (string.IsNullOrWhiteSpace(workspacePath) || !Directory.Exists(workspacePath))
        {
            return GitRepositorySnapshot.NotAGitRepo;
        }

        var topRes = RunGit(["rev-parse", "--show-toplevel"], workspacePath);
        if (topRes.ExitCode != 0)
        {
            return GitRepositorySnapshot.NotAGitRepo;
        }

        var rootRaw = topRes.Stdout.Trim();
        if (string.IsNullOrEmpty(rootRaw))
        {
            return GitRepositorySnapshot.NotAGitRepo;
        }

        var repoRootPath = Path.GetFullPath(rootRaw);
        var fullWorkspace = Path.GetFullPath(workspacePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var prefixRes = RunGit(["rev-parse", "--show-prefix"], fullWorkspace);
        if (prefixRes.ExitCode == 0)
        {
            var relPrefix = prefixRes.Stdout.Trim().Trim('/');
            if (string.IsNullOrEmpty(relPrefix))
            {
                repoRootPath = fullWorkspace;
            }
            else
            {
                var depth = relPrefix.Split('/', StringSplitOptions.RemoveEmptyEntries).Length;
                var candidate = fullWorkspace;
                for (int d = 0; d < depth && !string.IsNullOrEmpty(candidate); d++)
                {
                    candidate = Path.GetDirectoryName(candidate);
                }
                if (!string.IsNullOrEmpty(candidate)
                    && (Directory.Exists(Path.Combine(candidate, ".git")) || File.Exists(Path.Combine(candidate, ".git"))))
                {
                    repoRootPath = candidate;
                }
            }
        }

        string branchName = "main";
        bool isDetachedHead = false;
        var symRes = RunGit(["symbolic-ref", "--quiet", "--short", "HEAD"], repoRootPath);
        if (symRes.ExitCode == 0 && !string.IsNullOrWhiteSpace(symRes.Stdout))
        {
            branchName = symRes.Stdout.Trim();
        }
        else
        {
            var headRes = RunGit(["rev-parse", "--short", "HEAD"], repoRootPath);
            if (headRes.ExitCode == 0 && !string.IsNullOrWhiteSpace(headRes.Stdout))
            {
                branchName = headRes.Stdout.Trim();
                isDetachedHead = true;
            }
        }

        var upstreamRes = RunGit(["rev-parse", "--abbrev-ref", "--symbolic-full-name", "@{upstream}"], repoRootPath);
        bool hasUpstream = upstreamRes.ExitCode == 0;

        var remotesRes = RunGit(["remote"], repoRootPath);
        bool hasRemote = remotesRes.ExitCode == 0
            && remotesRes.Stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length > 0;

        int aheadCount = 0;
        int behindCount = 0;
        if (hasUpstream)
        {
            var abRes = RunGit(["rev-list", "--left-right", "--count", "HEAD...@{upstream}"], repoRootPath);
            if (abRes.ExitCode == 0 && !string.IsNullOrWhiteSpace(abRes.Stdout))
            {
                var parts = abRes.Stdout.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    _ = int.TryParse(parts[0], out aheadCount);
                    _ = int.TryParse(parts[1], out behindCount);
                }
            }
        }

        var branchesRes = RunGit(["for-each-ref", "--format=%(refname:short)", "refs/heads"], repoRootPath);
        var localBranches = branchesRes.ExitCode == 0
            ? branchesRes.Stdout
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .OrderBy(b => b, StringComparer.OrdinalIgnoreCase)
                .ToList()
            : new List<string>();

        var statusRes = RunGit(["status", "--porcelain=v1", "-z", "-uall"], repoRootPath);
        var changes = statusRes.ExitCode == 0 ? ParsePorcelainStatus(statusRes.Stdout, repoRootPath) : [];
        var statusMap = new Dictionary<string, GitChangeStatus>(
            changes.Count,
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var item in changes)
        {
            statusMap[item.CanonicalPath] = item.EffectiveStatus;
        }

        var logRes = RunGit(["log", "-n", maxCommits.ToString(), $"--format={LogFormat}"], repoRootPath);
        var commits = logRes.ExitCode == 0 ? ParseCommitLog(logRes.Stdout) : [];
        var fileLastCommits = FetchFileLastCommits(repoRootPath, maxCommits: 500);

        return new GitRepositorySnapshot(
            IsGitRepo: true,
            RepoRootPath: repoRootPath,
            BranchName: branchName,
            IsDetachedHead: isDetachedHead,
            AheadCount: aheadCount,
            BehindCount: behindCount,
            HasUpstream: hasUpstream,
            HasRemote: hasRemote,
            LocalBranches: localBranches,
            Changes: changes,
            StatusByCanonicalPath: statusMap,
            RecentCommits: commits,
            FileLastCommitByCanonicalPath: fileLastCommits);
    }

    public static IReadOnlyDictionary<string, GitFileLastCommit> FetchFileLastCommits(string repoRootPath, int maxCommits = 500)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var result = new Dictionary<string, GitFileLastCommit>(comparer);
        var logRes = RunGit(
            ["log", "-m", "--first-parent", "-n", maxCommits.ToString(), "--name-only", "-z", "--format=%x1e%at%x1f%ar%x1f%s%x1f"],
            repoRootPath);
        if (logRes.ExitCode != 0 || string.IsNullOrEmpty(logRes.Stdout))
        {
            return result;
        }

        var records = logRes.Stdout.Split('\u001E', StringSplitOptions.RemoveEmptyEntries);
        foreach (var record in records)
        {
            var tokens = record.Split('\0', StringSplitOptions.None);
            if (tokens.Length == 0) continue;
            var fields = tokens[0].Split('\u001F');
            if (fields.Length < 3) continue;

            _ = long.TryParse(fields[0], out var ts);
            var relDate = fields[1];
            var subject = fields[2];
            var commitInfo = new GitFileLastCommit(ts, relDate, subject);

            for (int i = 1; i < tokens.Length; i++)
            {
                var relPath = tokens[i].Trim('\r', '\n');
                if (string.IsNullOrEmpty(relPath)) continue;
                var fullPath = CombineRepoRelative(repoRootPath, relPath);
                var canonical = WorkspaceScanner.CanonicalPath(fullPath);
                result.TryAdd(canonical, commitInfo);
            }
        }
        return result;
    }

    public static IReadOnlyList<GitCommitEntry> FileCommits(string filePath, string repoRootPath, int maxCommits = 30)
    {
        var relPath = RelativePath(filePath, repoRootPath);
        if (string.IsNullOrEmpty(relPath)) return [];

        var logRes = RunGit(["log", "--follow", "-n", maxCommits.ToString(), $"--format={LogFormat}", "--", relPath], repoRootPath);
        return logRes.ExitCode == 0 ? ParseCommitLog(logRes.Stdout) : [];
    }

    public static IReadOnlyList<GitCommitFileChange> CommitFiles(string hash, string repoRootPath)
    {
        var res = RunGit(["diff-tree", "--no-commit-id", "--name-status", "-r", "-M", "-m", "--first-parent", "-z", "--root", hash], repoRootPath);
        return res.ExitCode == 0 ? ParseDiffTree(res.Stdout, repoRootPath) : [];
    }

    public static string? FileContentAtRevision(string revision, string relativePath, string repoRootPath)
    {
        var normalized = relativePath.Replace('\\', '/');
        var res = RunGit(["show", $"{revision}:{normalized}"], repoRootPath);
        return res.ExitCode == 0 ? res.Stdout : null;
    }

    public static string? ParentRevision(string hash, string repoRootPath)
    {
        var res = RunGit(["rev-parse", "--verify", "--quiet", $"{hash}^"], repoRootPath);
        if (res.ExitCode != 0) return null;
        var trimmed = res.Stdout.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    public static string? RelativePath(string filePath, string repoRootPath)
    {
        var canonicalFile = WorkspaceScanner.CanonicalPath(filePath);
        var canonicalRoot = WorkspaceScanner.CanonicalPath(repoRootPath);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var sep = canonicalRoot.EndsWith(Path.DirectorySeparatorChar) ? "" : Path.DirectorySeparatorChar.ToString();
        var prefix = canonicalRoot + sep;
        if (!canonicalFile.StartsWith(prefix, comparison))
        {
            return null;
        }
        var rel = canonicalFile[prefix.Length..].Replace('\\', '/');
        return string.IsNullOrEmpty(rel) ? null : rel;
    }

    // MARK: - Write, Branch & Remote Commands

    public static GitCommandResult StageFiles(IEnumerable<string> relativePaths, string repoRootPath)
    {
        var cleaned = relativePaths
            .Select(p => p.Replace('\\', '/'))
            .Where(p => !string.IsNullOrEmpty(p))
            .ToList();
        if (cleaned.Count == 0)
        {
            return new GitCommandResult(true, 0, string.Empty, string.Empty);
        }
        var args = new List<string> { "add", "--" };
        args.AddRange(cleaned);
        return MakeCommandResult(RunGit(args, repoRootPath));
    }

    public static GitCommandResult StageAll(string repoRootPath) =>
        MakeCommandResult(RunGit(["add", "-A"], repoRootPath));

    public static GitCommandResult UnstageFiles(IEnumerable<string> relativePaths, string repoRootPath)
    {
        var cleaned = relativePaths
            .Select(p => p.Replace('\\', '/'))
            .Where(p => !string.IsNullOrEmpty(p))
            .ToList();
        if (cleaned.Count == 0)
        {
            return new GitCommandResult(true, 0, string.Empty, string.Empty);
        }
        bool hasHead = RunGit(["rev-parse", "--verify", "--quiet", "HEAD"], repoRootPath).ExitCode == 0;
        var args = hasHead
            ? new List<string> { "reset", "HEAD", "--" }
            : new List<string> { "rm", "--cached", "-f", "--" };
        args.AddRange(cleaned);
        return MakeCommandResult(RunGit(args, repoRootPath));
    }

    public static GitCommandResult UnstageAll(string repoRootPath)
    {
        bool hasHead = RunGit(["rev-parse", "--verify", "--quiet", "HEAD"], repoRootPath).ExitCode == 0;
        return hasHead
            ? MakeCommandResult(RunGit(["reset", "HEAD"], repoRootPath))
            : MakeCommandResult(RunGit(["rm", "--cached", "-r", "-f", "."], repoRootPath));
    }

    public static GitCommandResult DiscardFileChanges(GitChangedFile change, string repoRootPath)
    {
        if (change.EffectiveStatus == GitChangeStatus.Untracked && !change.IsStaged)
        {
            var canonicalTarget = WorkspaceScanner.CanonicalPath(change.FullPath);
            var canonicalRoot = WorkspaceScanner.CanonicalPath(repoRootPath);
            var sep = canonicalRoot.EndsWith(Path.DirectorySeparatorChar) ? string.Empty : Path.DirectorySeparatorChar.ToString();
            var prefix = canonicalRoot + sep;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!canonicalTarget.StartsWith(prefix, comparison))
            {
                return new GitCommandResult(false, 1, string.Empty, "Refused to delete file outside repository root.");
            }
            try
            {
                if (File.Exists(change.FullPath))
                {
                    File.Delete(change.FullPath);
                }
                return new GitCommandResult(true, 0, $"Removed {change.RelativePath}", string.Empty);
            }
            catch (Exception ex)
            {
                return new GitCommandResult(false, 1, string.Empty, ex.Message);
            }
        }

        var normalized = change.RelativePath.Replace('\\', '/');
        return MakeCommandResult(RunGit(["checkout", "--", normalized], repoRootPath));
    }

    public static GitCommandResult Commit(string message, bool stageAllIfNoneStaged, string repoRootPath)
    {
        var trimmed = (message ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return new GitCommandResult(false, 1, string.Empty, "Commit message cannot be empty.");
        }

        if (stageAllIfNoneStaged)
        {
            var diffCheck = RunGit(["diff", "--cached", "--quiet"], repoRootPath);
            if (diffCheck.ExitCode == 0)
            {
                var stageRes = StageAll(repoRootPath);
                if (!stageRes.Succeeded)
                {
                    return stageRes;
                }
            }
        }

        return MakeCommandResult(RunGit(["commit", "-m", trimmed], repoRootPath));
    }

    public static GitCommandResult Push(string repoRootPath, string? branchName = null, bool setUpstreamIfNeeded = true)
    {
        var upstreamCheck = RunGit(["rev-parse", "--abbrev-ref", "--symbolic-full-name", "@{upstream}"], repoRootPath);
        if (upstreamCheck.ExitCode == 0 || !setUpstreamIfNeeded)
        {
            return MakeCommandResult(RunGit(["push"], repoRootPath));
        }

        var remotesRes = RunGit(["remote"], repoRootPath);
        var remotes = remotesRes.Stdout
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var remote = remotes.Contains("origin", StringComparer.Ordinal) ? "origin" : remotes.FirstOrDefault();
        if (string.IsNullOrEmpty(remote))
        {
            return new GitCommandResult(false, 1, string.Empty, "No Git remote is configured for this repository.");
        }

        string resolvedBranch;
        if (!string.IsNullOrWhiteSpace(branchName))
        {
            resolvedBranch = branchName.Trim();
        }
        else
        {
            var symRes = RunGit(["symbolic-ref", "--quiet", "--short", "HEAD"], repoRootPath);
            var sym = symRes.Stdout.Trim();
            if (symRes.ExitCode != 0 || sym.Length == 0)
            {
                return new GitCommandResult(false, 1, string.Empty, "Cannot push from a detached HEAD.");
            }
            resolvedBranch = sym;
        }

        return MakeCommandResult(RunGit(["push", "-u", remote, resolvedBranch], repoRootPath));
    }

    public static GitCommandResult Pull(string repoRootPath) =>
        MakeCommandResult(RunGit(["pull"], repoRootPath));

    public static GitCommandResult Fetch(string repoRootPath) =>
        MakeCommandResult(RunGit(["fetch", "--prune"], repoRootPath));

    public static GitCommandResult CheckoutBranch(string branchName, bool createNew, string repoRootPath)
    {
        var trimmed = (branchName ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return new GitCommandResult(false, 1, string.Empty, "Branch name cannot be empty.");
        }
        return createNew
            ? MakeCommandResult(RunGit(["checkout", "-b", trimmed], repoRootPath))
            : MakeCommandResult(RunGit(["checkout", trimmed], repoRootPath));
    }

    private static GitCommandResult MakeCommandResult((int ExitCode, string Stdout, string Stderr) raw) =>
        new(raw.ExitCode == 0, raw.ExitCode, raw.Stdout, raw.Stderr);

    private static (bool IsPlantUml, bool IsBpmn, bool IsWhiteboard) ClassifyExtension(string relativePath)
    {
        var ext = Path.GetExtension(relativePath).TrimStart('.').ToLowerInvariant();
        return (
            WorkspaceScanner.PlantUmlExtensions.Contains(ext),
            WorkspaceScanner.BpmnExtensions.Contains(ext),
            WorkspaceScanner.WhiteboardExtensions.Contains(ext));
    }

    private static string CombineRepoRelative(string repoRootPath, string relativePath)
    {
        var osRel = relativePath.Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(repoRootPath, osRel));
    }

    private static List<GitChangedFile> ParsePorcelainStatus(string stdout, string repoRootPath)
    {
        if (string.IsNullOrEmpty(stdout)) return [];
        var tokens = stdout.Split('\0', StringSplitOptions.None);
        int limit = stdout.EndsWith('\0') ? tokens.Length - 1 : tokens.Length;
        var results = new List<GitChangedFile>();

        int i = 0;
        while (i < limit)
        {
            var token = tokens[i];
            if (token.Length < 4)
            {
                i++;
                continue;
            }

            char x = token[0];
            char y = token[1];
            var relPath = token[3..].Replace('\\', '/');
            string? origPath = null;

            if (x is 'R' or 'C' || y is 'R' or 'C')
            {
                if (i + 1 < limit)
                {
                    origPath = tokens[i + 1].Replace('\\', '/');
                    i += 2;
                }
                else
                {
                    i++;
                }
            }
            else
            {
                i++;
            }

            var mapped = MapPorcelainCodes(x, y);
            if (mapped is null) continue;

            var fullPath = CombineRepoRelative(repoRootPath, relPath);
            var canonical = WorkspaceScanner.CanonicalPath(fullPath);
            var (isPuml, isBpmn, isWb) = ClassifyExtension(relPath);

            results.Add(new GitChangedFile(
                RelativePath: relPath,
                OriginalRelativePath: origPath,
                FullPath: fullPath,
                CanonicalPath: canonical,
                StagedStatus: mapped.Value.Staged,
                UnstagedStatus: mapped.Value.Unstaged,
                EffectiveStatus: mapped.Value.Effective,
                IsPlantUmlFile: isPuml,
                IsBpmnFile: isBpmn,
                IsWhiteboardFile: isWb));
        }

        return results
            .OrderByDescending(f => f.IsDiagramFile)
            .ThenBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static (GitChangeStatus? Staged, GitChangeStatus? Unstaged, GitChangeStatus Effective)? MapPorcelainCodes(char x, char y)
    {
        if (x == '?' && y == '?') return (null, GitChangeStatus.Untracked, GitChangeStatus.Untracked);
        if (x == '!' && y == '!') return null;
        if (x == 'U' || y == 'U' || (x == 'A' && y == 'A') || (x == 'D' && y == 'D'))
            return (GitChangeStatus.Conflicted, GitChangeStatus.Conflicted, GitChangeStatus.Conflicted);

        var staged = SingleCodeStatus(x);
        var unstaged = SingleCodeStatus(y);
        var effective = unstaged ?? staged;
        return effective is null ? null : (staged, unstaged, effective.Value);
    }

    private static GitChangeStatus? SingleCodeStatus(char code) => code switch
    {
        'M' or 'T' => GitChangeStatus.Modified,
        'A' => GitChangeStatus.Added,
        'D' => GitChangeStatus.Deleted,
        'R' or 'C' => GitChangeStatus.Renamed,
        'U' => GitChangeStatus.Conflicted,
        '?' => GitChangeStatus.Untracked,
        _ => null
    };

    private static List<GitCommitFileChange> ParseDiffTree(string stdout, string repoRootPath)
    {
        if (string.IsNullOrEmpty(stdout)) return [];
        var tokens = stdout.Split('\0', StringSplitOptions.None);
        int limit = stdout.EndsWith('\0') ? tokens.Length - 1 : tokens.Length;
        var results = new List<GitCommitFileChange>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        int i = 0;
        while (i < limit)
        {
            var statusTok = tokens[i];
            if (string.IsNullOrEmpty(statusTok))
            {
                i++;
                continue;
            }

            char first = statusTok[0];
            if (first is 'R' or 'C')
            {
                if (i + 2 >= limit) break;
                var oldPath = tokens[i + 1].Replace('\\', '/');
                var newPath = tokens[i + 2].Replace('\\', '/');
                i += 3;
                if (seen.Add(newPath))
                {
                    var fullPath = CombineRepoRelative(repoRootPath, newPath);
                    var (isPuml, isBpmn, isWb) = ClassifyExtension(newPath);
                    results.Add(new GitCommitFileChange(GitChangeStatus.Renamed, newPath, oldPath, fullPath, isPuml, isBpmn, isWb));
                }
            }
            else
            {
                if (i + 1 >= limit) break;
                var relPath = tokens[i + 1].Replace('\\', '/');
                i += 2;
                if (seen.Add(relPath))
                {
                    var status = SingleCodeStatus(first) ?? GitChangeStatus.Modified;
                    var fullPath = CombineRepoRelative(repoRootPath, relPath);
                    var (isPuml, isBpmn, isWb) = ClassifyExtension(relPath);
                    results.Add(new GitCommitFileChange(status, relPath, null, fullPath, isPuml, isBpmn, isWb));
                }
            }
        }

        return results
            .OrderByDescending(f => f.IsDiagramFile)
            .ThenBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<GitCommitEntry> ParseCommitLog(string stdout)
    {
        if (string.IsNullOrEmpty(stdout)) return [];
        var entries = new List<GitCommitEntry>();
        foreach (var rawLine in stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = rawLine.Split('\u001F');
            if (fields.Length < 7) continue;
            _ = long.TryParse(fields[3], out var ts);
            var refs = fields[5]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
            entries.Add(new GitCommitEntry(
                Hash: fields[0],
                ShortHash: fields[1],
                AuthorName: fields[2],
                Timestamp: ts,
                RelativeDate: fields[4],
                Subject: fields[6],
                Refs: refs));
        }
        return entries;
    }

    private static (int ExitCode, string Stdout, string Stderr) RunGit(IReadOnlyList<string> arguments, string workingDirectory)
    {
        try
        {
            var psi = new ProcessStartInfo("git")
            {
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
            psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add("core.quotepath=false");
            foreach (var arg in arguments)
            {
                psi.ArgumentList.Add(arg);
            }

            using var process = Process.Start(psi);
            if (process is null) return (-1, string.Empty, string.Empty);

            var outTask = process.StandardOutput.ReadToEndAsync();
            var errTask = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            Task.WaitAll(outTask, errTask);
            return (process.ExitCode, outTask.Result, errTask.Result);
        }
        catch
        {
            return (-1, string.Empty, string.Empty);
        }
    }
}
