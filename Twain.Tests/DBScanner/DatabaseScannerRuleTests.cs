using System.Collections.Generic;
using NUnit.Framework;
using Twain.Core.DBScanner;

namespace Twain.Tests.DBScanner;

[TestFixture]
public class DatabaseScannerRuleTests
{
    [TestCase(0, true)]
    [TestCase(1, false)]
    [TestCase(2, false)]
    [TestCase(10, true)]
    [TestCase(14, true)]
    [TestCase(3000, false)]
    public void CheckNamespace_SelectedNamespaces_ReturnsExpectedResult(
        int namespaceId,
        bool expected)
    {
        CheckNamespace scanner = new(
            new List<int> { 0, 10, 14 });

        ArticleInfo article = new()
        {
            Title = "Example",
            NamespaceId = namespaceId
        };

        Assert.That(
            scanner.Check(article),
            Is.EqualTo(expected));
    }

    [Test]
    public void CheckNamespace_CustomNamespace_MatchesDumpIdentifier()
    {
        CheckNamespace scanner = new(
            new List<int> { 3000 });

        ArticleInfo article = new()
        {
            Title = "Custom:Example",
            NamespaceId = 3000
        };

        Assert.That(scanner.Check(article), Is.True);
    }

    [Test]
    public void CheckNamespace_DumpIdentifier_TakesPriorityOverTitle()
    {
        CheckNamespace scanner = new(
            new List<int> { 0 });

        ArticleInfo article = new()
        {
            Title = "Talk:Example",
            NamespaceId = 0
        };

        Assert.That(scanner.Check(article), Is.True);
    }

    [Test]
    public void CheckNamespace_NoSelectedNamespaces_ReturnsFalse()
    {
        CheckNamespace scanner = new(
            new List<int>());

        ArticleInfo article = new()
        {
            Title = "Example",
            NamespaceId = 0
        };

        Assert.That(scanner.Check(article), Is.False);
    }

    [Test]
    public void CheckNamespace_SelectionChanges_DoNotAffectScanner()
    {
        List<int> selectedNamespaces = new() { 0 };

        CheckNamespace scanner = new(selectedNamespaces);

        selectedNamespaces.Clear();
        selectedNamespaces.Add(10);

        ArticleInfo article = new()
        {
            Title = "Example",
            NamespaceId = 0
        };

        Assert.That(scanner.Check(article), Is.True);
    }
}