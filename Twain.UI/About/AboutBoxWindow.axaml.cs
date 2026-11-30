using Avalonia.Interactivity;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using Twain.Core.Controls;
using Twain.Core.Reporting;
using Twain.Core.Versioning;
using Twain.UI.Reporting;

namespace Twain.UI.About;

/// <summary>
/// Displays version, environment, licensing, and historical project
/// information for Twain.
/// </summary>
public partial class AboutBoxWindow : Avalonia.Controls.Window
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AboutBoxWindow"/> class.
    /// </summary>
    public AboutBoxWindow()
    {
        InitializeComponent();

        Assembly assembly =
            typeof(AboutBoxWindow).Assembly;

        VersionText.Text =
            $"Version {ApplicationVersionInfo.ReleaseVersion}";

        EnvironmentText.Text =
            $"""
        .NET version: {Environment.Version}
        Operating system: {Environment.OSVersion}
        Build version: {ApplicationVersionInfo.BuildVersion}
        Build configuration: {ApplicationVersionInfo.BuildConfiguration}
        Git commit: {ApplicationVersionInfo.GitCommitIdShort}
        """;

        DetailsText.Text =
            AboutInformation.GetDetailedMessage(
                assembly);
    }

    private void OkButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        Close();
    }

    private void AutoWikiBrowserButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        OpenExternalLink(
            "https://en.wikipedia.org/wiki/Wikipedia:AutoWikiBrowser");
    }

    private void EmailButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        OpenExternalLink(
            "mailto:twainwiki@gmail.com");
    }

    private void DiscordButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        OpenExternalLink(
            "https://discord.gg/WXhnu388g");
    }

    /// <summary>
    /// Opens an external link using the operating system's
    /// registered application.
    /// </summary>
    /// <param name="address">
    /// The external web or email address to open.
    /// </param>
    private static void OpenExternalLink(string address)
    {
        try
        {
            Process.Start(
                new ProcessStartInfo
                {
                    FileName = address,
                    UseShellExecute = true
                });
        }
        catch (Exception ex)
        {
            Debug.WriteLine(
                $"Unable to open external link: {ex}");
        }
    }

    /// <summary>
    /// Opens the bug reporting window.
    /// </summary>
    private async void ReportBugButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        await OpenIssueReportAsync(IssueReportType.Bug);
    }

    /// <summary>
    /// Opens the enhancement request window.
    /// </summary>
    private async void RequestEnhancementButton_Click(
        object? sender,
        RoutedEventArgs e)
    {
        await OpenIssueReportAsync(IssueReportType.Enhancement);
    }

    /// <summary>
    /// Opens the reporting window for the specified report type.
    /// </summary>
    private async Task OpenIssueReportAsync(
        IssueReportType reportType)
    {
        var window = new IssueReportWindow(reportType);

        await window.ShowDialog(this);
    }
}