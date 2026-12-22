using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Topograph.Core;

public static partial class BpmnDiffEngine
{
    private static readonly HashSet<string> NodeElementTypes = new(StringComparer.Ordinal)
    {
        "startEvent", "endEvent", "intermediateCatchEvent", "intermediateThrowEvent", "boundaryEvent",
        "task", "userTask", "serviceTask", "scriptTask", "sendTask", "receiveTask",
        "manualTask", "businessRuleTask", "callActivity", "subProcess", "adHocSubProcess", "transaction",
        "exclusiveGateway", "parallelGateway", "inclusiveGateway", "eventBasedGateway", "complexGateway",
        "participant", "lane", "dataObjectReference", "dataStoreReference", "textAnnotation", "group"
    };

    private static readonly HashSet<string> EdgeElementTypes = new(StringComparer.Ordinal)
    {
        "sequenceFlow", "messageFlow", "association"
    };

    private sealed class ParsedElement
    {
        public required string Id { get; init; }
        public required string ElementType { get; init; }
        public required bool IsEdge { get; init; }
        public required int Line { get; init; }
        public string? Name { get; init; }
        public string? CalledElement { get; init; }
        public string? SourceRef { get; init; }
        public string? TargetRef { get; init; }
        public string? AttachedToRef { get; init; }
        public string? ConditionExpression { get; init; }
        public string? EventDefinition { get; init; }
        public string? TextAnnotationBody { get; init; }
    }

    private sealed class ParsedModel
    {
        public List<ParsedElement> Nodes { get; } = [];
        public List<ParsedElement> Edges { get; } = [];
        public Dictionary<string, DiagramRect> BoundsByElementId { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<DiagramPoint>> WaypointsByElementId { get; } = new(StringComparer.Ordinal);
    }

    public static DiagramDiffReport Diff(string baseXml, string targetXml)
    {
        var baseModel = Parse(baseXml);
        var targetModel = Parse(targetXml);

        var matchedNodePairs = new List<(ParsedElement Base, ParsedElement Target)>();
        var matchedBaseNodeIds = new HashSet<string>(StringComparer.Ordinal);
        var matchedTargetNodeIds = new HashSet<string>(StringComparer.Ordinal);
        var baseToTargetId = new Dictionary<string, string>(StringComparer.Ordinal);

        var targetNodesById = targetModel.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);

        // Pass 1: exact ID match
        foreach (var bNode in baseModel.Nodes)
        {
            if (targetNodesById.TryGetValue(bNode.Id, out var tNode))
            {
                matchedNodePairs.Add((bNode, tNode));
                matchedBaseNodeIds.Add(bNode.Id);
                matchedTargetNodeIds.Add(tNode.Id);
                baseToTargetId[bNode.Id] = tNode.Id;
            }
        }

        // Pass 2: structural match for unmatched nodes
        var unmatchedBaseNodes = baseModel.Nodes.Where(n => !matchedBaseNodeIds.Contains(n.Id)).ToList();
        var remainingTargetNodes = targetModel.Nodes.Where(n => !matchedTargetNodeIds.Contains(n.Id)).ToList();

        var candidates = new List<(int BaseIdx, string TargetId, double Score)>();
        for (int bIdx = 0; bIdx < unmatchedBaseNodes.Count; bIdx++)
        {
            var bNode = unmatchedBaseNodes[bIdx];
            var bName = NormalizedText(EffectiveLabel(bNode));
            var bFamily = TypeFamily(bNode.ElementType);
            baseModel.BoundsByElementId.TryGetValue(bNode.Id, out var bBounds);

            foreach (var tNode in remainingTargetNodes)
            {
                if (TypeFamily(tNode.ElementType) != bFamily) continue;
                double score = bNode.ElementType == tNode.ElementType ? 35.0 : 15.0;
                var tName = NormalizedText(EffectiveLabel(tNode));

                if (bName is not null && tName is not null)
                {
                    if (bName == tName) score += 120.0;
                    else continue;
                }
                else if (bName is not null || tName is not null)
                {
                    score -= 10.0;
                }
                else
                {
                    score += 20.0;
                }

                if (bBounds is not null && targetModel.BoundsByElementId.TryGetValue(tNode.Id, out var tBounds))
                {
                    var dist = Hypot(tBounds.Center.X - bBounds.Center.X, tBounds.Center.Y - bBounds.Center.Y);
                    score += Math.Max(0.0, 40.0 - dist / 15.0);
                }

                if (score >= 55.0)
                {
                    candidates.Add((bIdx, tNode.Id, score));
                }
            }
        }

        candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
        var usedBaseIndices = new HashSet<int>();
        foreach (var cand in candidates)
        {
            if (usedBaseIndices.Contains(cand.BaseIdx) || matchedTargetNodeIds.Contains(cand.TargetId)) continue;
            var bNode = unmatchedBaseNodes[cand.BaseIdx];
            var tNode = remainingTargetNodes.FirstOrDefault(n => n.Id == cand.TargetId);
            if (tNode is null) continue;

            usedBaseIndices.Add(cand.BaseIdx);
            matchedBaseNodeIds.Add(bNode.Id);
            matchedTargetNodeIds.Add(tNode.Id);
            matchedNodePairs.Add((bNode, tNode));
            baseToTargetId[bNode.Id] = tNode.Id;
        }

        // Edge matching
        var matchedEdgePairs = new List<(ParsedElement Base, ParsedElement Target)>();
        var matchedBaseEdgeIds = new HashSet<string>(StringComparer.Ordinal);
        var matchedTargetEdgeIds = new HashSet<string>(StringComparer.Ordinal);
        var targetEdgesById = targetModel.Edges.ToDictionary(e => e.Id, StringComparer.Ordinal);

        foreach (var bEdge in baseModel.Edges)
        {
            if (targetEdgesById.TryGetValue(bEdge.Id, out var tEdge))
            {
                matchedEdgePairs.Add((bEdge, tEdge));
                matchedBaseEdgeIds.Add(bEdge.Id);
                matchedTargetEdgeIds.Add(tEdge.Id);
                baseToTargetId[bEdge.Id] = tEdge.Id;
            }
        }

        foreach (var bEdge in baseModel.Edges.Where(e => !matchedBaseEdgeIds.Contains(e.Id)))
        {
            if (bEdge.SourceRef is null || bEdge.TargetRef is null) continue;
            var mappedSrc = baseToTargetId.GetValueOrDefault(bEdge.SourceRef, bEdge.SourceRef);
            var mappedDst = baseToTargetId.GetValueOrDefault(bEdge.TargetRef, bEdge.TargetRef);
            var bLabel = NormalizedText(bEdge.Name);

            var edgeCands = targetModel.Edges.Where(t =>
                !matchedTargetEdgeIds.Contains(t.Id) &&
                t.ElementType == bEdge.ElementType &&
                t.SourceRef == mappedSrc &&
                t.TargetRef == mappedDst).ToList();

            if (edgeCands.Count == 0) continue;
            var best = edgeCands.FirstOrDefault(c => NormalizedText(c.Name) == bLabel) ?? edgeCands[0];
            matchedBaseEdgeIds.Add(bEdge.Id);
            matchedTargetEdgeIds.Add(best.Id);
            matchedEdgePairs.Add((bEdge, best));
            baseToTargetId[bEdge.Id] = best.Id;
        }

        // Global auto-alignment median (dx, dy)
        var dxs = new List<double>();
        var dys = new List<double>();
        foreach (var (b, t) in matchedNodePairs)
        {
            if (baseModel.BoundsByElementId.TryGetValue(b.Id, out var bb) &&
                targetModel.BoundsByElementId.TryGetValue(t.Id, out var tb))
            {
                dxs.Add(tb.X - bb.X);
                dys.Add(tb.Y - bb.Y);
            }
        }
        double alignOffsetX = Median(dxs);
        double alignOffsetY = Median(dys);

        var items = new List<DiagramDiffItem>();
        var unchangedBaseIds = new List<string>();
        var unchangedTargetIds = new List<string>();
        int addedCount = 0, removedCount = 0, modifiedCount = 0, movedCount = 0;

        foreach (var tEl in targetModel.Nodes.Concat(targetModel.Edges))
        {
            bool isMatched = tEl.IsEdge ? matchedTargetEdgeIds.Contains(tEl.Id) : matchedTargetNodeIds.Contains(tEl.Id);
            if (isMatched) continue;
            addedCount++;
            items.Add(new DiagramDiffItem(
                Id: $"add:{tEl.Id}",
                KindWire: DiagramDiffKind.Added.WireValue(),
                ElementType: HumanReadableType(tEl.ElementType),
                Label: DisplayLabel(tEl),
                Summary: $"Added {HumanReadableType(tEl.ElementType)}",
                TargetElementId: tEl.Id,
                TargetLine: tEl.Line,
                TargetBounds: ElementBounds(tEl, targetModel)));
        }

        foreach (var bEl in baseModel.Nodes.Concat(baseModel.Edges))
        {
            bool isMatched = bEl.IsEdge ? matchedBaseEdgeIds.Contains(bEl.Id) : matchedBaseNodeIds.Contains(bEl.Id);
            if (isMatched) continue;
            removedCount++;
            items.Add(new DiagramDiffItem(
                Id: $"rem:{bEl.Id}",
                KindWire: DiagramDiffKind.Removed.WireValue(),
                ElementType: HumanReadableType(bEl.ElementType),
                Label: DisplayLabel(bEl),
                Summary: $"Removed {HumanReadableType(bEl.ElementType)}",
                BaseElementId: bEl.Id,
                BaseLine: bEl.Line,
                BaseBounds: ElementBounds(bEl, baseModel)));
        }

        foreach (var (bNode, tNode) in matchedNodePairs)
        {
            var propDiffs = new List<DiagramPropertyDiff>();
            if (bNode.ElementType != tNode.ElementType)
                propDiffs.Add(new DiagramPropertyDiff("Type", HumanReadableType(bNode.ElementType), HumanReadableType(tNode.ElementType)));
            if (bNode.Name != tNode.Name)
                propDiffs.Add(new DiagramPropertyDiff("Name", bNode.Name ?? "\u2014", tNode.Name ?? "\u2014"));
            if (bNode.CalledElement != tNode.CalledElement)
                propDiffs.Add(new DiagramPropertyDiff("Called Process", bNode.CalledElement ?? "\u2014", tNode.CalledElement ?? "\u2014"));
            if (bNode.EventDefinition != tNode.EventDefinition)
                propDiffs.Add(new DiagramPropertyDiff("Event Trigger", bNode.EventDefinition ?? "none", tNode.EventDefinition ?? "none"));
            if (bNode.TextAnnotationBody != tNode.TextAnnotationBody)
                propDiffs.Add(new DiagramPropertyDiff("Annotation", bNode.TextAnnotationBody ?? "\u2014", tNode.TextAnnotationBody ?? "\u2014"));
            if (bNode.AttachedToRef is not null && tNode.AttachedToRef is not null)
            {
                var mappedAtt = baseToTargetId.GetValueOrDefault(bNode.AttachedToRef, bNode.AttachedToRef);
                if (mappedAtt != tNode.AttachedToRef)
                    propDiffs.Add(new DiagramPropertyDiff("Attached To", bNode.AttachedToRef, tNode.AttachedToRef));
            }
            else if (bNode.AttachedToRef != tNode.AttachedToRef)
            {
                propDiffs.Add(new DiagramPropertyDiff("Attached To", bNode.AttachedToRef ?? "\u2014", tNode.AttachedToRef ?? "\u2014"));
            }

            baseModel.BoundsByElementId.TryGetValue(bNode.Id, out var bb);
            targetModel.BoundsByElementId.TryGetValue(tNode.Id, out var tb);
            double shiftDx = 0, shiftDy = 0;
            bool layoutMoved = false;
            if (bb is not null && tb is not null)
            {
                shiftDx = tb.X - (bb.X + alignOffsetX);
                shiftDy = tb.Y - (bb.Y + alignOffsetY);
                double posShift = Hypot(shiftDx, shiftDy);
                double sizeShift = Math.Max(Math.Abs(tb.Width - bb.Width), Math.Abs(tb.Height - bb.Height));
                layoutMoved = posShift > 4.0 || sizeShift > 4.0;
            }

            if (propDiffs.Count > 0)
            {
                modifiedCount++;
                items.Add(new DiagramDiffItem(
                    Id: $"mod:{tNode.Id}",
                    KindWire: DiagramDiffKind.Modified.WireValue(),
                    ElementType: HumanReadableType(tNode.ElementType),
                    Label: DisplayLabel(tNode),
                    Summary: $"Updated {string.Join(", ", propDiffs.Select(d => d.Field))}",
                    BaseElementId: bNode.Id,
                    TargetElementId: tNode.Id,
                    PropertyDiffs: propDiffs,
                    BaseLine: bNode.Line,
                    TargetLine: tNode.Line,
                    BaseBounds: bb,
                    TargetBounds: tb,
                    HasLayoutShift: layoutMoved,
                    ShiftDx: shiftDx,
                    ShiftDy: shiftDy));
            }
            else if (layoutMoved)
            {
                movedCount++;
                items.Add(new DiagramDiffItem(
                    Id: $"mov:{tNode.Id}",
                    KindWire: DiagramDiffKind.Moved.WireValue(),
                    ElementType: HumanReadableType(tNode.ElementType),
                    Label: DisplayLabel(tNode),
                    Summary: string.Format(CultureInfo.InvariantCulture, "Moved ({0:+0;-0;0}, {1:+0;-0;0} px)", shiftDx, shiftDy),
                    BaseElementId: bNode.Id,
                    TargetElementId: tNode.Id,
                    BaseLine: bNode.Line,
                    TargetLine: tNode.Line,
                    BaseBounds: bb,
                    TargetBounds: tb,
                    HasLayoutShift: true,
                    ShiftDx: shiftDx,
                    ShiftDy: shiftDy));
            }
            else
            {
                unchangedBaseIds.Add(bNode.Id);
                unchangedTargetIds.Add(tNode.Id);
            }
        }

        foreach (var (bEdge, tEdge) in matchedEdgePairs)
        {
            var propDiffs = new List<DiagramPropertyDiff>();
            if (bEdge.ElementType != tEdge.ElementType)
                propDiffs.Add(new DiagramPropertyDiff("Flow Type", HumanReadableType(bEdge.ElementType), HumanReadableType(tEdge.ElementType)));
            if (bEdge.Name != tEdge.Name)
                propDiffs.Add(new DiagramPropertyDiff("Label", bEdge.Name ?? "\u2014", tEdge.Name ?? "\u2014"));
            if (bEdge.ConditionExpression != tEdge.ConditionExpression)
                propDiffs.Add(new DiagramPropertyDiff("Condition", bEdge.ConditionExpression ?? "\u2014", tEdge.ConditionExpression ?? "\u2014"));

            var mappedSrc = bEdge.SourceRef is not null ? baseToTargetId.GetValueOrDefault(bEdge.SourceRef, bEdge.SourceRef) : null;
            if (mappedSrc != tEdge.SourceRef)
                propDiffs.Add(new DiagramPropertyDiff("Source", bEdge.SourceRef ?? "\u2014", tEdge.SourceRef ?? "\u2014"));

            var mappedDst = bEdge.TargetRef is not null ? baseToTargetId.GetValueOrDefault(bEdge.TargetRef, bEdge.TargetRef) : null;
            if (mappedDst != tEdge.TargetRef)
                propDiffs.Add(new DiagramPropertyDiff("Target", bEdge.TargetRef ?? "\u2014", tEdge.TargetRef ?? "\u2014"));

            var bWaypoints = baseModel.WaypointsByElementId.GetValueOrDefault(bEdge.Id) ?? [];
            var tWaypoints = targetModel.WaypointsByElementId.GetValueOrDefault(tEdge.Id) ?? [];
            var bb = BoundsFromWaypoints(bWaypoints);
            var tb = BoundsFromWaypoints(tWaypoints);

            double shiftDx = 0, shiftDy = 0;
            bool layoutMoved = false;
            if (bWaypoints.Count > 0 && tWaypoints.Count > 0)
            {
                double maxDist = MaxWaypointDistance(bWaypoints, tWaypoints, alignOffsetX, alignOffsetY);
                layoutMoved = maxDist > 6.0 || bWaypoints.Count != tWaypoints.Count;
                shiftDx = tWaypoints[0].X - (bWaypoints[0].X + alignOffsetX);
                shiftDy = tWaypoints[0].Y - (bWaypoints[0].Y + alignOffsetY);
            }

            if (propDiffs.Count > 0)
            {
                modifiedCount++;
                items.Add(new DiagramDiffItem(
                    Id: $"mod:{tEdge.Id}",
                    KindWire: DiagramDiffKind.Modified.WireValue(),
                    ElementType: HumanReadableType(tEdge.ElementType),
                    Label: DisplayLabel(tEdge),
                    Summary: $"Updated {string.Join(", ", propDiffs.Select(d => d.Field))}",
                    BaseElementId: bEdge.Id,
                    TargetElementId: tEdge.Id,
                    PropertyDiffs: propDiffs,
                    BaseLine: bEdge.Line,
                    TargetLine: tEdge.Line,
                    BaseBounds: bb,
                    TargetBounds: tb,
                    HasLayoutShift: layoutMoved,
                    ShiftDx: shiftDx,
                    ShiftDy: shiftDy));
            }
            else if (layoutMoved)
            {
                movedCount++;
                items.Add(new DiagramDiffItem(
                    Id: $"mov:{tEdge.Id}",
                    KindWire: DiagramDiffKind.Moved.WireValue(),
                    ElementType: HumanReadableType(tEdge.ElementType),
                    Label: DisplayLabel(tEdge),
                    Summary: "Rerouted flow path",
                    BaseElementId: bEdge.Id,
                    TargetElementId: tEdge.Id,
                    BaseLine: bEdge.Line,
                    TargetLine: tEdge.Line,
                    BaseBounds: bb,
                    TargetBounds: tb,
                    HasLayoutShift: true,
                    ShiftDx: shiftDx,
                    ShiftDy: shiftDy));
            }
            else
            {
                unchangedBaseIds.Add(bEdge.Id);
                unchangedTargetIds.Add(tEdge.Id);
            }
        }

        items.Sort((a, b) =>
        {
            int rankA = KindRank(a.Kind);
            int rankB = KindRank(b.Kind);
            if (rankA != rankB) return rankA.CompareTo(rankB);
            return string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase);
        });

        return new DiagramDiffReport(
            FormatWire: "bpmn",
            StrategyWire: CompareStrategy.BpmnSemanticOverlay.WireValue(),
            AlignOffsetX: alignOffsetX,
            AlignOffsetY: alignOffsetY,
            Counts: new DiagramDiffCounts(addedCount, removedCount, modifiedCount, movedCount, unchangedTargetIds.Count),
            Items: items,
            UnchangedBaseIds: unchangedBaseIds,
            UnchangedTargetIds: unchangedTargetIds,
            MatchedIdPairs: baseToTargetId,
            Warnings: []);
    }

    private static ParsedModel Parse(string xml)
    {
        var model = new ParsedModel();
        if (string.IsNullOrWhiteSpace(xml)) return model;
        try
        {
            var doc = XDocument.Parse(xml, LoadOptions.SetLineInfo);
            foreach (var el in doc.Descendants())
            {
                string local = el.Name.LocalName;
                int line = el is IXmlLineInfo li && li.HasLineInfo() ? Math.Max(1, li.LineNumber) : 1;

                if (NodeElementTypes.Contains(local))
                {
                    var id = CleanOptional(el.Attribute("id")?.Value);
                    if (id is null) continue;

                    var eventDefs = el.Elements()
                        .Where(c => c.Name.LocalName.EndsWith("EventDefinition", StringComparison.Ordinal))
                        .Select(c => c.Name.LocalName[..^"EventDefinition".Length])
                        .ToList();

                    string? textBody = local == "textAnnotation"
                        ? CleanOptional(el.Elements().FirstOrDefault(c => c.Name.LocalName == "text")?.Value)
                        : null;

                    model.Nodes.Add(new ParsedElement
                    {
                        Id = id,
                        ElementType = local,
                        IsEdge = false,
                        Line = line,
                        Name = CleanOptional(el.Attribute("name")?.Value),
                        CalledElement = CleanOptional(el.Attribute("calledElement")?.Value),
                        AttachedToRef = CleanOptional(el.Attribute("attachedToRef")?.Value),
                        EventDefinition = eventDefs.Count > 0 ? string.Join(",", eventDefs) : null,
                        TextAnnotationBody = textBody
                    });
                }
                else if (EdgeElementTypes.Contains(local))
                {
                    var id = CleanOptional(el.Attribute("id")?.Value);
                    if (id is null) continue;
                    var cond = CleanOptional(el.Elements().FirstOrDefault(c => c.Name.LocalName == "conditionExpression")?.Value);

                    model.Edges.Add(new ParsedElement
                    {
                        Id = id,
                        ElementType = local,
                        IsEdge = true,
                        Line = line,
                        Name = CleanOptional(el.Attribute("name")?.Value),
                        SourceRef = CleanOptional(el.Attribute("sourceRef")?.Value),
                        TargetRef = CleanOptional(el.Attribute("targetRef")?.Value),
                        ConditionExpression = cond
                    });
                }
                else if (local == "BPMNShape")
                {
                    var shapeId = CleanOptional(el.Attribute("bpmnElement")?.Value);
                    var boundsEl = el.Elements().FirstOrDefault(c => c.Name.LocalName == "Bounds");
                    if (shapeId is not null && boundsEl is not null &&
                        TryDouble(boundsEl.Attribute("x")?.Value, out var x) &&
                        TryDouble(boundsEl.Attribute("y")?.Value, out var y) &&
                        TryDouble(boundsEl.Attribute("width")?.Value, out var w) &&
                        TryDouble(boundsEl.Attribute("height")?.Value, out var h))
                    {
                        model.BoundsByElementId[shapeId] = new DiagramRect(x, y, w, h);
                    }
                }
                else if (local == "BPMNEdge")
                {
                    var edgeId = CleanOptional(el.Attribute("bpmnElement")?.Value);
                    if (edgeId is null) continue;
                    var pts = new List<DiagramPoint>();
                    foreach (var wp in el.Elements().Where(c => c.Name.LocalName == "waypoint"))
                    {
                        if (TryDouble(wp.Attribute("x")?.Value, out var x) &&
                            TryDouble(wp.Attribute("y")?.Value, out var y))
                        {
                            pts.Add(new DiagramPoint(x, y));
                        }
                    }
                    if (pts.Count > 0)
                    {
                        model.WaypointsByElementId[edgeId] = pts;
                    }
                }
            }
        }
        catch
        {
            // Malformed XML returns empty/partial model gracefully
        }
        return model;
    }

    private static bool TryDouble(string? raw, out double value) =>
        double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static string? CleanOptional(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var collapsed = WhitespaceRegex().Replace(raw, " ").Trim();
        return collapsed.Length == 0 ? null : collapsed;
    }

    private static string? EffectiveLabel(ParsedElement el) => el.Name ?? el.TextAnnotationBody ?? el.CalledElement;

    private static string DisplayLabel(ParsedElement el)
    {
        if (!string.IsNullOrEmpty(el.Name)) return el.Name;
        if (!string.IsNullOrEmpty(el.TextAnnotationBody)) return el.TextAnnotationBody;
        if (!string.IsNullOrEmpty(el.CalledElement)) return $"Call {el.CalledElement}";
        if (el.IsEdge) return $"{el.SourceRef ?? "?"} \u2192 {el.TargetRef ?? "?"}";
        return el.Id;
    }

    private static string? NormalizedText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var cleaned = WhitespaceRegex().Replace(raw, " ").Trim().ToLowerInvariant();
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static string TypeFamily(string elementType)
    {
        var lower = elementType.ToLowerInvariant();
        if (lower.Contains("event")) return "event";
        if (lower.Contains("gateway")) return "gateway";
        if (lower.Contains("task") || lower is "callactivity" or "subprocess" or "transaction" or "adhocsubprocess") return "activity";
        return lower;
    }

    private static string HumanReadableType(string elementType) => elementType switch
    {
        "startEvent" => "Start Event",
        "endEvent" => "End Event",
        "intermediateCatchEvent" => "Catch Event",
        "intermediateThrowEvent" => "Throw Event",
        "boundaryEvent" => "Boundary Event",
        "userTask" => "User Task",
        "serviceTask" => "Service Task",
        "scriptTask" => "Script Task",
        "sendTask" => "Send Task",
        "receiveTask" => "Receive Task",
        "manualTask" => "Manual Task",
        "businessRuleTask" => "Business Rule Task",
        "task" => "Task",
        "callActivity" => "Call Activity",
        "subProcess" => "Sub-Process",
        "exclusiveGateway" => "Exclusive Gateway",
        "parallelGateway" => "Parallel Gateway",
        "inclusiveGateway" => "Inclusive Gateway",
        "eventBasedGateway" => "Event Gateway",
        "complexGateway" => "Complex Gateway",
        "sequenceFlow" => "Sequence Flow",
        "messageFlow" => "Message Flow",
        "association" => "Association",
        "participant" => "Pool / Participant",
        "lane" => "Lane",
        "dataObjectReference" => "Data Object",
        "dataStoreReference" => "Data Store",
        "textAnnotation" => "Annotation",
        "group" => "Group",
        _ => elementType
    };

    private static DiagramRect? ElementBounds(ParsedElement el, ParsedModel model) =>
        el.IsEdge ? BoundsFromWaypoints(model.WaypointsByElementId.GetValueOrDefault(el.Id) ?? []) : model.BoundsByElementId.GetValueOrDefault(el.Id);

    private static DiagramRect? BoundsFromWaypoints(List<DiagramPoint> pts)
    {
        if (pts.Count == 0) return null;
        double minX = pts[0].X, maxX = pts[0].X, minY = pts[0].Y, maxY = pts[0].Y;
        for (int i = 1; i < pts.Count; i++)
        {
            minX = Math.Min(minX, pts[i].X);
            maxX = Math.Max(maxX, pts[i].X);
            minY = Math.Min(minY, pts[i].Y);
            maxY = Math.Max(maxY, pts[i].Y);
        }
        return new DiagramRect(minX, minY, Math.Max(1, maxX - minX), Math.Max(1, maxY - minY));
    }

    private static double Hypot(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);

    private static double MaxWaypointDistance(List<DiagramPoint> b, List<DiagramPoint> t, double ax, double ay)
    {
        int count = Math.Min(b.Count, t.Count);
        double max = 0;
        for (int i = 0; i < count; i++)
        {
            double d = Hypot(t[i].X - (b[i].X + ax), t[i].Y - (b[i].Y + ay));
            if (d > max) max = d;
        }
        return max;
    }

    private static double Median(List<double> values)
    {
        if (values.Count == 0) return 0;
        values.Sort();
        int mid = values.Count / 2;
        return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2.0;
    }

    private static int KindRank(DiagramDiffKind kind) => kind switch
    {
        DiagramDiffKind.Added => 0,
        DiagramDiffKind.Removed => 1,
        DiagramDiffKind.Modified => 2,
        DiagramDiffKind.Moved => 3,
        _ => 9
    };

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
