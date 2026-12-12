using System;
using System.Linq;
using MPEIPlugin.MPSite;

namespace MPEIPlugin
{
    // Minimal stand-in for the plugin's translation helper.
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

internal static class CompatProbe
{
    private static void Main()
    {
        MPSiteUtil site = new MPSiteUtil();
        site.LoadCatTree();

        string[] lists = new string[]
        {
            "/extensions/new", "/extensions/updated", "/extensions/most-installed",
            "/extensions/popular", "/extensions/most-rated", "/extensions/top-rated",
            "/extensions/most-reviewed", "/extensions/plugins/news-a-info"
        };

        foreach (string url in lists)
        {
            Category cat = new Category { Id = "probe", Name = url, Url = url, PId = "0" };
            bool ok = site.LoadItems(cat);
            int compat = cat.SiteItems.Count(i => !string.IsNullOrEmpty(i.CompatibleVersions));
            int feat = cat.SiteItems.Count(i => i.EditorPick);
            int fresh = cat.SiteItems.Count(i => i.JustAdded);
            int hits = cat.SiteItems.Count(i => !string.IsNullOrEmpty(i.Hits));
            Console.WriteLine(string.Format("{0,-34} ok={1,-5} items={2,-3} featured={3,-3} new={4,-2} hits={5,-3} compat={6}",
                url, ok, cat.SiteItems.Count, feat, fresh, hits, compat));
            SiteItems sample = cat.SiteItems.FirstOrDefault(i => !string.IsNullOrEmpty(i.CompatibleVersions));
            if (sample != null)
            {
                Console.WriteLine("      compat e.g. " + sample.Name + " -> " + sample.CompatibleVersions);
            }
        }

        // Detail page of a plugin with a documented compatibility list.
        Category detailCat = new Category { Id = "p", Name = "upd", Url = "/extensions/updated", PId = "0" };
        site.LoadItems(detailCat);
        SiteItems detail = detailCat.SiteItems.FirstOrDefault(i => i.Name != null && i.Name.IndexOf("IPTV", StringComparison.OrdinalIgnoreCase) >= 0)
                           ?? detailCat.SiteItems.FirstOrDefault();
        if (detail != null)
        {
            Console.WriteLine();
            Console.WriteLine("detail LoadInfo: " + detail.LoadInfo());
            Console.WriteLine("  name=" + detail.Name + "  author=" + detail.Author + "  version=" + detail.Version);
            Console.WriteLine("  hits=" + detail.Hits + "  downloads=" + detail.Downloads + "  rating=" + detail.Rating + "  votes=" + detail.Votes);
            Console.WriteLine("  compat(list)=" + detail.CompatibleVersions);
            Console.WriteLine("  file=" + detail.File);
            Console.WriteLine("  fileurl=" + detail.FileUrl);
            Console.WriteLine("  images=" + detail.Images.Count);
        }
    }
}
