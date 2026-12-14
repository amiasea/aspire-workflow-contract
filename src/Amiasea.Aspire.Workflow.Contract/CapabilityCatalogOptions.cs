using System.ComponentModel.DataAnnotations;

namespace Amiasea.Aspire.Workflow.Contract;

public sealed class CapabilityCatalogOptions
{
    public const string SectionName = "Amiasea:Capabilities";

    [Required]
    public required CapabilitySourceKind SourceKind { get; init; }

    /// <summary>
    /// Path to the lock file when <see cref="SourceKind"/> is <see cref="CapabilitySourceKind.LockFile"/>,
    /// or one or more semicolon-delimited solution file paths when <see cref="SourceKind"/> is
    /// <see cref="CapabilitySourceKind.SolutionFile"/>.
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    public required string FilePath { get; init; }

    public string? CapabilityFilterPattern { get; init; }
}
