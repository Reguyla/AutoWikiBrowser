namespace Twain.Core.Reporting;

/// <summary>
/// Contains the information supplied by a user when
/// reporting a bug or requesting an enhancement.
/// </summary>
public sealed class IssueReport
{
    public IssueReportType ReportType { get; set; } =
        IssueReportType.Bug;

    public string Title { get; set; } = string.Empty;

    public string Summary { get; set; } = string.Empty;

    // Bug report information.

    public string ExpectedBehavior { get; set; } = string.Empty;

    public string ActualBehavior { get; set; } = string.Empty;

    public string StepsToReproduce { get; set; } = string.Empty;

    // Enhancement request information.

    public string Motivation { get; set; } = string.Empty;

    public string ProposedSolution { get; set; } = string.Empty;

    public string AlternativesConsidered { get; set; } = string.Empty;

    // Shared report information.

    public string AdditionalNotes { get; set; } = string.Empty;

    // Application and environment information.

    public bool IncludeEnvironmentInformation { get; set; } = true;

    public string ApplicationVersion { get; set; } = string.Empty;

    public string DotNetVersion { get; set; } = string.Empty;

    public string OperatingSystem { get; set; } = string.Empty;

    public string WikiProject { get; set; } = string.Empty;

    public string GitBranch { get; set; } = string.Empty;

    public string GitCommit { get; set; } = string.Empty;
}