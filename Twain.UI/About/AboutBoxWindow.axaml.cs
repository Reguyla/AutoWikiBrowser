using Avalonia.Interactivity;
using System.Diagnostics;
using System.Reflection;
using Twain.Core.Controls;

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

        Version? version =
            assembly.GetName().Version;

        VersionText.Text =
            version is null
                ? "Version information unavailable"
                : $"Version {version}";

        EnvironmentText.Text =
            $"""
            .NET version: {Environment.Version}
            Operating system: {Environment.OSVersion}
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
}