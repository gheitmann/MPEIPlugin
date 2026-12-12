using System;
using System.Linq;
using MPEIPlugin.MPSite;

namespace MPEIPlugin
{
    // Minimal stand-in for the plugin's translation helper so the parsers can
    // be exercised without the whole plugin.
    public static class Translation
    {
        public static string CategoryRecentlyAdded = "Recently Added";
        public static string CategoryRecentlyUpdated = "Recently Updated";
        public static string CategoryMostInstalled = "Most Installed";
        public static string CategoryMostPopular = "Most Popular";
        public static string CategoryMostRated = "Most Rated";
        public static string CategoryTopRated = "Top Rated";
        public static string CategoryMostReviewed = "Most Reviewed";

        public static string GetByName(string name) { return name; }
    }
}

internal static class ParserCheck
{
    private static void Main()
    {
        MPSiteUtil site = new MPSiteUtil();

        Console.WriteLine("categories: " + site.LoadCatTree());
        foreach (Category category in site.GetCats("0").Take(12))
        {
            Console.WriteLine(string.Format("  root  id={0,-4} {1,-28} {2}", category.Id, category.Name, category.Url));
        }
        Category plugins = site.GetCats("0").FirstOrDefault(c => c.Url == "/extensions/plugins");
        if (plugins != null)
        {
            foreach (Category child in site.GetCats(plugins.Id).Take(8))
            {
                Console.WriteLine(string.Format("  child id={0,-4} {1,-28} {2}", child.Id, child.Name, child.Url));
            }
        }

        Category newest = new Category { Id = "-1", Name = "new", Url = "/extensions/new", PId = "0" };
        Console.WriteLine();
        Console.WriteLine("LoadItems(/extensions/new): " + site.LoadItems(newest) + " -> " + newest.SiteItems.Count);
        foreach (SiteItems item in newest.SiteItems.Take(5))
        {
            Console.WriteLine(string.Format("  {0,-52} v{1,-6} hits={2,-7} featured={3,-5} new={4,-5} rating={5} desc={6}",
                Trim(item.Name, 50), item.Version, item.Hits, item.EditorPick, item.JustAdded, item.Rating,
                Trim(item.Descriptions, 40)));
            Console.WriteLine("      url=" + item.Url);
            Console.WriteLine("      logo=" + item.LogoUrl);
        }

        Category leaf = site.GetCats("0").SelectMany(root => site.GetCats(root.Id))
            .FirstOrDefault(c => c.Name.IndexOf("Movies", StringComparison.OrdinalIgnoreCase) >= 0);
        if (leaf != null)
        {
            Console.WriteLine();
            Console.WriteLine(string.Format("LoadItems({0} = {1}): {2} -> {3}", leaf.Name, leaf.Url,
                site.LoadItems(leaf), leaf.SiteItems.Count));
            foreach (SiteItems item in leaf.SiteItems.Take(3))
            {
                Console.WriteLine("  " + Trim(item.Name, 40) + " | v" + item.Version + " | hits=" + item.Hits);
            }
        }

        SiteItems detail = newest.SiteItems.FirstOrDefault();
        if (detail != null)
        {
            Console.WriteLine();
            Console.WriteLine("LoadInfo: " + detail.LoadInfo());
            Console.WriteLine("  name=" + detail.Name);
            Console.WriteLine("  author=" + detail.Author);
            Console.WriteLine("  version=" + detail.Version + "  status=" + detail.Status);
            Console.WriteLine("  added=" + detail.DateAdded + "  updated=" + detail.DateUpdated);
            Console.WriteLine("  hits=" + detail.Hits + "  votes=" + detail.Votes + "  rating=" + detail.Rating);
            Console.WriteLine("  file=" + detail.File);
            Console.WriteLine("  fileurl=" + detail.FileUrl);
            Console.WriteLine("  images=" + detail.Images.Count);
            Console.WriteLine("  compat=" + detail.CompatibleVersions);
            detail.LoadFileName();
            Console.WriteLine("  filename=" + detail.File);
        }
    }

    private static string Trim(string value, int length)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        value = value.Replace("\r", " ").Replace("\n", " ").Trim();
        return value.Length <= length ? value : value.Substring(0, length) + "...";
    }
}
