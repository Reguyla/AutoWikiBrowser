#nullable enable

using NUnit.Framework;
using System.Xml;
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

    /// <summary>
    /// Matches articles whose titles begin with the specified prefix.
    /// </summary>
    private sealed class TitlePrefixScan : Scan
    {
        private readonly string _prefix;

        public TitlePrefixScan(string prefix)
        {
            _prefix = prefix;
        }

        public override bool Check(ArticleInfo article)
        {
            return article.Title.StartsWith(
                _prefix,
                StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Simulates a scanner rule that throws an exception
    /// during article evaluation.
    /// </summary>
    private sealed class ThrowingScan : Scan
    {
        private readonly Exception _exception;

        public ThrowingScan(Exception exception)
        {
            _exception = exception;
        }

        public override bool Check(ArticleInfo article)
        {
            throw _exception;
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
        return RunScanner(
            xml,
            out _,
            startFrom,
            scanners);
    }

    private static List<string> RunScanner(
        string xml,
        out DatabaseScanResult completionResult,
        string startFrom = "",
        List<Scan>? scanners = null)
    {
        string fileName = Path.Combine(
            Path.GetTempPath(),
            $"TwainScanner-{Guid.NewGuid():N}.xml");

        File.WriteAllText(
            fileName,
            xml,
            Encoding.UTF8);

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
                OutputQueue = outputQueue,
                Message = false
            };

            DatabaseScanResult? publishedResult = null;

            void OnScanCompleted(DatabaseScanResult result)
            {
                publishedResult = result;
                completed.Set();
            }

            scanner.ScanCompleted += OnScanCompleted;

            SynchronizationContext? originalContext =
                SynchronizationContext.Current;

            try
            {
                SynchronizationContext.SetSynchronizationContext(null);

                scanner.Start();

                Assert.That(
                    completed.Wait(TimeSpan.FromSeconds(15)),
                    Is.True,
                    "Database Scanner did not complete within the timeout.");

                List<string> results = new();

                while (outputQueue.TryRemove(out string? title))
                {
                    results.Add(title);
                }

                Assert.That(
                    scanner.CompletionResult,
                    Is.Not.Null,
                    "The scanner did not produce a completion result.");

                Assert.That(
                    publishedResult,
                    Is.Not.Null,
                    "The scanner did not publish a completion result.");

                Assert.That(
                    publishedResult,
                    Is.SameAs(scanner.CompletionResult),
                    "The published completion result differs from the stored result.");

                completionResult = publishedResult!;

                return results;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(
                    originalContext);

                scanner.Stop();

                scanner.ScanCompleted -= OnScanCompleted;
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
            out DatabaseScanResult completion,
            startFrom);

        string[] expected = titles
            .Skip(Array.IndexOf(titles, startFrom))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(completion.IsSuccessful, Is.True);
            Assert.That(completion.ArticlesScanned, Is.EqualTo(expectedCount));
            Assert.That(completion.MatchesFound, Is.EqualTo(expectedCount));
            Assert.That(completion.LastArticleTitle, Is.EqualTo("Echo"));
            Assert.That(completion.Error, Is.Null);

            Assert.That(results, Has.Count.EqualTo(expectedCount));
            Assert.That(results, Does.Contain(startFrom));
            Assert.That(results, Is.EquivalentTo(expected));
        });
    }

    [Test]
    public void Scan_StartFromNonexistentArticle_ReturnsStartArticleNotFound()
    {
        string xml = CreateDump(
            new[] { "Alpha", "Bravo", "Charlie" });

        List<string> results = RunScanner(
            xml,
            out DatabaseScanResult completion,
            startFrom: "Nonexistent");

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(
                    DatabaseScanCompletionReason.StartArticleNotFound));

            Assert.That(completion.IsSuccessful, Is.False);
            Assert.That(completion.ArticlesScanned, Is.Zero);
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.LastArticleTitle, Is.EqualTo("Charlie"));
            Assert.That(completion.Error, Is.Null);
            Assert.That(results, Is.Empty);
        });
    }

    [Test]
    public void Scan_StartFrom_IsCaseSensitive()
    {
        string xml = CreateDump(
            new[] { "Alpha", "Bravo", "Charlie" });

        List<string> results = RunScanner(
            xml,
            out DatabaseScanResult completion,
            startFrom: "bravo");

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(
                    DatabaseScanCompletionReason.StartArticleNotFound));

            Assert.That(completion.IsSuccessful, Is.False);
            Assert.That(completion.ArticlesScanned, Is.Zero);
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.Error, Is.Null);
            Assert.That(results, Is.Empty);
        });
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

    [Test]
    public void Scan_Completed_ReturnsSuccessfulCompletionResult()
    {
        string[] titles =
        {
        "Alpha",
        "Bravo",
        "Charlie"
    };

        List<string> results = RunScanner(
            CreateDump(titles),
            out DatabaseScanResult completion);

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(completion.IsSuccessful, Is.True);
            Assert.That(completion.ArticlesScanned, Is.EqualTo(3));
            Assert.That(completion.MatchesFound, Is.EqualTo(3));
            Assert.That(completion.LastArticleTitle, Is.EqualTo("Charlie"));
            Assert.That(completion.Error, Is.Null);
            Assert.That(results, Is.EquivalentTo(titles));
        });
    }

    [Test]
    public void Scan_EmptyDump_ReturnsZeroStatistics()
    {
        List<string> results = RunScanner(
            CreateDump(Array.Empty<string>()),
            out DatabaseScanResult completion);

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(completion.IsSuccessful, Is.True);
            Assert.That(completion.ArticlesScanned, Is.Zero);
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.LastArticleTitle, Is.Empty);
            Assert.That(completion.Error, Is.Null);
            Assert.That(results, Is.Empty);
        });
    }

    [Test]
    public void Scan_SelectiveMatching_TracksScannedAndMatchedArticles()
    {
        string[] titles =
        {
        "Alpha",
        "Bravo",
        "Alpine",
        "Charlie",
        "Apple"
    };

        List<string> results = RunScanner(
            CreateDump(titles),
            out DatabaseScanResult completion,
            scanners: new List<Scan>
            {
            new TitlePrefixScan("A")
            });

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(completion.ArticlesScanned, Is.EqualTo(5));
            Assert.That(completion.MatchesFound, Is.EqualTo(3));

            Assert.That(
                results,
                Is.EquivalentTo(
                    new[] { "Alpha", "Alpine", "Apple" }));
        });
    }

    [Test]
    public void Scan_NoMatches_ReturnsSuccessfulCompletion()
    {
        string[] titles =
        {
        "Alpha",
        "Bravo",
        "Charlie"
    };

        List<string> results = RunScanner(
            CreateDump(titles),
            out DatabaseScanResult completion,
            scanners: new List<Scan>
            {
            new TitlePrefixScan("Z")
            });

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(completion.IsSuccessful, Is.True);
            Assert.That(completion.ArticlesScanned, Is.EqualTo(3));
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(results, Is.Empty);
        });
    }

    [Test]
    public void Scan_StartFrom_ExcludesEarlierArticlesFromStatistics()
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
            out DatabaseScanResult completion,
            startFrom: "Charlie");

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(completion.ArticlesScanned, Is.EqualTo(3));
            Assert.That(completion.MatchesFound, Is.EqualTo(3));
            Assert.That(completion.LastArticleTitle, Is.EqualTo("Echo"));

            Assert.That(
                results,
                Is.EquivalentTo(
                    new[] { "Charlie", "Delta", "Echo" }));
        });
    }

    [Test]
    public void Scan_SlowProcessing_RecordsElapsedTime()
    {
        SlowScan slowScan = new(250);

        List<string> results = RunScanner(
            CreateDump(new[] { "Alpha" }),
            out DatabaseScanResult completion,
            scanners: new List<Scan> { slowScan });

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(
                completion.ElapsedTime,
                Is.GreaterThanOrEqualTo(
                    TimeSpan.FromMilliseconds(200)));

            Assert.That(completion.ArticlesScanned, Is.EqualTo(1));
            Assert.That(completion.MatchesFound, Is.EqualTo(1));
            Assert.That(results, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Scan_EmptyDumpWithStartFrom_ReturnsStartArticleNotFound()
    {
        List<string> results = RunScanner(
            CreateDump(Array.Empty<string>()),
            out DatabaseScanResult completion,
            startFrom: "Alpha");

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(
                    DatabaseScanCompletionReason.StartArticleNotFound));

            Assert.That(completion.IsSuccessful, Is.False);
            Assert.That(completion.ArticlesScanned, Is.Zero);
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.LastArticleTitle, Is.Empty);
            Assert.That(completion.Error, Is.Null);
            Assert.That(results, Is.Empty);
        });
    }

    [Test]
    public void Scan_StartFromFoundWithNoMatches_ReturnsCompleted()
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
            out DatabaseScanResult completion,
            startFrom: "Charlie",
            scanners: new List<Scan>
            {
            new TitlePrefixScan("Z")
            });

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(completion.IsSuccessful, Is.True);
            Assert.That(completion.ArticlesScanned, Is.EqualTo(3));
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.LastArticleTitle, Is.EqualTo("Echo"));
            Assert.That(completion.Error, Is.Null);
            Assert.That(results, Is.Empty);
        });
    }

    [Test]
    public void Scan_StartFromArticleRejected_ContinuesScanning()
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
            out DatabaseScanResult completion,
            startFrom: "Charlie",
            scanners: new List<Scan>
            {
            new TitlePrefixScan("D")
            });

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Completed));

            Assert.That(completion.IsSuccessful, Is.True);
            Assert.That(completion.ArticlesScanned, Is.EqualTo(3));
            Assert.That(completion.MatchesFound, Is.EqualTo(1));
            Assert.That(completion.LastArticleTitle, Is.EqualTo("Echo"));
            Assert.That(completion.Error, Is.Null);

            Assert.That(
                results,
                Is.EquivalentTo(new[] { "Delta" }));
        });
    }


    [Test]
    public void Scan_MalformedXml_ReturnsFailedCompletion()
    {
        const string xml = """
        <mediawiki>
            <page>
                <title>Alpha</title>
            </invalid>
        </mediawiki>
        """;

        List<string> results = RunScanner(
            xml,
            out DatabaseScanResult completion);

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Failed));

            Assert.That(completion.IsSuccessful, Is.False);
            Assert.That(completion.Error, Is.TypeOf<XmlException>());
            Assert.That(completion.ArticlesScanned, Is.Zero);
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.LastArticleTitle, Is.Empty);
            Assert.That(results, Is.Empty);
        });
    }

    [Test]
    public void Scan_EmptyFile_ReturnsFailedCompletion()
    {
        List<string> results = RunScanner(
            string.Empty,
            out DatabaseScanResult completion);

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Failed));

            Assert.That(completion.IsSuccessful, Is.False);
            Assert.That(completion.Error, Is.TypeOf<XmlException>());
            Assert.That(completion.ArticlesScanned, Is.Zero);
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.LastArticleTitle, Is.Empty);
            Assert.That(results, Is.Empty);
        });
    }

    [Test]
    public void Scan_MalformedXmlBeforeStartFrom_ReturnsFailedCompletion()
    {
        const string xml = """
        <mediawiki>
            <page>
                <title>Alpha</title>
            </invalid>
        </mediawiki>
        """;

        List<string> results = RunScanner(
            xml,
            out DatabaseScanResult completion,
            startFrom: "Charlie");

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Failed));

            Assert.That(completion.IsSuccessful, Is.False);
            Assert.That(completion.Error, Is.TypeOf<XmlException>());
            Assert.That(completion.ArticlesScanned, Is.Zero);
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.LastArticleTitle, Is.Empty);
            Assert.That(results, Is.Empty);
        });
    }

    [Test]
    public void Scan_RuleThrowsException_ReturnsFailedCompletion()
    {
        InvalidOperationException expectedException =
            new("Simulated scanner rule failure.");

        List<string> results = RunScanner(
            CreateDump(new[] { "Alpha" }),
            out DatabaseScanResult completion,
            scanners: new List<Scan>
            {
            new ThrowingScan(expectedException)
            });

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Failed));

            Assert.That(completion.IsSuccessful, Is.False);
            Assert.That(completion.Error, Is.SameAs(expectedException));
            Assert.That(completion.ArticlesScanned, Is.EqualTo(1));
            Assert.That(completion.MatchesFound, Is.Zero);
            Assert.That(completion.LastArticleTitle, Is.EqualTo("Alpha"));
            Assert.That(results, Is.Empty);
        });
    }

    /// <summary>
    /// Simulates a scanner rule that fails only when
    /// evaluating a specified article.
    /// </summary>
    private sealed class ConditionalThrowingScan : Scan
    {
        private readonly string _failureTitle;
        private readonly Exception _exception;

        public ConditionalThrowingScan(
            string failureTitle,
            Exception exception)
        {
            _failureTitle = failureTitle;
            _exception = exception;
        }

        public override bool Check(ArticleInfo article)
        {
            if (string.Equals(
                article.Title,
                _failureTitle,
                StringComparison.Ordinal))
            {
                throw _exception;
            }

            return true;
        }
    }

    [Test]
    public void Scan_RuleThrowsDuringMultipleArticles_ReturnsFailedCompletion()
    {
        InvalidOperationException expectedException =
            new("Simulated failure while evaluating Charlie.");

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
            out DatabaseScanResult completion,
            scanners: new List<Scan>
            {
            new ConditionalThrowingScan(
                "Charlie",
                expectedException)
            });

        Assert.Multiple(() =>
        {
            Assert.That(
                completion.Reason,
                Is.EqualTo(DatabaseScanCompletionReason.Failed));

            Assert.That(completion.IsSuccessful, Is.False);
            Assert.That(completion.Error, Is.SameAs(expectedException));

            Assert.That(
                completion.ArticlesScanned,
                Is.InRange(1, titles.Length));

            Assert.That(
                completion.MatchesFound,
                Is.EqualTo(results.Count));

            Assert.That(
                completion.MatchesFound,
                Is.LessThan(completion.ArticlesScanned));

            Assert.That(results, Does.Not.Contain("Charlie"));
            Assert.That(results, Is.SubsetOf(titles));
            Assert.That(results, Is.Unique);
        });
    }
}