using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Options;

namespace Amiasea.Aspire.Workflow.Contract;

public sealed class CapabilityCatalog
{
  public string CapabilitiesHostRoot { get; }
  public CapabilitySourceKind SourceKind { get; }

  public IReadOnlyList<string> ApiReferences { get; }
  public IReadOnlyList<string> ClientReferences { get; }
  public IReadOnlyList<string> UiReferences { get; }
  public IReadOnlyList<string> WorkerReferences { get; }
  public IReadOnlyList<string> MigrationReferences { get; }
  public IReadOnlyList<string> SeedReferences { get; }
  public IReadOnlyDictionary<string, string> ClientProjectDirectoriesByCapability { get; }

  public string ApiReferenceList => string.Join(';', ApiReferences);
  public string ClientReferenceList => string.Join(';', ClientReferences);
  public string UiReferenceList => string.Join(';', UiReferences);
  public string WorkerReferenceList => string.Join(';', WorkerReferences);
  public string MigrationReferenceList => string.Join(';', MigrationReferences);
  public string SeedReferenceList => string.Join(';', SeedReferences);

  public CapabilityCatalog(IOptions<CapabilityCatalogOptions> options)
  {
    ArgumentNullException.ThrowIfNull(options);

    var value = options.Value;
    SourceKind = value.SourceKind;

    var filter = string.IsNullOrWhiteSpace(value.CapabilityFilterPattern)
        ? null
        : new Regex(value.CapabilityFilterPattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);

    var api = new List<string>();
    var client = new List<string>();
    var ui = new List<string>();
    var worker = new List<string>();
    var migration = new List<string>();
    var seed = new List<string>();
    var clientDirs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    switch (SourceKind)
    {
      case CapabilitySourceKind.SolutionFile:
        var fullSolutionPaths = value.FilePath
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (fullSolutionPaths.Count == 0)
        {
          throw new InvalidOperationException("At least one solution file path must be provided when SourceKind is SolutionFile.");
        }

        CapabilitiesHostRoot = ResolveHostRootForSolutions(fullSolutionPaths);

        foreach (var slnxPath in fullSolutionPaths)
        {
          LoadSolutionFile(slnxPath, CapabilitiesHostRoot, filter, api, client, ui, worker, migration, seed, clientDirs);
        }
        break;

      case CapabilitySourceKind.LockFile:
        var fullFilePath = Path.GetFullPath(value.FilePath);

        CapabilitiesHostRoot = Path.GetDirectoryName(fullFilePath)
            ?? throw new InvalidOperationException($"Could not determine root directory for '{fullFilePath}'.");

        LoadLockFile(fullFilePath, filter, api, client, ui, worker, migration, seed);
        break;

      default:
        throw new UnreachableException($"Unsupported source kind: {SourceKind}");
    }

    ApiReferences = api;
    ClientReferences = client;
    UiReferences = ui;
    WorkerReferences = worker;
    MigrationReferences = migration;
    SeedReferences = seed;
    ClientProjectDirectoriesByCapability = clientDirs;
  }

  private static string ResolveHostRootForSolutions(IReadOnlyList<string> fullSolutionPaths)
  {
    var candidateRoots = fullSolutionPaths
        .Select(p =>
        {
          var slnxDir = Path.GetDirectoryName(p)
              ?? throw new InvalidOperationException($"Could not determine directory for '{p}'.");

          return Directory.GetParent(slnxDir)?.FullName
              ?? throw new InvalidOperationException($"Could not determine parent root directory for '{slnxDir}'.");
        })
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    if (candidateRoots.Count != 1)
    {
      throw new InvalidOperationException(
          "All capability solution files must reside in sibling capability directories under a single CapabilitiesHostRoot.");
    }

    return candidateRoots[0];
  }

  private static void LoadSolutionFile(
      string slnxPath,
      string fullLocalRoot,
      Regex? filter,
      List<string> api,
      List<string> client,
      List<string> ui,
      List<string> worker,
      List<string> migration,
      List<string> seed,
      Dictionary<string, string> clientDirs)
  {
    if (!File.Exists(slnxPath))
    {
      throw new FileNotFoundException($"Could not find capabilities solution file at '{slnxPath}'.", slnxPath);
    }

    var slnxDir = Path.GetDirectoryName(slnxPath)
        ?? throw new InvalidOperationException($"Could not determine directory for '{slnxPath}'.");

    var doc = XDocument.Load(slnxPath);

    foreach (var folder in doc.Descendants("Folder"))
    {
      var rawFolderName = folder.Attribute("Name")?.Value?.Trim('/');
      if (string.IsNullOrWhiteSpace(rawFolderName)) continue;

      var segments = rawFolderName.Split('/', StringSplitOptions.RemoveEmptyEntries);
      if (segments.Length < 2) continue;

      var capabilityName = segments[0];
      var roleSegment = segments[^1];

      if (filter is not null && !filter.IsMatch(capabilityName))
      {
        continue;
      }

      foreach (var project in folder.Elements("Project"))
      {
        var relativePath = project.Attribute("Path")?.Value;
        if (string.IsNullOrWhiteSpace(relativePath)) continue;

        var localProjectPath = Path.GetFullPath(
            Path.Combine(slnxDir, relativePath.Replace('\\', Path.DirectorySeparatorChar)));

        var relativeToHostRoot = Path.GetRelativePath(fullLocalRoot, localProjectPath)
            .Replace('\\', '/');

        if (relativeToHostRoot.StartsWith("../", StringComparison.Ordinal))
        {
          throw new InvalidOperationException(
              $"Project '{localProjectPath}' is outside CapabilitiesHostRoot '{fullLocalRoot}'.");
        }

        var containerPath = $"/external/{relativeToHostRoot}";

        switch (roleSegment.ToLowerInvariant())
        {
          case "api":
            api.Add(containerPath);
            break;
          case "client":
            client.Add(containerPath);
            var projectDir = Path.GetDirectoryName(localProjectPath);
            if (!string.IsNullOrWhiteSpace(projectDir))
            {
              clientDirs[capabilityName] = projectDir;
            }
            break;
          case "ui":
            ui.Add(containerPath);
            break;
          case "worker":
            worker.Add(containerPath);
            break;
          case "migration":
            migration.Add(containerPath);
            break;
          case "seed":
            seed.Add(containerPath);
            break;
        }
      }
    }
  }

  private static void LoadLockFile(
      string lockFilePath,
      Regex? filter,
      List<string> api,
      List<string> client,
      List<string> ui,
      List<string> worker,
      List<string> migration,
      List<string> seed)
  {
    if (!File.Exists(lockFilePath))
    {
      throw new FileNotFoundException($"Could not find capabilities lock file at '{lockFilePath}'.", lockFilePath);
    }

    var manifest = JsonSerializer.Deserialize<CapabilityLockManifest>(
        File.ReadAllText(lockFilePath),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? throw new InvalidOperationException($"Failed to deserialize '{lockFilePath}'.");

    foreach (var (capabilityName, roles) in manifest.Capabilities)
    {
      if (filter is not null && !filter.IsMatch(capabilityName))
      {
        continue;
      }

      AddIfPresent(api, roles.Api);
      AddIfPresent(client, roles.Client);
      AddIfPresent(ui, roles.Ui);
      AddIfPresent(worker, roles.Worker);
      AddIfPresent(migration, roles.Migration);
      AddIfPresent(seed, roles.Seed);
    }
  }

  private static void AddIfPresent(List<string> target, string? packageSpec)
  {
    if (!string.IsNullOrWhiteSpace(packageSpec))
    {
      target.Add(packageSpec);
    }
  }

  private sealed record CapabilityLockManifest(
      Dictionary<string, CapabilityRolePackages> Capabilities);

  private sealed record CapabilityRolePackages(
      string? Api,
      string? Client,
      string? Ui,
      string? Worker,
      string? Migration,
      string? Seed);
}
