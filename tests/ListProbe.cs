using System;
using System.Linq;
using MPEIPlugin.MPSite;

internal static class ListProbe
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
            int feat = cat.SiteItems.Count(i => i.EditorPick);
            int fresh = cat.SiteItems.Count(i => i.JustAdded);
            int withHits = cat.SiteItems.Count(i => !string.IsNullOrEmpty(i.Hits));
            int withVer = cat.SiteItems.Count(i => !string.IsNullOrEmpty(i.Version));
            int withLogo = cat.SiteItems.Count(i => !string.IsNullOrEmpty(i.LogoUrl));
            int withCompat = cat.SiteItems.Count(i => !string.IsNullOrEmpty(i.CompatibleVersions));
            Console.WriteLine(string.Format("{0,-38} ok={1,-5} items={2,-3} featured={3,-3} new={4,-2} hits={5,-3} version={6,-3} logo={7,-3} compat={8}",
                url, ok, cat.SiteItems.Count, feat, fresh, withHits, withVer, withLogo, withCompat));
            SiteItems first = cat.SiteItems.FirstOrDefault();
            if (first != null)
            {
                Console.WriteLine("      e.g. " + first.Name + " | v" + first.Version + " | hits=" + first.Hits + " | rating=" + first.Rating + " | compat=" + first.CompatibleVersions);
            }
        }
    }
}
