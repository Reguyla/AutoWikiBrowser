using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using NUnit.Framework;
using Twain.Core.Background;
using Twain.Core.DBScanner;

namespace Twain.Tests.DBScanner;

[TestFixture]
public class DatabaseScannerTests
{
    private const string Timestamp = "2026-01-01T12:00:00Z";

    /// <summary>
    /// Simulates a scanner rule that requires additional
    /// processing time before returning a match.
    /// </summary>
    private sealed class SlowScan : Scan
    {
        private readonly int _delayMilliseconds;
        private int _processedCount;

        public SlowScan(int delayMilliseconds)
        {
            _delayMilliseconds = delayMilliseconds;
        }

        public int ProcessedCount =>
            Volatile.Read(ref _processedCount);

        public override bool Check(ArticleInfo article)
        {
            Thread.Sleep(_delayMilliseconds);

            Interlocked.Increment(ref _processedCount);

            return true;
        }
    }

    private static string CreatePage(string title)
    {
        return $"""
            <page>
                <title>{title}</title>
                <ns>0</ns>
                <revision>
                    <timestamp>{Timestamp}</timestamp>
                    <text>Example article text.</text>
                </revision>
            </page>
            """;
    }

    private static string CreateDump(IEnumerable<string> titles)
    {
        string pages = string.Concat(
            titles.Select(CreatePage));

        return $"""
            <mediawiki xmlns="http://www.mediawiki.org/xml/export-0.11/">
                {pages}
            </mediawiki>
            """;
    }

    private static List<string> RunScanner(
        string xml,
        string startFrom = "",
        List<Scan>? scanners = null)
    {
        string fileName = Path.Combine(
            Path.GetTempPath(),
            $"TwainScanner-{Guid.NewGuid():N}.xml");

        File.WriteAllText(fileName, xml, Encoding.UTF8);

        try
        {
            using ManualResetEventSlim completed = new(false);

            CrossThreadQueue<string> outputQueue = new();

            MainProcess scanner = new(
                scanners ?? new List<Scan>(),
                fileName,
                ThreadPriority.Normal,
                false,
                startFrom)
            {
                OutputQueue = outputQueue
            };

            void OnStopped()
            {
                completed.Set();
            }

            scanner.StoppedEvent += OnStopped;

            SynchronizationContext? originalContext =
                SynchronizationContext.Current;

            try
            {
                // Avoid capturing a test framework synchronization
                // context when starting the background scanner.
                SynchronizationContext.SetSynchronizationContext(null);

                scanner.Start();

                Assert.That(
                    completed.Wait(TimeSpan.FromSeconds(15)),
                    Is.True,
                    "Database Scanner did not complete within the timeout.");

                List<string> results = new();

                while (outputQueue.TryRemove(out string title))
                {
                    results.Add(title);
                }

                return results;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(
                    originalContext);

                scanner.Stop();
                scanner.StoppedEvent -= OnStopped;
            }
        }
        finally
        {
            File.Delete(fileName);
        }
    }

    [Test]
    public void Scan_SingleArticle_ReturnsArticle()
    {
        string xml = CreateDump(new[] { "Alpha" });

        List<string> results = RunScanner(xml);

        Assert.That(
            results,
            Is.EquivalentTo(new[] { "Alpha" }));
    }

    [Test]
    public void Scan_MultipleArticles_ReturnsAllArticles()
    {
        string[] titles =
        {
            "Alpha",
            "Bravo",
            "Charlie",
            "Delta",
            "Echo"
        };

        List<string> results = RunScanner(
            CreateDump(titles));

        Assert.That(results, Is.EquivalentTo(titles));
    }

    [Test]
    public void Scan_EmptyDump_ReturnsNoArticles()
    {
        List<string> results = RunScanner(
            CreateDump(Array.Empty<string>()));

        Assert.That(results, Is.Empty);
    }

    [TestCase("Alpha", 5)]
    [TestCase("Bravo", 4)]
    [TestCase("Charlie", 3)]
    [TestCase("Delta", 2)]
    [TestCase("Echo", 1)]
    public void Scan_StartFrom_IncludesRequestedArticle(
        string startFrom,
        int expectedCount)
    {
        string[] titles =
        {
            "Alpha",
            "Bravo",
            "Charlie",
            "Delta",
            "Echo"
        };

        List<string> results = RunScanner(
            CreateDump(titles),
            startFrom);

        string[] expected = titles
            .Skip(Array.IndexOf(titles, startFrom))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(results, Has.Count.EqualTo(expectedCount));
            Assert.That(results, Does.Contain(startFrom));
            Assert.That(results, Is.EquivalentTo(expected));
        });
    }

    [Test]
    public void Scan_StartFromNonexistentArticle_ReturnsNoArticles()
    {
        string xml = CreateDump(
            new[] { "Alpha", "Bravo", "Charlie" });

        List<string> results = RunScanner(
            xml,
            "Nonexistent");

        Assert.That(results, Is.Empty);
    }

    [Test]
    public void Scan_StartFrom_IsCaseSensitive()
    {
        string xml = CreateDump(
            new[] { "Alpha", "Bravo", "Charlie" });

        List<string> results = RunScanner(
            xml,
            "bravo");

        Assert.That(results, Is.Empty);
    }

    [Test]
    public void Scan_LargeArticleList_ReturnsEveryArticle()
    {
        string[] titles = Enumerable
            .Range(1, 1000)
            .Select(i => $"Article {i:D4}")
            .ToArray();

        List<string> results = RunScanner(
            CreateDump(titles));

        Assert.Multiple(() =>
        {
            Assert.That(results, Has.Count.EqualTo(1000));
            Assert.That(results, Is.EquivalentTo(titles));
        });
    }

    [Test]
    public void Scan_SlowSingleArticle_WaitsForProcessingCompletion()
    {
        SlowScan slowScan = new(250);

        List<string> results = RunScanner(
            CreateDump(new[] { "Alpha" }),
            scanners: new List<Scan> { slowScan });

        Assert.Multiple(() =>
        {
            Assert.That(slowScan.ProcessedCount, Is.EqualTo(1));

            Assert.That(
                results,
                Is.EquivalentTo(new[] { "Alpha" }));
        });
    }

    [TestCase(5)]
    [TestCase(20)]
    [TestCase(50)]
    public void Scan_SlowMultipleArticles_ReturnsEveryArticle(
        int articleCount)
    {
        SlowScan slowScan = new(20);

        string[] titles = Enumerable
            .Range(1, articleCount)
            .Select(i => $"Article {i:D4}")
            .ToArray();

        List<string> results = RunScanner(
            CreateDump(titles),
            scanners: new List<Scan> { slowScan });

        Assert.Multiple(() =>
        {
            Assert.That(
                slowScan.ProcessedCount,
                Is.EqualTo(articleCount));

            Assert.That(
                results,
                Has.Count.EqualTo(articleCount));

            Assert.That(
                results,
                Is.EquivalentTo(titles));
        });
    }

    [Test]
    public void Scan_SlowProcessing_StartFromReturnsAllRemainingArticles()
    {
        SlowScan slowScan = new(20);

        string[] titles =
        {
        "Alpha",
        "Bravo",
        "Charlie",
        "Delta",
        "Echo"
    };

        List<string> results = RunScanner(
            CreateDump(titles),
            "Charlie",
            new List<Scan> { slowScan });

        Assert.Multiple(() =>
        {
            Assert.That(
                slowScan.ProcessedCount,
                Is.EqualTo(3));

            Assert.That(
                results,
                Is.EquivalentTo(
                    new[] { "Charlie", "Delta", "Echo" }));
        });
    }
}