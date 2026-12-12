using System;

namespace MPEIPlugin
{
    // Minimal stand-in for the plugin's translation helper so the site parsers
    // can be compiled and exercised without the whole plugin.
    public static class Translation
    {
        public static string CategoryNew = "Recently Added";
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
