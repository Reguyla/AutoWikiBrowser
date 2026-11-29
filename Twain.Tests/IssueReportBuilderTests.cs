using NUnit.Framework;
using Twain.Core.Reporting;

namespace Twain.Tests.Reporting;

/// <summary>
/// Verifies issue report formatting, report-type-specific
/// sections, and environment information handling.
/// </summary>
[TestFixture]
public class IssueReportBuilderTests
{
    [TestCase(IssueReportType.Bug, "[Bug]: Example")]
    [TestCase(IssueReportType.Enhancement, "[Enhancement]: Example")]
    public void BuildTitle_AddsCorrectPrefix(
        IssueReportType reportType,
        string expected)
    {
        var report = new IssueReport
        {
            ReportType = reportType,
            Title = "Example"
        };

        Assert.That(
            IssueReportBuilder.BuildTitle(report),
            Is.EqualTo(expected));
    }

    [TestCase(IssueReportType.Bug, "[Bug]: Example")]
    [TestCase(IssueReportType.Enhancement, "[Enhancement]: Example")]
    public void BuildTitle_DoesNotDuplicatePrefix(
        IssueReportType reportType,
        string title)
    {
        var report = new IssueReport
        {
            ReportType = reportType,
            Title = title
        };

        Assert.That(
            IssueReportBuilder.BuildTitle(report),
            Is.EqualTo(title));
    }

    [Test]
    public void BuildTitle_TrimsWhitespace()
    {
        var report = new IssueReport
        {
            Title = "  Example issue  "
        };

        Assert.That(
            IssueReportBuilder.BuildTitle(report),
            Is.EqualTo("[Bug]: Example issue"));
    }

    [Test]
    public void BuildBody_IncludesBugReportSections()
    {
        var report = new IssueReport
        {
            ReportType = IssueReportType.Bug,
            Summary = "Processing stops unexpectedly.",
            ExpectedBehavior = "Processing continues.",
            ActualBehavior = "Processing stops.",
            StepsToReproduce = "Start processing.",
            AdditionalNotes = "Occurs intermittently."
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Contain("## Summary"));
            Assert.That(body, Does.Contain(report.Summary));

            Assert.That(body, Does.Contain("## Expected Behavior"));
            Assert.That(body, Does.Contain(report.ExpectedBehavior));

            Assert.That(body, Does.Contain("## Actual Behavior"));
            Assert.That(body, Does.Contain(report.ActualBehavior));

            Assert.That(body, Does.Contain("## Steps to Reproduce"));
            Assert.That(body, Does.Contain(report.StepsToReproduce));

            Assert.That(body, Does.Contain("## Additional Notes"));
            Assert.That(body, Does.Contain(report.AdditionalNotes));
        });
    }

    [Test]
    public void BuildBody_IncludesEnhancementReportSections()
    {
        var report = new IssueReport
        {
            ReportType = IssueReportType.Enhancement,
            Summary = "Improve article list filtering.",
            ProposedSolution = "Add additional filters.",
            AdditionalNotes =
                "Reduces manual processing and improves the experience " +
                "when working with large article lists. Manual filtering " +
                "was considered as an alternative."
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Contain("## Summary"));
            Assert.That(body, Does.Contain(report.Summary));

            Assert.That(body, Does.Contain("## Proposed Solution"));
            Assert.That(body, Does.Contain(report.ProposedSolution));

            Assert.That(body, Does.Contain("## Additional Notes"));
            Assert.That(body, Does.Contain(report.AdditionalNotes));

            Assert.That(body, Does.Not.Contain("## Motivation"));
            Assert.That(body, Does.Not.Contain("## Alternatives Considered"));
        });
    }

    [Test]
    public void BuildBody_BugReportExcludesEnhancementSections()
    {
        var report = new IssueReport
        {
            ReportType = IssueReportType.Bug,
            Summary = "Example bug.",
            ProposedSolution = "Example solution."
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Not.Contain("## Proposed Solution"));
            Assert.That(body, Does.Not.Contain(report.ProposedSolution));
        });
    }

    [Test]
    public void BuildBody_EnhancementOmitsEmptyOptionalSections()
    {
        var report = new IssueReport
        {
            ReportType = IssueReportType.Enhancement,
            Summary = "Example enhancement.",
            ProposedSolution = "   ",
            AdditionalNotes = string.Empty,
            IncludeEnvironmentInformation = false
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Contain("## Summary"));
            Assert.That(body, Does.Contain(report.Summary));

            Assert.That(body, Does.Not.Contain("## Proposed Solution"));
            Assert.That(body, Does.Not.Contain("## Additional Notes"));
            Assert.That(body, Does.Not.Contain("## Environment"));
        });
    }

    [Test]
    public void BuildBody_EnhancementExcludesBugSections()
    {
        var report = new IssueReport
        {
            ReportType = IssueReportType.Enhancement,
            Summary = "Example enhancement.",
            ExpectedBehavior = "Expected behavior.",
            ActualBehavior = "Actual behavior.",
            StepsToReproduce = "Example steps."
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Not.Contain("## Expected Behavior"));
            Assert.That(body, Does.Not.Contain("## Actual Behavior"));
            Assert.That(body, Does.Not.Contain("## Steps to Reproduce"));
        });
    }

    [Test]
    public void BuildBody_IncludesEnvironmentInformation()
    {
        var report = new IssueReport
        {
            Summary = "Example report.",
            IncludeEnvironmentInformation = true,
            ApplicationVersion = "3.0.0.0",
            DotNetVersion = "10.0.0",
            OperatingSystem = "Windows 11",
            WikiProject = "English Wikipedia",
            GitBranch = "main",
            GitCommit = "abc123"
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Contain("## Environment"));
            Assert.That(body, Does.Contain("- Twain version: 3.0.0.0"));
            Assert.That(body, Does.Contain("- .NET version: 10.0.0"));
            Assert.That(body, Does.Contain("- Operating system: Windows 11"));
            Assert.That(body, Does.Contain("- Wiki project: English Wikipedia"));
            Assert.That(body, Does.Contain("- Branch: main"));
            Assert.That(body, Does.Contain("- Commit: abc123"));
        });
    }

    [Test]
    public void BuildBody_ExcludesEnvironmentWhenDisabled()
    {
        var report = new IssueReport
        {
            Summary = "Example report.",
            IncludeEnvironmentInformation = false,
            ApplicationVersion = "3.0.0.0",
            DotNetVersion = "10.0.0",
            OperatingSystem = "Windows 11",
            WikiProject = "English Wikipedia",
            GitBranch = "main",
            GitCommit = "abc123"
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Not.Contain("## Environment"));
            Assert.That(body, Does.Not.Contain("3.0.0.0"));
            Assert.That(body, Does.Not.Contain("10.0.0"));
            Assert.That(body, Does.Not.Contain("Windows 11"));
            Assert.That(body, Does.Not.Contain("English Wikipedia"));
            Assert.That(body, Does.Not.Contain("- Branch:"));
            Assert.That(body, Does.Not.Contain("abc123"));
        });
    }

    [Test]
    public void BuildBody_OmitsUnavailableEnvironmentValues()
    {
        var report = new IssueReport
        {
            Summary = "Example report.",
            IncludeEnvironmentInformation = true,
            ApplicationVersion = "3.0.0.0"
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Contain("## Environment"));
            Assert.That(body, Does.Contain("- Twain version: 3.0.0.0"));

            Assert.That(body, Does.Not.Contain("- .NET version:"));
            Assert.That(body, Does.Not.Contain("- Operating system:"));
            Assert.That(body, Does.Not.Contain("- Wiki project:"));
            Assert.That(body, Does.Not.Contain("- Branch:"));
            Assert.That(body, Does.Not.Contain("- Commit:"));
        });
    }

    [Test]
    public void BuildBody_OmitsEmptyEnvironmentSection()
    {
        var report = new IssueReport
        {
            Summary = "Example report.",
            IncludeEnvironmentInformation = true
        };

        Assert.That(
            IssueReportBuilder.BuildBody(report),
            Does.Not.Contain("## Environment"));
    }

    [Test]
    public void BuildBody_OmitsEmptyOptionalSections()
    {
        var report = new IssueReport
        {
            Summary = "Example report.",
            ExpectedBehavior = string.Empty,
            ActualBehavior = "   ",
            StepsToReproduce = string.Empty,
            AdditionalNotes = string.Empty,
            IncludeEnvironmentInformation = false
        };

        string body = IssueReportBuilder.BuildBody(report);

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Contain("## Summary"));
            Assert.That(body, Does.Not.Contain("## Expected Behavior"));
            Assert.That(body, Does.Not.Contain("## Actual Behavior"));
            Assert.That(body, Does.Not.Contain("## Steps to Reproduce"));
            Assert.That(body, Does.Not.Contain("## Additional Notes"));
        });
    }

    [Test]
    public void BuildReport_IncludesTitleAndBody()
    {
        var report = new IssueReport
        {
            ReportType = IssueReportType.Bug,
            Title = "Processing issue",
            Summary = "Processing stops unexpectedly.",
            IncludeEnvironmentInformation = false
        };

        string result = IssueReportBuilder.BuildReport(report);

        Assert.Multiple(() =>
        {
            Assert.That(
                result,
                Does.StartWith("# [Bug]: Processing issue"));

            Assert.That(result, Does.Contain("## Summary"));
            Assert.That(result, Does.Contain(report.Summary));
        });
    }

    [Test]
    public void BuildReport_PreservesMultilineContent()
    {
        var report = new IssueReport
        {
            Title = "Example issue",
            Summary = "Example report.",
            StepsToReproduce =
                "1. Open Twain.\n2. Load articles.\n3. Start processing."
        };

        Assert.That(
            IssueReportBuilder.BuildReport(report),
            Does.Contain(report.StepsToReproduce));
    }

    [Test]
    public void Builder_RejectsNullReport()
    {
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(
                () => IssueReportBuilder.BuildTitle(null!));

            Assert.Throws<ArgumentNullException>(
                () => IssueReportBuilder.BuildBody(null!));

            Assert.Throws<ArgumentNullException>(
                () => IssueReportBuilder.BuildReport(null!));
        });
    }
}