using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Web;
using MediaPortal.GUI.Library;

namespace MPEIPlugin.MPSite
{
  public class SiteItems
  {
    private const string SiteBase = "https://www.team-mediaportal.com";

    public SiteItems()
    {
      Images = new List<string>();
    }

    public string Name { get; set; }
    public string Descriptions { get; set; }
    public string Hits { get; set; }
    public string Url { get; set; }
    public string DateAdded { get; set; }
    public string DateUpdated { get; set; }
    public string Rating { get; set; }
    public string Votes { get; set; }
    public string Status { get; set; }
    public string LogoUrl { get; set; }
    public string Author { get; set; }
    public string Downloads { get; set; }
    public string FileUrl { get; set; }
    public string Version { get; set; }
    public string File { get; set; }
    public List<string> Images { get; set; }
    public bool EditorPick { get; set; }
    public bool JustAdded { get; set; }
    public bool Popular { get; set; }
    public string CompatibleVersions { get; set; }

    public bool LoadInfo()
    {
      if (string.IsNullOrEmpty(Url))
        return false;

      string site = Url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? Url : SiteBase + Url;
      string html = MPSiteUtil.Download(site);
      if (html == null)
      {
        return false;
      }

      LoadInfoCurrent(html);
      if (string.IsNullOrEmpty(FileUrl))
      {
        LoadInfoLegacy(html);
      }

      if (LogoUrl != null)
      {
        LogoUrl = LogoUrl.Replace("/s/", "/m/");
      }

      return true;
    }

    /// <summary>
    /// Current repository detail page ("modern" container): a definition list
    /// with Version, Status, Last Update, Date Added and Submitted By, a lead
    /// paragraph, numeric views/votes and a release card that carries the
    /// direct download link, file name and SHA-256.
    /// </summary>
    private void LoadInfoCurrent(string html)
    {
      Match field = Regex.Match(html, "<dt>Submitted By</dt>\\s*<dd>(?:<a[^>]*>)?(?<value>[^<]+)", RegexOptions.Singleline);
      if (field.Success)
      {
        Author = HtmlText(field.Groups["value"].Value);
      }

      field = Regex.Match(html, "<dt>Version</dt>\\s*<dd>(?<value>[^<]+)", RegexOptions.Singleline);
      if (field.Success)
      {
        Version = HtmlText(field.Groups["value"].Value);
      }

      field = Regex.Match(html, "<dt>Status</dt>\\s*<dd>(?<value>[^<]+)", RegexOptions.Singleline);
      if (field.Success)
      {
        Status = HtmlText(field.Groups["value"].Value);
      }

      field = Regex.Match(html, "<dt>Last Update</dt>\\s*<dd>\\s*<time datetime=\"(?<value>[^\"]+)\"", RegexOptions.Singleline);
      if (field.Success)
      {
        DateUpdated = field.Groups["value"].Value;
      }

      field = Regex.Match(html, "<dt>Date Added</dt>\\s*<dd>\\s*<time datetime=\"(?<value>[^\"]+)\"", RegexOptions.Singleline);
      if (field.Success)
      {
        DateAdded = field.Groups["value"].Value;
      }

      field = Regex.Match(html, "<strong>(?<value>[0-9.,]+)</strong>\\s*<span>views</span>", RegexOptions.Singleline);
      if (field.Success)
      {
        Hits = field.Groups["value"].Value;
      }

      field = Regex.Match(html, "<strong>(?<rating>[0-9.]+)</strong>\\s*<span>(?<votes>[0-9]+) votes", RegexOptions.Singleline);
      if (field.Success)
      {
        Votes = field.Groups["votes"].Value;
        // The site rates 0-5, the plugin's dialect uses a 0-10 star scale.
        double rating;
        if (double.TryParse(field.Groups["rating"].Value, System.Globalization.NumberStyles.Float,
              System.Globalization.CultureInfo.InvariantCulture, out rating))
        {
          Rating = Math.Round(rating * 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
      }

      field = Regex.Match(html, "<p class=\"modern-lead\">(?<value>.*?)</p>", RegexOptions.Singleline);
      if (field.Success)
      {
        Descriptions = MediaPortal.Util.Utils.stripHTMLtags(HttpUtility.HtmlDecode(field.Groups["value"].Value));
      }

      field = Regex.Match(html, "<a[^>]*class=\"repo-release-download\"[^>]*href=\"(?<value>[^\"]+)\"", RegexOptions.Singleline);
      if (field.Success)
      {
        FileUrl = HttpUtility.HtmlDecode(field.Groups["value"].Value);
      }

      field = Regex.Match(html, "<small class=\"repo-release-file\">(?<value>[^<]*)</small>", RegexOptions.Singleline);
      if (field.Success)
      {
        string file = HtmlText(field.Groups["value"].Value);
        int separator = file.IndexOf('·');
        File = (separator > 0 ? file.Substring(0, separator) : file).Trim();
      }

      field = Regex.Match(html, "<a[^>]*class=\"modern-product-image\"[^>]*>\\s*<img[^>]*src=\"(?<value>[^\"]+)\"", RegexOptions.Singleline);
      if (field.Success && string.IsNullOrEmpty(LogoUrl))
      {
        LogoUrl = field.Groups["value"].Value;
      }

      Images.Clear();
      foreach (Match image in Regex.Matches(html, "<a[^>]*href=\"(?<value>[^\"]+)\"[^>]*data-modern-thumb", RegexOptions.Singleline))
      {
        Images.Add(HttpUtility.HtmlDecode(image.Groups["value"].Value));
      }

      CompatibleVersions = ParseCompatibleVersions(html);
    }

    private void LoadInfoLegacy(string html)
    {
      if (string.IsNullOrEmpty(Author))
      {
        Author = Regex.Match(html, "<div class=\"caption\">Author[^<]+</div><div class=\"data\">(?<authors>[^<]+)</div>", RegexOptions.Singleline).Groups["authors"].Value;
        if (string.IsNullOrEmpty(Author))
        {
          Author = Regex.Match(html, "Submitted By.*?\"><a.*?>(?<name>.*?)</a", RegexOptions.Singleline).Groups["name"].Value;
        }
      }
      if (string.IsNullOrEmpty(Version))
      {
        Version = Regex.Match(html, "<div class=\"caption\">Version</div><div class=\"data\">(?<version>[^<]+)</div>", RegexOptions.Singleline).Groups["version"].Value;
      }
      if (string.IsNullOrEmpty(Downloads))
      {
        Downloads = Regex.Match(html, @"(?<downloads>\d+) Downloads.</div></div>", RegexOptions.Singleline).Groups["downloads"].Value;
      }
      if (string.IsNullOrEmpty(FileUrl))
      {
        FileUrl = Regex.Match(html, "<div class=\"data-short\"><a href=\"(?<name>.*?)\" t", RegexOptions.Singleline).Groups["name"].Value;
      }
      if (string.IsNullOrEmpty(Descriptions))
      {
        string description = Regex.Match(html, "<div class=\"listing-desc\">(?<name>.*?)</div>", RegexOptions.Singleline).Groups["name"].Value;
        Descriptions = MediaPortal.Util.Utils.stripHTMLtags(HttpUtility.HtmlDecode(description.Replace(@"</p>", "\n")));
      }
      if (string.IsNullOrEmpty(CompatibleVersions))
      {
        CompatibleVersions = ParseCompatibleVersions(html);
      }
      if (string.IsNullOrEmpty(Rating))
      {
        var ratings = Regex.Match(html, "<div class=\"rating\"><div id=\"rating-msg\">(?<ratings>.+?)<div id=\"total-votes\">", RegexOptions.Singleline).Groups["ratings"].Value.Split(new char[] { ' ' });
        Rating = ((ratings.Count(r => r.Contains("star_10.png")) * 2) + ratings.Count(r => r.Contains("star_05.png"))).ToString();
      }
      if (Images.Count == 0)
      {
        foreach (Match match in Regex.Matches(html, "<a rel=\"shadowbox.ca.\".*?href=\"(?<name>.*?)\">", RegexOptions.Singleline))
        {
          Images.Add(match.Groups[1].Value);
        }
      }
    }

    internal static string ParseCompatibleVersions(string html)
    {
      // Current markup keeps the supported MediaPortal releases in collapsible
      // blocks: <details class="compact-compatibility"> on listing pages
      // (spans read "MediaPortal 1.11.0") and
      // <details class="repo-release-compat"> on detail pages (spans read
      // "1.11.0"). Both variants are read before the old image attributes,
      // which the repository no longer renders.
      List<string> versions = new List<string>();
      MatchCollection containers = Regex.Matches(html,
        "<details[^>]*class=\"[^\"]*(?:compact-compatibility|repo-release-compat)[^\"]*\"[^>]*>(?<body>.*?)</details>",
        RegexOptions.Singleline);
      foreach (Match container in containers)
      {
        foreach (Match span in Regex.Matches(container.Groups["body"].Value,
          "<span>\\s*(?:MediaPortal\\s*)?(?<version>[0-9]+\\.[0-9]+(?:\\.[0-9]+){0,2})\\s*</span>"))
        {
          versions.Add(span.Groups["version"].Value);
        }
      }
      if (versions.Count == 0)
      {
        MatchCollection legacy = Regex.Matches(html, "title=\"MediaPortal (?<version>[0-9.]+)\"");
        if (legacy.Count == 0)
        {
          legacy = Regex.Matches(html, "alt=\"MediaPortal (?<version>[0-9.]+)\"");
        }
        versions.AddRange(legacy.Cast<Match>().Select(m => m.Groups["version"].Value));
      }

      if (versions.Count == 0)
      {
        return string.Empty;
      }
      return versions.Where(v => !string.IsNullOrEmpty(v)).Distinct()
        .Aggregate((c, n) => c + ", " + n);
    }

    private static string HtmlText(string value)
    {
      string text = Regex.Replace(value, "<[^>]+>", string.Empty);
      return HttpUtility.HtmlDecode(text).Trim();
    }

    /// <summary>
    /// The repository answers with both a legacy "filename=" and an RFC 5987
    /// "filename*=UTF-8''…" token; the legacy one only says "download", so the
    /// encoded name has to win.
    /// </summary>
    private static string FileNameFromDisposition(string header)
    {
      if (string.IsNullOrEmpty(header))
        return null;

      Match encoded = Regex.Match(header, "filename\\*\\s*=\\s*[^']*''(?<name>[^;]+)", RegexOptions.IgnoreCase);
      string name = encoded.Success
        ? Uri.UnescapeDataString(encoded.Groups["name"].Value.Trim())
        : Regex.Match(header, "filename\\s*=\\s*\"?(?<name>[^\";]+)", RegexOptions.IgnoreCase).Groups["name"].Value.Trim();

      name = Path.GetFileName(name);
      return string.IsNullOrEmpty(name) || name.IndexOf('.') < 0 ? null : name;
    }

    public void LoadFileName()
    {
      if (!string.IsNullOrEmpty(File))
        return;

      if (string.IsNullOrEmpty(FileUrl))
        return;

      if (FileUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
      {
        try
        {
          var request = (HttpWebRequest)WebRequest.Create(FileUrl);
          request.Method = "HEAD";
          request.AllowAutoRedirect = true;
          request.Timeout = 20000;

          using (var response = request.GetResponse() as HttpWebResponse)
          {
            if (response != null)
            {
              File = FileNameFromDisposition(response.GetResponseHeader("Content-Disposition"));
            }
          }
        }
        catch (Exception e)
        {
          Log.Error("[MPEI] Unable to generate filename from url: {0}", e.Message);
        }

        if (string.IsNullOrEmpty(File))
        {
          // Attachment links carry the identifier in the query string, so the
          // path alone would produce "index.php".
          string path = new Uri(FileUrl).AbsolutePath;
          string candidate = Path.GetFileName(path);
          if (!string.IsNullOrEmpty(candidate) && candidate.IndexOf('.') > 0)
          {
            File = candidate;
          }
        }
      }
      else
      {
        File = Path.GetFileName(FileUrl);
      }
    }
  }
}
