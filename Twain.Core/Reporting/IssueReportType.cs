namespace Twain.Core.Reporting;

/// <summary>
/// Identifies the type of feedback being submitted
/// to the Twain project.
/// </summary>
public enum IssueReportType
{
    /// <summary>
    /// Reports a defect, unexpected behavior, or regression.
    /// </summary>
    Bug,

    /// <summary>
    /// Requests a new feature or improvement.
    /// </summary>
    Enhancement
}