using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using MediaPortal.GUI.Library;

namespace MPEIPlugin.MPSite
{
  /// <summary>
  /// Name index over the online repository.
  ///
  /// Installed packages only carry what is written in their own manifest, so
  /// hits, rating, votes, compatibility and the "New"/"Featured" badges are
  /// missing as soon as an extension is installed locally. Those values only
  /// exist on the site, therefore the directory (/extensions/all) is crawled
  /// once, keyed by a normalised name, and the entries are matched against the
  /// installed package name.
  ///
  /// The crawl runs on a background thread and is cached for <see
  /// cref="CacheHours"/> hours, so opening the list never blocks on the
  /// network.
  /// </summary>
  public class RepoIndex
  {
    private const string AllUrl = "/extensions/all";
    private const int PageSize = 20;
    private const int MaxPages = 40;
    private const int CacheHours = 24;
    private const string CacheHeader = "MPEI-RepoIndex-2";

    private readonly object sync = new object();
    private readonly string cacheFile;
    private readonly MPSiteUtil site = new MPSiteUtil();

    private Dictionary<string, SiteItems> entries = new Dictionary<string, SiteItems>(StringComparer.Ordinal);
    private Dictionary<string, SiteItems> compactEntries = new Dictionary<string, SiteItems>(StringComparer.Ordinal);
    private bool loading;
    private bool ready;
    private int generation;
    private string error = string.Empty;

    public RepoIndex()
      : this(null)
    {
    }

    /// <param name="cacheFile">
    /// File used to keep the index between sessions. Pass null to work without
    /// a cache (used by the probes).
    /// </param>
    public RepoIndex(string cacheFile)
    {
      this.cacheFile = cacheFile;
    }

    /// <summary>True as soon as a cache read or a completed crawl is available.</summary>
    public bool Ready
    {
      get { lock (sync) { return ready; } }
    }

    public bool Loading
    {
      get { lock (sync) { return loading; } }
    }

    /// <summary>Incremented whenever the index is replaced; lets the GUI refresh.</summary>
    public int Generation
    {
      get { lock (sync) { return generation; } }
    }

    public int Count
    {
      get { lock (sync) { return entries.Count; } }
    }

    public string Error
    {
      get { lock (sync) { return error; } }
    }

    public void StartLoad()
    {
      lock (sync)
      {
        if (loading || ready)
        {
          return;
        }
        loading = true;
      }

      Thread worker = new Thread(LoadWorker);
      worker.IsBackground = true;
      worker.Name = "MPEI-repoindex";
      worker.Start();
    }

    private void LoadWorker()
    {
      try
      {
        Dictionary<string, SiteItems> cached = ReadCache();
        if (cached != null && cached.Count > 0)
        {
          Swap(cached);
          Log.Info("[MPEI] Repository index from cache: {0} entries", cached.Count);
        }

        Dictionary<string, SiteItems> fresh = BuildIndex();
        if (fresh.Count > 0)
        {
          Swap(fresh);
          WriteCache(fresh);
          Log.Info("[MPEI] Repository index loaded: {0} entries", fresh.Count);
        }
        else if (cached == null || cached.Count == 0)
        {
          lock (sync) { error = "no entries"; }
          Log.Warn("[MPEI] Repository index empty - /extensions/all delivered no entries");
        }
      }
      catch (Exception exception)
      {
        lock (sync) { error = exception.Message; }
        Log.Error("[MPEI] Repository index failed: {0}", exception.Message);
      }
      finally
      {
        lock (sync) { loading = false; }
      }
    }

    private void Swap(Dictionary<string, SiteItems> fresh)
    {
      lock (sync)
      {
        Dictionary<string, SiteItems> compact = new Dictionary<string, SiteItems>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, SiteItems> pair in fresh)
        {
          string key = Compact(pair.Key);
          if (key.Length > 0 && !compact.ContainsKey(key))
          {
            compact.Add(key, pair.Value);
          }
        }

        entries = fresh;
        compactEntries = compact;
        generation++;
        ready = true;
      }
    }

    private Dictionary<string, SiteItems> BuildIndex()
    {
      Dictionary<string, SiteItems> result = new Dictionary<string, SiteItems>(StringComparer.Ordinal);

      for (int page = 0; page < MaxPages; page++)
      {
        Category category = new Category
        {
          Id = "repoindex",
          Name = "Repository",
          Url = AllUrl + "?start=" + (page * PageSize).ToString(CultureInfo.InvariantCulture),
          PId = "0"
        };

        if (!site.LoadItems(category) || category.SiteItems.Count == 0)
        {
          break;
        }

        foreach (SiteItems item in category.SiteItems)
        {
          string key = Normalize(item.Name);
          if (key.Length == 0 || result.ContainsKey(key))
          {
            continue;
          }
          result.Add(key, item);
        }

        if (category.SiteItems.Count < PageSize)
        {
          break;
        }
        // Be polite to the repository; the crawl happens in the background.
        Thread.Sleep(150);
      }

      return result;
    }

    /// <summary>
    /// Looks an installed extension up by its package name. The site spells
    /// names differently from the manifests ("WorldWeather" vs. "World
    /// Weather", "TITANIUS" vs. "Titanius"), so four passes are tried: exact,
    /// spaceless, then the shortest prefix on either side - the spaceless
    /// prefix only for names of at least six characters, otherwise "Titan"
    /// would end up on "Titan Extended".
    /// </summary>
    public bool TryGet(string name, out SiteItems found)
    {
      found = null;
      string key = Normalize(name);
      if (key.Length == 0)
      {
        return false;
      }
      string compactKey = Compact(key);

      lock (sync)
      {
        SiteItems exact;
        if (entries.TryGetValue(key, out exact))
        {
          found = exact;
          return true;
        }
        if (compactKey.Length > 0 && compactEntries.TryGetValue(compactKey, out exact))
        {
          found = exact;
          return true;
        }

        string bestKey = null;
        string bestCompactKey = null;
        foreach (KeyValuePair<string, SiteItems> pair in entries)
        {
          string candidate = pair.Key;
          if (candidate.StartsWith(key + " ", StringComparison.Ordinal) &&
              IsDecoration(candidate.Substring(key.Length + 1)))
          {
            if (bestKey == null || candidate.Length < bestKey.Length)
            {
              bestKey = candidate;
              found = pair.Value;
            }
            continue;
          }
          if (key.StartsWith(candidate + " ", StringComparison.Ordinal) &&
              IsDecoration(key.Substring(candidate.Length + 1)))
          {
            if (bestKey == null || candidate.Length < bestKey.Length)
            {
              bestKey = candidate;
              found = pair.Value;
            }
            continue;
          }

          if (compactKey.Length < 6)
          {
            continue;
          }
          string candidateCompact = Compact(candidate);
          if (candidateCompact.Length == 0)
          {
            continue;
          }
          if (!IsPluralOf(candidateCompact, compactKey) && !IsPluralOf(compactKey, candidateCompact))
          {
            continue;
          }
          if (bestCompactKey == null || candidateCompact.Length < bestCompactKey.Length)
          {
            bestCompactKey = candidateCompact;
            found = pair.Value;
          }
        }
        return found != null;
      }
    }

    private static string Compact(string normalizedKey)
    {
      return normalizedKey.Replace(" ", string.Empty);
    }

    /// <summary>
    /// True when <paramref name="longer"/> is just the plural of <paramref
    /// name="shorter"/> ("Bing Images" / "BingImage"). Only a trailing "s" or
    /// "es" is accepted - otherwise "YouTube" would land on "Youtube.Fm".
    /// </summary>
    private static bool IsPluralOf(string longer, string shorter)
    {
      if (longer.Length <= shorter.Length || !longer.StartsWith(shorter, StringComparison.Ordinal))
      {
        return false;
      }
      string rest = longer.Substring(shorter.Length);
      return rest == "s" || rest == "es";
    }

    /// <summary>
    /// Decides whether the words a repository name adds to the installed name
    /// are decoration ("ShowTimes <b>Plugin Suite V3</b>", "Extensions
    /// <b>1.6.0</b>") and not another product ("Youtube<b>.Fm</b>",
    /// "Titan <b>Extended</b>").
    /// </summary>
    private static bool IsDecoration(string remainder)
    {
      if (string.IsNullOrEmpty(remainder))
      {
        return false;
      }

      string[] allowed = new string[]
      {
        "plugin", "plugins", "suite", "skin", "skins", "extension", "extensions",
        "mp", "mp1", "mp2", "hd", "v"
      };

      foreach (string token in remainder.Split(' '))
      {
        if (token.Length == 0)
        {
          continue;
        }
        if (IsNumberToken(token))
        {
          continue;
        }

        bool known = false;
        foreach (string name in allowed)
        {
          if (token == name)
          {
            known = true;
            break;
          }
        }
        if (!known)
        {
          return false;
        }
      }
      return true;
    }

    /// <summary>True for "1", "39", "1.39", "1-39", "v3", "mp1".</summary>
    private static bool IsNumberToken(string token)
    {
      string value = token.StartsWith("v", StringComparison.Ordinal) ? token.Substring(1) : token;
      if (value.Length == 0)
      {
        return false;
      }
      foreach (char c in value)
      {
        if (!char.IsDigit(c) && c != '.' && c != '-')
        {
          return false;
        }
      }
      return true;
    }

    /// <summary>
    /// Lower case, accents removed, everything that is not a letter or digit
    /// collapsed into single spaces.
    /// </summary>
    internal static string Normalize(string name)
    {
      if (string.IsNullOrEmpty(name))
      {
        return string.Empty;
      }

      StringBuilder text = new StringBuilder(name.Length);
      foreach (char c in name.Normalize(NormalizationForm.FormD))
      {
        if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
        {
          continue;
        }
        text.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
      }

      return Regex.Replace(text.ToString(), "\\s+", " ").Trim();
    }

    private static string Escape(string value)
    {
      return (value ?? string.Empty).Replace('|', '/').Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    }

    private void WriteCache(Dictionary<string, SiteItems> data)
    {
      if (string.IsNullOrEmpty(cacheFile))
      {
        return;
      }

      try
      {
        StringBuilder text = new StringBuilder();
        text.AppendLine(CacheHeader);
        foreach (KeyValuePair<string, SiteItems> pair in data)
        {
          SiteItems item = pair.Value;
          text.Append(Escape(pair.Key)).Append('|')
            .Append(Escape(item.Name)).Append('|')
            .Append(Escape(item.Url)).Append('|')
            .Append(Escape(item.Hits)).Append('|')
            .Append(Escape(item.Rating)).Append('|')
            .Append(Escape(item.Votes)).Append('|')
            .Append(Escape(item.Downloads)).Append('|')
            .Append(Escape(item.CompatibleVersions)).Append('|')
            .Append(Escape(item.DateAdded)).Append('|')
            .Append(Escape(item.DateUpdated)).Append('|')
            .Append(Escape(item.Version)).Append('|')
            .Append(Escape(item.Status)).Append('|')
            .Append(Escape(item.FileUrl)).Append('|')
            .Append(Escape(item.File)).Append('|')
            .Append(item.EditorPick ? '1' : '0')
            .Append(item.JustAdded ? '1' : '0')
            .Append(item.Popular ? '1' : '0')
            .Append('|').Append(Escape(item.Descriptions))
            .AppendLine();
        }

        string folder = Path.GetDirectoryName(cacheFile);
        if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
        {
          Directory.CreateDirectory(folder);
        }
        File.WriteAllText(cacheFile, text.ToString(), Encoding.UTF8);
      }
      catch (Exception exception)
      {
        Log.Error("[MPEI] Unable to write repository index cache: {0}", exception.Message);
      }
    }

    private Dictionary<string, SiteItems> ReadCache()
    {
      if (string.IsNullOrEmpty(cacheFile) || !File.Exists(cacheFile))
      {
        return null;
      }

      try
      {
        if (File.GetLastWriteTimeUtc(cacheFile) < DateTime.UtcNow.AddHours(-CacheHours))
        {
          return null;
        }

        string[] lines = File.ReadAllLines(cacheFile, Encoding.UTF8);
        if (lines.Length < 2 || !lines[0].StartsWith(CacheHeader, StringComparison.Ordinal))
        {
          return null;
        }

        Dictionary<string, SiteItems> result = new Dictionary<string, SiteItems>(StringComparer.Ordinal);
        for (int i = 1; i < lines.Length; i++)
        {
          string[] fields = lines[i].Split('|');
          if (fields.Length < 15 || fields[0].Length == 0)
          {
            continue;
          }

          SiteItems item = new SiteItems
          {
            Name = fields[1],
            Url = fields[2],
            Hits = fields[3],
            Rating = fields[4],
            Votes = fields[5],
            Downloads = fields[6],
            CompatibleVersions = fields[7],
            DateAdded = fields[8],
            DateUpdated = fields[9],
            Version = fields[10],
            Status = fields[11],
            FileUrl = fields[12],
            File = fields[13],
            EditorPick = fields[14].Length > 0 && fields[14][0] == '1',
            JustAdded = fields[14].Length > 1 && fields[14][1] == '1',
            Popular = fields[14].Length > 2 && fields[14][2] == '1',
            Descriptions = fields.Length > 15 ? fields[15] : string.Empty
          };
          result[fields[0]] = item;
        }

        return result.Count > 0 ? result : null;
      }
      catch (Exception exception)
      {
        Log.Error("[MPEI] Unable to read repository index cache: {0}", exception.Message);
        return null;
      }
    }
  }
}
