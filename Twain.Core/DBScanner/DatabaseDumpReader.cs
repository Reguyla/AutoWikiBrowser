using System.Xml;

namespace Twain.Core.DBScanner;

/// <summary>
/// Provides XML reading and article extraction
/// for MediaWiki database dumps.
/// </summary>
public static class DatabaseDumpReader
{
    /// <summary>
    /// Creates an XML reader configured for reading
    /// MediaWiki database dumps.
    /// </summary>
    public static XmlReader CreateReader(Stream stream)
    {
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreWhitespace = false,
            CloseInput = true
        };

        return XmlReader.Create(stream, settings);
    }

    /// <summary>
    /// Reads the next complete article from the XML dump.
    /// Skips incomplete pages and returns null when the
    /// end of the dump is reached or cancellation is requested.
    /// </summary>
    public static ArticleInfo? ReadArticle(
        XmlReader reader,
        Func<bool>? shouldContinue = null)
    {
        shouldContinue ??= static () => true;

        while (shouldContinue() &&
               reader.ReadToFollowing("page"))
        {
            ArticleInfo ai = new();

            using (XmlReader pageReader = reader.ReadSubtree())
            {
                pageReader.Read();

                while (shouldContinue() && !pageReader.EOF)
                {
                    if (pageReader.NodeType == XmlNodeType.Element)
                    {
                        switch (pageReader.LocalName)
                        {
                            case "title":
                                ai.Title =
                                    pageReader.ReadElementContentAsString();
                                continue;

                            case "ns" when pageReader.Depth == 1:
                                string namespaceValue =
                                    pageReader.ReadElementContentAsString();

                                if (int.TryParse(
                                        namespaceValue,
                                        out int namespaceId))
                                {
                                    ai.NamespaceId = namespaceId;
                                }

                                continue;

                            case "timestamp":
                                ai.Timestamp =
                                    pageReader.ReadElementContentAsString();
                                continue;

                            case "restrictions":
                                ai.Restrictions =
                                    pageReader.ReadElementContentAsString();
                                continue;

                            case "text":
                                ai.Text =
                                    pageReader.ReadElementContentAsString();
                                continue;
                        }
                    }

                    pageReader.Read();
                }
            }

            if (!shouldContinue())
                return null;

            if (ai.IsFullyRead)
                return ai;
        }

        return null;
    }
}