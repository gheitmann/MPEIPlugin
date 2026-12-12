using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using MediaPortal.GUI.Library;

namespace MPEIPlugin.MPSite
{
  /// <summary>
  /// Reads the extension repository from team-mediaportal.com.
  ///
  /// The site was migrated to Joomla 6 with a new repository component, so the
  /// markup the old regular expressions expected is gone. This class parses the
  /// current markup and keeps the previous expressions as a fallback, because
  /// mirrors or cached pages may still deliver the old layout.
  /// </summary>
  public class MPSiteUtil
  {
    private const string SiteBase = "https://www.team-mediaportal.com";
    private const int RequestTimeoutMilliseconds = 20000;

    private readonly List<Category> cats = new List<Category>();

    public bool LoadCatTree()
    {
      // just do this once as it doesnt really change
      if (cats.Count > 0) return true;

      string site = Download(SiteBase + "/extensions");
      if (site == null) return false;

      int parsed = ParseCategoryTree(site);
      if (parsed == 0)
      {
        // Old dTree based menu, kept for mirrors that still serve the old site.
        parsed = ParseCategoryTreeLegacy(site);
      }

      Log.Info("[MPEI] Loaded {0} repository categories", parsed);

      AddQuickLinks();
      return true;
    }

    private static bool IsOverviewLink(string url)
    {
      switch (url.TrimEnd('/'))
      {
        case "/extensions/new":
        case "/extensions/updated":
        case "/extensions/popular":
        case "/extensions/installed":
        case "/extensions/most-installed":
        case "/extensions/most-rated":
        case "/extensions/top-rated":
        case "/extensions/most-reviewed":
        case "/extensions/add-category":
        case "/extensions/search-by":
          return true;
        default:
          return false;
      }
    }

    private void AddQuickLinks()
    {
      // Only the overview pages that the current repository still serves. The
      // former list URLs (recently-updated, featured-listing, popular-listing-2,
      // most-favoured, new-listing) answer with 404 since the migration to the
      // new repository component.
      cats.Add(new Category
      {
        Id = "-1",
        Name = Translation.CategoryRecentlyAdded,
        Number = "",
        Url = "/extensions/new",
        PId = "0"
      });
      cats.Add(new Category
      {
        Id = "-2",
        Name = Translation.CategoryRecentlyUpdated,
        Number = "",
        Url = "/extensions/updated",
        PId = "0"
      });
      cats.Add(new Category
      {
        Id = "-3",
        Name = Translation.CategoryMostInstalled,
        Number = "",
        Url = "/extensions/most-installed",
        PId = "0"
      });
      cats.Add(new Category
      {
        Id = "-5",
        Name = Translation.CategoryMostPopular,
        Number = "",
        Url = "/extensions/popular",
        PId = "0"
      });
      cats.Add(new Category
      {
        Id = "-6",
        Name = Translation.CategoryMostRated,
        Number = "",
        Url = "/extensions/most-rated",
        PId = "0"
      });
      cats.Add(new Category
      {
        Id = "-7",
        Name = Translation.CategoryTopRated,
        Number = "",
        Url = "/extensions/top-rated",
        PId = "0"
      });
      cats.Add(new Category
      {
        Id = "-8",
        Name = Translation.CategoryMostReviewed,
        Number = "",
        Url = "/extensions/most-reviewed",
        PId = "0"
      });
    }

    /// <summary>
    /// Parses the current "Directory Tree" navigation:
    /// &lt;ul class="mp-directory-tree" data-level="n"&gt; with one
    /// &lt;a class="mp-repository-nav-link" href="/extensions/..."&gt; per entry.
    /// </summary>
    private int ParseCategoryTree(string site)
    {
      Match navStart = Regex.Match(site, "<nav[^>]*class=\"mp-directory-nav\"", RegexOptions.Singleline);
      string nav = site;
      if (navStart.Success)
      {
        int navEnd = site.IndexOf("</nav>", navStart.Index, StringComparison.OrdinalIgnoreCase);
        nav = navEnd > navStart.Index
          ? site.Substring(navStart.Index, navEnd - navStart.Index)
          : site.Substring(navStart.Index);
      }

      // Attribute order differs between entries, so match the tag as a whole and
      // decide in code instead of relying on class-before-href. The nesting is
      // tracked with a stack: after a sub tree closes there is no tag that
      // restores the previous level, so data-level alone is not enough.
      Regex token = new Regex(
        "<ul(?<utag>[^>]*)>|</ul>|<a\\b(?<tag>[^>]*)>(?<body>.*?)</a>",
        RegexOptions.Singleline);

      Dictionary<int, string> lastIdAtLevel = new Dictionary<int, string>();
      List<int> levels = new List<int>();
      int index = 0;

      foreach (Match match in token.Matches(nav))
      {
        if (match.Groups["utag"].Success)
        {
          Match declared = Regex.Match(match.Groups["utag"].Value, "data-level=\"(?<level>[0-9]+)\"");
          if (declared.Success)
          {
            levels.Add(int.Parse(declared.Groups["level"].Value));
          }
          else
          {
            levels.Add(levels.Count == 0 ? 0 : levels[levels.Count - 1] + 1);
          }
          continue;
        }
        if (match.Value == "</ul>")
        {
          if (levels.Count > 0)
          {
            levels.RemoveAt(levels.Count - 1);
          }
          continue;
        }

        int currentLevel = levels.Count == 0 ? 0 : levels[levels.Count - 1];

        string tag = match.Groups["tag"].Value;
        if (tag.IndexOf("mp-repository-nav-link", StringComparison.Ordinal) < 0)
        {
          continue;
        }

        Match href = Regex.Match(tag, "href=\"(?<url>[^\"]+)\"");
        Match label = Regex.Match(match.Groups["body"].Value,
          "<span[^>]*class=\"mp-repository-nav-label\"[^>]*>(?<name>.*?)</span>", RegexOptions.Singleline);
        if (!href.Success || !label.Success)
        {
          continue;
        }

        string url = HttpUtility.HtmlDecode(href.Groups["url"].Value);
        string name = HtmlText(label.Groups["name"].Value);
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(name))
        {
          continue;
        }
        // The root link ("Directory") and the repository overview links are not
        // categories; the overview links are added by AddQuickLinks().
        if (url == "/extensions" || IsOverviewLink(url))
        {
          continue;
        }

        string id = "c" + index++;
        string parent = "0";
        if (currentLevel > 0)
        {
          string parentId;
          if (lastIdAtLevel.TryGetValue(currentLevel - 1, out parentId))
          {
            parent = parentId;
          }
        }

        cats.Add(new Category
        {
          Id = id,
          Name = GetCategoryTranslation(name),
          Number = "",
          Url = url,
          PId = parent
        });
        lastIdAtLevel[currentLevel] = id;
      }

      return cats.Count;
    }

    private int ParseCategoryTreeLegacy(string site)
    {
      MatchCollection matches = Regex.Matches(site, @"dTree\('(.+?)</script>", RegexOptions.Singleline);
      if (matches.Count == 0)
      {
        return 0;
      }

      int before = cats.Count;
      Regex entry = new Regex(@".add.(?<id>.+?),(?<pid>.+?),'(?<name>.+?)','(?<url>.+?)','', '',fpath\);");
      foreach (Match match in entry.Matches(matches[0].Groups[1].Value))
      {
        cats.Add(new Category
        {
          Id = match.Groups["id"].Value,
          Name = GetCategoryTranslation(match.Groups["name"].Value.Replace("&amp;", "&").Trim()),
          Number = "",
          Url = match.Groups["url"].Value,
          PId = match.Groups["pid"].Value
        });
      }

      return cats.Count - before;
    }

    private string GetCategoryTranslation(string originalName)
    {
      string before = originalName;
      string translation = string.Empty;

      // try to find a corresponding translation field
      foreach (var c in new char[] { ' ', '-', '_', '&', '/', '\\' })
      {
        before = before.Replace(c.ToString(), string.Empty);
      }

      before = string.Format("Category{0}", before);
      translation = Translation.GetByName(before);

      if (translation == before)
        translation = originalName;

      return translation;
    }

    public bool LoadItems(Category category)
    {
      string url = category.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase)
        ? category.Url
        : SiteBase + category.Url;

      string site = Download(url);
      if (site == null)
      {
        return false;
      }

      category.SiteItems.Clear();

      int parsed = ParseItemsCurrent(site, category);
      if (parsed == 0)
      {
        parsed = ParseItemsLegacy(site, category);
      }

      Log.Info("[MPEI] {0}: {1} entries from {2}", category.Name, parsed, url);
      return true;
    }

    /// <summary>
    /// Current listing markup: one &lt;div class="listing-summary ..."&gt; per entry
    /// with an &lt;h2&gt; headline, a compact description, version/status tags and
    /// a "Hits" field row.
    /// </summary>
    private int ParseItemsCurrent(string site, Category category)
    {
      const string Marker = "<div class=\"listing-summary";
      List<int> starts = new List<int>();
      int position = site.IndexOf(Marker, StringComparison.Ordinal);
      while (position >= 0)
      {
        starts.Add(position);
        position = site.IndexOf(Marker, position + Marker.Length, StringComparison.Ordinal);
      }

      for (int i = 0; i < starts.Count; i++)
      {
        int end = i + 1 < starts.Count ? starts[i + 1] : Math.Min(site.Length, starts[i] + 20000);
        string block = site.Substring(starts[i], end - starts[i]);

        Match head = Regex.Match(block,
          "<h2>\\s*<a href=\"(?<url>[^\"]+)\"[^>]*>\\s*(?:<span itemprop=\"name\">)?(?<name>.*?)(?:</span>)?\\s*</a>",
          RegexOptions.Singleline);
        if (!head.Success)
        {
          continue;
        }

        SiteItems item = new SiteItems();
        item.Url = HttpUtility.HtmlDecode(head.Groups["url"].Value);
        item.Name = HtmlText(head.Groups["name"].Value);

        Match description = Regex.Match(block, "<div class=\"compact-description\">(?<desc>.*?)</div>", RegexOptions.Singleline);
        item.Descriptions = MediaPortal.Util.Utils.stripHTMLtags(HttpUtility.HtmlDecode(description.Groups["desc"].Value));

        Match thumbnail = Regex.Match(block, "<div class=\"compact-thumbnail\">.*?<img[^>]*src=\"(?<img>[^\"]+)\"", RegexOptions.Singleline);
        item.LogoUrl = thumbnail.Success ? thumbnail.Groups["img"].Value : string.Empty;

        item.Version = FieldAfterCaption(block, "Version", "compact-caption");
        item.Status = FieldAfterCaption(block, "Status", "compact-caption");

        Match updated = Regex.Match(block, "<time datetime=\"(?<date>[^\"]+)\"", RegexOptions.Singleline);
        item.DateUpdated = updated.Success ? updated.Groups["date"].Value : string.Empty;

        item.Hits = OutputAfterCaption(block, "Hits");
        item.Votes = OutputAfterCaption(block, "Votes");
        item.Downloads = OutputAfterCaption(block, "Downloads");

        MatchCollection stars = Regex.Matches(block, "star_(?<value>[0-9]+)\\.png");
        int rating = 0;
        foreach (Match star in stars)
        {
          int value = int.Parse(star.Groups["value"].Value);
          if (value == 10) rating += 2;
          else if (value == 5) rating += 1;
        }
        item.Rating = rating.ToString();

        item.EditorPick = block.IndexOf("<sup class=\"featured\">", StringComparison.Ordinal) >= 0;
        item.Popular = block.IndexOf("class=\"listing-summary", StringComparison.Ordinal) >= 0 &&
                       Regex.IsMatch(block, "class=\"listing-summary[^\"]*\\bpopular\\b");
        item.JustAdded = block.IndexOf("<sup class=\"new\">", StringComparison.Ordinal) >= 0;
        item.CompatibleVersions = ParseCompatibleVersions(block);

        category.SiteItems.Add(item);
      }

      return category.SiteItems.Count;
    }

    private int ParseItemsLegacy(string site, Category category)
    {
      Regex blocks = new Regex("<div class=\"listing-summary(.*?)</div></div></div>", RegexOptions.Singleline);
      foreach (Match match in blocks.Matches(site))
      {
        string item = match.Groups[0].Value;
        Match found = Regex.Match(item,
          "<h3><a href=\"(?<url>[^\"]+)\">(?<name>[^<]+)</a>.+?</h3>(?<rating>.+?)<span class=\"reviews\">(?:.+?<span class=\"website\">(?:<img src=\"[^\"]+\" alt=\"MediaPortal (?<compatability>[^\"]+)\"[^>]+>(?:&nbsp;)?)*</span>)?.*?<p style=\"margin:0;\">(?:<a.+?</a>)?\\s*(?<desc>.+?)</p>.*?<div class=\"fields\">.*?<span class=\"caption\">Hits:</span><span class=\"output\">(?<hits>[^<]+)</span>.*?<span class=\"caption\">Votes:</span><span class=\"output\">(?<votes>[^<]+)</span>.*?<div class=\"fieldRow\"><span class=\"caption\">Date Added:</span><span class=\"output\">(?<date_added>[^<]+)</span>.*?<span class=\"caption\">Last Update:</span><span class=\"output\">(?<date_update>[^<]+)</span>.*?<span class=\"caption\">Version:</span><span class=\"output\">(?<version>[^<]+)</span>.*?<span class=\"caption\">Status:</span><span class=\"output\">(?<status>[^<]+)</span>",
          RegexOptions.Singleline);
        if (!found.Success)
        {
          continue;
        }

        SiteItems items = new SiteItems
        {
          Url = found.Groups["url"].Value,
          Name = HttpUtility.HtmlDecode(found.Groups["name"].Value),
          Descriptions = MediaPortal.Util.Utils.stripHTMLtags(HttpUtility.HtmlDecode(found.Groups["desc"].Value)),
          Hits = found.Groups["hits"].Value,
          Votes = found.Groups["votes"].Value,
          DateAdded = found.Groups["date_added"].Value,
          DateUpdated = found.Groups["date_update"].Value,
          Version = found.Groups["version"].Value,
          Status = found.Groups["status"].Value,
          LogoUrl = Regex.Match(item, "<p.*?src=\"(?<img>.*?)\"", RegexOptions.Singleline).Groups["img"].Value,
          EditorPick = found.Value.Contains("status_editorpick.png"),
          Popular = found.Value.Contains("status_popular.png"),
          JustAdded = found.Value.Contains("status_new.png")
        };

        CaptureCollection compVersions = found.Groups["compatability"].Captures;
        if (compVersions.Count > 0)
          items.CompatibleVersions = compVersions.Cast<Capture>().Select(c => c.Value).Aggregate((c, n) => c + ", " + n);

        var ratings = HttpUtility.HtmlDecode(found.Groups["rating"].Value).Split(new char[] { ' ' });
        items.Rating = ((ratings.Count(r => r.Contains("star_10.png")) * 2) + ratings.Count(r => r.Contains("star_05.png"))).ToString();

        category.SiteItems.Add(items);
      }

      return category.SiteItems.Count;
    }

    private static string FieldAfterCaption(string block, string caption, string captionClass)
    {
      Match match = Regex.Match(block,
        "<span class=\"" + captionClass + "\">" + Regex.Escape(caption) + "</span>(?<value>[^<]*)",
        RegexOptions.Singleline);
      return match.Success ? HtmlText(match.Groups["value"].Value) : string.Empty;
    }

    private static string OutputAfterCaption(string block, string caption)
    {
      Match match = Regex.Match(block,
        "<span class=\"caption\">" + Regex.Escape(caption) + "</span>\\s*<span class=\"output\">(?<value>[^<]*)</span>",
        RegexOptions.Singleline);
      return match.Success ? HtmlText(match.Groups["value"].Value) : string.Empty;
    }

    private static string ParseCompatibleVersions(string block)
    {
      return SiteItems.ParseCompatibleVersions(block);
    }

    private static string HtmlText(string value)
    {
      string text = Regex.Replace(value, "<[^>]+>", string.Empty);
      return HttpUtility.HtmlDecode(text).Trim();
    }

    /// <summary>
    /// WebClient has no request timeout, so a stalled host would block the
    /// calling thread for the full TCP timeout.
    /// </summary>
    internal static string Download(string url)
    {
      try
      {
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
        request.Timeout = RequestTimeoutMilliseconds;
        request.ReadWriteTimeout = RequestTimeoutMilliseconds;
        request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        request.UserAgent = "MPEIPlugin/1.6 (+https://github.com/Mediaportal-Plugin-Team/mpei-plugin)";
        request.AllowAutoRedirect = true;

        using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
        using (Stream stream = response.GetResponseStream())
        {
          if (stream == null)
          {
            return null;
          }
          using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
          {
            return reader.ReadToEnd();
          }
        }
      }
      catch (Exception error)
      {
        Log.Error("[MPEI] Error loading '{0}': {1}", url, error.Message);
        return null;
      }
    }

    public List<Category> GetCats(string pid)
    {
      List<Category> list = new List<Category>();
      foreach (Category category in cats)
      {
        if (category.PId == pid)
          list.Add(category);
      }
      return list;
    }

    public Category GetCat(string id)
    {
      foreach (Category category in cats)
      {
        if (category.Id == id)
          return category;
      }
      return null;
    }
  }
}
