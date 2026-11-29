using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using System.Reflection;
using Twain.Core.Reporting;

namespace Twain.UI.Reporting;

/// <summary>
/// Provides a user interface for reporting bugs
/// and requesting enhancements to Twain.
/// </summary>
public partial class IssueReportWindow : Window
{
    private readonly IssueReport _report;

    /// <summary>
    /// Initializes the reporting window with the
    /// default report type.
    /// </summary>
    public IssueReportWindow()
        : this(IssueReportType.Bug)
    {
    }

    /// <summary>
    /// Initializes the reporting window for the
    /// specified report type.
    /// </summary>
    public IssueReportWindow(IssueReportType reportType)
    {
        InitializeComponent();

        _report = new IssueReport
        {
            ReportType = reportType
        };

        ApplyReportType();
        PopulateEnvironmentInformation();
    }

    /// <summary>
    /// Configures the window for the selected report type.
    /// </summary>
    private void ApplyReportType()
    {
        bool isBug =
            _report.ReportType == IssueReportType.Bug;

        Title = isBug
            ? "Twain - Report a bug"
            : "Twain - Request an enhancement";

        ReportHeadingText.Text = isBug
            ? "Report a bug"
            : "Request an enhancement";

        ReportDescriptionText.Text = isBug
            ? "Help improve Twain by reporting a problem."
            : "Help improve Twain by suggesting a new feature or improvement.";

        BugReportPanel.IsVisible = isBug;
        EnhancementReportPanel.IsVisible = !isBug;

        ReportTitleText.PlaceholderText = isBug
            ? "Briefly describe the problem"
            : "Briefly describe the requested enhancement";

        AdditionalNotesText.PlaceholderText = isBug
            ? "Any other relevant information"
            : "Any other relevant information, such as how this " +
              "would improve your experience or alternatives " +
              "you have considered.";

        AdditionalNotesText.MinHeight = isBug ? 100 : 140;
    }

    /// <summary>
    /// Collects basic application and environment information.
    /// </summary>
    private void PopulateEnvironmentInformation()
    {
        Assembly assembly =
            typeof(IssueReportWindow).Assembly;

        _report.ApplicationVersion =
            assembly.GetName().Version?.ToString()
            ?? string.Empty;

        _report.DotNetVersion =
            Environment.Version.ToString();

        _report.OperatingSystem =
            Environment.OSVersion.ToString();

        EnvironmentInformationText.Text =
            $"""
            Twain version: {_report.ApplicationVersion}
            .NET version: {_report.DotNetVersion}
            Operating system: {_report.OperatingSystem}
            """;
    }

    /// <summary>
    /// Closes the reporting window without submitting a report.
    /// </summary>
    private void CancelButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        Close();
    }

    /// <summary>
    /// Collects the report information entered by the user.
    /// </summary>
    private void CollectReportInformation()
    {
        _report.Title =
            ReportTitleText.Text?.Trim() ?? string.Empty;

        _report.Summary =
            SummaryText.Text?.Trim() ?? string.Empty;

        _report.ExpectedBehavior =
            ExpectedBehaviorText.Text?.Trim() ?? string.Empty;

        _report.ActualBehavior =
            ActualBehaviorText.Text?.Trim() ?? string.Empty;

        _report.StepsToReproduce =
            StepsToReproduceText.Text?.Trim() ?? string.Empty;

        _report.ProposedSolution =
            ProposedSolutionText.Text?.Trim() ?? string.Empty;

        _report.AdditionalNotes =
            AdditionalNotesText.Text?.Trim() ?? string.Empty;

        _report.IncludeEnvironmentInformation =
            IncludeEnvironmentCheckBox.IsChecked == true;
    }

    /// <summary>
    /// Validates the required report information.
    /// </summary>
    private bool ValidateReport()
    {
        StatusText.Text = string.Empty;

        if (string.IsNullOrWhiteSpace(_report.Title))
        {
            StatusText.Text = "Please enter a report title.";
            ReportTitleText.Focus();

            return false;
        }

        if (string.IsNullOrWhiteSpace(_report.Summary))
        {
            StatusText.Text = "Please enter a report summary.";
            SummaryText.Focus();

            return false;
        }

        return true;
    }

    /// <summary>
    /// Copies the complete formatted report to the clipboard.
    /// </summary>
    private async void CopyReportButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        CollectReportInformation();

        if (!ValidateReport())
        {
            return;
        }

        try
        {
            var clipboard = Clipboard;

            if (clipboard is null)
            {
                StatusText.Text = "The clipboard is unavailable.";
                return;
            }

            string report =
                IssueReportBuilder.BuildReport(_report);

            await clipboard.SetTextAsync(report);

            StatusText.Text = "Report copied to clipboard.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Unable to copy the report.";

            System.Diagnostics.Debug.WriteLine(ex);
        }
    }
}