using System.Xml;

namespace Topograph.Core;

public static class WhiteboardSupport
{
    public static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "drawio", "topograph"
    };

    public static bool IsWhiteboardContent(string? content)
    {
        var trimmed = (content ?? string.Empty).Trim();
        if (trimmed.Length == 0) return false;
        var sample = trimmed.Length > 2048 ? trimmed[..2048].ToLowerInvariant() : trimmed.ToLowerInvariant();
        return sample.Contains("<mxfile", StringComparison.Ordinal)
            || sample.Contains("<mxgraphmodel", StringComparison.Ordinal);
    }

    public const string BlankWhiteboardXml = """
        <mxfile host="Topograph" version="1.0">
          <diagram id="page-1" name="Page-1">
            <mxGraphModel dx="1200" dy="800" grid="1" gridSize="20" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" pageWidth="1600" pageHeight="1000">
              <root>
                <mxCell id="0" />
                <mxCell id="1" parent="0" />
              </root>
            </mxGraphModel>
          </diagram>
        </mxfile>
        """;

    public const string StarterArchitectureXml = """
        <mxfile host="Topograph" version="1.0">
          <diagram id="page-1" name="System Architecture">
            <mxGraphModel dx="1200" dy="800" grid="1" gridSize="20" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" pageWidth="1600" pageHeight="1000">
              <root>
                <mxCell id="0" />
                <mxCell id="1" parent="0" />
                <mxCell id="wb-client" value="Client App&#xa;(Web / Mobile)" style="rounded=1;whiteSpace=wrap;html=1;fillColor=#e0f2fe;strokeColor=#0284c7;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=mobile;" vertex="1" parent="1">
                  <mxGeometry x="80" y="200" width="160" height="76" as="geometry" />
                </mxCell>
                <mxCell id="wb-gw" value="API Gateway&#xa;Auth + Rate Limit" style="rounded=1;whiteSpace=wrap;html=1;fillColor=#ede9fe;strokeColor=#7c3aed;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=gateway;" vertex="1" parent="1">
                  <mxGeometry x="340" y="200" width="170" height="76" as="geometry" />
                </mxCell>
                <mxCell id="wb-core" value="Order Service&#xa;REST / gRPC" style="rounded=1;whiteSpace=wrap;html=1;fillColor=#dcfce7;strokeColor=#16a34a;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=service;" vertex="1" parent="1">
                  <mxGeometry x="620" y="200" width="170" height="76" as="geometry" />
                </mxCell>
                <mxCell id="wb-db" value="PostgreSQL DB&#xa;Primary Store" style="shape=cylinder3;whiteSpace=wrap;html=1;fillColor=#fef3c7;strokeColor=#d97706;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=database;" vertex="1" parent="1">
                  <mxGeometry x="920" y="100" width="160" height="84" as="geometry" />
                </mxCell>
                <mxCell id="wb-cache" value="Redis Cache&#xa;Session &amp; Hot Keys" style="rounded=1;whiteSpace=wrap;html=1;fillColor=#fee2e2;strokeColor=#dc2626;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=cache;" vertex="1" parent="1">
                  <mxGeometry x="920" y="220" width="160" height="70" as="geometry" />
                </mxCell>
                <mxCell id="wb-kafka" value="Kafka Event Bus&#xa;Async Domain Events" style="rounded=1;whiteSpace=wrap;html=1;fillColor=#f1f5f9;strokeColor=#475569;strokeWidth=2;dashed=1;fontSize=13;fontColor=#0f172a;topographIcon=queue;" vertex="1" parent="1">
                  <mxGeometry x="920" y="330" width="160" height="72" as="geometry" />
                </mxCell>
                <mxCell id="wb-e1" value="HTTPS" style="edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=#0284c7;strokeWidth=2;endArrow=classic;fontSize=11;fontColor=#334155;" edge="1" parent="1" source="wb-client" target="wb-gw">
                  <mxGeometry relative="1" as="geometry" />
                </mxCell>
                <mxCell id="wb-e2" value="JWT Validated" style="edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=#7c3aed;strokeWidth=2;endArrow=classic;fontSize=11;fontColor=#334155;" edge="1" parent="1" source="wb-gw" target="wb-core">
                  <mxGeometry relative="1" as="geometry" />
                </mxCell>
                <mxCell id="wb-e3" value="SQL" style="edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=#d97706;strokeWidth=2;endArrow=classic;fontSize=11;fontColor=#334155;" edge="1" parent="1" source="wb-core" target="wb-db">
                  <mxGeometry relative="1" as="geometry" />
                </mxCell>
                <mxCell id="wb-e4" value="Read/Write" style="edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=#dc2626;strokeWidth=2;endArrow=classic;fontSize=11;fontColor=#334155;" edge="1" parent="1" source="wb-core" target="wb-cache">
                  <mxGeometry relative="1" as="geometry" />
                </mxCell>
                <mxCell id="wb-e5" value="Publish" style="edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=#475569;strokeWidth=2;dashed=1;endArrow=classic;fontSize=11;fontColor=#334155;" edge="1" parent="1" source="wb-core" target="wb-kafka">
                  <mxGeometry relative="1" as="geometry" />
                </mxCell>
              </root>
            </mxGraphModel>
          </diagram>
        </mxfile>
        """;
}

public static class WhiteboardXmlValidator
{
    public static DiagramSyntaxError? Validate(string xml)
    {
        var trimmed = (xml ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return new DiagramSyntaxError(1, "Whiteboard XML document is empty.");
        }

        string? rootName = null;
        int rootLine = 1;

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            XmlResolver = null
        };

        try
        {
            using var sr = new StringReader(trimmed);
            using var reader = XmlReader.Create(sr, settings);
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && rootName is null)
                {
                    rootName = reader.Name;
                    if (reader is IXmlLineInfo lineInfo && lineInfo.HasLineInfo())
                    {
                        rootLine = Math.Max(1, lineInfo.LineNumber);
                    }
                }
            }
        }
        catch (XmlException ex)
        {
            return new DiagramSyntaxError(Math.Max(1, ex.LineNumber), ex.Message);
        }
        catch (Exception ex)
        {
            return new DiagramSyntaxError(1, ex.Message);
        }

        if (string.IsNullOrEmpty(rootName))
        {
            return new DiagramSyntaxError(1, "No root XML element found.");
        }

        int colonIdx = rootName.LastIndexOf(':');
        var localName = colonIdx >= 0 ? rootName[(colonIdx + 1)..] : rootName;
        if (!string.Equals(localName, "mxfile", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(localName, "mxgraphmodel", StringComparison.OrdinalIgnoreCase))
        {
            return new DiagramSyntaxError(rootLine, $"Root element must be <mxfile> or <mxGraphModel> (found <{rootName}>).");
        }

        return null;
    }
}
