using System.Text.Json;
using System.Xml.Linq;

if (args.Length != 3)
    throw new ArgumentException("Usage: QualityEvidence <repository> <audit-json> <results-directory>");
var root = Path.GetFullPath(args[0]);
var auditPath = args[1];
var results = args[2];
var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["Daqeeqa.Domain"] = [],
    ["Daqeeqa.Application"] = ["Daqeeqa.Domain"],
    ["Daqeeqa.Infrastructure"] = ["Daqeeqa.Application"],
    ["Daqeeqa.Api"] = ["Daqeeqa.Application", "Daqeeqa.Infrastructure"]
};
var projects = Directory.GetFiles(Path.Combine(root, "backend", "src"), "*.csproj", SearchOption.AllDirectories);
Require(projects.Length == expected.Count, "Unexpected number of backend projects; review the architecture manifest.");
foreach (var project in projects)
{
    var name = Path.GetFileNameWithoutExtension(project);
    Require(expected.TryGetValue(name, out var allowed), $"Unregistered project {name}");
    var xml = XDocument.Load(project);
    var refs = xml.Descendants().Where(x => x.Name.LocalName == "ProjectReference")
        .Select(x => Path.GetFileNameWithoutExtension(((string?)x.Attribute("Include") ?? "").Replace('\\', '/')))
        .Order(StringComparer.Ordinal).ToArray();
    Require(refs.SequenceEqual(allowed!.Order(StringComparer.Ordinal)), $"Invalid project references in {name}: {string.Join(", ", refs)}");
    if (name is "Daqeeqa.Domain" or "Daqeeqa.Application")
        Require(!xml.Descendants().Any(x => x.Name.LocalName is "PackageReference" or "FrameworkReference"), $"Unexpected external dependency in {name}");
}
Console.WriteLine("Architecture references: PASS (4 layers)");

using var audit = JsonDocument.Parse(File.ReadAllText(auditPath));
var report = audit.RootElement;
Require(report.GetProperty("version").GetInt32() == 1, "Unsupported NuGet audit format.");
Require(report.GetProperty("parameters").GetString()!.Contains("--include-transitive", StringComparison.Ordinal), "Transitive package audit required.");
Require(report.GetProperty("sources").GetArrayLength() > 0, "No NuGet audit source.");
var audited = report.GetProperty("projects").EnumerateArray().ToArray();
var expectedAudited = Directory.GetFiles(Path.Combine(root, "backend", "src"), "*.csproj", SearchOption.AllDirectories)
    .Concat(Directory.GetFiles(Path.Combine(root, "tests", "backend"), "*.csproj", SearchOption.AllDirectories))
    .Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal).ToArray();
Require(audited.Select(p => Path.GetFileNameWithoutExtension(p.GetProperty("path").GetString()!)).Order(StringComparer.Ordinal).SequenceEqual(expectedAudited), "Audit did not cover every expected project.");
foreach (var p in audited)
{
    if (!p.TryGetProperty("frameworks", out var frameworks)) continue;
    foreach (var framework in frameworks.EnumerateArray())
        foreach (var group in new[] { "topLevelPackages", "transitivePackages" })
            if (framework.TryGetProperty(group, out var packages))
                foreach (var package in packages.EnumerateArray())
                    if (package.TryGetProperty("vulnerabilities", out var vulnerabilities))
                        Require(vulnerabilities.GetArrayLength() == 0, $"Vulnerable NuGet package: {package.GetProperty("id").GetString()}");
}
Console.WriteLine($"NuGet audit: PASS ({audited.Length} projects; direct + transitive)");

var trx = Directory.GetFiles(results, "*.trx", SearchOption.TopDirectoryOnly);
Require(trx.Length > 0, "No TRX results.");
var totals = new Dictionary<string, long> { ["total"] = 0, ["executed"] = 0, ["passed"] = 0, ["failed"] = 0, ["notExecuted"] = 0 };
foreach (var path in trx)
{
    var doc = XDocument.Load(path);
    var counters = doc.Descendants().Single(x => x.Name.LocalName == "Counters");
    foreach (var k in totals.Keys.ToArray())
        totals[k] += (long?)counters.Attribute(k) ?? throw new InvalidOperationException($"Missing TRX counter {k}");
}
Require(totals["total"] >= 21 && totals["total"] == totals["passed"] && totals["executed"] == totals["total"] && totals["failed"] == 0 && totals["notExecuted"] == 0, "Expected at least 21 executed passing tests; no skipped or failed tests.");
Console.WriteLine($"Tests: PASS ({totals["passed"]}/{totals["total"]})");

var coverageFiles = Directory.GetDirectories(results)
    .Where(p => Guid.TryParse(Path.GetFileName(p), out _))
    .SelectMany(p => Directory.GetFiles(p, "coverage.cobertura.xml", SearchOption.TopDirectoryOnly)).ToArray();
Require(coverageFiles.Length > 0, "No coverage artifacts.");
foreach (var path in coverageFiles)
{
    var coverage = XDocument.Load(path).Root!;
    Require(coverage.Name.LocalName == "coverage", "Invalid coverage report.");
    var lines = (long?)coverage.Attribute("lines-valid") ?? 0;
    var covered = (long?)coverage.Attribute("lines-covered") ?? 0;
    Require(lines > 0 && covered > 0 && covered <= lines, "Empty or invalid line coverage.");
    Require(!coverage.Descendants("class").Any(c => ((string?)c.Attribute("filename") ?? "").Replace('\\', '/').Contains("Persistence/Migrations/", StringComparison.Ordinal)), "Generated migration code was included in coverage.");
    var branch = (string?)coverage.Attribute("branch-rate");
    Console.WriteLine($"Coverage evidence: {covered}/{lines} lines ({100.0 * covered / lines:F2}%); branch rate {branch}. No product-wide coverage claim.");
}

static void Require(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}
