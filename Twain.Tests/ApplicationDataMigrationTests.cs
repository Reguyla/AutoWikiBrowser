using NUnit.Framework;
using Twain.Core;

namespace Twain.Tests;

/// <summary>
/// Tests persistent application data migration, including
/// file preservation, migration safety, and completion tracking.
/// </summary>
[TestFixture]
public class ApplicationDataMigrationTests
{

    private string _testDirectory = null!;
    private string _sourceDirectory = null!;
    private string _destinationDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            "TwainMigrationTests",
            Guid.NewGuid().ToString("N"));

        _sourceDirectory = Path.Combine(
            _testDirectory,
            "Source");

        _destinationDirectory = Path.Combine(
            _testDirectory,
            "Destination");

        Directory.CreateDirectory(_sourceDirectory);
        Directory.CreateDirectory(_destinationDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(
                _testDirectory,
                recursive: true);
        }
    }

    [TestCase("appearance.json")]
    [TestCase("ObjectCache.xml")]
    [TestCase("Default.xml")]
    public void Migrate_CopiesKnownDataFiles(string fileName)
    {
        const string content = "Existing user data";

        string sourceFile = Path.Combine(
            _sourceDirectory,
            fileName);

        string destinationFile = Path.Combine(
            _destinationDirectory,
            fileName);

        File.WriteAllText(sourceFile, content);

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(File.Exists(destinationFile), Is.True);
        Assert.That(File.ReadAllText(destinationFile),
            Is.EqualTo(content));
    }

    [Test]
    public void Migrate_PreservesOriginalFiles()
    {
        const string content = "Original user settings";

        string sourceFile = Path.Combine(
            _sourceDirectory,
            "appearance.json");

        File.WriteAllText(sourceFile, content);

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(File.Exists(sourceFile), Is.True);
        Assert.That(File.ReadAllText(sourceFile),
            Is.EqualTo(content));
    }

    [Test]
    public void Migrate_DoesNotOverwriteExistingFiles()
    {
        string sourceFile = Path.Combine(
            _sourceDirectory,
            "appearance.json");

        string destinationFile = Path.Combine(
            _destinationDirectory,
            "appearance.json");

        File.WriteAllText(sourceFile, "Old settings");
        File.WriteAllText(destinationFile, "New settings");

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(File.ReadAllText(destinationFile),
            Is.EqualTo("New settings"));

        Assert.That(File.ReadAllText(sourceFile),
            Is.EqualTo("Old settings"));
    }

    [Test]
    public void Migrate_ExcludesInstallationFiles()
    {
        string currentDirectory = Path.Combine(
            _sourceDirectory,
            "current");

        string packagesDirectory = Path.Combine(
            _sourceDirectory,
            "packages");

        Directory.CreateDirectory(currentDirectory);
        Directory.CreateDirectory(packagesDirectory);

        File.WriteAllText(
            Path.Combine(currentDirectory, "Twain.Desktop.exe"),
            "Application executable");

        File.WriteAllText(
            Path.Combine(packagesDirectory, "Twain-full.nupkg"),
            "Installation package");

        File.WriteAllText(
            Path.Combine(_sourceDirectory, "Update.exe"),
            "Velopack updater");

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(Directory.Exists(
            Path.Combine(_destinationDirectory, "current")),
            Is.False);

        Assert.That(Directory.Exists(
            Path.Combine(_destinationDirectory, "packages")),
            Is.False);

        Assert.That(File.Exists(
            Path.Combine(_destinationDirectory, "Update.exe")),
            Is.False);
    }

    [Test]
    public void Migrate_CopiesDiagnosticEventLog()
    {
        string sourceDiagnostics = Path.Combine(
            _sourceDirectory,
            "Diagnostics");

        Directory.CreateDirectory(sourceDiagnostics);

        const string content = "{\"event\":\"ApplicationStarted\"}";

        string sourceFile = Path.Combine(
            sourceDiagnostics,
            "diagnostics.jsonl");

        string destinationFile = Path.Combine(
            _destinationDirectory,
            "Diagnostics",
            "diagnostics.jsonl");

        File.WriteAllText(sourceFile, content);

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(File.Exists(destinationFile), Is.True);
        Assert.That(File.ReadAllText(destinationFile),
            Is.EqualTo(content));

        Assert.That(File.Exists(sourceFile), Is.True);
    }

    [TestCase("error-20261201-120000-1234-1.txt")]
    [TestCase("error-20261202-130000-5678-2.txt")]
    public void Migrate_CopiesExceptionReports(string fileName)
    {
        string sourceDiagnostics = Path.Combine(
            _sourceDirectory,
            "Diagnostics");

        Directory.CreateDirectory(sourceDiagnostics);

        const string content = "Existing exception report";

        string sourceFile = Path.Combine(
            sourceDiagnostics,
            fileName);

        string destinationFile = Path.Combine(
            _destinationDirectory,
            "Diagnostics",
            fileName);

        File.WriteAllText(sourceFile, content);

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(File.Exists(destinationFile), Is.True);
        Assert.That(File.ReadAllText(destinationFile),
            Is.EqualTo(content));

        Assert.That(File.Exists(sourceFile), Is.True);
    }

    [Test]
    public void Migrate_ExcludesUnrecognizedFiles()
    {
        string sourceDiagnostics = Path.Combine(
            _sourceDirectory,
            "Diagnostics");

        Directory.CreateDirectory(sourceDiagnostics);

        File.WriteAllText(
            Path.Combine(_sourceDirectory, "unknown.dat"),
            "Unrecognized application file");

        File.WriteAllText(
            Path.Combine(sourceDiagnostics, "unknown.log"),
            "Unrecognized diagnostic file");

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(File.Exists(
            Path.Combine(_destinationDirectory, "unknown.dat")),
            Is.False);

        Assert.That(File.Exists(
            Path.Combine(
                _destinationDirectory,
                "Diagnostics",
                "unknown.log")),
            Is.False);
    }

    [Test]
    public void Migrate_HandlesMissingSourceDirectory()
    {
        Directory.Delete(
            _sourceDirectory,
            recursive: true);

        Assert.DoesNotThrow(() =>
            ApplicationDataMigration.Migrate(
                _sourceDirectory,
                _destinationDirectory));

        Assert.That(
            Directory.Exists(_destinationDirectory),
            Is.True);

        Assert.That(
            Directory.Exists(_sourceDirectory),
            Is.False);
    }

    [Test]
    public void Migrate_CreatesDestinationDirectory()
    {
        Directory.Delete(
            _destinationDirectory,
            recursive: true);

        File.WriteAllText(
            Path.Combine(_sourceDirectory, "appearance.json"),
            "Existing settings");

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(
            Directory.Exists(_destinationDirectory),
            Is.True);

        Assert.That(
            File.Exists(Path.Combine(
                _destinationDirectory,
                "appearance.json")),
            Is.True);
    }

    [Test]
    public void Migrate_CreatesCompletionMarker()
    {
        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        string markerFile = Path.Combine(
            _destinationDirectory,
            ".migration-v1-complete");

        Assert.That(File.Exists(markerFile), Is.True);

        Assert.That(
            File.ReadAllText(markerFile),
            Is.Not.Empty);
    }

    [Test]
    public void Migrate_DoesNotRepeatCompletedMigration()
    {
        string sourceFile = Path.Combine(
            _sourceDirectory,
            "appearance.json");

        string destinationFile = Path.Combine(
            _destinationDirectory,
            "appearance.json");

        File.WriteAllText(sourceFile, "Original settings");

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(File.Exists(destinationFile), Is.True);

        // Simulate the user intentionally removing their settings.
        File.Delete(destinationFile);

        ApplicationDataMigration.Migrate(
            _sourceDirectory,
            _destinationDirectory);

        Assert.That(File.Exists(destinationFile), Is.False);
        Assert.That(File.Exists(sourceFile), Is.True);
    }

    [Test]
    public void Migrate_FailureDoesNotCreateCompletionMarker()
    {
        File.WriteAllText(
            Path.Combine(_sourceDirectory, "appearance.json"),
            "Existing settings");

        Directory.CreateDirectory(
            Path.Combine(_destinationDirectory, "appearance.json"));

        Assert.That(() =>
            ApplicationDataMigration.Migrate(
                _sourceDirectory,
                _destinationDirectory),
            Throws.Exception);

        Assert.That(File.Exists(Path.Combine(
            _destinationDirectory,
            ".migration-v1-complete")),
            Is.False);
    }

    [Test]
    public void Migrate_CanRetryAfterFailure()
    {
        const string content = "Existing settings";

        string sourceFile = Path.Combine(
            _sourceDirectory,
            "appearance.json");

        string destinationFile = Path.Combine(
            _destinationDirectory,
            "appearance.json");

        File.WriteAllText(sourceFile, content);

        // Create an obstruction to simulate a migration failure.
        Directory.CreateDirectory(destinationFile);

        Assert.That(() =>
            ApplicationDataMigration.Migrate(
                _sourceDirectory,
                _destinationDirectory),
            Throws.Exception);

        // Remove the obstruction and retry.
        Directory.Delete(destinationFile);

        Assert.DoesNotThrow(() =>
            ApplicationDataMigration.Migrate(
                _sourceDirectory,
                _destinationDirectory));

        Assert.That(File.Exists(destinationFile), Is.True);

        Assert.That(File.ReadAllText(destinationFile),
            Is.EqualTo(content));

        Assert.That(File.Exists(Path.Combine(
            _destinationDirectory,
            ".migration-v1-complete")),
            Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Migrate_CleansUpTemporaryFiles(bool simulateFailure)
    {
        File.WriteAllText(
            Path.Combine(_sourceDirectory, "appearance.json"),
            "Existing settings");

        if (simulateFailure)
        {
            Directory.CreateDirectory(
                Path.Combine(
                    _destinationDirectory,
                    "appearance.json"));

            Assert.That(() =>
                ApplicationDataMigration.Migrate(
                    _sourceDirectory,
                    _destinationDirectory),
                Throws.Exception);
        }
        else
        {
            ApplicationDataMigration.Migrate(
                _sourceDirectory,
                _destinationDirectory);
        }

        string[] temporaryFiles = Directory.GetFiles(
            _destinationDirectory,
            "*.tmp",
            SearchOption.AllDirectories);

        Assert.That(temporaryFiles, Is.Empty);
    }

    [Test]
    public void Migrate_ConcurrentAttemptsPreserveData()
    {
        const string content = "Existing user settings";

        string sourceFile = Path.Combine(
            _sourceDirectory,
            "appearance.json");

        string destinationFile = Path.Combine(
            _destinationDirectory,
            "appearance.json");

        File.WriteAllText(sourceFile, content);

        Parallel.For(0, 8, _ =>
        {
            ApplicationDataMigration.Migrate(
                _sourceDirectory,
                _destinationDirectory);
        });

        Assert.That(File.Exists(destinationFile), Is.True);

        Assert.That(File.ReadAllText(destinationFile),
            Is.EqualTo(content));

        Assert.That(File.ReadAllText(sourceFile),
            Is.EqualTo(content));

        Assert.That(Directory.GetFiles(
            _destinationDirectory,
            "*.tmp",
            SearchOption.AllDirectories),
            Is.Empty);

        Assert.That(File.Exists(Path.Combine(
            _destinationDirectory,
            ".migration-v1-complete")),
            Is.True);
    }


}