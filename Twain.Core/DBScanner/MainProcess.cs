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

/// <summary>
/// Performs a single database dump scan and owns its input stream.
/// </summary>
public class MainProcess : IDisposable
{
    public event StopDel? StoppedEvent;
    public event Action<DatabaseScanResult>? ScanCompleted;

    private readonly object _lifecycleLock = new();
    private readonly object _streamLock = new();
    // TODO: PHASE-II - Remove secondary processing synchronization
    // once all scanner dependencies have been verified as thread-safe.
    private readonly object _secondaryProcessingLock = new();
    private readonly List<Thread> SecondaryThreads = new();
    private readonly CrossThreadQueue<ArticleInfo> PendingArticles = new();
    private readonly int ProcessorCount = Environment.ProcessorCount;
    private readonly List<Scan> Scanners;
    private readonly bool IgnoreComments;
    private readonly string From;
    private readonly Stopwatch _scanStopwatch = new();
    private Stream? stream;
    private Thread? ScanThread;
    private SynchronizationContext? Context;
    private Exception? _workerException;
    private Exception? _primaryException;
    private DatabaseScanResult? _completionResult;
    private volatile bool _run = true;
    private volatile bool _message = true;
    private volatile bool _cancellationRequested;
    private bool _startRequested;
    private bool _disposed;
    private bool _resultLimitReached;
    private int _resultLimit = int.MaxValue;
    private int _articlesScanned;
    private int _matchesFound;
    private ThreadPriority mPriority;
    private const int ThreadStopTimeoutMilliseconds = 5000;

    public CrossThreadQueue<string> OutputQueue = new();

    /// <summary>Final result, available after processing and cleanup.</summary>
    public DatabaseScanResult? CompletionResult => Volatile.Read(ref _completionResult);
    public bool IsCompleted => CompletionResult is not null;
    public bool IsCancellationRequested => _cancellationRequested;
    public bool HasStarted { get { lock (_lifecycleLock) return _startRequested; } }
    public int ArticlesScanned => Volatile.Read(ref _articlesScanned);
    public int MatchesFound => Volatile.Read(ref _matchesFound);
    public TimeSpan ElapsedTime => _scanStopwatch.Elapsed;

    /// <summary>Maximum matches to publish. Configure before Start.</summary>
    public int ResultLimit
    {
        get { lock (_lifecycleLock) return _resultLimit; }
        set
        {
            if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
            lock (_lifecycleLock)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_startRequested)
                    throw new InvalidOperationException("Configure the result limit before starting the scan.");
                _resultLimit = value;
            }
        }
    }

    public MainProcess(List<Scan> z, string filename, ThreadPriority tp, bool ignoreComments)
        : this(z, filename, tp, ignoreComments, string.Empty) { }

    public MainProcess(List<Scan> z, string filename, ThreadPriority tp, bool ignoreComments, string startFrom)
    {
        Scanners = new List<Scan>(z);
        IgnoreComments = ignoreComments;
        From = startFrom ?? string.Empty;
        Priority = tp;
        // Preserve synchronous file-open errors for existing callers.
        stream = new FileStream(filename, FileMode.Open, FileAccess.Read);
    }

    /// <summary>Approximate input read progress, not evaluation progress.</summary>
    public double PercentageComplete
    {
        get
        {
            lock (_streamLock)
            {
                if (stream is null) return 1;
                try
                {
                    return stream.Length == 0 ? 0 :
                        Math.Clamp((double)stream.Position / stream.Length, 0.0, 1.0);
                }
                catch (ObjectDisposedException) { return 1; }
            }
        }
    }

    private void DisposeStream()
    {
        lock (_streamLock)
        {
            try { stream?.Dispose(); }
            finally { stream = null; }
        }
    }

    /// <summary>Starts this single-use scanner. Startup failures throw synchronously.</summary>
    public void Start()
    {
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_startRequested)
                throw new InvalidOperationException("This database scanner instance has already been started.");
            _startRequested = true;
            try
            {
                Context = SynchronizationContext.Current;
                ScanThread = new Thread(Process)
                {
                    Name = "DB Scanner thread",
                    IsBackground = true,
                    Priority = mPriority
                };
                for (int i = 0; i < ProcessorCount - 1; i++)
                {
                    SecondaryThreads.Add(new Thread(SecondaryThread)
                    {
                        Name = "DB Scanner thread #" + (i + 2),
                        IsBackground = true,
                        Priority = mPriority
                    });
                }
                _scanStopwatch.Start();
                foreach (Thread thread in SecondaryThreads) thread.Start();
                ScanThread.Start();
            }
            catch (Exception ex)
            {
                _primaryException = ex;
                // No primary thread has started, so no articles can have been queued.
                FinishProcessing(string.Empty, string.IsNullOrEmpty(From));
                throw;
            }
        }
    }

    /// <summary>Requests cancellation without joining worker threads.</summary>
    public void RequestStop()
    {
        lock (_lifecycleLock)
        {
            if (_completionResult is not null || _resultLimitReached) return;
            _cancellationRequested = true;
            _run = false;
        }
    }

    /// <summary>Requests cancellation and waits up to five seconds for the primary worker.</summary>
    public void Stop()
    {
        RequestStop();
        Thread? primary;
        lock (_lifecycleLock)
        {
            Thread current = Thread.CurrentThread;
            // The primary joins secondary workers. Never wait on it from a worker.
            if (current == ScanThread || SecondaryThreads.Contains(current)) return;
            primary = ScanThread;
        }
        if (primary is not null && CanJoinThread(primary))
            primary.Join(ThreadStopTimeoutMilliseconds);
    }

    /// <summary>
    /// Releases an unused scanner immediately, or requests cancellation of an
    /// active scanner. Active input is released by its primary worker.
    /// </summary>
    public void Dispose()
    {
        lock (_lifecycleLock)
        {
            if (_disposed) return;
            _disposed = true;
            if (!_startRequested)
            {
                _cancellationRequested = true;
                _run = false;
                FinishProcessing(string.Empty, string.IsNullOrEmpty(From));
                return;
            }
        }
        Stop();
    }

    private static bool CanJoinThread(Thread thread) =>
        thread != Thread.CurrentThread &&
        (thread.ThreadState & System.Threading.ThreadState.Unstarted) == 0;

    private void StopSecondaryWorkers()
    {
        _run = false;
        foreach (Thread thread in SecondaryThreads)
            if (CanJoinThread(thread)) thread.Join();
        PendingArticles.Clear();
    }

    private void ScanArticle(ArticleInfo ai)
    {
        if (!Run) return;
        Interlocked.Increment(ref _articlesScanned);
        if (IgnoreComments) ai.Text = WikiRegexes.Comments.Replace(ai.Text, "");
        foreach (Scan scanner in Scanners)
            if (!Run || !scanner.Check(ai)) return;

        // Serialize publication with cancellation and the result limit.
        lock (_lifecycleLock)
        {
            if (!Run) return;
            OutputQueue.Add(ai.Title);
            int count = Interlocked.Increment(ref _matchesFound);
            if (count >= _resultLimit)
            {
                _resultLimitReached = true;
                _run = false;
            }
        }
    }

    private void Process()
    {
        string articleTitle = string.Empty;
        bool startArticleFound = string.IsNullOrEmpty(From);
        try
        {
            using (XmlReader reader = DatabaseDumpReader.CreateReader(
                stream ?? throw new InvalidOperationException("The database dump stream is not available.")))
            {
                while (Run)
                {
                    ArticleInfo? ai = DatabaseDumpReader.ReadArticle(reader, () => Run);
                    if (ai is null) break;
                    articleTitle = ai.Title;
                    if (!startArticleFound)
                    {
                        if (!string.Equals(From, articleTitle, StringComparison.Ordinal)) continue;
                        startArticleFound = true;
                    }
                    if (ProcessorCount > 1 && PendingArticles.Count < ProcessorCount * 10)
                        PendingArticles.Add(ai);
                    else
                        ScanArticle(ai);
                }
                if (ProcessorCount > 1)
                {
                    while (Run && !PendingArticles.IsEmpty) Thread.Sleep(10);
                    // Wait for the final dequeued article before normal termination.
                    if (Run)
                    {
                        lock (_secondaryProcessingLock) _run = false;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _primaryException = ex;
            _run = false;
        }
        finally
        {
            FinishProcessing(articleTitle, startArticleFound);
            NotifyStopped();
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
                    if (Run && PendingArticles.TryRemove(out ArticleInfo ai))
                    {
                        ScanArticle(ai);
                        processed = true;
                    }
                }
                if (!processed) Thread.Sleep(1);
            }
        }
        catch (Exception ex)
        {
            Interlocked.CompareExchange(ref _workerException, ex, null);
            _run = false;
        }
    }

    private void FinishProcessing(string articleTitle, bool startArticleFound)
    {
        try { StopSecondaryWorkers(); }
        catch (Exception ex) { _primaryException ??= ex; }
        try { DisposeStream(); }
        catch (Exception ex) { _primaryException ??= ex; }
        _scanStopwatch.Stop();
        lock (_lifecycleLock)
        {
            if (_completionResult is not null) return;
            Exception? error = _primaryException ?? _workerException;
            DatabaseScanCompletionReason reason = error is not null
                ? DatabaseScanCompletionReason.Failed
                : _resultLimitReached ? DatabaseScanCompletionReason.ResultLimitReached
                : _cancellationRequested ? DatabaseScanCompletionReason.Cancelled
                : !startArticleFound ? DatabaseScanCompletionReason.StartArticleNotFound
                : DatabaseScanCompletionReason.Completed;
            Volatile.Write(ref _completionResult, new DatabaseScanResult
            {
                Reason = reason,
                ArticlesScanned = ArticlesScanned,
                MatchesFound = MatchesFound,
                LastArticleTitle = articleTitle,
                ElapsedTime = ElapsedTime,
                Error = error
            });
        }
    }

    private void NotifyStopped()
    {
        void Publish(object? state)
        {
            try
            {
                // TODO: LEGACY-REMOVAL - Remove direct error reporting once
                // all callers handle structured completion results.
                if (Message && CompletionResult?.Error is Exception error)
                    ErrorHandler.HandleException(error);
            }
            finally
            {
                try
                {
                    if (CompletionResult is DatabaseScanResult result)
                        ScanCompleted?.Invoke(result);
                }
                finally
                {
                    // TODO: LEGACY-REMOVAL - Remove legacy completion event.
                    if (Message) StoppedEvent?.Invoke();
                }
            }
        }
        if (Context is not null) Context.Post(Publish, null);
        else Publish(null);
    }

    /// <summary>Whether workers should continue processing.</summary>
    public bool Run
    {
        get => _run;
        // TODO: LEGACY-REMOVAL - Remove setter after caller migration.
        set
        {
            if (!value) RequestStop();
            // A single-use scanner cannot be resumed after termination.
        }
    }

    /// <summary>Controls legacy error and completion notifications only.</summary>
    public bool Message { get => _message; set => _message = value; }

    public ThreadPriority Priority
    {
        get { lock (_lifecycleLock) return mPriority; }
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            lock (_lifecycleLock)
            {
                mPriority = value;
                if (ScanThread is not null) ApplyPriority(ScanThread, value);
                foreach (Thread thread in SecondaryThreads) ApplyPriority(thread, value);
            }
        }
    }

    private static void ApplyPriority(Thread thread, ThreadPriority priority)
    {
        try { if (thread.IsAlive) thread.Priority = priority; }
        catch (ThreadStateException) { /* Thread exited during the update. */ }
    }
}
