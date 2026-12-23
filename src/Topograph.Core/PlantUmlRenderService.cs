using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace Topograph.Core;

public enum PlantUmlServiceErrorKind
{
    MissingJavaRuntime,
    MissingPlantUmlJar,
    ServerStartupFailed,
    SyntaxError,
    RenderFailed,
    ExportFailed
}

public sealed class PlantUmlServiceException : Exception
{
    public PlantUmlServiceErrorKind Kind { get; }
    public DiagramSyntaxError? SyntaxError { get; }

    public PlantUmlServiceException(PlantUmlServiceErrorKind kind, string message, DiagramSyntaxError? syntaxError = null)
        : base(message)
    {
        Kind = kind;
        SyntaxError = syntaxError;
    }

    public static PlantUmlServiceException MissingJava() =>
        new(PlantUmlServiceErrorKind.MissingJavaRuntime,
            OperatingSystem.IsWindows()
                ? "Java runtime (java.exe) not found. Install Eclipse Temurin / OpenJDK 17+ or set JAVA_HOME."
                : "Java runtime not found. Install OpenJDK (`brew install openjdk`) to render PlantUML diagrams.");

    public static PlantUmlServiceException MissingJar() =>
        new(PlantUmlServiceErrorKind.MissingPlantUmlJar,
            "plantuml.jar was not found inside the application Resources folder or PLANTUML_JAR.");

    public static PlantUmlServiceException StartupFailed(string detail) =>
        new(PlantUmlServiceErrorKind.ServerStartupFailed, $"Failed to start local PlantUML rendering engine: {detail}");

    public static PlantUmlServiceException FromSyntaxError(DiagramSyntaxError err) =>
        new(PlantUmlServiceErrorKind.SyntaxError, $"PlantUML syntax error at line {err.Line}: {err.Message}", err);

    public static PlantUmlServiceException RenderError(string detail) =>
        new(PlantUmlServiceErrorKind.RenderFailed, $"Diagram render failed: {detail}");

    public static PlantUmlServiceException ExportError(string detail) =>
        new(PlantUmlServiceErrorKind.ExportFailed, $"Image export failed: {detail}");
}

public sealed record PlantUmlRuntimeDiagnostics(
    string? JavaPath,
    string? PlantUmlJarPath,
    string? GraphvizDotPath);

public sealed partial class PlantUmlRenderService : IAsyncDisposable
{
    public static string? CustomJavaPath { get; set; }
    public static string? CustomPlantUmlJarPath { get; set; }
    public static string? CustomGraphvizDotPath { get; set; }

    public static PlantUmlRuntimeDiagnostics GetRuntimeDiagnostics() =>
        new(ResolveJavaExecutable(), ResolvePlantUmlJar(), ResolveDotExecutable());

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HttpClient _httpClient;
    private Process? _serverProcess;
    private int? _serverPort;
    private int? _serverPid;
    private int _disposed;

    private static readonly object RegistryLock = new();
    private static readonly List<PlantUmlRenderService> ActiveServices = [];

    private sealed record RecordedPicoWebPid(int ChildPid, int ParentPid, int Port, long StartedAtUnixSeconds);

    private static string PidRegistryPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Topograph", "picoweb-pids.json");

    public int? ActiveServerPid
    {
        get
        {
            int? pid;
            lock (RegistryLock) pid = _serverPid;
            if (pid is not int p) return null;
            try
            {
                using var proc = Process.GetProcessById(p);
                return proc.HasExited ? null : p;
            }
            catch
            {
                return null;
            }
        }
    }

    private sealed record RuntimePaths(string JavaPath, string JarPath, string? DotPath);

    public PlantUmlRenderService()
    {
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };
        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        lock (RegistryLock) ActiveServices.Add(this);
    }

    public void TerminateSynchronously()
    {
        Process? proc;
        int? pid;
        lock (RegistryLock)
        {
            proc = _serverProcess;
            pid = _serverPid;
            _serverProcess = null;
            _serverPort = null;
            _serverPid = null;
        }
        KillProcessAndRemoveRecord(proc, pid);
    }

    public static void TerminateAllActiveSynchronously()
    {
        List<PlantUmlRenderService> snapshot;
        lock (RegistryLock) snapshot = [.. ActiveServices];
        foreach (var svc in snapshot)
        {
            try { svc.TerminateSynchronously(); }
            catch { }
        }
    }

    public static int CleanupOrphanedPicoWebProcesses()
    {
        int killed = 0;
        var records = LoadPidRecords();
        if (records.Count == 0) return 0;

        var surviving = new List<RecordedPicoWebPid>();
        int myPid = Environment.ProcessId;
        foreach (var rec in records)
        {
            if (rec.ParentPid == myPid)
            {
                surviving.Add(rec);
                continue;
            }

            bool parentAlive = IsProcessAlive(rec.ParentPid, rec.StartedAtUnixSeconds);
            if (parentAlive)
            {
                surviving.Add(rec);
                continue;
            }

            try
            {
                using var child = Process.GetProcessById(rec.ChildPid);
                if (!child.HasExited && child.ProcessName.Contains("java", StringComparison.OrdinalIgnoreCase))
                {
                    child.Kill(entireProcessTree: true);
                    child.WaitForExit(1500);
                    killed++;
                }
            }
            catch
            {
                // Already exited or inaccessible
            }
        }
        SavePidRecords(surviving);
        return killed;
    }

    private static bool IsProcessAlive(int pid, long recordedStartUnix)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (p.HasExited) return false;
            try
            {
                var startUnix = new DateTimeOffset(p.StartTime.ToUniversalTime()).ToUnixTimeSeconds();
                // If PID was reused after the record was written, treat original parent as dead
                if (startUnix > recordedStartUnix + 5) return false;
            }
            catch { }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void KillProcessAndRemoveRecord(Process? proc, int? pid)
    {
        if (proc is not null)
        {
            try
            {
                if (!proc.HasExited)
                {
                    proc.Kill(entireProcessTree: true);
                    proc.WaitForExit(2000);
                }
            }
            catch { }
            finally
            {
                try { proc.Dispose(); } catch { }
            }
        }
        else if (pid is int p)
        {
            try
            {
                using var fallback = Process.GetProcessById(p);
                if (!fallback.HasExited && fallback.ProcessName.Contains("java", StringComparison.OrdinalIgnoreCase))
                {
                    fallback.Kill(entireProcessTree: true);
                    fallback.WaitForExit(2000);
                }
            }
            catch { }
        }

        if (pid is int removePid)
            RemovePidRecord(removePid);
    }

    private static void AppendPidRecord(int childPid, int port)
    {
        lock (RegistryLock)
        {
            var records = LoadPidRecords();
            records.RemoveAll(r => r.ChildPid == childPid);
            records.Add(new RecordedPicoWebPid(childPid, Environment.ProcessId, port, DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
            SavePidRecords(records);
        }
    }

    private static void RemovePidRecord(int childPid)
    {
        lock (RegistryLock)
        {
            var records = LoadPidRecords();
            if (records.RemoveAll(r => r.ChildPid == childPid) > 0)
                SavePidRecords(records);
        }
    }

    private static List<RecordedPicoWebPid> LoadPidRecords()
    {
        try
        {
            if (!File.Exists(PidRegistryPath)) return [];
            var json = File.ReadAllText(PidRegistryPath, Encoding.UTF8);
            return System.Text.Json.JsonSerializer.Deserialize<List<RecordedPicoWebPid>>(json) ?? [];
        }
        catch { return []; }
    }

    private static void SavePidRecords(List<RecordedPicoWebPid> records)
    {
        try
        {
            var dir = Path.GetDirectoryName(PidRegistryPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (records.Count == 0 && File.Exists(PidRegistryPath))
            {
                File.Delete(PidRegistryPath);
                return;
            }
            var json = System.Text.Json.JsonSerializer.Serialize(records);
            File.WriteAllText(PidRegistryPath, json, Encoding.UTF8);
        }
        catch { }
    }

    public async Task ShutdownAsync()
    {
        if (Volatile.Read(ref _disposed) != 0) return;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await TerminateServerAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        lock (RegistryLock) ActiveServices.Remove(this);
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await TerminateServerAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
        _httpClient.Dispose();
        _gate.Dispose();
    }

    private async Task TerminateServerAsync()
    {
        Process? proc;
        int? pid;
        lock (RegistryLock)
        {
            proc = _serverProcess;
            pid = _serverPid;
            _serverProcess = null;
            _serverPort = null;
            _serverPid = null;
        }
        if (proc is null)
        {
            if (pid is int p) RemovePidRecord(p);
            return;
        }

        try
        {
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
                using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
                try
                {
                    await proc.WaitForExitAsync(cts.Token).ConfigureAwait(false);
                }
                catch
                {
                    // Ignore timeout on shutdown
                }
            }
        }
        catch
        {
            // Process already exited
        }
        finally
        {
            proc.Dispose();
            if (pid is int p) RemovePidRecord(p);
        }
    }

    public async Task<RenderResult> RenderSvgAsync(string source, string? documentPath = null, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        if (NeedsLocalFileIncludePipe(source, documentPath) && documentPath is not null)
        {
            var workDir = Path.GetDirectoryName(Path.GetFullPath(documentPath)) ?? Environment.CurrentDirectory;
            var svgBytes = await RenderViaPipeAsync(source, "-tsvg", workDir, ct).ConfigureAwait(false);
            var svgText = Encoding.UTF8.GetString(svgBytes);
            var (w, h) = ParseSvgDimensions(svgText);
            sw.Stop();
            return new RenderResult(svgBytes, svgText, w, h, null, null, (int)sw.ElapsedMilliseconds, 0);
        }

        var payload = PlantUmlTranscoder.PrepareAndEncode(source);
        var (data, statusCode, headers) = await FetchFromPicoWebAsync("/plantuml/svg/", payload.Encoded, ct).ConfigureAwait(false);
        var svgString = Encoding.UTF8.GetString(data);

        int? headerWidth = TryGetHeaderInt(headers, "X-PlantUML-Diagram-Width");
        int? headerHeight = TryGetHeaderInt(headers, "X-PlantUML-Diagram-Height");
        string? description = TryGetHeaderString(headers, "X-PlantUML-Diagram-Description");
        string? errorMsg = TryGetHeaderString(headers, "X-PlantUML-Diagram-Error");
        int? errorLineRaw = TryGetHeaderInt(headers, "X-PlantUML-Diagram-Error-Line");

        DiagramSyntaxError? syntaxError = null;
        if (!string.IsNullOrEmpty(errorMsg))
        {
            int line = Math.Max(1, (errorLineRaw ?? 1) + payload.LeadingTrimmedLines);
            syntaxError = new DiagramSyntaxError(line, errorMsg);
        }
        else if (statusCode >= 400)
        {
            syntaxError = new DiagramSyntaxError(1, $"PlantUML syntax error (HTTP {statusCode})");
        }

        var (fallbackW, fallbackH) = ParseSvgDimensions(svgString);
        sw.Stop();

        return new RenderResult(
            data,
            svgString,
            headerWidth ?? fallbackW,
            headerHeight ?? fallbackH,
            description,
            syntaxError,
            (int)sw.ElapsedMilliseconds,
            payload.LeadingTrimmedLines);
    }

    public async Task<JpegExportResult> ExportHighResJpegAsync(
        string source,
        int baseWidth,
        JpegExportOptions options,
        string? documentPath = null,
        CancellationToken ct = default)
    {
        var (pngData, effectiveDpi) = await RenderPngBytesAndDpiAsync(source, baseWidth, options.SizingMode, documentPath, ct)
            .ConfigureAwait(false);

        return CompositePngToJpeg(pngData, options.Quality, options.BackgroundColorHex, effectiveDpi);
    }

    public async Task<PngExportResult> ExportHighResPngAsync(
        string source,
        int baseWidth = 0,
        JpegSizingMode? sizingMode = null,
        string? documentPath = null,
        CancellationToken ct = default)
    {
        sizingMode ??= new JpegSizingMode.ScaleMultiplier(2.0);
        var (pngData, effectiveDpi) = await RenderPngBytesAndDpiAsync(source, baseWidth, sizingMode, documentPath, ct)
            .ConfigureAwait(false);

        try
        {
            using var ms = new MemoryStream(pngData, writable: false);
            using var codec = SKCodec.Create(ms)
                ?? throw PlantUmlServiceException.ExportError("Unable to decode rendered PNG raster.");
            if (codec.Info.Width <= 0 || codec.Info.Height <= 0)
            {
                throw PlantUmlServiceException.ExportError("Rendered image has zero dimensions.");
            }
            return new PngExportResult(pngData, codec.Info.Width, codec.Info.Height, effectiveDpi);
        }
        catch (PlantUmlServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw PlantUmlServiceException.ExportError($"Unable to decode rendered PNG raster: {ex.Message}");
        }
    }

    public async Task<byte[]> ExportPngAsync(
        string source,
        int baseWidth,
        double scaleMultiplier = 2.0,
        string? documentPath = null,
        CancellationToken ct = default)
    {
        var res = await ExportHighResPngAsync(
            source,
            baseWidth,
            new JpegSizingMode.ScaleMultiplier(scaleMultiplier),
            documentPath,
            ct).ConfigureAwait(false);
        return res.PngData;
    }

    public async Task<byte[]> ExportSvgAsync(string source, string? documentPath = null, CancellationToken ct = default)
    {
        var result = await RenderSvgAsync(source, documentPath, ct).ConfigureAwait(false);
        if (result.SyntaxError is { } err)
        {
            throw PlantUmlServiceException.FromSyntaxError(err);
        }
        return result.SvgData;
    }

    private async Task<(byte[] PngData, int EffectiveDpi)> RenderPngBytesAndDpiAsync(
        string source,
        int baseWidth,
        JpegSizingMode sizingMode,
        string? documentPath,
        CancellationToken ct)
    {
        int resolvedBaseWidth;
        if (baseWidth <= 0)
        {
            var svgRes = await RenderSvgAsync(source, documentPath, ct).ConfigureAwait(false);
            if (svgRes.SyntaxError is { } err)
            {
                throw PlantUmlServiceException.FromSyntaxError(err);
            }
            resolvedBaseWidth = Math.Max(1, svgRes.DiagramWidth);
        }
        else
        {
            resolvedBaseWidth = baseWidth;
        }

        var (preparedSource, effectiveDpi) = PrepareSourceForHighResExport(source, resolvedBaseWidth, sizingMode);

        byte[] pngData;
        if (NeedsLocalFileIncludePipe(preparedSource, documentPath) && documentPath is not null)
        {
            var workDir = Path.GetDirectoryName(Path.GetFullPath(documentPath)) ?? Environment.CurrentDirectory;
            pngData = await RenderViaPipeAsync(preparedSource, "-tpng", workDir, ct).ConfigureAwait(false);
        }
        else
        {
            var payload = PlantUmlTranscoder.PrepareAndEncode(preparedSource);
            var (data, statusCode, headers) = await FetchFromPicoWebAsync("/plantuml/png/", payload.Encoded, ct).ConfigureAwait(false);
            var errorMsg = TryGetHeaderString(headers, "X-PlantUML-Diagram-Error");
            if (!string.IsNullOrEmpty(errorMsg))
            {
                int rawLine = TryGetHeaderInt(headers, "X-PlantUML-Diagram-Error-Line") ?? 1;
                int adjustedLine = Math.Max(1, rawLine + payload.LeadingTrimmedLines - 1);
                throw PlantUmlServiceException.FromSyntaxError(new DiagramSyntaxError(adjustedLine, errorMsg));
            }
            if (statusCode >= 400)
            {
                throw PlantUmlServiceException.FromSyntaxError(
                    new DiagramSyntaxError(1, $"PlantUML syntax error (HTTP {statusCode})"));
            }
            pngData = data;
        }

        return (pngData, effectiveDpi);
    }

    private static (string Source, int EffectiveDpi) PrepareSourceForHighResExport(
        string source,
        int baseWidth,
        JpegSizingMode sizingMode)
    {
        var normalized = (source ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n");
        var lines = normalized.Split('\n').ToList();

        int effectiveDpi;
        switch (sizingMode)
        {
            case JpegSizingMode.ScaleMultiplier sm:
                double clamped = Math.Clamp(sm.Factor, 1.0, 8.0);
                effectiveDpi = Math.Clamp((int)Math.Round(96.0 * clamped), 72, 1200);
                var updated = new List<string>(lines.Count);
                foreach (var line in lines)
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("skinparam dpi ", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (TryMatchFirstInt(trimmed, ScaleWidthLineRegex(), out int w))
                        updated.Add($"scale {(int)(w * clamped)} width");
                    else if (TryMatchFirstInt(trimmed, ScaleHeightLineRegex(), out int h))
                        updated.Add($"scale {(int)(h * clamped)} height");
                    else
                        updated.Add(line);
                }
                lines = updated;
                break;

            case JpegSizingMode.CustomPixelWidth cpw:
                int clampedTarget = Math.Clamp(cpw.TargetWidth, 200, 10000);
                effectiveDpi = Math.Clamp((int)Math.Round(96.0 * clampedTarget / Math.Max(1, baseWidth)), 72, 1440);
                var filtered = new List<string>(lines.Count);
                foreach (var line in lines)
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("skinparam dpi ", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (IsScaleDirective(trimmed))
                        continue;
                    filtered.Add(line);
                }
                lines = filtered;
                break;

            default:
                effectiveDpi = 192;
                break;
        }

        int startIdx = lines.FindIndex(l => l.TrimStart().StartsWith("@start", StringComparison.OrdinalIgnoreCase));
        if (startIdx >= 0)
        {
            lines.Insert(startIdx + 1, $"skinparam dpi {effectiveDpi}");
        }
        else
        {
            var wrapped = new List<string> { "@startuml", $"skinparam dpi {effectiveDpi}" };
            wrapped.AddRange(lines);
            wrapped.Add("@enduml");
            lines = wrapped;
        }

        return (string.Join('\n', lines), effectiveDpi);
    }

    public static (int PixelWidth, int PixelHeight, int EffectiveDpi) ComputeExportMetrics(
        int baseWidth,
        int baseHeight,
        JpegSizingMode sizingMode)
    {
        int safeW = Math.Max(1, baseWidth);
        int safeH = Math.Max(1, baseHeight);

        return sizingMode switch
        {
            JpegSizingMode.ScaleMultiplier sm =>
                ComputeScaleMetrics(safeW, safeH, sm.Factor),
            JpegSizingMode.CustomPixelWidth cpw =>
                ComputeWidthMetrics(safeW, safeH, cpw.TargetWidth),
            _ => (safeW, safeH, 96)
        };
    }

    private static (int, int, int) ComputeScaleMetrics(int safeW, int safeH, double mult)
    {
        double clamped = Math.Clamp(mult, 1.0, 8.0);
        int dpi = Math.Clamp((int)Math.Round(96.0 * clamped), 72, 1200);
        int outW = Math.Max(1, (int)Math.Round(safeW * clamped));
        int outH = Math.Max(1, (int)Math.Round(safeH * clamped));
        return (outW, outH, dpi);
    }

    private static (int, int, int) ComputeWidthMetrics(int safeW, int safeH, int targetWidth)
    {
        int clampedTarget = Math.Clamp(targetWidth, 200, 10000);
        double ratio = (double)clampedTarget / safeW;
        int dpi = Math.Clamp((int)Math.Round(96.0 * ratio), 72, 1440);
        int outH = Math.Max(1, (int)Math.Round(safeH * ratio));
        return (clampedTarget, outH, dpi);
    }

    public static JpegExportResult CompositePngToJpeg(
        byte[] pngData,
        double quality,
        string backgroundColorHex,
        int dpi)
    {
        try
        {
            using var sourceBitmap = SKBitmap.Decode(pngData)
                ?? throw PlantUmlServiceException.ExportError("Failed to decode rendered PNG image.");
            int width = sourceBitmap.Width;
            int height = sourceBitmap.Height;
            if (width <= 0 || height <= 0)
            {
                throw PlantUmlServiceException.ExportError("Rendered image has zero dimensions.");
            }

            var (r, g, b) = ParseHexRgb(backgroundColorHex);
            var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using var surface = SKSurface.Create(info)
                ?? throw PlantUmlServiceException.ExportError("Failed to create Skia surface for JPEG export.");
            using var sourceImage = SKImage.FromBitmap(sourceBitmap);
            surface.Canvas.Clear(new SKColor(r, g, b, 255));
            surface.Canvas.DrawImage(sourceImage, 0, 0, SKSamplingOptions.Default);
            surface.Canvas.Flush();

            int q = Math.Clamp((int)Math.Round(Math.Clamp(quality, 0.5, 1.0) * 100.0), 50, 100);
            using var snapshot = surface.Snapshot();
            using var pixmap = snapshot.PeekPixels()
                ?? throw PlantUmlServiceException.ExportError("Failed to read pixels for JPEG encoding.");
            var jpegOptions = new SKJpegEncoderOptions(
                q,
                SKJpegEncoderDownsample.Downsample444,
                SKJpegEncoderAlphaOption.Ignore);
            using var encoded = pixmap.Encode(jpegOptions)
                ?? throw PlantUmlServiceException.ExportError("Failed to encode JPEG image.");

            var jpegBytes = PatchJpegJfifDpi(encoded.ToArray(), dpi);
            return new JpegExportResult(jpegBytes, width, height, dpi);
        }
        catch (PlantUmlServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw PlantUmlServiceException.ExportError($"Failed to composite opaque RGB JPEG: {ex.Message}");
        }
    }

    private static byte[] PatchJpegJfifDpi(byte[] jpegData, int dpi)
    {
        ushort clampedDpi = (ushort)Math.Clamp(dpi, 1, ushort.MaxValue);
        byte dpiHi = (byte)(clampedDpi >> 8);
        byte dpiLo = (byte)(clampedDpi & 0xFF);

        if (jpegData.Length < 2 || jpegData[0] != 0xFF || jpegData[1] != 0xD8)
            return jpegData;

        int pos = 2;
        while (pos + 1 < jpegData.Length)
        {
            if (jpegData[pos] != 0xFF)
                break;

            while (pos < jpegData.Length && jpegData[pos] == 0xFF)
                pos++;
            if (pos >= jpegData.Length)
                break;

            byte marker = jpegData[pos];
            pos++;

            if (marker == 0xDA || marker == 0xD9) // SOS or EOI
                break;

            if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8))
                continue;

            if (pos + 1 >= jpegData.Length)
                break;

            int segLen = (jpegData[pos] << 8) | jpegData[pos + 1];
            if (segLen < 2 || pos + segLen > jpegData.Length)
                break;

            if (marker == 0xE0
                && segLen >= 16
                && jpegData[pos + 2] == (byte)'J'
                && jpegData[pos + 3] == (byte)'F'
                && jpegData[pos + 4] == (byte)'I'
                && jpegData[pos + 5] == (byte)'F'
                && jpegData[pos + 6] == 0x00)
            {
                jpegData[pos + 9] = 1; // units: pixels per inch (DPI)
                jpegData[pos + 10] = dpiHi;
                jpegData[pos + 11] = dpiLo;
                jpegData[pos + 12] = dpiHi;
                jpegData[pos + 13] = dpiLo;
                return jpegData;
            }

            pos += segLen;
        }

        // No JFIF APP0 segment found before SOS — insert one right after SOI
        ReadOnlySpan<byte> app0 =
        [
            0xFF, 0xE0, 0x00, 0x10,
            (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0x00,
            0x01, 0x01, // version 1.1
            0x01,       // units: DPI
            dpiHi, dpiLo,
            dpiHi, dpiLo,
            0x00, 0x00  // no thumbnail
        ];

        var patched = new byte[jpegData.Length + app0.Length];
        patched[0] = jpegData[0];
        patched[1] = jpegData[1];
        app0.CopyTo(patched.AsSpan(2));
        jpegData.AsSpan(2).CopyTo(patched.AsSpan(2 + app0.Length));
        return patched;
    }

    public static bool TryReadJpegJfifDpi(byte[] jpegData, out int xDpi, out int yDpi)
    {
        xDpi = 0;
        yDpi = 0;
        if (jpegData.Length < 2 || jpegData[0] != 0xFF || jpegData[1] != 0xD8)
            return false;

        int pos = 2;
        while (pos + 1 < jpegData.Length)
        {
            if (jpegData[pos] != 0xFF)
                return false;

            while (pos < jpegData.Length && jpegData[pos] == 0xFF)
                pos++;
            if (pos >= jpegData.Length)
                return false;

            byte marker = jpegData[pos];
            pos++;

            if (marker == 0xDA || marker == 0xD9) // SOS or EOI
                return false;

            if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8))
                continue;

            if (pos + 1 >= jpegData.Length)
                return false;

            int segLen = (jpegData[pos] << 8) | jpegData[pos + 1];
            if (segLen < 2 || pos + segLen > jpegData.Length)
                return false;

            if (marker == 0xE0
                && segLen >= 16
                && jpegData[pos + 2] == (byte)'J'
                && jpegData[pos + 3] == (byte)'F'
                && jpegData[pos + 4] == (byte)'I'
                && jpegData[pos + 5] == (byte)'F'
                && jpegData[pos + 6] == 0x00)
            {
                if (jpegData[pos + 9] != 1)
                    return false;
                xDpi = (jpegData[pos + 10] << 8) | jpegData[pos + 11];
                yDpi = (jpegData[pos + 12] << 8) | jpegData[pos + 13];
                return true;
            }

            pos += segLen;
        }

        return false;
    }

    private static (byte R, byte G, byte B) ParseHexRgb(string? hex)
    {
        var norm = DiagramParamsSyncEngine.NormalizeHex(hex);
        if (norm is null || norm.Length != 7) return (255, 255, 255);
        byte r = Convert.ToByte(norm[1..3], 16);
        byte g = Convert.ToByte(norm[3..5], 16);
        byte b = Convert.ToByte(norm[5..7], 16);
        return (r, g, b);
    }

    private async Task<(byte[] Data, int StatusCode, Dictionary<string, string> Headers)> FetchFromPicoWebAsync(
        string pathPrefix,
        string encodedPayload,
        CancellationToken ct)
    {
        Exception? lastError = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            int port = await EnsureServerRunningAsync(ct).ConfigureAwait(false);
            var uri = new Uri($"http://127.0.0.1:{port}{pathPrefix}{encodedPayload}");

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, uri);
                using var resp = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
                var data = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var h in resp.Headers)
                {
                    headers[h.Key] = string.Join(",", h.Value);
                }
                foreach (var h in resp.Content.Headers)
                {
                    headers[h.Key] = string.Join(",", h.Value);
                }
                return (data, (int)resp.StatusCode, headers);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex;
                if (attempt == 0)
                {
                    await _gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                    try
                    {
                        await TerminateServerAsync().ConfigureAwait(false);
                    }
                    finally
                    {
                        _gate.Release();
                    }
                    continue;
                }
            }
        }

        throw PlantUmlServiceException.RenderError(lastError?.Message ?? "Connection to PlantUML daemon failed.");
    }

    private async Task<int> EnsureServerRunningAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_serverProcess is not null && !_serverProcess.HasExited && _serverPort is int existingPort)
            {
                return existingPort;
            }

            await TerminateServerAsync().ConfigureAwait(false);
            var paths = ResolveRuntimePaths();
            int port = AllocateEphemeralPort();

            try
            {
                await LaunchPicoWebAsync(paths, [
                    "-Djava.awt.headless=true",
                    "-Dfile.encoding=UTF-8",
                    "-DPLANTUML_LIMIT_SIZE=16384",
                    "-Xmx1024m",
                    "-jar", paths.JarPath,
                    $"-picoweb:{port}:127.0.0.1"
                ], port, ct).ConfigureAwait(false);
                return port;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await TerminateServerAsync().ConfigureAwait(false);
                int fallbackPort = AllocateEphemeralPort();
                await LaunchPicoWebAsync(paths, [
                    "-Djava.awt.headless=true",
                    "-Dfile.encoding=UTF-8",
                    "-DPLANTUML_LIMIT_SIZE=16384",
                    "-Xmx1024m",
                    "-jar", paths.JarPath,
                    $"-picoweb:{fallbackPort}"
                ], fallbackPort, ct).ConfigureAwait(false);
                return fallbackPort;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task LaunchPicoWebAsync(RuntimePaths paths, string[] arguments, int port, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = paths.JavaPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in arguments) psi.ArgumentList.Add(arg);
        ApplyChildEnvironment(psi, paths.DotPath);

        var proc = new Process { StartInfo = psi };
        if (!proc.Start())
        {
            throw PlantUmlServiceException.StartupFailed("Failed to launch java process.");
        }

        lock (RegistryLock)
        {
            _serverProcess = proc;
            _serverPort = port;
            _serverPid = proc.Id;
        }
        AppendPidRecord(proc.Id, port);

        var errBuffer = new StringBuilder();
        _ = Task.Run(async () =>
        {
            try
            {
                while (await proc.StandardError.ReadLineAsync().ConfigureAwait(false) is { } line)
                {
                    if (errBuffer.Length < 8192) errBuffer.AppendLine(line);
                }
            }
            catch { }
        }, CancellationToken.None);

        _ = Task.Run(async () =>
        {
            try
            {
                while (await proc.StandardOutput.ReadLineAsync().ConfigureAwait(false) is not null)
                {
                }
            }
            catch { }
        }, CancellationToken.None);

        var deadline = DateTime.UtcNow.AddSeconds(8);
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            if (proc.HasExited)
            {
                throw PlantUmlServiceException.StartupFailed(errBuffer.Length > 0
                    ? errBuffer.ToString().Trim()
                    : $"Java exited with code {proc.ExitCode}.");
            }
            if (await IsLocalPortReachableAsync(port).ConfigureAwait(false))
            {
                return;
            }
            await Task.Delay(40, ct).ConfigureAwait(false);
        }

        throw PlantUmlServiceException.StartupFailed($"Timed out waiting for PlantUML PicoWeb on port {port}.");
    }

    private async Task<byte[]> RenderViaPipeAsync(string source, string formatFlag, string workingDirectory, CancellationToken ct)
    {
        var paths = ResolveRuntimePaths();
        var psi = new ProcessStartInfo
        {
            FileName = paths.JavaPath,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-Djava.awt.headless=true");
        psi.ArgumentList.Add("-Dfile.encoding=UTF-8");
        psi.ArgumentList.Add("-DPLANTUML_LIMIT_SIZE=16384");
        psi.ArgumentList.Add("-jar");
        psi.ArgumentList.Add(paths.JarPath);
        psi.ArgumentList.Add("-charset");
        psi.ArgumentList.Add("UTF-8");
        psi.ArgumentList.Add(formatFlag);
        psi.ArgumentList.Add("-pipe");
        ApplyChildEnvironment(psi, paths.DotPath);

        using var proc = new Process { StartInfo = psi };
        if (!proc.Start())
        {
            throw PlantUmlServiceException.RenderError("Failed to start pipe render process.");
        }

        var outMs = new MemoryStream();
        var errMs = new MemoryStream();

        var outTask = proc.StandardOutput.BaseStream.CopyToAsync(outMs, ct);
        var errTask = proc.StandardError.BaseStream.CopyToAsync(errMs, ct);

        var inputBytes = Encoding.UTF8.GetBytes(source);
        await proc.StandardInput.BaseStream.WriteAsync(inputBytes, ct).ConfigureAwait(false);
        await proc.StandardInput.BaseStream.FlushAsync(ct).ConfigureAwait(false);
        proc.StandardInput.Close();

        await Task.WhenAll(outTask, errTask, proc.WaitForExitAsync(ct)).ConfigureAwait(false);

        var outData = outMs.ToArray();
        var errText = Encoding.UTF8.GetString(errMs.ToArray()).Trim();

        if (proc.ExitCode == 200 && !string.IsNullOrEmpty(errText))
        {
            int line = TryMatchFirstInt(errText, PipeErrorLineRegex(), out int parsedLine) ? Math.Max(1, parsedLine) : 1;
            throw PlantUmlServiceException.FromSyntaxError(new DiagramSyntaxError(line, errText));
        }

        if (outData.Length == 0 && proc.ExitCode != 0)
        {
            throw PlantUmlServiceException.RenderError(string.IsNullOrEmpty(errText) ? "Pipe render failed." : errText);
        }

        return outData;
    }

    private static RuntimePaths ResolveRuntimePaths()
    {
        var javaPath = ResolveJavaExecutable() ?? throw PlantUmlServiceException.MissingJava();
        var jarPath = ResolvePlantUmlJar() ?? throw PlantUmlServiceException.MissingJar();
        var dotPath = ResolveDotExecutable();
        return new RuntimePaths(javaPath, jarPath, dotPath);
    }

    private static string? ResolveJavaExecutable()
    {
        var exeName = OperatingSystem.IsWindows() ? "java.exe" : "java";
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(CustomJavaPath))
            candidates.Add(CustomJavaPath.Trim());

        if (Environment.GetEnvironmentVariable("TOPOGRAPH_JAVA") is { Length: > 0 } envJava)
            candidates.Add(envJava);

        var baseDir = AppContext.BaseDirectory;
        candidates.Add(Path.Combine(baseDir, "runtime", "jre", "bin", exeName));
        candidates.Add(Path.Combine(baseDir, "jre", "bin", exeName));
        candidates.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "runtime", "jre", "bin", exeName)));

        if (Environment.GetEnvironmentVariable("JAVA_HOME") is { Length: > 0 } javaHome)
            candidates.Add(Path.Combine(javaHome, "bin", exeName));

        if (OperatingSystem.IsWindows())
        {
            var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localApp))
            {
                candidates.Add(Path.Combine(localApp, "Programs", "Topograph", "runtime", "jre", "bin", exeName));
            }
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(pf))
            {
                candidates.Add(Path.Combine(pf, "Topograph", "runtime", "jre", "bin", exeName));
            }
            foreach (var root in new[] { pf, pf86 })
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                foreach (var vendor in new[] { "Eclipse Adoptium", "Microsoft", "Java", "Zulu", "Amazon Corretto", "BellSoft", "Semeru" })
                {
                    var vendorDir = Path.Combine(root, vendor);
                    if (!Directory.Exists(vendorDir)) continue;
                    try
                    {
                        foreach (var dir in Directory.GetDirectories(vendorDir))
                        {
                            candidates.Add(Path.Combine(dir, "bin", "java.exe"));
                        }
                    }
                    catch { }
                }
            }
        }
        else
        {
            candidates.AddRange([
                "/opt/homebrew/opt/openjdk/bin/java",
                "/opt/homebrew/bin/java",
                "/usr/local/opt/openjdk/bin/java",
                "/usr/local/bin/java",
                "/usr/bin/java"
            ]);
            if (Directory.Exists("/Library/Java/JavaVirtualMachines"))
            {
                try
                {
                    foreach (var dir in Directory.GetDirectories("/Library/Java/JavaVirtualMachines"))
                    {
                        candidates.Add(Path.Combine(dir, "Contents", "Home", "bin", "java"));
                    }
                }
                catch { }
            }
        }

        candidates.AddRange(FindInPath(exeName));
        return candidates.FirstOrDefault(File.Exists);
    }

    private static string? ResolvePlantUmlJar()
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(CustomPlantUmlJarPath))
            candidates.Add(CustomPlantUmlJarPath.Trim());

        if (Environment.GetEnvironmentVariable("PLANTUML_JAR") is { Length: > 0 } envJar)
            candidates.Add(envJar);

        var baseDir = AppContext.BaseDirectory;
        candidates.Add(Path.Combine(baseDir, "Resources", "plantuml.jar"));
        candidates.Add(Path.Combine(baseDir, "plantuml.jar"));
        candidates.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "Resources", "plantuml.jar")));

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows())
        {
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrEmpty(pf))
            {
                candidates.Add(Path.Combine(pf, "Topograph", "Resources", "plantuml.jar"));
            }
            var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localApp))
            {
                candidates.Add(Path.Combine(localApp, "Programs", "Topograph", "Resources", "plantuml.jar"));
            }
        }
        else
        {
            candidates.AddRange([
                "/Applications/Topograph.app/Contents/Resources/plantuml.jar",
                Path.Combine(home, "Applications", "Topograph.app", "Contents", "Resources", "plantuml.jar"),
                "/opt/homebrew/opt/plantuml/libexec/plantuml.jar",
                "/usr/local/opt/plantuml/libexec/plantuml.jar"
            ]);
        }

        if (!string.IsNullOrEmpty(home))
        {
            candidates.Add(Path.Combine(home, ".antigravity", "extensions", "jebbs.plantuml-2.18.1-universal", "plantuml.jar"));
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    private static string? ResolveDotExecutable()
    {
        var exeName = OperatingSystem.IsWindows() ? "dot.exe" : "dot";
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(CustomGraphvizDotPath))
            candidates.Add(CustomGraphvizDotPath.Trim());

        if (Environment.GetEnvironmentVariable("GRAPHVIZ_DOT") is { Length: > 0 } envDot)
            candidates.Add(envDot);

        var baseDir = AppContext.BaseDirectory;
        candidates.Add(Path.Combine(baseDir, "runtime", "graphviz", "bin", exeName));
        candidates.Add(Path.Combine(baseDir, "graphviz", "bin", exeName));
        candidates.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "runtime", "graphviz", "bin", exeName)));

        if (OperatingSystem.IsWindows())
        {
            var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localApp))
            {
                candidates.Add(Path.Combine(localApp, "Programs", "Topograph", "runtime", "graphviz", "bin", exeName));
            }
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(pf))
            {
                candidates.Add(Path.Combine(pf, "Topograph", "runtime", "graphviz", "bin", exeName));
                candidates.Add(Path.Combine(pf, "Graphviz", "bin", "dot.exe"));
            }
            if (!string.IsNullOrEmpty(pf86)) candidates.Add(Path.Combine(pf86, "Graphviz", "bin", "dot.exe"));
            candidates.Add(@"C:\ProgramData\chocolatey\bin\dot.exe");
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home))
            {
                candidates.Add(Path.Combine(home, "scoop", "apps", "graphviz", "current", "bin", "dot.exe"));
            }
        }
        else
        {
            candidates.AddRange(["/opt/homebrew/bin/dot", "/usr/local/bin/dot", "/opt/local/bin/dot"]);
        }

        candidates.AddRange(FindInPath(exeName));
        return candidates.FirstOrDefault(File.Exists);
    }

    private static IEnumerable<string> FindInPath(string exeName)
    {
        var pathVar = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathVar)) yield break;
        foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = dir.Trim().Trim('"');
            if (trimmed.Length == 0) continue;
            yield return Path.Combine(trimmed, exeName);
        }
    }

    private static void ApplyChildEnvironment(ProcessStartInfo psi, string? dotPath)
    {
        if (!OperatingSystem.IsWindows())
        {
            const string extraPath = "/opt/homebrew/bin:/opt/homebrew/opt/openjdk/bin:/usr/local/bin:/usr/bin:/bin";
            var existing = Environment.GetEnvironmentVariable("PATH");
            psi.Environment["PATH"] = string.IsNullOrEmpty(existing) ? extraPath : $"{extraPath}:{existing}";
        }
        if (!string.IsNullOrEmpty(dotPath))
        {
            psi.Environment["GRAPHVIZ_DOT"] = dotPath;
            var dotDir = Path.GetDirectoryName(dotPath);
            if (!string.IsNullOrEmpty(dotDir))
            {
                var existing = psi.Environment.TryGetValue("PATH", out var curPath)
                    ? curPath
                    : Environment.GetEnvironmentVariable("PATH");
                psi.Environment["PATH"] = string.IsNullOrEmpty(existing)
                    ? dotDir
                    : $"{dotDir}{Path.PathSeparator}{existing}";
            }
        }
    }

    private static int AllocateEphemeralPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static async Task<bool> IsLocalPortReachableAsync(int port)
    {
        try
        {
            using var client = new TcpClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
            await client.ConnectAsync(IPAddress.Loopback, port, cts.Token).ConfigureAwait(false);
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    private static bool NeedsLocalFileIncludePipe(string source, string? documentPath)
    {
        if (string.IsNullOrEmpty(documentPath)) return false;
        var lower = source.ToLowerInvariant();
        return lower.Contains("!include ", StringComparison.Ordinal)
            || lower.Contains("!include_many ", StringComparison.Ordinal)
            || lower.Contains("!include_once ", StringComparison.Ordinal);
    }

    private static (int Width, int Height) ParseSvgDimensions(string svg)
    {
        int w = TryMatchFirstInt(svg, SvgWidthRegex(), out int pw) ? pw : 0;
        int h = TryMatchFirstInt(svg, SvgHeightRegex(), out int ph) ? ph : 0;
        if (w > 0 && h > 0) return (w, h);

        var m = SvgViewBoxRegex().Match(svg);
        if (m.Success
            && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double vw)
            && double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double vh))
        {
            return ((int)Math.Round(vw), (int)Math.Round(vh));
        }

        return (w, h);
    }

    private static bool IsScaleDirective(string trimmedLine) =>
        ScaleWidthLineRegex().IsMatch(trimmedLine)
        || ScaleHeightLineRegex().IsMatch(trimmedLine)
        || ScalePairLineRegex().IsMatch(trimmedLine)
        || ScaleFactorLineRegex().IsMatch(trimmedLine)
        || ScaleMaxLineRegex().IsMatch(trimmedLine);

    private static bool TryMatchFirstInt(string text, Regex regex, out int value)
    {
        value = 0;
        var m = regex.Match(text);
        return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static int? TryGetHeaderInt(Dictionary<string, string> headers, string key) =>
        headers.TryGetValue(key, out var raw) && int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? v
            : null;

    private static string? TryGetHeaderString(Dictionary<string, string> headers, string key) =>
        headers.TryGetValue(key, out var raw) ? raw : null;

    [GeneratedRegex(@"^scale\s+(\d+)\s+width\b", RegexOptions.IgnoreCase)]
    private static partial Regex ScaleWidthLineRegex();

    [GeneratedRegex(@"^scale\s+(\d+)\s+height\b", RegexOptions.IgnoreCase)]
    private static partial Regex ScaleHeightLineRegex();

    [GeneratedRegex(@"^scale\s+(\d+)\*\d+\b", RegexOptions.IgnoreCase)]
    private static partial Regex ScalePairLineRegex();

    [GeneratedRegex(@"^scale\s+\d+(?:\.\d+)?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex ScaleFactorLineRegex();

    [GeneratedRegex(@"^scale\s+max\s+", RegexOptions.IgnoreCase)]
    private static partial Regex ScaleMaxLineRegex();

    [GeneratedRegex(@"width=""(\d+)(?:px)?""", RegexOptions.IgnoreCase)]
    private static partial Regex SvgWidthRegex();

    [GeneratedRegex(@"height=""(\d+)(?:px)?""", RegexOptions.IgnoreCase)]
    private static partial Regex SvgHeightRegex();

    [GeneratedRegex(@"viewBox=""0\s+0\s+(\d+(?:\.\d+)?)\s+(\d+(?:\.\d+)?)""", RegexOptions.IgnoreCase)]
    private static partial Regex SvgViewBoxRegex();

    [GeneratedRegex(@"line\s+(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex PipeErrorLineRegex();
}
