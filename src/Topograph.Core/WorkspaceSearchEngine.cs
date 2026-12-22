using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Topograph.Core;

public sealed record WorkspaceSearchOptions(
    string Query,
    bool IsCaseSensitive = false,
    bool IsWholeWord = false,
    bool IsRegex = false,
    WorkspaceFileTypeFilter FileTypeFilter = WorkspaceFileTypeFilter.All,
    int MaxMatchesPerFile = 100,
    int MaxTotalMatches = 1000,
    int MaxFileSizeBytes = 2_000_000);

public sealed record WorkspaceSearchMatch(
    string Id,
    int LineNumber,
    int Column,
    string LineText,
    int MatchStartOffset,
    int MatchLength);

public sealed record WorkspaceSearchFileResult(
    string Id,
    FileTreeNode Node,
    string RelativePath,
    List<WorkspaceSearchMatch> Matches,
    bool IsTruncated);

public sealed record WorkspaceSearchResult(
    List<WorkspaceSearchFileResult> Files,
    int TotalMatchCount,
    int SearchedFileCount,
    bool IsTruncated,
    string? RegexError = null,
    int DurationMs = 0)
{
    public static WorkspaceSearchResult Empty { get; } = new([], 0, 0, false, null, 0);
}

public static class WorkspaceSearchEngine
{
    public static WorkspaceSearchResult Search(
        FileTreeNode root,
        WorkspaceSearchOptions options,
        IReadOnlyDictionary<string, string>? unsavedContentsByCanonicalPath = null)
    {
        var sw = Stopwatch.StartNew();
        if (string.IsNullOrEmpty(options.Query))
            return WorkspaceSearchResult.Empty;

        var patternBase = options.IsRegex ? options.Query : Regex.Escape(options.Query);
        var pattern = options.IsWholeWord ? $@"\b(?:{patternBase})\b" : patternBase;
        var regexOpts = options.IsCaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase;

        Regex regex;
        try
        {
            regex = new Regex(pattern, regexOpts, TimeSpan.FromMilliseconds(500));
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new WorkspaceSearchResult([], 0, 0, false, ex.Message, (int)sw.ElapsedMilliseconds);
        }

        var candidates = new List<(FileTreeNode Node, string RelativePath)>();
        CollectCandidates(root.Children, string.Empty, options.FileTypeFilter, candidates);

        var fileResults = new List<WorkspaceSearchFileResult>();
        int totalMatches = 0;
        int searchedFiles = 0;
        bool globalTruncated = false;

        foreach (var (node, relPath) in candidates)
        {
            if (totalMatches >= options.MaxTotalMatches)
            {
                globalTruncated = true;
                break;
            }

            string? content = null;
            if (unsavedContentsByCanonicalPath is not null)
            {
                if (unsavedContentsByCanonicalPath.TryGetValue(node.Id, out var unsaved))
                    content = unsaved;
                else if (unsavedContentsByCanonicalPath.TryGetValue(WorkspaceScanner.CanonicalPath(node.FullPath), out var unsavedCanon))
                    content = unsavedCanon;
            }

            content ??= ReadUtf8Text(node.FullPath, options.MaxFileSizeBytes);
            if (content is null) continue;

            searchedFiles++;
            int fileBudget = Math.Min(options.MaxMatchesPerFile, options.MaxTotalMatches - totalMatches);
            var (matches, fileTruncated) = FindMatches(content, node.Id, regex, fileBudget);
            if (matches.Count > 0)
            {
                fileResults.Add(new WorkspaceSearchFileResult(node.Id, node, relPath, matches, fileTruncated));
                totalMatches += matches.Count;
                if (fileTruncated && totalMatches >= options.MaxTotalMatches)
                    globalTruncated = true;
            }
        }

        sw.Stop();
        return new WorkspaceSearchResult(fileResults, totalMatches, searchedFiles, globalTruncated, null, (int)sw.ElapsedMilliseconds);
    }

    private static void CollectCandidates(
        IReadOnlyList<FileTreeNode> children,
        string prefix,
        WorkspaceFileTypeFilter filter,
        List<(FileTreeNode Node, string RelativePath)> output)
    {
        foreach (var child in children)
        {
            var rel = prefix.Length == 0 ? child.Name : $"{prefix}/{child.Name}";
            if (child.IsDirectory)
                CollectCandidates(child.Children, rel, filter, output);
            else if (child.IsEditableText && filter.Matches(child))
                output.Add((child, rel));
        }
    }

    private static string? ReadUtf8Text(string path, int maxBytes)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || fi.Length > maxBytes) return null;
            var bytes = File.ReadAllBytes(path);
            int probe = Math.Min(bytes.Length, 1024);
            for (int i = 0; i < probe; i++)
            {
                if (bytes[i] == 0) return null;
            }
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return null;
        }
    }

    private static (List<WorkspaceSearchMatch> Matches, bool Truncated) FindMatches(
        string content,
        string fileId,
        Regex regex,
        int maxMatches)
    {
        if (maxMatches <= 0) return ([], true);
        var normalized = content.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        var results = new List<WorkspaceSearchMatch>();

        for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
        {
            var rawLine = lines[lineIdx];
            if (rawLine.Length == 0) continue;

            MatchCollection hits;
            try
            {
                hits = regex.Matches(rawLine);
            }
            catch (RegexMatchTimeoutException)
            {
                continue;
            }

            foreach (Match hit in hits)
            {
                if (!hit.Success || hit.Length <= 0) continue;
                if (results.Count >= maxMatches)
                    return (results, true);

                int lineNumber = lineIdx + 1;
                int column = hit.Index + 1;
                var (snippet, mStart, mLen) = BuildSnippet(rawLine, hit.Index, hit.Length, 240);
                results.Add(new WorkspaceSearchMatch(
                    $"{fileId}:{lineNumber}:{column}:{results.Count}",
                    lineNumber,
                    column,
                    snippet,
                    mStart,
                    mLen));
            }
        }

        return (results, false);
    }

    private static (string Text, int MatchStart, int MatchLength) BuildSnippet(
        string line,
        int matchIndex,
        int matchLength,
        int maxLength)
    {
        int totalLen = line.Length;
        int lead = 0;
        while (lead < totalLen && lead < matchIndex && line[lead] is ' ' or '\t')
            lead++;

        int tail = totalLen;
        int matchEnd = matchIndex + matchLength;
        while (tail > matchEnd && line[tail - 1] is ' ' or '\t')
            tail--;

        int trimmedLen = Math.Max(0, tail - lead);
        int relStart = Math.Max(0, matchIndex - lead);
        int relLen = Math.Min(matchLength, Math.Max(0, trimmedLen - relStart));

        if (trimmedLen <= maxLength)
            return (line.Substring(lead, trimmedLen), relStart, relLen);

        int prefixKeep = Math.Min(48, relStart);
        int windowStartInTrimmed = Math.Max(0, relStart - prefixKeep);
        bool hasLeadEllipsis = windowStartInTrimmed > 0;
        int budget = Math.Max(16, maxLength - (hasLeadEllipsis ? 1 : 0));
        int rawWindowEnd = Math.Min(trimmedLen, windowStartInTrimmed + budget);
        bool hasTrailEllipsis = rawWindowEnd < trimmedLen;
        int actualEnd = hasTrailEllipsis ? Math.Max(windowStartInTrimmed + 1, rawWindowEnd - 1) : rawWindowEnd;

        int absStart = lead + windowStartInTrimmed;
        int absLen = Math.Max(0, Math.Min(totalLen - absStart, actualEnd - windowStartInTrimmed));
        var body = line.Substring(absStart, absLen);
        var outText = (hasLeadEllipsis ? "…" : string.Empty) + body + (hasTrailEllipsis ? "…" : string.Empty);
        int outMatchStart = Math.Clamp((matchIndex - absStart) + (hasLeadEllipsis ? 1 : 0), 0, outText.Length);
        int outMatchLen = Math.Min(matchLength, Math.Max(0, outText.Length - outMatchStart));
        return (outText, outMatchStart, outMatchLen);
    }
}
