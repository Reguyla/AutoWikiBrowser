using System.Xml;

namespace Twain.Core.DBScanner;

/// <summary>
/// Creates the database scan pipeline from scanner options.
/// </summary>
public static class DatabaseScannerProcessor
{
    /// <summary>
    /// Creates the scanners required for the supplied database scanner options.
    /// </summary>
    /// <param name="options">
    /// The configured database scanner options.
    /// </param>
    /// <returns>
    /// The scanners to apply to each article in the database dump.
    /// </returns>
    public static List<Scan> CreateScanners(DatabaseScannerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<Scan> scanners = [];

        // First set of checks: namespace and title.
        if (options.Namespaces.Count > 0)
            scanners.Add(new CheckNamespace(options.Namespaces));

        if (options.TitleContainsEnabled)
            scanners.Add(new TitleContains(CreateRegex(
                options.TitleContains, options.TitleRegex, options.TitleCaseSensitive)));

        if (options.TitleDoesNotContainEnabled)
            scanners.Add(new TitleDoesNotContain(CreateRegex(
                options.TitleDoesNotContain, options.TitleRegex, options.TitleCaseSensitive)));

        // Second set of checks: redirects and article text.
        if (options.IgnoreRedirects)
            scanners.Add(new IsNotRedirect());

        if (options.ArticleContainsEnabled)
            scanners.Add(new TextContainsRegex(CreateRegex(
                options.ArticleContains, options.ArticleRegex, options.ArticleCaseSensitive, options.ArticleRegexMultiline, options.ArticleRegexSingleline)));

        if (options.ArticleDoesNotContainEnabled)
            scanners.Add(new TextDoesNotContainRegex(CreateRegex(
                options.ArticleDoesNotContain, options.ArticleRegex, options.ArticleCaseSensitive, options.ArticleRegexMultiline, options.ArticleRegexSingleline)));

        if (options.SearchDates)
            scanners.Add(new DateRange(options.DateFrom, options.DateTo));

        if (options.CheckProtection)
        {
            scanners.Add(
                new Restriction(
                    options.EditProtectionLevel,
                    options.MoveProtectionLevel));
        }

        switch (options.LengthComparison)
        {
            case 1:
                scanners.Add(
                    new CountCharacters(
                        MoreLessThan.MoreThan,
                        options.Length));
                break;

            case 2:
                scanners.Add(
                    new CountCharacters(
                        MoreLessThan.LessThan,
                        options.Length));
                break;
        }

        switch (options.LinkComparison)
        {
            case 1:
                scanners.Add(
                    new CountLinks(
                        MoreLessThan.MoreThan,
                        options.Links));
                break;

            case 2:
                scanners.Add(
                    new CountLinks(
                        MoreLessThan.LessThan,
                        options.Links));
                break;
        }

        switch (options.WordComparison)
        {
            case 1:
                scanners.Add(
                    new CountWords(
                        MoreLessThan.MoreThan,
                        options.Words));
                break;

            case 2:
                scanners.Add(
                    new CountWords(
                        MoreLessThan.LessThan,
                        options.Words));
                break;
        }

        if (options.CheckBadLinks)
            scanners.Add(new HasBadLinks());

        if (options.CheckNoBoldTitle)
            scanners.Add(new HasNoBoldTitle());

        if (options.CheckCiteTemplateDates)
            scanners.Add(new CiteTemplateDates());

        if (options.CheckReorderReferences)
            scanners.Add(new ReorderReferences());

        if (options.CheckPeopleCategories)
            scanners.Add(new PeopleCategories());

        if (options.CheckUnbalancedBrackets)
            scanners.Add(new UnbalancedBrackets());

        if (options.CheckSimpleLinks)
            scanners.Add(new HasSimpleLinks());

        if (options.CheckHtmlEntities)
            scanners.Add(new HasHTMLEntities());

        if (options.CheckSectionErrors)
            scanners.Add(new HasSectionError());

        if (options.CheckUnbulletedLinks)
            scanners.Add(new HasUnbulletedLinks());

        if (options.CheckTypos)
            scanners.Add(new Typo());

        if (options.CheckMissingDefaultSort)
            scanners.Add(new MissingDefaultsort());

        return scanners;
    }

    private static Regex CreateRegex(
        string pattern, bool isRegex, bool caseSensitive,
        bool multiline = false, bool singleline = false)
    {
        pattern = pattern.ReplaceLineEndings("\n");
        RegexOptions options = RegexOptions.Compiled;
        if (!caseSensitive)
            options |= RegexOptions.IgnoreCase;
        if (!isRegex)
            pattern = Regex.Escape(pattern);
        else
        {
            if (multiline) options |= RegexOptions.Multiline;
            if (singleline) options |= RegexOptions.Singleline;
        }
        return new Regex(pattern, options, TimeSpan.FromSeconds(10));
    }

    /// <summary>
    /// Creates a wiki-formatted list from database scanner results.
    /// </summary>
    /// <param name="articles">
    /// The articles to include in the list.
    /// </param>
    /// <param name="useNumberedList">
    /// Whether to use numbered list items instead of bullet points.
    /// </param>
    /// <param name="useNumberedHeadings">
    /// Whether to divide the results into numbered sections.
    /// </param>
    /// <param name="articlesPerSection">
    /// The number of articles to include in each numbered section.
    /// </param>
    /// <param name="useAlphabeticalHeadings">
    /// Whether to divide the results using alphabetical headings.
    /// </param>
    /// <returns>
    /// The wiki-formatted article list.
    /// </returns>
    public static string CreateWikiList(
        IEnumerable<Article> articles,
        bool useNumberedList,
        bool useNumberedHeadings,
        int articlesPerSection,
        bool useAlphabeticalHeadings)
    {
        ArgumentNullException.ThrowIfNull(articles);

        if (useNumberedHeadings && articlesPerSection <= 0)
            throw new ArgumentOutOfRangeException(nameof(articlesPerSection));

        List<Article> articleList = articles.ToList();
        StringBuilder result = new();
        string bullet = useNumberedList ? "#" : "*";

        void AppendArticle(Article article)
        {
            string title = GetTitle(article);
            if (article.NameSpaceKey == Namespace.File ||
                article.NameSpaceKey == Namespace.Category)
                title = ":" + title;
            result.AppendLine($"{bullet} [[{title}]]");
        }

        if (useNumberedHeadings)
        {
            for (int i = 0; i < articleList.Count; i++)
            {
                if (i % articlesPerSection == 0)
                {
                    if (i > 0) result.AppendLine();
                    result.AppendLine($"=={i / articlesPerSection}==");
                }
                AppendArticle(articleList[i]);
            }
        }
        else if (useAlphabeticalHeadings)
        {
            foreach (var group in articleList.GroupBy(article =>
            {
                string title = GetTitle(article);
                return Tools.RemoveDiacritics(title.Length > 0
                    ? title.Substring(0, 1) : string.Empty);
            }).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                if (result.Length > 0) result.AppendLine();
                result.AppendLine($"== {group.Key} ==");
                foreach (Article article in group)
                    AppendArticle(article);
            }
        }
        else
        {
            foreach (Article article in articleList)
                AppendArticle(article);
        }
        return result.ToString().Trim();
    }

    private static string GetTitle(Article article) =>
        article.ToString().Replace("&amp;", "&");

    /// <summary>
    /// Reads the site metadata from a MediaWiki XML database dump.
    /// </summary>
    /// <param name="fileName">
    /// The path to the database dump.
    /// </param>
    /// <returns>
    /// The metadata stored in the dump header.
    /// </returns>
    public static DatabaseDumpMetadata ReadDumpMetadata(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        DatabaseDumpMetadata metadata = new();

        using FileStream stream = File.OpenRead(fileName);
        using XmlReader reader = DatabaseDumpReader.CreateReader(stream);
        reader.MoveToContent();
        if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "mediawiki")
            throw new XmlException("The file is not a MediaWiki XML dump.");

        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.Depth != 1)
                continue;
            if (reader.LocalName == "page") break;
            if (reader.LocalName != "siteinfo") continue;

            using XmlReader header = reader.ReadSubtree();
            header.Read();
            header.Read();
            while (!header.EOF)
            {
                if (header.NodeType == XmlNodeType.Element && header.Depth == 1)
                {
                    switch (header.LocalName)
                    {
                        case "sitename": metadata.SiteName = header.ReadElementContentAsString(); continue;
                        case "base": metadata.BaseUrl = header.ReadElementContentAsString(); continue;
                        case "generator": metadata.Generator = header.ReadElementContentAsString(); continue;
                        case "case": metadata.Case = header.ReadElementContentAsString(); continue;
                    }
                }
                header.Read();
            }
            break;
        }
        return metadata;
    }

    /// <summary>
    /// Calculates the overall progress of a database scan.
    /// </summary>
    /// <param name="matches">
    /// The number of matching articles found so far.
    /// </param>
    /// <param name="resultLimit">
    /// The maximum number of matching articles requested.
    /// </param>
    /// <param name="scanCompletion">
    /// The fraction of the database dump that has been scanned, ranging from 0 to 1.
    /// </param>
    /// <returns>
    /// The overall scan progress as a fraction ranging from 0 to 1.
    /// </returns>
    public static double CalculateProgress(
        int matches,
        int resultLimit,
        double scanCompletion)
    {
        double matchesByLimit =
            resultLimit > 0
                ? (double)matches / resultLimit
                : 0;

        return Math.Clamp(Math.Max(matchesByLimit,
            double.IsFinite(scanCompletion) ? scanCompletion : 0), 0, 1);
    }
}