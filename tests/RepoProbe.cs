using System;
using System.Diagnostics;
using System.IO;
using MPEIPlugin.MPSite;

internal static class RepoProbe
{
    private static void Main(string[] args)
    {
        string cacheFile = args.Length > 0
            ? args[0]
            : Path.Combine(Path.GetTempPath(), "mpei-repoindex-probe.txt");

        Stopwatch watch = Stopwatch.StartNew();
        RepoIndex index = new RepoIndex(null);

        // Build synchronously through the public path: StartLoad + wait.
        index.StartLoad();
        while (!index.Ready && watch.ElapsedMilliseconds < 120000)
        {
            System.Threading.Thread.Sleep(100);
        }
        Console.WriteLine(string.Format("index: ready={0} entries={1} after {2} ms error='{3}'",
            index.Ready, index.Count, watch.ElapsedMilliseconds, index.Error));

        string[] names = new string[]
        {
            "Backdrop", "Backdrop (MP 1.39)", "Titanius", "TITANIUS", "Titan",
            "StreamedMP", "aMPed", "Apollo", "FanartHandler", "Fanart Handler",
            "Moving Pictures", "MP-TVSeries", "WorldWeather", "WorldWeatherLite",
            "World Weather Lite", "Extensions", "GUIWikipedia", "Wikipedia",
            "ShowTimes", "WorldClock", "PowerControl", "VolumeControl",
            "MailTip", "MediaTip", "HTPCInfo", "APOD", "BingImage", "Bing Images",
            "WorldNews", "VoiceMemo", "ScreenControl", "SleepControl",
            "WorldPlaces", "YouTube", "Doesnotexist 4711"
        };

        int found = 0;
        foreach (string name in names)
        {
            SiteItems item;
            bool hit = index.TryGet(name, out item);
            if (hit)
            {
                found++;
                Console.WriteLine(string.Format("{0,-26} -> {1,-34} hits={2,-8} rating={3,-3} votes={4,-6} compat={5,-18} new={6} featured={7}",
                    name, item.Name, item.Hits, item.Rating, item.Votes,
                    string.IsNullOrEmpty(item.CompatibleVersions) ? "-" : item.CompatibleVersions,
                    item.JustAdded, item.EditorPick));
            }
            else
            {
                Console.WriteLine(string.Format("{0,-26} -> no repository entry", name));
            }
        }
        Console.WriteLine(string.Format("matched {0} of {1} names", found, names.Length));

        // Cache round trip: write, then read through a second instance and make
        // sure the values survive.
        RepoIndex writer = new RepoIndex(cacheFile);
        writer.StartLoad();
        Stopwatch cacheWatch = Stopwatch.StartNew();
        while (!writer.Ready && cacheWatch.ElapsedMilliseconds < 180000)
        {
            System.Threading.Thread.Sleep(50);
        }
        Console.WriteLine(string.Format("cache: exists={0} bytes={1} lines={2}",
            File.Exists(cacheFile), File.Exists(cacheFile) ? new FileInfo(cacheFile).Length : 0,
            File.Exists(cacheFile) ? File.ReadAllLines(cacheFile).Length : 0));

        RepoIndex reader = new RepoIndex(cacheFile);
        reader.StartLoad();
        Stopwatch readWatch = Stopwatch.StartNew();
        while (!reader.Ready && readWatch.ElapsedMilliseconds < 10000)
        {
            System.Threading.Thread.Sleep(20);
        }
        Console.WriteLine(string.Format("cache read: ready={0} entries={1} after {2} ms",
            reader.Ready, reader.Count, readWatch.ElapsedMilliseconds));

        SiteItems cached;
        if (reader.TryGet("Backdrop", out cached))
        {
            Console.WriteLine(string.Format("cache hit Backdrop: hits={0} rating={1} compat={2} featured={3}",
                cached.Hits, cached.Rating, cached.CompatibleVersions, cached.EditorPick));
        }
        else
        {
            Console.WriteLine("cache hit Backdrop: MISSING");
        }

        Console.WriteLine("normalize: '" + RepoIndex.Normalize("Backdrop (MP 1.39)") + "' / '" +
                          RepoIndex.Normalize("MP-TVSeries") + "' / '" + RepoIndex.Normalize("  Ärger  &  Co. ") + "'");
    }
}
