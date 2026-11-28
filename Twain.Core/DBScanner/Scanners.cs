/*
DumpSearcher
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

using Twain.Core.Parse;

namespace Twain.Core.DBScanner;

/// <summary>
/// Abstract base class for Scan objects
/// </summary>
public abstract class Scan
{
    public virtual bool Check(ArticleInfo article)
    {
        return true;
    }
}

/// <summary>
/// Returns whether the article is not a redirect
/// </summary>
public class IsNotRedirect : Scan
{
    public override bool Check(ArticleInfo article)
    {
        return (!Tools.IsRedirect(article.Text));
    }
}

// TODO: Evaluate migrating text and title comparison
// scanners to shared IArticleComparer implementations.

/// <summary>
/// Determines whether the article text matches all
/// of the supplied regular expressions.
/// </summary>
public class TextContainsRegex : Scan
{
    private readonly Regex[] Contains;

    public TextContainsRegex(params Regex[] containsR)
    {
        Contains = containsR.ToArray();
    }

    public override bool Check(ArticleInfo article)
    {
        return Contains.All(r => r.IsMatch(article.Text));
    }
}

/// <summary>
/// Returns whether the article doesn't match the provided regexes
/// </summary>
public class TextDoesNotContainRegex : TextContainsRegex
{
    public TextDoesNotContainRegex(params Regex[] notContainsR)
        : base(notContainsR)
    { }

    public override bool Check(ArticleInfo article)
    {
        return !base.Check(article);
    }
}

/// <summary>
/// Returns whether the article title matches the provided regexes
/// </summary>
public class TitleContains : Scan
{
    public TitleContains(Regex containsR)
    {
        Contains = containsR;
    }

    private readonly Regex Contains;

    public override bool Check(ArticleInfo article)
    {
        return (Contains.IsMatch(article.Title));
    }
}

/// <summary>
/// Returns whether the article title doesn't match the provided regexes
/// </summary>
public class TitleDoesNotContain : TitleContains
{
    public TitleDoesNotContain(Regex notContainsR)
        : base(notContainsR)
    { }

    public override bool Check(ArticleInfo article)
    {
        return !base.Check(article);
    }
}

public enum MoreLessThan { LessThan, MoreThan, EqualTo }

/// <summary>
/// Returns whether the article matches the specified boundaries for number of characters
/// </summary>
public class CountCharacters : Scan
{
    public CountCharacters(MoreLessThan value, int characters)
    {
        M = value;
        Test = characters;
    }

    private readonly MoreLessThan M;
    private readonly int Test;

    public override bool Check(ArticleInfo article)
    {
        int actual = article.Text.Length;

        if (M == MoreLessThan.MoreThan)
            return actual > Test;

        if (M == MoreLessThan.LessThan)
            return actual < Test;

        return actual == Test;
    }
}

/// <summary>
/// Returns whether the article matches the specified boundaries for number of links
/// </summary>
public class CountLinks : Scan
{
    public CountLinks(MoreLessThan value, int links)
    {
        M = value;
        Test = links;
    }

    private readonly MoreLessThan M;
    private readonly int Test;

    public override bool Check(ArticleInfo article)
    {
        int actual = WikiRegexes.SimpleWikiLink
            .Matches(article.Text).Count;

        if (M == MoreLessThan.MoreThan)
            return actual > Test;

        if (M == MoreLessThan.LessThan)
            return actual < Test;

        return actual == Test;
    }
}

/// <summary>
/// Returns whether the article matches the specified boundaries for number of words
/// </summary>
public class CountWords : Scan
{
    public CountWords(MoreLessThan value, int words)
    {
        M = value;
        Test = words;
    }

    private readonly MoreLessThan M;
    private readonly int Test;

    public override bool Check(ArticleInfo article)
    {
        int actual = Tools.WordCount(article.Text);

        if (M == MoreLessThan.MoreThan)
            return actual > Test;

        if (M == MoreLessThan.LessThan)
            return actual < Test;

        return actual == Test;
    }
}

/// <summary>
/// Returns whether the article belongs to one of
/// the specified namespaces.
/// </summary>
public class CheckNamespace : Scan
{
    private readonly HashSet<int> Namespaces;

    public CheckNamespace(List<int> nameSpaces)
    {
        Namespaces = new HashSet<int>(nameSpaces);
    }

    public override bool Check(ArticleInfo article)
    {
        int namespaceId = article.NamespaceId ??
            Namespace.Determine(article.Title);

        return Namespaces.Contains(namespaceId);
    }
}

/// <summary>
/// Returns whether the article has links that AWB would improve/simplify
/// </summary>
public class HasBadLinks : Scan
{
    public override bool Check(ArticleInfo article)
    {
        foreach (Match m in WikiRegexes.SimpleWikiLink.Matches(article.Text))
        {
            string y = WebUtility.UrlDecode(
                m.Value.Replace("+", "%2B"));

            if (m.Value != y)
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// Determines whether the article title requires bold formatting.
/// </summary>
public class HasNoBoldTitle : Scan
{
    public override bool Check(ArticleInfo article)
    {
        Parsers parser = new();

        parser.BoldTitle(
            article.Text,
            article.Title,
            out bool skip);

        return !skip;
    }
}

/// <summary>
/// Determines whether citation template dates require correction.
/// </summary>
public class CiteTemplateDates : Scan
{
    public override bool Check(ArticleInfo article)
    {
        Parsers parser = new();

        parser.CiteTemplateDates(
            article.Text,
            out bool skip);

        return !skip;
    }
}

/// <summary>
/// Returns whether ReorderReferences fixed something in the article
/// </summary>
public class ReorderReferences : Scan
{
    public override bool Check(ArticleInfo article)
    {
        string articleTextAfter = Parsers.ReorderReferences(article.Text);

        return !articleTextAfter.Equals(article.Text);
    }
}

/// <summary>
/// Determines whether the article requires corrections to
/// birth, death or living people categories.
/// </summary>
public class PeopleCategories : Scan
{
    public override bool Check(ArticleInfo article)
    {
        Parsers parser = new();

        parser.FixPeopleCategories(
            article.Text,
            article.Title,
            false,
            out bool skip);

        return !skip;
    }
}

/// <summary>
/// Returns whether the article has unbalanced brackets
/// </summary>
public class UnbalancedBrackets : Scan
{
    public override bool Check(ArticleInfo article)
    {
        int bracketLength;

        return (Parsers.UnbalancedBrackets(article.Text, out bracketLength) != -1);
    }
}

/// <summary>
/// Determines whether the article contains HTML entities
/// that can be converted to Unicode characters.
/// </summary>
public class HasHTMLEntities : Scan
{
    public override bool Check(ArticleInfo article)
    {
        Parsers parser = new();

        parser.Unicodify(
            article.Text,
            out bool skip);

        return !skip;
    }
}

/// <summary>
///
/// </summary>
public class HasSimpleLinks : Scan
{
    public override bool Check(ArticleInfo article)
    {
        foreach (Match m in WikiRegexes.PipedWikiLink.Matches(article.Text))
        {
            string a = m.Groups[1].Value;
            string b = m.Groups[2].Value;

            if (a == b || Tools.TurnFirstToLower(a) == b)
                return true;
            if (a + "s" == b || Tools.TurnFirstToLower(a) + "s" == b)
                return true;
        }
        return false;
    }
}

/// <summary>
/// Determines whether the article contains section headings
/// that require correction.
/// </summary>
public class HasSectionError : Scan
{
    public override bool Check(ArticleInfo article)
    {
        Parsers.FixHeadings(
            article.Text,
            article.Title,
            out bool skip);

        return !skip;
    }
}

/// <summary>
/// Returns whether the article has unbulleted link sections
/// </summary>
public class HasUnbulletedLinks : Scan
{
    private readonly Regex BulletRegex = new Regex(@"External [Ll]inks? ? ?={1,4} ? ?(
){0,3}\[?http", RegexOptions.Compiled);

    public override bool Check(ArticleInfo article)
    {
        return (BulletRegex.IsMatch(article.Text));
    }
}

/// <summary>
/// Returns whether the article is missing a defaultsort (i.e. criteria match so that defaultsort would be added)
/// </summary>
public class MissingDefaultsort : Scan
{
    public override bool Check(ArticleInfo article)
    {
        return Parsers.MissingDefaultSort(article.Text, article.Title);
    }
}

// TODO: Introduce read-only typo detection that
// shares compiled rules without modifying correction statistics.
/// <summary>
/// Determines whether an article contains correctable
/// regular expression typos.
/// </summary>
public class Typo : Scan
{
    private readonly RegExTypoFix Retf = new(false);
    private readonly object _syncRoot = new();

    public override bool Check(ArticleInfo article)
    {
        lock (_syncRoot)
        {
            return Retf.DetectTypo(
                article.Text,
                article.Title);
        }
    }
}

/// <summary>
/// Returns if the article was last edited between the specified dates
/// </summary>
public class DateRange : Scan
{
    private readonly DateTime From, To;

    public DateRange(DateTime from, DateTime to)
    {
        From = from;
        To = to;
    }

    public override bool Check(ArticleInfo article)
    {
        DateTime timestamp;
        if (DateTime.TryParse(article.Timestamp, out timestamp))
            return ((DateTime.Compare(timestamp, From) >= 0) && (DateTime.Compare(timestamp, To) <= 0));
        return false;
    }
}

/// <summary>
/// Returns whether the article matches the specified move and edit restrictions
/// </summary>
public class Restriction : Scan
{
    private const string EditRest = "edit=", MoveRest = "move=";

    private readonly string Edit, Move;

    public Restriction(string editLevel, string moveLevel)
    {
        Edit = editLevel;
        Move = moveLevel;
    }

    public override bool Check(ArticleInfo article)
    {
        bool restrictionStringEmpty = (string.IsNullOrEmpty(article.Restrictions));
        bool noEditRestriction = string.IsNullOrEmpty(Edit);
        bool noMoveRestriction = string.IsNullOrEmpty(Move);

        if (restrictionStringEmpty)
        {
            return (noEditRestriction && noMoveRestriction);
        }

        if (!noEditRestriction && !article.Restrictions.Contains(EditRest + Edit))
            return false;

        return noMoveRestriction || article.Restrictions.Contains(MoveRest + Move);
    }
}