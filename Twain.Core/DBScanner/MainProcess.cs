/*
Database Scanner
Copyright (C) 2007 Martin Richards

This program is free software; you can redistribute it and/or modify
it under the terms of the GNU General Public License as published by
the Free Software Foundation; either version 2 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License
along with this program; if not, write to the Free Software
Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA  02110-1301  USA
*/

using System.Diagnostics;
using System.Threading;
using System.Xml;
using Twain.Core.Background;

namespace Twain.Core.DBScanner;

public delegate void StopDel();

public class ArticleInfo
{
    public string Title, Text, Timestamp, Restrictions;

    /// <summary>
    /// Gets or sets the namespace identifier supplied by the
    /// database dump, when available.
    /// </summary>
    public int? NamespaceId { get; set; }

    public bool IsFullyRead
    {
        get
        {
            return !string.IsNullOrEmpty(Title)
            && !string.IsNullOrEmpty(Timestamp)
            && Text != null;
        }
    }
}

public class MainProcess
{
    public event StopDel? StoppedEvent;

    /// <summary>
    /// Raised when a database scan terminates and its
    /// final processing result is available.
    /// </summary>
    public event Action<DatabaseScanResult>? ScanCompleted;

    /// <summary>
    /// Gets the final result of the database scan,
    /// or null if the scan has not yet terminated.
    /// </summary>
    public DatabaseScanResult? CompletionResult { get; private set; }

    /// <summary>
    /// Indicates whether cancellation of the database scan
    /// has been explicitly requested.
    /// </summary>
    public bool IsCancellationRequested =>
        _cancellationRequested;

    public CrossThreadQueue<string> OutputQueue;

    private readonly string FileName;
    private readonly string From = string.Empty;
    private Stream stream;

    private readonly SendOrPostCallback SOPCstopped;
    private SynchronizationContext? Context;

    private Thread ScanThread;
    readonly List<Thread> SecondaryThreads = new();
    private readonly bool MultiThreaded;
    private readonly int ProcessorCount;
    private readonly CrossThreadQueue<ArticleInfo> PendingArticles = new CrossThreadQueue<ArticleInfo>();

    // TODO: PHASE-II - Remove secondary processing synchronization
    // once all scanner dependencies have been verified as thread-safe.
    private readonly object _secondaryProcessingLock = new();

    /// <summary>
    /// Stores the first exception encountered during
    /// secondary worker processing.
    /// </summary>
    private Exception? _workerException;

    private Exception? _primaryException;

    private volatile bool _cancellationRequested;

    /// <summary>
    /// Gets the number of articles submitted for scanner evaluation.
    /// </summary>
    public int ArticlesScanned =>
        Volatile.Read(ref _articlesScanned);

    /// <summary>
    /// Gets the number of matching articles recorded by the scanner.
    /// </summary>
    public int MatchesFound =>
        Volatile.Read(ref _matchesFound);

    /// <summary>
    /// Gets the elapsed processing time for the database scan.
    /// </summary>
    public TimeSpan ElapsedTime =>
        _scanStopwatch.Elapsed;

    private int _articlesScanned;
    private int _matchesFound;

    private readonly Stopwatch _scanStopwatch = new();

    private readonly List<Scan> Scanners;
    private readonly bool IgnoreComments;

    public MainProcess(List<Scan> z, string filename, ThreadPriority tp, bool ignoreComments, string startFrom)
        : this(z, filename, tp, ignoreComments)
    {
        From = startFrom;
    }

    public MainProcess(List<Scan> z, string filename, ThreadPriority tp, bool ignoreComments)
    {
        ProcessorCount = Environment.ProcessorCount; // caching
        FileName = filename;
        SOPCstopped = Stopped;
        Priority = tp;
        IgnoreComments = ignoreComments;
        MultiThreaded = ProcessorCount > 1;

        Scanners = z;

        stream = new FileStream(
            FileName,
            FileMode.Open,
            FileAccess.Read);
    }

    /// <summary>
    /// Gets the percentage of scan complete, ranging from 0 to 1
    /// </summary>
    public double PercentageComplete
    {
        get
        {
            try
            {
                lock (ScanThread)
                {
                    if (stream == null)
                        return 1; // scan complete

                    if (stream.Length == 0)
                        return 0;

                    return (double)stream.Position / stream.Length;
                }
            }
            // ObjectDisposedException is still possible if we exited the main loop in Process() due to exception
            catch (ObjectDisposedException) { } // ignore

            return 1; // scan ended, probably in fire
        }
    }

    private void Stopped(object? state)
    {
        try
        {
            if (CompletionResult is DatabaseScanResult result)
            {
                ScanCompleted?.Invoke(result);
            }
        }
        finally
        {
            // TODO: LEGACY-REMOVAL - Remove the legacy completion
            // event once all scanner callers use ScanCompleted.
            if (Message)
            {
                StoppedEvent?.Invoke();
            }
        }
    }

    /// <summary>
    /// Creates the final result after all scanner workers
    /// have finished processing.
    /// </summary>
    private DatabaseScanResult CreateCompletionResult(
        string articleTitle,
        bool startArticleFound)
    {
        Exception? error =
            _primaryException ?? _workerException;

        DatabaseScanCompletionReason reason;

        if (error is not null)
        {
            reason = DatabaseScanCompletionReason.Failed;
        }
        else if (IsCancellationRequested)
        {
            reason = DatabaseScanCompletionReason.Cancelled;
        }
        else if (!startArticleFound)
        {
            reason = DatabaseScanCompletionReason.StartArticleNotFound;
        }
        else
        {
            reason = DatabaseScanCompletionReason.Completed;
        }

        return new DatabaseScanResult
        {
            Reason = reason,
            ArticlesScanned = ArticlesScanned,
            MatchesFound = MatchesFound,
            LastArticleTitle = articleTitle,
            ElapsedTime = ElapsedTime,
            Error = error
        };
    }

    /// <summary>
    /// Reports scan completion through the captured synchronization
    /// context when available, or directly when running without one.
    /// </summary>
    private void NotifyStopped(string articleTitle)
    {
        if (Context is not null)
        {
            Context.Post(SOPCstopped, articleTitle);
        }
        else
        {
            Stopped(articleTitle);
        }
    }

    private const int ThreadStopTimeoutMilliseconds = 5000;

    /// <summary>
    /// Requests that the scan and secondary worker threads stop gracefully.
    /// </summary>
    public void Stop()
    {
        if (Run)
        {
            RequestStop();
        }

        if (ScanThread != null &&
            ScanThread.ManagedThreadId !=
            Thread.CurrentThread.ManagedThreadId)
        {
            ScanThread.Join(ThreadStopTimeoutMilliseconds);
        }

        foreach (Thread thread in SecondaryThreads)
        {
            if (thread.ManagedThreadId !=
                Thread.CurrentThread.ManagedThreadId)
            {
                thread.Join(ThreadStopTimeoutMilliseconds);
            }
        }
    }

    /// <summary>
    /// Requests cancellation without blocking the calling thread.
    /// </summary>
    public void RequestStop()
    {
        _cancellationRequested = true;
        Run = false;
    }

    /// <summary>
    /// Stops secondary workers and waits for all active
    /// article processing to finish.
    /// </summary>
    private void StopSecondaryWorkers()
    {
        Run = false;

        foreach (Thread thread in SecondaryThreads)
        {
            if (thread.ManagedThreadId !=
                Thread.CurrentThread.ManagedThreadId)
            {
                thread.Join();
            }
        }

        PendingArticles.Clear();
    }

    /// <summary>
    /// Initializes and starts the database scanner
    /// and its secondary worker threads.
    /// </summary>
    public void Start()
    {
        Context = SynchronizationContext.Current;

        ScanThread = new Thread(Process)
        {
            Name = "DB Scanner thread",
            IsBackground = true,
            Priority = mPriority
        };

        // Initialize all secondary workers before starting processing.
        for (int i = 0; i < ProcessorCount - 1; i++)
        {
            Thread thr = new Thread(SecondaryThread)
            {
                Name = "DB Scanner thread #" + (i + 2),
                IsBackground = true,
                Priority = mPriority
            };

            SecondaryThreads.Add(thr);
        }

        // Start secondary workers before the primary scanner
        // begins reading and queuing articles.
        _scanStopwatch.Start();

        foreach (Thread thread in SecondaryThreads)
        {
            thread.Start();
        }

        ScanThread.Start();
    }

    private void ScanArticle(ArticleInfo ai)
    {
        if (!Run)
        {
            return;
        }

        Interlocked.Increment(ref _articlesScanned);

        if (IgnoreComments)
        {
            ai.Text = WikiRegexes.Comments.Replace(ai.Text, "");
        }

        foreach (Scan z in Scanners)
        {
            if (!Run || !z.Check(ai))
            {
                return;
            }
        }

        if (Run)
        {
            OutputQueue.Add(ai.Title);

            Interlocked.Increment(ref _matchesFound);
        }
    }

    private void Process()
    {
        string articleTitle = string.Empty;

        bool startArticleFound = string.IsNullOrEmpty(From);

        try
        {
            using (XmlReader reader = DatabaseDumpReader.CreateReader(stream))

            {

                while (Run)
                {
                    ArticleInfo? ai = DatabaseDumpReader.ReadArticle(
                        reader,
                        () => Run);

                    if (ai == null)
                        break;

                    articleTitle = ai.Title;

                    if (!startArticleFound)
                    {
                        if (!string.Equals(
                                From,
                                articleTitle,
                                StringComparison.Ordinal))
                        {
                            continue;
                        }

                        startArticleFound = true;
                    }

                    if (MultiThreaded &&
                        PendingArticles.Count < ProcessorCount * 10)
                    {
                        PendingArticles.Add(ai);
                    }
                    else
                    {
                        ScanArticle(ai);
                    }
                }

                if (MultiThreaded)
                {
                    // Allow queued articles to finish during normal completion.
                    // Cancellation bypasses the remaining queued articles.
                    while (Run && !PendingArticles.IsEmpty)
                    {
                        Thread.Sleep(10);
                    }

                    // An empty queue does not guarantee that the final
                    // dequeued article has finished processing.
                    if (Run)
                    {
                        lock (_secondaryProcessingLock)
                        {
                            Run = false;
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _primaryException = ex;

            Run = false;
        }
        finally
        {
            StopSecondaryWorkers();

            _scanStopwatch.Stop();

            CompletionResult = CreateCompletionResult(
                articleTitle,
                startArticleFound);

            lock (ScanThread)
            {
                stream = null;
            }

            try
            {
                // TODO: LEGACY-REMOVAL - Remove direct error reporting
                // once scanner callers handle structured completion results.
                if (Message && CompletionResult?.Error is Exception error)
                {
                    ErrorHandler.HandleException(error);
                }
            }
            finally
            {
                NotifyStopped(articleTitle);
            }
        }
    }

    private void SecondaryThread()
    {
        try
        {
            while (Run)
            {
                bool processed = false;

                lock (_secondaryProcessingLock)
                {
                    if (Run &&
                        PendingArticles.TryRemove(out ArticleInfo ai))
                    {
                        ScanArticle(ai);
                        processed = true;
                    }
                }

                if (!processed)
                    Thread.Sleep(1);
            }
        }
        catch (Exception ex)
        {
            // Preserve the first worker failure.
            Interlocked.CompareExchange(
                ref _workerException,
                ex,
                null);

            // Request termination of the entire scan.
            Run = false;
        }
    }

    #region Properties

    /// <summary>
    /// Indicates whether database scanning should continue.
    /// Shared between the primary scanner, secondary workers
    /// and the calling thread.
    /// </summary>
    private volatile bool _run = true;

    public bool Run
    {
        get => _run;
        set => _run = value;
    }

    /// <summary>
    /// Indicates whether scan completion and error
    /// notifications should be reported.
    /// </summary>
    private volatile bool _message = true;

    /// <summary>
    /// Controls legacy error reporting and completion notifications.
    /// Structured scan completion results are published regardless
    /// of this setting.
    /// </summary>
    public bool Message
    {
        get => _message;
        set => _message = value;
    }

    ThreadPriority mPriority = ThreadPriority.BelowNormal;
    public ThreadPriority Priority
    {
        get { return mPriority; }
        set
        {
            mPriority = value;
            if (ScanThread != null)
                ScanThread.Priority = value;

            foreach (Thread thr in SecondaryThreads)
            {
                thr.Priority = value;
            }
        }
    }
    #endregion
}