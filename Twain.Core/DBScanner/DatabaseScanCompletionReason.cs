namespace Twain.Core.DBScanner;

/// <summary>
/// Identifies why a database scan has terminated.
/// </summary>
public enum DatabaseScanCompletionReason
{
    Completed,
    Cancelled,
    ResultLimitReached,
    StartArticleNotFound,
    Failed
}