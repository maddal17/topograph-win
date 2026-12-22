using System.Text.RegularExpressions;

namespace Topograph.Core;

public static partial class PlantUmlDiffEngine
{
    private enum MergeDialect { Sequence, Graph }

    private sealed record SequenceParticipant(string Id, string Keyword, string? DisplayName, int Line, string RawDeclaration);
    private sealed record SequenceMessage(string Source, string Arrow, string CanonicalArrow, string Target, string TargetModifier, string Label, int Line, string RawLine);
    private sealed record SequenceNote(string Kind, string Header, string PlacementKey, List<string> BodyLines, bool IsSingleLine, int Line);
    private sealed record GraphNodeDecl(string Id, string Keyword, string? DisplayName, int Line, string HeaderLine, List<string> Members, bool HasBody);
    private sealed record GraphRelation(string Source, string Arrow, string Target, string Label, int Line, string RawLine);

    private enum SeqEventKind { Message, Divider, Note, ControlOpen, ControlBranch, ControlClose, Auxiliary }
    private sealed record SequenceEvent(
        SeqEventKind Kind,
        int Line,
        string RawLine,
        string LcsKey,
        SequenceMessage? Msg = null,
        string? DividerText = null,
        SequenceNote? Note = null,
        string? ControlKeyword = null);

    private sealed class ParsedSequence
    {
        public List<string> Directives { get; } = [];
        public List<SequenceParticipant> Participants { get; } = [];
        public List<SequenceEvent> Events { get; } = [];
        public bool HasAutonumber { get; set; }
    }

    private sealed class ParsedGraph
    {
        public List<string> Directives { get; } = [];
        public List<GraphNodeDecl> Nodes { get; } = [];
        public List<GraphRelation> Relations { get; } = [];
        public bool HasUnsupportedSyntax { get; set; }
    }

    public static PlantUmlMergeResult AnalyzeAndMerge(string baseSource, string targetSource, bool isDarkCanvas = false)
    {
        var baseLines = NormalizeLines(baseSource);
        var targetLines = NormalizeLines(targetSource);

        var reason = DetectNonMergeableReason(baseLines, targetLines);
        if (reason is not null)
        {
            return new PlantUmlMergeResult(
                BuildStructuralFallbackReport(baseLines, targetLines),
                MergedSource: null,
                CanUseUnifiedGraph: false,
                FallbackReason: reason);
        }

        var dialect = DetectDialect(baseLines, targetLines);
        var result = dialect == MergeDialect.Sequence
            ? TryDiffAndMergeSequence(baseLines, targetLines, isDarkCanvas)
            : TryDiffAndMergeGraph(baseLines, targetLines, isDarkCanvas);

        if (result is not null) return result;

        return new PlantUmlMergeResult(
            BuildStructuralFallbackReport(baseLines, targetLines),
            MergedSource: null,
            CanUseUnifiedGraph: false,
            FallbackReason: "Diagram uses layout constructs not suited for single-graph merge; using Aligned SVG Overlay.");
    }

    private static string? DetectNonMergeableReason(List<string> baseLines, List<string> targetLines)
    {
        foreach (var raw in baseLines.Concat(targetLines))
        {
            var t = raw.Trim().ToLowerInvariant();
            if (t.StartsWith('\'') || t.StartsWith("/'")) continue;

            if (t.StartsWith("!include") || t.StartsWith("!define") || t.StartsWith("!procedure")
                || t.StartsWith("!function") || t.StartsWith("!if") || t.StartsWith("!foreach") || t.StartsWith("!while"))
            {
                return "Preprocessor directives (!include / !define / macros) detected; using Aligned SVG Overlay.";
            }
            if (t.StartsWith("@start") && !t.StartsWith("@startuml"))
            {
                return $"Specialized PlantUML dialect ({t}) detected; using Aligned SVG Overlay.";
            }
            if (t.StartsWith("nwdiag") || t.StartsWith("robust ") || t.StartsWith("concise ")
                || t.StartsWith("clock ") || t.StartsWith("binary ")
                || t.StartsWith("if (") || t.StartsWith("elseif (") || t.StartsWith("while (")
                || t == "fork" || t == "split" || t == "repeat")
            {
                return "Control-flow / timing / network diagram syntax detected; using Aligned SVG Overlay.";
            }
            if ((t.StartsWith("package ") || t.StartsWith("namespace ") || t.StartsWith("together ") || t.StartsWith("frame ")) && t.Contains('{'))
            {
                return "Nested container blocks detected; using Aligned SVG Overlay.";
            }
        }
        return null;
    }

    private static MergeDialect DetectDialect(List<string> baseLines, List<string> targetLines)
    {
        var strictGraphKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "class", "interface", "enum", "abstract", "component",
            "node", "usecase", "state", "object", "cloud", "artifact",
            "storage", "rectangle", "card", "agent"
        };
        var explicitSeqKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "participant", "boundary", "control", "collections", "queue",
            "autonumber", "activate", "deactivate", "return"
        };

        bool hasStrictGraph = false, hasExplicitSeq = false, hasSeqArrow = false;
        foreach (var raw in baseLines.Concat(targetLines))
        {
            var t = raw.Trim().ToLowerInvariant();
            if (t.Length == 0 || t.StartsWith('\'') || t.StartsWith("@start") || t.StartsWith("@end")) continue;
            var firstWord = t.Split([' ', '\t', '{'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
            if (explicitSeqKeywords.Contains(firstWord)) hasExplicitSeq = true;
            if (t.StartsWith("==") && t.EndsWith("==") && t.Length >= 4) hasExplicitSeq = true;
            if (strictGraphKeywords.Contains(firstWord) && !t.Contains("->") && !t.Contains("<-")) hasStrictGraph = true;
            if (firstWord == "entity" && t.Contains('{')) hasStrictGraph = true;
            if (t.Contains("||--") || t.Contains("}o--") || t.Contains("o{") || t.Contains("<|--") || t.Contains("*--")) hasStrictGraph = true;
            if (ParseSequenceMessage(raw.Trim(), 1) is not null) hasSeqArrow = true;
        }
        if (hasExplicitSeq && !hasStrictGraph) return MergeDialect.Sequence;
        if (hasStrictGraph && !hasExplicitSeq) return MergeDialect.Graph;
        if (hasSeqArrow && !hasStrictGraph) return MergeDialect.Sequence;
        return hasStrictGraph ? MergeDialect.Graph : MergeDialect.Sequence;
    }

    private static PlantUmlMergeResult? TryDiffAndMergeSequence(List<string> baseLines, List<string> targetLines, bool isDarkCanvas)
    {
        var baseSeq = ParseSequence(baseLines);
        var targetSeq = ParseSequence(targetLines);
        if (baseSeq.Participants.Count == 0 && baseSeq.Events.Count == 0 && targetSeq.Participants.Count == 0 && targetSeq.Events.Count == 0)
            return null;

        foreach (var ev in baseSeq.Events.Concat(targetSeq.Events))
        {
            if (ev.Msg is { } m && ColorizeSequenceArrow(m.CanonicalArrow, "#16A34A,bold") is null) return null;
        }

        var items = new List<DiagramDiffItem>();
        var unchangedBaseIds = new List<string>();
        var unchangedTargetIds = new List<string>();
        var matchedPairs = new Dictionary<string, string>(StringComparer.Ordinal);
        int addedCount = 0, removedCount = 0, modifiedCount = 0;

        var basePById = baseSeq.Participants.ToDictionary(p => p.Id, StringComparer.Ordinal);
        var targetPById = targetSeq.Participants.ToDictionary(p => p.Id, StringComparer.Ordinal);
        var participantStatusById = new Dictionary<string, DiagramDiffKind>(StringComparer.Ordinal);

        foreach (var tp in targetSeq.Participants)
        {
            if (basePById.TryGetValue(tp.Id, out var bp))
            {
                matchedPairs[$"p:{bp.Id}"] = $"p:{tp.Id}";
                if (bp.Keyword != tp.Keyword || bp.DisplayName != tp.DisplayName)
                {
                    participantStatusById[tp.Id] = DiagramDiffKind.Modified;
                    modifiedCount++;
                    var diffs = new List<DiagramPropertyDiff>();
                    if (bp.Keyword != tp.Keyword) diffs.Add(new DiagramPropertyDiff("Role", bp.Keyword, tp.Keyword));
                    if (bp.DisplayName != tp.DisplayName) diffs.Add(new DiagramPropertyDiff("Label", bp.DisplayName ?? bp.Id, tp.DisplayName ?? tp.Id));
                    items.Add(new DiagramDiffItem(
                        Id: $"p:mod:{tp.Id}",
                        KindWire: DiagramDiffKind.Modified.WireValue(),
                        ElementType: "Participant",
                        Label: tp.DisplayName ?? tp.Id,
                        Summary: $"Updated {string.Join(", ", diffs.Select(d => d.Field))}",
                        BaseElementId: bp.Id,
                        TargetElementId: tp.Id,
                        PropertyDiffs: diffs,
                        BaseLine: bp.Line,
                        TargetLine: tp.Line));
                }
                else
                {
                    unchangedBaseIds.Add(bp.Id);
                    unchangedTargetIds.Add(tp.Id);
                }
            }
            else
            {
                participantStatusById[tp.Id] = DiagramDiffKind.Added;
                addedCount++;
                items.Add(new DiagramDiffItem(
                    Id: $"p:add:{tp.Id}",
                    KindWire: DiagramDiffKind.Added.WireValue(),
                    ElementType: "Participant",
                    Label: tp.DisplayName ?? tp.Id,
                    Summary: $"Added {tp.Keyword}",
                    TargetElementId: tp.Id,
                    TargetLine: tp.Line));
            }
        }

        var removedParticipants = new List<SequenceParticipant>();
        foreach (var bp in baseSeq.Participants.Where(p => !targetPById.ContainsKey(p.Id)))
        {
            removedParticipants.Add(bp);
            removedCount++;
            items.Add(new DiagramDiffItem(
                Id: $"p:rem:{bp.Id}",
                KindWire: DiagramDiffKind.Removed.WireValue(),
                ElementType: "Participant",
                Label: bp.DisplayName ?? bp.Id,
                Summary: $"Removed {bp.Keyword}",
                BaseElementId: bp.Id,
                BaseLine: bp.Line));
        }

        var baseKeys = baseSeq.Events.Select(e => e.LcsKey).ToList();
        var targetKeys = targetSeq.Events.Select(e => e.LcsKey).ToList();
        var lcsPairs = LcsIndices(baseKeys, targetKeys);
        var matchedBaseEvIdx = new HashSet<int>(lcsPairs.Select(p => p.Item1));
        var matchedTargetEvIdx = new HashSet<int>(lcsPairs.Select(p => p.Item2));

        var modifiedTargetToBase = new Dictionary<int, int>();
        var secondaryMatchedBase = new HashSet<int>();
        var gapAnchors = lcsPairs.Concat([(baseSeq.Events.Count, targetSeq.Events.Count)]).ToList();
        int prevB = -1, prevT = -1;
        foreach (var (bAnchor, tAnchor) in gapAnchors)
        {
            int bStart = prevB + 1, tStart = prevT + 1;
            if (tStart < tAnchor && bStart < bAnchor)
            {
                for (int tIdx = tStart; tIdx < tAnchor; tIdx++)
                {
                    if (matchedTargetEvIdx.Contains(tIdx)) continue;
                    var tev = targetSeq.Events[tIdx];
                    for (int bIdx = bStart; bIdx < bAnchor; bIdx++)
                    {
                        if (!matchedBaseEvIdx.Contains(bIdx) && !secondaryMatchedBase.Contains(bIdx)
                            && CanPairAsModified(baseSeq.Events[bIdx], tev))
                        {
                            modifiedTargetToBase[tIdx] = bIdx;
                            secondaryMatchedBase.Add(bIdx);
                            break;
                        }
                    }
                }
            }
            prevB = bAnchor;
            prevT = tAnchor;
        }

        var mergedEntries = new List<(string Kind, SequenceEvent? Base, SequenceEvent? Target)>();
        int bCursor = 0, tCursor = 0;
        foreach (var (bAnchor, tAnchor) in gapAnchors)
        {
            while (bCursor < bAnchor)
            {
                if (!secondaryMatchedBase.Contains(bCursor))
                {
                    var bev = baseSeq.Events[bCursor];
                    mergedEntries.Add(("rem", bev, null));
                    if (MakeRemovedSequenceItem(bev) is { } dItem) { removedCount++; items.Add(dItem); }
                }
                bCursor++;
            }
            while (tCursor < tAnchor)
            {
                var tev = targetSeq.Events[tCursor];
                if (modifiedTargetToBase.TryGetValue(tCursor, out int bIdx))
                {
                    var bev = baseSeq.Events[bIdx];
                    mergedEntries.Add(("mod", bev, tev));
                    if (MakeModifiedSequenceItem(bev, tev) is { } dItem) { modifiedCount++; items.Add(dItem); }
                }
                else
                {
                    mergedEntries.Add(("add", null, tev));
                    if (MakeAddedSequenceItem(tev) is { } dItem) { addedCount++; items.Add(dItem); }
                }
                tCursor++;
            }
            if (bAnchor < baseSeq.Events.Count && tAnchor < targetSeq.Events.Count)
            {
                var bev = baseSeq.Events[bAnchor];
                var tev = targetSeq.Events[tAnchor];
                mergedEntries.Add(("same", bev, tev));
                unchangedBaseIds.Add($"e:{bev.Line}");
                unchangedTargetIds.Add($"e:{tev.Line}");
                bCursor++;
                tCursor++;
            }
        }

        int depth = 0;
        foreach (var (_, bev, tev) in mergedEntries)
        {
            var ev = tev ?? bev!;
            if (ev.Kind == SeqEventKind.ControlOpen) depth++;
            else if (ev.Kind == SeqEventKind.ControlBranch) { if (depth <= 0) return null; }
            else if (ev.Kind == SeqEventKind.ControlClose) { depth--; if (depth < 0) return null; }
        }
        if (depth != 0) return null;

        bool hasAutonumber = baseSeq.HasAutonumber || targetSeq.HasAutonumber;
        string mutedStroke = isDarkCanvas ? "#64748B" : "#94A3B8";
        string mutedText = isDarkCanvas ? "#94A3B8" : "#64748B";
        string mutedFill = isDarkCanvas ? "#1E293B" : "#F8FAFC";
        string mutedBorder = isDarkCanvas ? "#475569" : "#CBD5E1";
        string dividerBg = isDarkCanvas ? "#1E293B" : "#F1F5F9";
        string dividerBorder = isDarkCanvas ? "#475569" : "#CBD5E1";

        var outLines = new List<string> { "@startuml" };
        outLines.AddRange(targetSeq.Directives);
        outLines.Add("hide stereotype");
        outLines.AddRange([
            "skinparam sequence {",
            $"  LifeLineBorderColor {mutedBorder}",
            $"  DividerBackgroundColor {dividerBg}",
            $"  DividerBorderColor {dividerBorder}",
            $"  DividerFontColor {mutedText}",
            "}"
        ]);
        foreach (var kindName in new[] { "participant", "actor", "database", "boundary", "control", "entity", "collections", "queue" })
        {
            outLines.AddRange([
                $"skinparam {kindName} {{",
                $"  BackgroundColor<<diff_unchanged>> {mutedFill}",
                $"  BorderColor<<diff_unchanged>> {mutedBorder}",
                $"  FontColor<<diff_unchanged>> {mutedText}",
                "  BackgroundColor<<diff_added>> #DCFCE7",
                "  BorderColor<<diff_added>> #16A34A",
                "  FontColor<<diff_added>> #14532D",
                "  BackgroundColor<<diff_removed>> #FEE2E2",
                "  BorderColor<<diff_removed>> #DC2626",
                "  FontColor<<diff_removed>> #7F1D1D",
                "  BackgroundColor<<diff_modified>> #FEF3C7",
                "  BorderColor<<diff_modified>> #D97706",
                "  FontColor<<diff_modified>> #78350F",
                "}"
            ]);
        }

        foreach (var p in targetSeq.Participants)
        {
            var stereo = participantStatusById.TryGetValue(p.Id, out var st) ? st switch
            {
                DiagramDiffKind.Added => " <<diff_added>>",
                DiagramDiffKind.Modified => " <<diff_modified>>",
                _ => " <<diff_unchanged>>"
            } : " <<diff_unchanged>>";
            outLines.Add(ApplyParticipantStereotype(p.RawDeclaration, stereo));
        }
        foreach (var p in removedParticipants)
        {
            outLines.Add(ApplyParticipantStereotype(p.RawDeclaration, " <<diff_removed>>"));
        }

        bool autonumberPaused = false;
        void SetAutonumberPaused(bool paused)
        {
            if (!hasAutonumber || autonumberPaused == paused) return;
            outLines.Add(paused ? "autonumber stop" : "autonumber resume");
            autonumberPaused = paused;
        }

        foreach (var (kind, bev, tev) in mergedEntries)
        {
            switch (kind)
            {
                case "same" when tev is not null:
                    SetAutonumberPaused(false);
                    EmitUnchangedSequenceEvent(tev, mutedStroke, mutedText, mutedFill, outLines);
                    break;
                case "add" when tev is not null:
                    SetAutonumberPaused(false);
                    EmitAddedSequenceEvent(tev, outLines);
                    break;
                case "rem" when bev is not null:
                    if (bev.Kind == SeqEventKind.Message) SetAutonumberPaused(true);
                    EmitRemovedSequenceEvent(bev, outLines);
                    break;
                case "mod" when bev is not null && tev is not null:
                    SetAutonumberPaused(false);
                    EmitModifiedSequenceEvent(bev, tev, mutedText, outLines);
                    break;
            }
        }
        SetAutonumberPaused(false);
        outLines.Add("@enduml");

        items.Sort((a, b) => KindRank(a.Kind).CompareTo(KindRank(b.Kind)));
        var report = new DiagramDiffReport(
            FormatWire: "plantUML",
            StrategyWire: CompareStrategy.PlantUmlUnifiedGraph.WireValue(),
            AlignOffsetX: 0,
            AlignOffsetY: 0,
            Counts: new DiagramDiffCounts(addedCount, removedCount, modifiedCount, 0, unchangedTargetIds.Count),
            Items: items,
            UnchangedBaseIds: unchangedBaseIds,
            UnchangedTargetIds: unchangedTargetIds,
            MatchedIdPairs: matchedPairs,
            Warnings: []);

        return new PlantUmlMergeResult(report, string.Join("\n", outLines), CanUseUnifiedGraph: true);
    }

    private static PlantUmlMergeResult? TryDiffAndMergeGraph(List<string> baseLines, List<string> targetLines, bool isDarkCanvas)
    {
        var baseGraph = ParseGraph(baseLines);
        var targetGraph = ParseGraph(targetLines);
        if (baseGraph.HasUnsupportedSyntax || targetGraph.HasUnsupportedSyntax) return null;
        if (baseGraph.Nodes.Count == 0 && baseGraph.Relations.Count == 0 && targetGraph.Nodes.Count == 0 && targetGraph.Relations.Count == 0)
            return null;

        foreach (var rel in baseGraph.Relations.Concat(targetGraph.Relations))
        {
            if (ColorizeGraphArrow(rel.Arrow, "#16A34A,bold") is null) return null;
        }

        var items = new List<DiagramDiffItem>();
        var unchangedBaseIds = new List<string>();
        var unchangedTargetIds = new List<string>();
        var matchedPairs = new Dictionary<string, string>(StringComparer.Ordinal);
        int addedCount = 0, removedCount = 0, modifiedCount = 0;

        var baseNodesById = baseGraph.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var targetNodesById = targetGraph.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        var emittedNodes = new List<string>();

        foreach (var tn in targetGraph.Nodes)
        {
            if (baseNodesById.TryGetValue(tn.Id, out var bn))
            {
                matchedPairs[bn.Id] = tn.Id;
                var baseMemberSet = new HashSet<string>(bn.Members, StringComparer.Ordinal);
                var targetMemberSet = new HashSet<string>(tn.Members, StringComparer.Ordinal);
                var addedMembers = tn.Members.Where(m => !baseMemberSet.Contains(m)).ToList();
                var removedMembers = bn.Members.Where(m => !targetMemberSet.Contains(m)).ToList();
                bool typeChanged = bn.Keyword != tn.Keyword;
                bool nameChanged = bn.DisplayName != tn.DisplayName;

                if (typeChanged || nameChanged || addedMembers.Count > 0 || removedMembers.Count > 0)
                {
                    modifiedCount++;
                    var propDiffs = new List<DiagramPropertyDiff>();
                    if (typeChanged) propDiffs.Add(new DiagramPropertyDiff("Type", bn.Keyword, tn.Keyword));
                    if (nameChanged) propDiffs.Add(new DiagramPropertyDiff("Name", bn.DisplayName ?? bn.Id, tn.DisplayName ?? tn.Id));
                    if (addedMembers.Count > 0 || removedMembers.Count > 0)
                    {
                        propDiffs.Add(new DiagramPropertyDiff(
                            "Members",
                            removedMembers.Count > 0 ? string.Join(", ", removedMembers) : null,
                            addedMembers.Count > 0 ? string.Join(", ", addedMembers) : null));
                    }
                    items.Add(new DiagramDiffItem(
                        Id: $"n:mod:{tn.Id}",
                        KindWire: DiagramDiffKind.Modified.WireValue(),
                        ElementType: Capitalize(tn.Keyword),
                        Label: tn.DisplayName ?? tn.Id,
                        Summary: $"Updated {string.Join(", ", propDiffs.Select(d => d.Field))}",
                        BaseElementId: bn.Id,
                        TargetElementId: tn.Id,
                        PropertyDiffs: propDiffs,
                        BaseLine: bn.Line,
                        TargetLine: tn.Line));

                    var header = InjectGraphStereotype(tn.HeaderLine, "<<diff_modified>>");
                    if (tn.HasBody || removedMembers.Count > 0)
                    {
                        emittedNodes.Add(header.EndsWith('{') ? header : $"{header} {{");
                        foreach (var m in tn.Members)
                            emittedNodes.Add(baseMemberSet.Contains(m) ? $"  {m}" : $"  <color:#16A34A><b>+ {m}</b></color>");
                        foreach (var r in removedMembers)
                            emittedNodes.Add($"  <color:#DC2626><s>- {r}</s></color>");
                        emittedNodes.Add("}");
                    }
                    else
                    {
                        emittedNodes.Add(header);
                    }
                }
                else
                {
                    unchangedBaseIds.Add(bn.Id);
                    unchangedTargetIds.Add(tn.Id);
                    var header = InjectGraphStereotype(tn.HeaderLine, "<<diff_unchanged>>");
                    if (tn.HasBody)
                    {
                        emittedNodes.Add(header.EndsWith('{') ? header : $"{header} {{");
                        foreach (var m in tn.Members) emittedNodes.Add($"  {m}");
                        emittedNodes.Add("}");
                    }
                    else
                    {
                        emittedNodes.Add(header);
                    }
                }
            }
            else
            {
                addedCount++;
                items.Add(new DiagramDiffItem(
                    Id: $"n:add:{tn.Id}",
                    KindWire: DiagramDiffKind.Added.WireValue(),
                    ElementType: Capitalize(tn.Keyword),
                    Label: tn.DisplayName ?? tn.Id,
                    Summary: $"Added {tn.Keyword}",
                    TargetElementId: tn.Id,
                    TargetLine: tn.Line));
                var header = InjectGraphStereotype(tn.HeaderLine, "<<diff_added>>");
                if (tn.HasBody)
                {
                    emittedNodes.Add(header.EndsWith('{') ? header : $"{header} {{");
                    foreach (var m in tn.Members) emittedNodes.Add($"  {m}");
                    emittedNodes.Add("}");
                }
                else
                {
                    emittedNodes.Add(header);
                }
            }
        }

        foreach (var bn in baseGraph.Nodes.Where(n => !targetNodesById.ContainsKey(n.Id)))
        {
            removedCount++;
            items.Add(new DiagramDiffItem(
                Id: $"n:rem:{bn.Id}",
                KindWire: DiagramDiffKind.Removed.WireValue(),
                ElementType: Capitalize(bn.Keyword),
                Label: bn.DisplayName ?? bn.Id,
                Summary: $"Removed {bn.Keyword}",
                BaseElementId: bn.Id,
                BaseLine: bn.Line));
            var header = InjectGraphStereotype(bn.HeaderLine, "<<diff_removed>>");
            if (bn.HasBody)
            {
                emittedNodes.Add(header.EndsWith('{') ? header : $"{header} {{");
                foreach (var m in bn.Members) emittedNodes.Add($"  {m}");
                emittedNodes.Add("}");
            }
            else
            {
                emittedNodes.Add(header);
            }
        }

        var baseRelKeys = baseGraph.Relations.Select(r => $"{r.Source}|{r.Arrow}|{r.Target}|{r.Label}").ToList();
        var targetRelKeys = targetGraph.Relations.Select(r => $"{r.Source}|{r.Arrow}|{r.Target}|{r.Label}").ToList();
        var relLcs = LcsIndices(baseRelKeys, targetRelKeys);
        var matchedBaseRels = new HashSet<int>(relLcs.Select(p => p.Item1));
        var matchedTargetRels = new HashSet<int>(relLcs.Select(p => p.Item2));

        var modRelMap = new Dictionary<int, int>();
        var secondaryMatchedBaseRels = new HashSet<int>();
        for (int tIdx = 0; tIdx < targetGraph.Relations.Count; tIdx++)
        {
            if (matchedTargetRels.Contains(tIdx)) continue;
            var tr = targetGraph.Relations[tIdx];
            for (int bIdx = 0; bIdx < baseGraph.Relations.Count; bIdx++)
            {
                if (!matchedBaseRels.Contains(bIdx) && !secondaryMatchedBaseRels.Contains(bIdx)
                    && baseGraph.Relations[bIdx].Source == tr.Source && baseGraph.Relations[bIdx].Target == tr.Target)
                {
                    modRelMap[tIdx] = bIdx;
                    secondaryMatchedBaseRels.Add(bIdx);
                    break;
                }
            }
        }

        string mutedStroke = isDarkCanvas ? "#64748B" : "#94A3B8";
        string mutedText = isDarkCanvas ? "#94A3B8" : "#64748B";
        var emittedRels = new List<string>();

        for (int tIdx = 0; tIdx < targetGraph.Relations.Count; tIdx++)
        {
            var tr = targetGraph.Relations[tIdx];
            if (matchedTargetRels.Contains(tIdx))
            {
                unchangedTargetIds.Add($"r:{tr.Line}");
                var styled = ColorizeGraphArrow(tr.Arrow, mutedStroke) ?? tr.Arrow;
                var suffix = string.IsNullOrEmpty(tr.Label) ? "" : $" : <color:{mutedText}>{EscapeLabel(tr.Label)}</color>";
                emittedRels.Add($"{tr.Source} {styled} {tr.Target}{suffix}");
            }
            else if (modRelMap.TryGetValue(tIdx, out int bIdx))
            {
                var br = baseGraph.Relations[bIdx];
                modifiedCount++;
                var propDiffs = new List<DiagramPropertyDiff>();
                if (br.Label != tr.Label) propDiffs.Add(new DiagramPropertyDiff("Label", br.Label, tr.Label));
                if (br.Arrow != tr.Arrow) propDiffs.Add(new DiagramPropertyDiff("Link", br.Arrow, tr.Arrow));
                items.Add(new DiagramDiffItem(
                    Id: $"r:mod:{tr.Line}:{tr.Source}->{tr.Target}",
                    KindWire: DiagramDiffKind.Modified.WireValue(),
                    ElementType: "Relation",
                    Label: $"{tr.Source} \u2192 {tr.Target}",
                    Summary: $"Updated {string.Join(", ", propDiffs.Select(d => d.Field))}",
                    PropertyDiffs: propDiffs,
                    BaseLine: br.Line,
                    TargetLine: tr.Line));
                var styled = ColorizeGraphArrow(tr.Arrow, "#D97706,bold") ?? tr.Arrow;
                var lbl = br.Label == tr.Label
                    ? $"[~] {EscapeLabel(tr.Label)}"
                    : $"[~] {EscapeLabel(br.Label)} \u2192 {EscapeLabel(tr.Label)}";
                emittedRels.Add($"{tr.Source} {styled} {tr.Target} : <color:#D97706><b>{lbl}</b></color>");
            }
            else
            {
                addedCount++;
                items.Add(new DiagramDiffItem(
                    Id: $"r:add:{tr.Line}:{tr.Source}->{tr.Target}",
                    KindWire: DiagramDiffKind.Added.WireValue(),
                    ElementType: "Relation",
                    Label: $"{tr.Source} \u2192 {tr.Target}{(string.IsNullOrEmpty(tr.Label) ? "" : $": {tr.Label}")}",
                    Summary: "Added relation",
                    TargetLine: tr.Line));
                var styled = ColorizeGraphArrow(tr.Arrow, "#16A34A,bold") ?? tr.Arrow;
                var lbl = string.IsNullOrEmpty(tr.Label) ? "[+]" : $"[+] {EscapeLabel(tr.Label)}";
                emittedRels.Add($"{tr.Source} {styled} {tr.Target} : <color:#16A34A><b>{lbl}</b></color>");
            }
        }

        for (int bIdx = 0; bIdx < baseGraph.Relations.Count; bIdx++)
        {
            if (matchedBaseRels.Contains(bIdx) || secondaryMatchedBaseRels.Contains(bIdx)) continue;
            var br = baseGraph.Relations[bIdx];
            removedCount++;
            items.Add(new DiagramDiffItem(
                Id: $"r:rem:{br.Line}:{br.Source}->{br.Target}",
                KindWire: DiagramDiffKind.Removed.WireValue(),
                ElementType: "Relation",
                Label: $"{br.Source} \u2192 {br.Target}{(string.IsNullOrEmpty(br.Label) ? "" : $": {br.Label}")}",
                Summary: "Removed relation",
                BaseLine: br.Line));
            var styled = ColorizeGraphArrow(br.Arrow, "#DC2626,dashed") ?? br.Arrow;
            var lbl = string.IsNullOrEmpty(br.Label) ? "[-]" : $"[-] {EscapeLabel(br.Label)}";
            emittedRels.Add($"{br.Source} {styled} {br.Target} : <color:#DC2626><s>{lbl}</s></color>");
        }

        var outLines = new List<string> { "@startuml" };
        foreach (var dir in targetGraph.Directives)
        {
            if (dir.Contains("monochrome", StringComparison.OrdinalIgnoreCase)) continue;
            outLines.Add(dir);
        }
        outLines.AddRange([
            "hide stereotype",
            "skinparam class {",
            "  BackgroundColor<<diff_added>> #DCFCE7",
            "  BorderColor<<diff_added>> #16A34A",
            "  BackgroundColor<<diff_removed>> #FEE2E2",
            "  BorderColor<<diff_removed>> #DC2626",
            "  BackgroundColor<<diff_modified>> #FEF3C7",
            "  BorderColor<<diff_modified>> #D97706",
            $"  BackgroundColor<<diff_unchanged>> {(isDarkCanvas ? "#1E293B" : "#F8FAFC")}",
            $"  BorderColor<<diff_unchanged>> {mutedStroke}",
            "}"
        ]);
        foreach (var compType in new[] { "entity", "component", "node", "database", "rectangle", "state", "interface", "enum", "usecase", "actor" })
        {
            outLines.AddRange([
                $"skinparam {compType} {{",
                "  BackgroundColor<<diff_added>> #DCFCE7",
                "  BorderColor<<diff_added>> #16A34A",
                "  BackgroundColor<<diff_removed>> #FEE2E2",
                "  BorderColor<<diff_removed>> #DC2626",
                "  BackgroundColor<<diff_modified>> #FEF3C7",
                "  BorderColor<<diff_modified>> #D97706",
                "}"
            ]);
        }
        outLines.AddRange(emittedNodes);
        outLines.AddRange(emittedRels);
        outLines.Add("@enduml");

        items.Sort((a, b) => KindRank(a.Kind).CompareTo(KindRank(b.Kind)));
        var report = new DiagramDiffReport(
            FormatWire: "plantUML",
            StrategyWire: CompareStrategy.PlantUmlUnifiedGraph.WireValue(),
            AlignOffsetX: 0,
            AlignOffsetY: 0,
            Counts: new DiagramDiffCounts(addedCount, removedCount, modifiedCount, 0, unchangedTargetIds.Count),
            Items: items,
            UnchangedBaseIds: unchangedBaseIds,
            UnchangedTargetIds: unchangedTargetIds,
            MatchedIdPairs: matchedPairs,
            Warnings: []);

        return new PlantUmlMergeResult(report, string.Join("\n", outLines), CanUseUnifiedGraph: true);
    }

    public static DiagramDiffReport BuildStructuralFallbackReport(string baseSource, string targetSource) =>
        BuildStructuralFallbackReport(NormalizeLines(baseSource), NormalizeLines(targetSource));

    private static DiagramDiffReport BuildStructuralFallbackReport(List<string> baseLines, List<string> targetLines)
    {
        var baseSem = ExtractSemanticLines(baseLines);
        var targetSem = ExtractSemanticLines(targetLines);
        var lcs = LcsIndices(baseSem.Select(x => x.Normalized).ToList(), targetSem.Select(x => x.Normalized).ToList());
        var matchedBase = new HashSet<int>(lcs.Select(p => p.Item1));
        var matchedTarget = new HashSet<int>(lcs.Select(p => p.Item2));

        var items = new List<DiagramDiffItem>();
        int added = 0, removed = 0;
        for (int i = 0; i < targetSem.Count; i++)
        {
            if (matchedTarget.Contains(i)) continue;
            added++;
            var item = targetSem[i];
            items.Add(new DiagramDiffItem(
                Id: $"l:add:{item.Line}",
                KindWire: DiagramDiffKind.Added.WireValue(),
                ElementType: "Statement",
                Label: item.Raw,
                Summary: $"Added in Target (Line {item.Line})",
                TargetLine: item.Line));
        }
        for (int i = 0; i < baseSem.Count; i++)
        {
            if (matchedBase.Contains(i)) continue;
            removed++;
            var item = baseSem[i];
            items.Add(new DiagramDiffItem(
                Id: $"l:rem:{item.Line}",
                KindWire: DiagramDiffKind.Removed.WireValue(),
                ElementType: "Statement",
                Label: item.Raw,
                Summary: $"Removed from Base (Line {item.Line})",
                BaseLine: item.Line));
        }

        items.Sort((a, b) => KindRank(a.Kind).CompareTo(KindRank(b.Kind)));
        return new DiagramDiffReport(
            FormatWire: "plantUML",
            StrategyWire: CompareStrategy.PlantUmlSvgOverlay.WireValue(),
            AlignOffsetX: 0,
            AlignOffsetY: 0,
            Counts: new DiagramDiffCounts(added, removed, 0, 0, lcs.Count),
            Items: items,
            UnchangedBaseIds: [],
            UnchangedTargetIds: [],
            MatchedIdPairs: new Dictionary<string, string>(),
            Warnings: []);
    }

    private static List<(int Line, string Raw, string Normalized)> ExtractSemanticLines(List<string> lines)
    {
        var list = new List<(int, string, string)>();
        for (int i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            var lower = trimmed.ToLowerInvariant();
            if (trimmed.Length == 0 || lower.StartsWith('\'') || lower.StartsWith("@start") || lower.StartsWith("@end")) continue;
            var norm = WhitespaceRegex().Replace(trimmed, " ");
            list.Add((i + 1, trimmed, norm));
        }
        return list;
    }

    private static ParsedSequence ParseSequence(List<string> lines)
    {
        var parsed = new ParsedSequence();
        var pKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "participant", "actor", "boundary", "control", "entity", "database", "collections", "queue" };
        var controlOpenKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "alt", "opt", "loop", "par", "break", "critical", "group" };
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        void RegisterImplicit(string rawId, int line)
        {
            var id = StripQuotes(rawId);
            if (!string.IsNullOrEmpty(id) && seenIds.Add(id))
            {
                parsed.Participants.Add(new SequenceParticipant(id, "participant", null, line, $"participant {rawId}"));
            }
        }

        int idx = 0;
        bool inBlockComment = false;
        while (idx < lines.Count)
        {
            int lineNum = idx + 1;
            var rawLine = lines[idx];
            idx++;
            var trimmed = rawLine.Trim();
            var lower = trimmed.ToLowerInvariant();

            if (inBlockComment)
            {
                if (trimmed.Contains("'/")) inBlockComment = false;
                continue;
            }
            if (lower.StartsWith("/'"))
            {
                if (!lower[2..].Contains("'/")) inBlockComment = true;
                continue;
            }
            if (trimmed.Length == 0 || lower.StartsWith('\'') || lower.StartsWith("@start") || lower.StartsWith("@end")) continue;

            if ((lower.StartsWith("skinparam") && trimmed.EndsWith('{')) || lower.StartsWith("<style>"))
            {
                bool isStyleTag = lower.StartsWith("<style>");
                var block = new List<string> { trimmed };
                int depth = 1;
                while (idx < lines.Count && depth > 0)
                {
                    var inner = lines[idx];
                    var innerTrim = inner.Trim();
                    var innerLower = innerTrim.ToLowerInvariant();
                    idx++;
                    if (innerLower.Contains("monochrome")) continue;
                    block.Add(inner);
                    if (isStyleTag)
                    {
                        if (innerLower.Contains("</style>")) depth = 0;
                    }
                    else
                    {
                        foreach (var ch in innerTrim)
                        {
                            if (ch == '{') depth++;
                            else if (ch == '}') depth--;
                        }
                    }
                }
                parsed.Directives.Add(string.Join("\n", block));
                continue;
            }

            var firstWord = lower.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
            if ((lower == "title" || lower == "header" || lower == "footer" || lower == "legend") && lower == firstWord)
            {
                var closeMarker = $"end {lower}";
                var block = new List<string> { trimmed };
                while (idx < lines.Count)
                {
                    var inner = lines[idx];
                    idx++;
                    block.Add(inner);
                    if (inner.Trim().Equals(closeMarker, StringComparison.OrdinalIgnoreCase)) break;
                }
                parsed.Directives.Add(string.Join("\n", block));
                continue;
            }

            if (lower == "autonumber" || lower.StartsWith("autonumber "))
            {
                parsed.HasAutonumber = true;
                if (parsed.Events.Count == 0)
                    parsed.Directives.Add(trimmed);
                else
                    parsed.Events.Add(new SequenceEvent(SeqEventKind.Auxiliary, lineNum, trimmed, $"aux|{WhitespaceRegex().Replace(lower, " ")}"));
                continue;
            }

            if (IsDirectiveLine(lower))
            {
                if (!lower.Contains("monochrome")) parsed.Directives.Add(trimmed);
                continue;
            }

            if (trimmed.StartsWith("==") && trimmed.EndsWith("==") && trimmed.Length >= 4)
            {
                var divText = trimmed[2..^2].Trim();
                parsed.Events.Add(new SequenceEvent(SeqEventKind.Divider, lineNum, trimmed, $"div|{divText}", DividerText: divText));
                continue;
            }

            if (firstWord is "note" or "rnote" or "hnote")
            {
                int colonIdx = FindNoteColonIndex(trimmed);
                if (colonIdx >= 0)
                {
                    var hdr = trimmed[..colonIdx].Trim();
                    var body = trimmed[(colonIdx + 1)..].Trim();
                    var pKey = NormalizeNotePlacement(hdr);
                    var note = new SequenceNote(firstWord, hdr, pKey, [body], IsSingleLine: true, lineNum);
                    parsed.Events.Add(new SequenceEvent(SeqEventKind.Note, lineNum, trimmed, $"note|{pKey}|{body}", Note: note));
                }
                else
                {
                    var bodyLines = new List<string>();
                    var endMarker = $"end {firstWord}";
                    while (idx < lines.Count)
                    {
                        var innerTrim = lines[idx].Trim();
                        idx++;
                        if (innerTrim.Equals(endMarker, StringComparison.OrdinalIgnoreCase)
                            || innerTrim.Equals("end note", StringComparison.OrdinalIgnoreCase)) break;
                        bodyLines.Add(innerTrim);
                    }
                    var pKey = NormalizeNotePlacement(trimmed);
                    var note = new SequenceNote(firstWord, trimmed, pKey, bodyLines, IsSingleLine: false, lineNum);
                    parsed.Events.Add(new SequenceEvent(SeqEventKind.Note, lineNum, trimmed, $"note|{pKey}|{string.Join("\n", bodyLines)}", Note: note));
                }
                continue;
            }

            if (controlOpenKeywords.Contains(firstWord))
            {
                var norm = WhitespaceRegex().Replace(trimmed, " ");
                parsed.Events.Add(new SequenceEvent(SeqEventKind.ControlOpen, lineNum, trimmed, $"copen|{firstWord}|{norm}", ControlKeyword: firstWord));
                continue;
            }
            if (firstWord == "else")
            {
                var norm = WhitespaceRegex().Replace(trimmed, " ");
                parsed.Events.Add(new SequenceEvent(SeqEventKind.ControlBranch, lineNum, trimmed, $"cbranch|{norm}"));
                continue;
            }
            if (lower == "end")
            {
                parsed.Events.Add(new SequenceEvent(SeqEventKind.ControlClose, lineNum, trimmed, "cclose"));
                continue;
            }

            if (pKeywords.Contains(firstWord))
            {
                var pm = SequenceParticipantRegex().Match(trimmed);
                if (pm.Success)
                {
                    var kw = pm.Groups[1].Value.ToLowerInvariant();
                    var rest = pm.Groups[2].Value.Trim();
                    var (id, display) = ParseAliasAndDisplay(rest);
                    if (seenIds.Add(id))
                        parsed.Participants.Add(new SequenceParticipant(id, kw, display, lineNum, trimmed));
                    continue;
                }
            }

            if (ParseSequenceMessage(trimmed, lineNum) is { } msg)
            {
                RegisterImplicit(msg.Source.Contains(' ') ? $"\"{msg.Source}\"" : msg.Source, lineNum);
                RegisterImplicit(msg.Target.Contains(' ') ? $"\"{msg.Target}\"" : msg.Target, lineNum);
                parsed.Events.Add(new SequenceEvent(
                    SeqEventKind.Message,
                    lineNum,
                    trimmed,
                    $"msg|{msg.Source}|{msg.CanonicalArrow}|{msg.Target}|{msg.Label}",
                    Msg: msg));
                continue;
            }

            if (firstWord is "activate" or "deactivate" or "destroy" or "return" or "ref" || trimmed == "..." || trimmed == "|||")
            {
                parsed.Events.Add(new SequenceEvent(SeqEventKind.Auxiliary, lineNum, trimmed, $"aux|{WhitespaceRegex().Replace(lower, " ")}"));
                continue;
            }

            if (parsed.Events.Count == 0 && !lower.Contains("->") && !lower.Contains("<-"))
                parsed.Directives.Add(trimmed);
            else
                parsed.Events.Add(new SequenceEvent(SeqEventKind.Auxiliary, lineNum, trimmed, $"aux|{WhitespaceRegex().Replace(lower, " ")}"));
        }
        return parsed;
    }

    private static SequenceMessage? ParseSequenceMessage(string trimmed, int line)
    {
        if (string.IsNullOrEmpty(trimmed)) return null;
        int n = trimmed.Length, i = 0;
        void SkipSpaces() { while (i < n && (trimmed[i] == ' ' || trimmed[i] == '\t')) i++; }
        string? ReadParticipant()
        {
            SkipSpaces();
            if (i >= n) return null;
            if (trimmed[i] == '"')
            {
                i++;
                int start = i;
                while (i < n && trimmed[i] != '"') i++;
                if (i >= n) return null;
                var tok = trimmed[start..i];
                i++;
                return tok;
            }
            int s = i;
            while (i < n)
            {
                char c = trimmed[i];
                if (c is ' ' or '\t' or ':' or '[' or '-' or '<' or '>' or '\\' or '/') break;
                if (c is 'o' or 'x' && i + 1 < n && trimmed[i + 1] == '-') break;
                i++;
            }
            return i > s ? trimmed[s..i] : null;
        }

        var src = ReadParticipant();
        if (string.IsNullOrEmpty(src)) return null;
        SkipSpaces();
        if (i >= n) return null;

        int arrowStart = i, bracketDepth = 0;
        while (i < n)
        {
            char c = trimmed[i];
            if (c == '[') { bracketDepth++; i++; continue; }
            if (c == ']') { bracketDepth = Math.Max(0, bracketDepth - 1); i++; continue; }
            if (bracketDepth > 0) { i++; continue; }
            if (c is ' ' or '\t' or ':' or '"') break;
            if (c is '<' or '>' or '-' or '\\' or '/' or 'o' or 'x') i++;
            else break;
        }
        var arrow = trimmed[arrowStart..i];
        var canonical = StripArrowBracketStyle(arrow);
        if (arrow.Length == 0 || !canonical.Contains('-') || (!canonical.Contains('>') && !canonical.Contains('<'))
            || canonical.Contains('|') || canonical.Contains('}') || canonical.Contains('{'))
            return null;

        var dst = ReadParticipant();
        if (string.IsNullOrEmpty(dst)) return null;

        SkipSpaces();
        var targetMod = string.Empty;
        if (i + 1 < n)
        {
            var two = trimmed.Substring(i, 2);
            if (two is "++" or "--" or "**" or "!!")
            {
                targetMod = two;
                i += 2;
                SkipSpaces();
                if (i < n && trimmed[i] == '#')
                {
                    int cStart = i;
                    while (i < n && trimmed[i] is not (' ' or '\t' or ':')) i++;
                    targetMod += " " + trimmed[cStart..i];
                    SkipSpaces();
                }
            }
        }

        var label = string.Empty;
        if (i < n)
        {
            if (trimmed[i] != ':') return null;
            i++;
            if (i < n) label = trimmed[i..].Trim();
        }
        return new SequenceMessage(src, arrow, canonical, dst, targetMod, label, line, trimmed);
    }

    private static string StripArrowBracketStyle(string arrow)
    {
        var s = Regex.Replace(arrow, @"-\[[^\]]+\]-", "-");
        return Regex.Replace(s, @"\[[^\]]+\]", "");
    }

    private static bool CanPairAsModified(SequenceEvent b, SequenceEvent t) => (b.Kind, t.Kind) switch
    {
        (SeqEventKind.Message, SeqEventKind.Message) => b.Msg!.Source == t.Msg!.Source && b.Msg!.Target == t.Msg!.Target,
        (SeqEventKind.Note, SeqEventKind.Note) => b.Note!.PlacementKey == t.Note!.PlacementKey,
        (SeqEventKind.Divider, SeqEventKind.Divider) => true,
        _ => false
    };

    private static DiagramDiffItem? MakeRemovedSequenceItem(SequenceEvent ev) => ev.Kind switch
    {
        SeqEventKind.Message when ev.Msg is { } bm => new DiagramDiffItem(
            $"m:rem:{bm.Line}:{bm.Source}->{bm.Target}", DiagramDiffKind.Removed.WireValue(), "Message",
            $"{bm.Source} \u2192 {bm.Target}: {bm.Label}", "Removed message", BaseLine: bm.Line),
        SeqEventKind.Note when ev.Note is { } bn => new DiagramDiffItem(
            $"note:rem:{bn.Line}", DiagramDiffKind.Removed.WireValue(), "Note",
            bn.BodyLines.FirstOrDefault() ?? bn.Header, "Removed note", BaseLine: bn.Line),
        SeqEventKind.Divider => new DiagramDiffItem(
            $"div:rem:{ev.Line}", DiagramDiffKind.Removed.WireValue(), "Divider",
            ev.DividerText ?? "", "Removed section divider", BaseLine: ev.Line),
        _ => null
    };

    private static DiagramDiffItem? MakeAddedSequenceItem(SequenceEvent ev) => ev.Kind switch
    {
        SeqEventKind.Message when ev.Msg is { } tm => new DiagramDiffItem(
            $"m:add:{tm.Line}:{tm.Source}->{tm.Target}", DiagramDiffKind.Added.WireValue(), "Message",
            $"{tm.Source} \u2192 {tm.Target}: {tm.Label}", "Added message", TargetLine: tm.Line),
        SeqEventKind.Note when ev.Note is { } tn => new DiagramDiffItem(
            $"note:add:{tn.Line}", DiagramDiffKind.Added.WireValue(), "Note",
            tn.BodyLines.FirstOrDefault() ?? tn.Header, "Added note", TargetLine: tn.Line),
        SeqEventKind.Divider => new DiagramDiffItem(
            $"div:add:{ev.Line}", DiagramDiffKind.Added.WireValue(), "Divider",
            ev.DividerText ?? "", "Added section divider", TargetLine: ev.Line),
        _ => null
    };

    private static DiagramDiffItem? MakeModifiedSequenceItem(SequenceEvent b, SequenceEvent t) => (b.Kind, t.Kind) switch
    {
        (SeqEventKind.Message, SeqEventKind.Message) when b.Msg is { } bm && t.Msg is { } tm => new DiagramDiffItem(
            $"m:mod:{tm.Line}:{tm.Source}->{tm.Target}", DiagramDiffKind.Modified.WireValue(), "Message",
            $"{tm.Source} \u2192 {tm.Target}: {tm.Label}", "Updated message",
            PropertyDiffs: BuildMsgPropDiffs(bm, tm), BaseLine: bm.Line, TargetLine: tm.Line),
        (SeqEventKind.Note, SeqEventKind.Note) when b.Note is { } bn && t.Note is { } tn => new DiagramDiffItem(
            $"note:mod:{tn.Line}", DiagramDiffKind.Modified.WireValue(), "Note",
            tn.BodyLines.FirstOrDefault() ?? tn.Header, "Updated note body",
            PropertyDiffs: [new DiagramPropertyDiff("Content", string.Join("\n", bn.BodyLines), string.Join("\n", tn.BodyLines))],
            BaseLine: bn.Line, TargetLine: tn.Line),
        (SeqEventKind.Divider, SeqEventKind.Divider) => new DiagramDiffItem(
            $"div:mod:{t.Line}", DiagramDiffKind.Modified.WireValue(), "Divider",
            t.DividerText ?? "", "Renamed section divider",
            PropertyDiffs: [new DiagramPropertyDiff("Section", b.DividerText, t.DividerText)],
            BaseLine: b.Line, TargetLine: t.Line),
        _ => null
    };

    private static List<DiagramPropertyDiff> BuildMsgPropDiffs(SequenceMessage bm, SequenceMessage tm)
    {
        var list = new List<DiagramPropertyDiff>();
        if (bm.Label != tm.Label) list.Add(new DiagramPropertyDiff("Message", bm.Label, tm.Label));
        if (bm.CanonicalArrow != tm.CanonicalArrow) list.Add(new DiagramPropertyDiff("Arrow", bm.CanonicalArrow, tm.CanonicalArrow));
        return list;
    }

    private static void EmitUnchangedSequenceEvent(SequenceEvent ev, string mutedStroke, string mutedText, string mutedFill, List<string> outLines)
    {
        switch (ev.Kind)
        {
            case SeqEventKind.Message when ev.Msg is { } m:
                var arrow = ColorizeSequenceArrow(m.CanonicalArrow, mutedStroke) ?? m.CanonicalArrow;
                var mod = string.IsNullOrEmpty(m.TargetModifier) ? "" : $" {m.TargetModifier}";
                if (string.IsNullOrEmpty(m.Label))
                    outLines.Add($"{FormatSeqRef(m.Source)} {arrow} {FormatSeqRef(m.Target)}{mod}");
                else
                    outLines.Add($"{FormatSeqRef(m.Source)} {arrow} {FormatSeqRef(m.Target)}{mod} : {WrapLabelLines(m.Label, $"<color:{mutedText}>", "</color>")}");
                break;
            case SeqEventKind.Divider:
                outLines.Add($"== {WrapPlainLine(ev.DividerText ?? "", $"<color:{mutedText}>", "</color>")} ==");
                break;
            case SeqEventKind.Note when ev.Note is { } n:
                var hdr = ApplyNoteColor(n.Header, mutedFill);
                if (n.IsSingleLine)
                    outLines.Add($"{hdr} : {WrapLabelLines(n.BodyLines.FirstOrDefault() ?? "", $"<color:{mutedText}>", "</color>")}");
                else
                {
                    outLines.Add(hdr);
                    foreach (var line in n.BodyLines) outLines.Add("  " + WrapPlainLine(line, $"<color:{mutedText}>", "</color>"));
                    outLines.Add($"end {n.Kind}");
                }
                break;
            default:
                outLines.Add(ev.RawLine);
                break;
        }
    }

    private static void EmitAddedSequenceEvent(SequenceEvent ev, List<string> outLines)
    {
        switch (ev.Kind)
        {
            case SeqEventKind.Message when ev.Msg is { } m:
                var arrow = ColorizeSequenceArrow(m.CanonicalArrow, "#16A34A,bold") ?? m.CanonicalArrow;
                var mod = string.IsNullOrEmpty(m.TargetModifier) ? "" : $" {m.TargetModifier}";
                var txt = string.IsNullOrEmpty(m.Label) ? "[+]" : $"[+] {m.Label}";
                outLines.Add($"{FormatSeqRef(m.Source)} {arrow} {FormatSeqRef(m.Target)}{mod} : {WrapLabelLines(txt, "<color:#16A34A><b>", "</b></color>")}");
                break;
            case SeqEventKind.Divider:
                outLines.Add($"== {WrapPlainLine($"[+] {ev.DividerText}", "<color:#16A34A><b>", "</b></color>")} ==");
                break;
            case SeqEventKind.Note when ev.Note is { } n:
                var hdr = ApplyNoteColor(n.Header, "#DCFCE7");
                if (n.IsSingleLine)
                    outLines.Add($"{hdr} : {WrapLabelLines($"[+] {n.BodyLines.FirstOrDefault() ?? ""}", "<color:#14532D><b>", "</b></color>")}");
                else
                {
                    outLines.Add(hdr);
                    foreach (var line in n.BodyLines) outLines.Add("  " + WrapPlainLine(line, "<color:#14532D><b>", "</b></color>"));
                    outLines.Add($"end {n.Kind}");
                }
                break;
            default:
                outLines.Add(ev.RawLine);
                break;
        }
    }

    private static void EmitRemovedSequenceEvent(SequenceEvent ev, List<string> outLines)
    {
        switch (ev.Kind)
        {
            case SeqEventKind.Message when ev.Msg is { } m:
                var arrow = ColorizeSequenceArrow(m.CanonicalArrow, "#DC2626,dashed") ?? m.CanonicalArrow;
                var txt = string.IsNullOrEmpty(m.Label) ? "[-]" : $"[-] {m.Label}";
                outLines.Add($"{FormatSeqRef(m.Source)} {arrow} {FormatSeqRef(m.Target)} : {WrapLabelLines(txt, "<color:#DC2626><s>", "</s></color>")}");
                break;
            case SeqEventKind.Divider:
                outLines.Add($"== {WrapPlainLine($"[-] {ev.DividerText}", "<color:#DC2626><s>", "</s></color>")} ==");
                break;
            case SeqEventKind.Note when ev.Note is { } n:
                var hdr = ApplyNoteColor(n.Header, "#FEE2E2");
                if (n.IsSingleLine)
                    outLines.Add($"{hdr} : {WrapLabelLines($"[-] {n.BodyLines.FirstOrDefault() ?? ""}", "<color:#7F1D1D><s>", "</s></color>")}");
                else
                {
                    outLines.Add(hdr);
                    foreach (var line in n.BodyLines) outLines.Add("  " + WrapPlainLine(line, "<color:#7F1D1D><s>", "</s></color>"));
                    outLines.Add($"end {n.Kind}");
                }
                break;
            default:
                outLines.Add(ev.RawLine);
                break;
        }
    }

    private static void EmitModifiedSequenceEvent(SequenceEvent bev, SequenceEvent tev, string mutedText, List<string> outLines)
    {
        if (bev.Msg is { } bm && tev.Msg is { } tm)
        {
            var arrow = ColorizeSequenceArrow(tm.CanonicalArrow, "#D97706,bold") ?? tm.CanonicalArrow;
            var mod = string.IsNullOrEmpty(tm.TargetModifier) ? "" : $" {tm.TargetModifier}";
            string lbl = (bm.Label == tm.Label || string.IsNullOrEmpty(bm.Label))
                ? WrapLabelLines($"[~] {tm.Label}", "<color:#D97706><b>", "</b></color>")
                : $"{WrapLabelLines(bm.Label, "<color:#DC2626><s>", "</s></color>")}\\n{WrapLabelLines($"[~] {tm.Label}", "<color:#D97706><b>", "</b></color>")}";
            outLines.Add($"{FormatSeqRef(tm.Source)} {arrow} {FormatSeqRef(tm.Target)}{mod} : {lbl}");
        }
        else if (bev.Note is { } bn && tev.Note is { } tn)
        {
            var hdr = ApplyNoteColor(tn.Header, "#FEF3C7");
            if (tn.IsSingleLine)
            {
                var combined = $"{WrapLabelLines(bn.BodyLines.FirstOrDefault() ?? "", "<color:#DC2626><s>", "</s></color>")}\\n{WrapLabelLines($"[~] {tn.BodyLines.FirstOrDefault() ?? ""}", "<color:#78350F><b>", "</b></color>")}";
                outLines.Add($"{hdr} : {combined}");
            }
            else
            {
                outLines.Add(hdr);
                var lcs = LcsIndices(bn.BodyLines, tn.BodyLines);
                var baseMatched = new HashSet<int>(lcs.Select(p => p.Item1));
                var targetMatched = new HashSet<int>(lcs.Select(p => p.Item2));
                int bCur = 0, tCur = 0;
                foreach (var (bA, tA) in lcs.Concat([(bn.BodyLines.Count, tn.BodyLines.Count)]))
                {
                    while (bCur < bA) { if (!baseMatched.Contains(bCur)) outLines.Add("  " + WrapPlainLine($"- {bn.BodyLines[bCur]}", "<color:#DC2626><s>", "</s></color>")); bCur++; }
                    while (tCur < tA) { if (!targetMatched.Contains(tCur)) outLines.Add("  " + WrapPlainLine($"+ {tn.BodyLines[tCur]}", "<color:#16A34A><b>", "</b></color>")); tCur++; }
                    if (bA < bn.BodyLines.Count && tA < tn.BodyLines.Count) { outLines.Add("  " + WrapPlainLine(tn.BodyLines[tA], $"<color:{mutedText}>", "</color>")); bCur++; tCur++; }
                }
                outLines.Add($"end {tn.Kind}");
            }
        }
        else if (bev.Kind == SeqEventKind.Divider && tev.Kind == SeqEventKind.Divider)
        {
            outLines.Add($"== {WrapPlainLine(bev.DividerText ?? "", "<color:#DC2626><s>", "</s></color>")} \u2192 {WrapPlainLine(tev.DividerText ?? "", "<color:#D97706><b>", "</b></color>")} ==");
        }
        else
        {
            EmitAddedSequenceEvent(tev, outLines);
        }
    }

    private static string FormatSeqRef(string id) => id.Any(char.IsWhiteSpace) ? $"\"{id}\"" : id;

    private static int FindNoteColonIndex(string line)
    {
        bool inQuotes = false;
        for (int idx = 0; idx < line.Length; idx++)
        {
            if (line[idx] == '"') inQuotes = !inQuotes;
            else if (line[idx] == ':' && !inQuotes) return idx;
        }
        return -1;
    }

    private static string NormalizeNotePlacement(string header) =>
        WhitespaceRegex().Replace(Regex.Replace(header, @"\s+#[^\s:]+", ""), " ").Trim().ToLowerInvariant();

    private static string ApplyNoteColor(string header, string hexColor) =>
        $"{Regex.Replace(header, @"\s+#[A-Za-z0-9_]+", "").Trim()} {hexColor}";

    private static string ApplyParticipantStereotype(string decl, string stereotype)
    {
        var cleaned = Regex.Replace(StereotypeRegex().Replace(decl, ""), @"\s+#[A-Za-z0-9_]+\s*$", "").Trim();
        return cleaned + stereotype;
    }

    private static string WrapLabelLines(string text, string openTag, string closeTag) =>
        string.Join("\\n", text.Split("\\n").Select(part => WrapPlainLine(part, openTag, closeTag)));

    private static string WrapPlainLine(string line, string openTag, string closeTag)
    {
        var t = line.TrimEnd('\r', '\n');
        return t.Length == 0 ? string.Empty : $"{openTag}{EscapeLabel(t)}{closeTag}";
    }

    private static ParsedGraph ParseGraph(List<string> lines)
    {
        var parsed = new ParsedGraph();
        int idx = 0;
        while (idx < lines.Count)
        {
            int lineNum = idx + 1;
            var trimmed = lines[idx].Trim();
            var lower = trimmed.ToLowerInvariant();
            idx++;
            if (trimmed.Length == 0 || lower.StartsWith('\'') || lower.StartsWith("@start") || lower.StartsWith("@end")) continue;
            if (IsDirectiveLine(lower))
            {
                parsed.Directives.Add(trimmed);
                continue;
            }

            if (!trimmed.Contains("->") && !trimmed.Contains("--"))
            {
                var nm = GraphNodeRegex().Match(trimmed);
                if (nm.Success)
                {
                    var kw = nm.Groups[1].Value.ToLowerInvariant();
                    var rest = nm.Groups[2].Value.Trim();
                    bool hasBody = false;
                    if (rest.EndsWith('{'))
                    {
                        hasBody = true;
                        rest = rest[..^1].Trim();
                    }
                    var (id, display) = ParseAliasAndDisplay(rest);
                    var members = new List<string>();
                    if (hasBody)
                    {
                        while (idx < lines.Count)
                        {
                            var inner = lines[idx].Trim();
                            idx++;
                            if (inner == "}") break;
                            if (inner.Length > 0 && !inner.StartsWith('\'')) members.Add(inner);
                        }
                    }
                    parsed.Nodes.Add(new GraphNodeDecl(id, kw, display, lineNum, $"{kw} {rest}", members, hasBody));
                    continue;
                }
            }

            var rm = GraphRelRegex().Match(trimmed);
            if (rm.Success)
            {
                var src = StripQuotes(rm.Groups[1].Value);
                var arrow = rm.Groups[2].Value;
                var dst = StripQuotes(rm.Groups[3].Value);
                var label = rm.Groups[4].Success ? rm.Groups[4].Value.Trim() : string.Empty;
                if (arrow.Contains('-') || arrow.Contains('.'))
                {
                    parsed.Relations.Add(new GraphRelation(src, arrow, dst, label, lineNum, trimmed));
                    continue;
                }
            }

            if (trimmed.Contains("-->") || trimmed.Contains("->") || trimmed.Contains("--") || trimmed.Contains(".."))
                parsed.HasUnsupportedSyntax = true;
            parsed.Directives.Add(trimmed);
        }
        return parsed;
    }

    private static bool IsDirectiveLine(string lowerTrimmed) =>
        lowerTrimmed.StartsWith("skinparam") || lowerTrimmed.StartsWith("!theme")
        || lowerTrimmed.StartsWith("left to right") || lowerTrimmed.StartsWith("top to bottom")
        || lowerTrimmed.StartsWith("hide ") || lowerTrimmed.StartsWith("show ")
        || lowerTrimmed == "autonumber" || lowerTrimmed.StartsWith("autonumber ")
        || lowerTrimmed.StartsWith("title ") || lowerTrimmed.StartsWith("scale ");

    private static (string Id, string? Display) ParseAliasAndDisplay(string raw)
    {
        var cleaned = StereotypeRegex().Replace(raw, string.Empty);
        cleaned = HexColorRegex().Replace(cleaned, string.Empty).Trim();
        var asMatch = AsKeywordRegex().Match(cleaned);
        if (asMatch.Success)
        {
            var lhs = cleaned[..asMatch.Index].Trim();
            var rhs = cleaned[(asMatch.Index + asMatch.Length)..].Trim();
            return lhs.StartsWith('"') ? (StripQuotes(rhs), StripQuotes(lhs)) : (StripQuotes(lhs), StripQuotes(rhs));
        }
        var s = StripQuotes(cleaned);
        return (s, s);
    }

    private static string StripQuotes(string s)
    {
        var t = s.Trim();
        return t.Length >= 2 && t.StartsWith('"') && t.EndsWith('"') ? t[1..^1] : t;
    }

    private static string AppendStereotype(string decl, string stereo) =>
        string.IsNullOrEmpty(stereo) || decl.Contains("<<") ? decl : decl + stereo;

    private static string InjectGraphStereotype(string header, string stereo) =>
        string.IsNullOrEmpty(stereo) || header.Contains("<<") ? header : $"{header} {stereo}";

    private static string? ColorizeSequenceArrow(string arrow, string colorSpec) => arrow switch
    {
        "->" => $"-[{colorSpec}]->",
        "-->" => $"--[{colorSpec}]->",
        "<-" => $"<-[{colorSpec}]-",
        "<--" => $"<--[{colorSpec}]-",
        "->>" => $"-[{colorSpec}]->>",
        "-->>" => $"--[{colorSpec}]->>",
        "<<-" => $"<<-[{colorSpec}]-",
        "<<--" => $"<<--[{colorSpec}]-",
        _ when arrow.Contains("--") => ReplaceFirst(arrow, "--", $"--[{colorSpec}]-"),
        _ when arrow.Contains('-') => ReplaceFirst(arrow, "-", $"-[{colorSpec}]-"),
        _ => null
    };

    private static string? ColorizeGraphArrow(string arrow, string colorSpec)
    {
        if (arrow.Contains('[')) return null;
        if (arrow.Contains("--")) return ReplaceFirst(arrow, "--", $"-[{colorSpec}]-");
        if (arrow.Contains("..")) return ReplaceFirst(arrow, "..", $".[{colorSpec}].");
        if (arrow.Contains('-')) return ReplaceFirst(arrow, "-", $"-[{colorSpec}]-");
        return null;
    }

    private static string ReplaceFirst(string input, string search, string replacement)
    {
        int idx = input.IndexOf(search, StringComparison.Ordinal);
        return idx < 0 ? input : input[..idx] + replacement + input[(idx + search.Length)..];
    }

    private static string EscapeLabel(string text) => text.Replace("<", "&lt;").Replace(">", "&gt;");
    private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    private static List<string> NormalizeLines(string source) =>
        (source ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();

    private static int KindRank(DiagramDiffKind kind) => kind switch
    {
        DiagramDiffKind.Added => 0,
        DiagramDiffKind.Removed => 1,
        DiagramDiffKind.Modified => 2,
        DiagramDiffKind.Moved => 3,
        _ => 9
    };

    private static List<(int, int)> LcsIndices(List<string> a, List<string> b)
    {
        int m = a.Count, n = b.Count;
        if (m == 0 || n == 0) return [];
        var dp = new int[m + 1, n + 1];
        for (int i = m - 1; i >= 0; i--)
        {
            for (int j = n - 1; j >= 0; j--)
            {
                dp[i, j] = a[i] == b[j] ? dp[i + 1, j + 1] + 1 : Math.Max(dp[i + 1, j], dp[i, j + 1]);
            }
        }
        var pairs = new List<(int, int)>();
        int x = 0, y = 0;
        while (x < m && y < n)
        {
            if (a[x] == b[y]) { pairs.Add((x, y)); x++; y++; }
            else if (dp[x + 1, y] >= dp[x, y + 1]) x++;
            else y++;
        }
        return pairs;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^(participant|actor|boundary|control|entity|database|collections|queue)\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex SequenceParticipantRegex();

    [GeneratedRegex(@"^([A-Za-z0-9_.""]+)\s*(<?-{1,2}>?|<?\.{1,2}>?)\s*([A-Za-z0-9_.""]+)(?:\s*:\s*(.*))?$")]
    private static partial Regex CleanSeqMessageRegex();

    [GeneratedRegex(@"^([A-Za-z0-9_.""\-]+)\s*(<-?-?|->?-?|\\?-?->|-?->|<--|-->>|->>)\s*([A-Za-z0-9_.""\-]+)(?:\s*:\s*(.*))?$")]
    private static partial Regex SeqMessageRegex();

    [GeneratedRegex(@"^((?:abstract\s+)?(?:class|interface|enum|entity|component|node|database|actor|usecase|rectangle|state|object|cloud|artifact|queue|storage|card|agent))\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex GraphNodeRegex();

    [GeneratedRegex(@"^([A-Za-z0-9_.""]+)\s*(?:\[[^\]]*\]\s*)?([|<>*o}\]{.\/\\-]+)\s*([A-Za-z0-9_.""]+)(?:\s*:\s*(.*))?$")]
    private static partial Regex GraphRelRegex();

    [GeneratedRegex(@"<<[^>]+>>")]
    private static partial Regex StereotypeRegex();

    [GeneratedRegex(@"\s+#[0-9A-Fa-f]{3,8}\b")]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"\s+as\s+", RegexOptions.IgnoreCase)]
    private static partial Regex AsKeywordRegex();
}
