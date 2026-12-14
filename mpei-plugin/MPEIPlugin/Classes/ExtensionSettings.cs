using System;
using System.Collections.Generic;
using System.Xml;
using System.IO;
using MpeCore;
using MediaPortal.Configuration;

namespace MPEIPlugin.Classes
{
  public class ExtensionSettings
  {
    public Dictionary<string, List<ExtensionSetting>> Settings { get; set; }

    public ExtensionSetting DisableSetting { get; set; }

    public ExtensionSettings()
    {
      Settings = new Dictionary<string, List<ExtensionSetting>>();
      DisableSetting = new ExtensionSetting();
    }

    public void Load(string file)
    {
      Settings.Clear();
      DisableSetting = new ExtensionSetting();

      XmlDocument doc = new XmlDocument();
      if(File.Exists(file))
      {
        doc.Load(file);
        XmlNode xml_file = doc.DocumentElement.SelectSingleNode("/extension_settings");
        DisableSetting.Load(doc.DocumentElement.SelectSingleNode("/extension_settings/disable_entry/setting"));
        XmlNodeList sections = xml_file.SelectNodes("settings");
        if (sections != null)
          foreach (XmlNode section in sections)
          {
            if (section.Attributes != null)
            {
              List<ExtensionSetting> set;
              string sectionname = ExtensionSetting.GetTranslatedString(section.Attributes["section"].Value);
              if (Settings.ContainsKey(sectionname))
                set = Settings[sectionname];
              else
              {
                set = new List<ExtensionSetting>();
                Settings.Add(sectionname, set);
              }
              XmlNodeList xml_settings = section.SelectNodes("setting");
              foreach (XmlNode node in xml_settings)
              {
                set.Add(new ExtensionSetting().Load(node));
              }
            }
          }
      }
    }
    public void LoadDefaultSettings(PackageClass package)
    {
        Settings.Clear();
        DisableSetting = new ExtensionSetting();
        if (package == null || package.GeneralInfo == null)
        {
            // GUISettings can be opened for a package that is not (or no longer) resolvable -
            // without this guard the dereference below throws and takes the whole page down.
            MediaPortal.GUI.Library.Log.Error("[MPEI] Settings: package details missing (package or GeneralInfo is null), no default settings built");
            return;
        }
        string configFile = Config.GetFile(Config.Dir.Config, "MediaPortal.xml");
        string entryName = package.GeneralInfo.Name;
        string isPluginEnabled = string.Empty;
        string listedInHome = string.Empty;
        string listedInPlugins = string.Empty;
        using (var xmlreader = new MediaPortal.Profile.Settings(configFile))
        {
            isPluginEnabled = xmlreader.GetValueAsString("plugins", entryName, "");
            listedInHome = xmlreader.GetValueAsString("home", entryName, "");
            listedInPlugins = xmlreader.GetValueAsString("myplugins", entryName, "");
        }
        // The config holds the name MediaPortal writes ("World Weather"), the manifest
        // spells it without spaces ("WorldWeather"). If nothing matched exactly, look the
        // entry up with a normalized comparison - otherwise the settings page stays empty.
        if (string.IsNullOrEmpty(isPluginEnabled) && string.IsNullOrEmpty(listedInHome) && string.IsNullOrEmpty(listedInPlugins))
        {
            string resolved = FindEntryName(configFile, package.GeneralInfo.Name);
            if (!string.IsNullOrEmpty(resolved))
            {
                entryName = resolved;
                using (var xmlreader2 = new MediaPortal.Profile.Settings(configFile))
                {
                    isPluginEnabled = xmlreader2.GetValueAsString("plugins", entryName, "");
                    listedInHome = xmlreader2.GetValueAsString("home", entryName, "");
                    listedInPlugins = xmlreader2.GetValueAsString("myplugins", entryName, "");
                }
                MediaPortal.GUI.Library.Log.Debug("[MPEI] Settings: package '{0}' matched config entry '{1}'", package.GeneralInfo.Name, entryName);
            }
            else
            {
                MediaPortal.GUI.Library.Log.Debug("[MPEI] Settings: no config entry for package '{0}'", package.GeneralInfo.Name);
            }
        }
        DisableSetting.EntryName = "plugins";
        DisableSetting.Name = entryName;
        DisableSetting.DisplayName = Translation.SettingListedPluginsName;
        DisableSetting.Description = package.ReplaceInfo("Enable / Disable this setting to control if [Name] is loaded with MediaPortal.");
        DisableSetting.DefaultValue = isPluginEnabled;
        DisableSetting.Type = SettingType.SString;
        DisableSetting.ListValues = "yes|no";
        DisableSetting.DisplayValues = new List<string> { Translation.Yes, Translation.No };
        DisableSetting.ConfigFile = "Mediaportal.xml";
        DisableSetting.Value = isPluginEnabled;
        List<ExtensionSetting> DefaultConfigs = new List<ExtensionSetting>();

        if (!string.IsNullOrEmpty(isPluginEnabled))
        {
        ExtensionSetting IsPluginEnabled = new ExtensionSetting();
        IsPluginEnabled.EntryName = "plugins";
        IsPluginEnabled.Name = entryName;
        IsPluginEnabled.DisplayName = Translation.SettingPluginEnabledName;
        IsPluginEnabled.Description = package.ReplaceInfo("Enable / Disable this setting to control if [Name] is loaded with MediaPortal.");
        IsPluginEnabled.DefaultValue = isPluginEnabled;
        IsPluginEnabled.Type = SettingType.SString;
        IsPluginEnabled.ListValues = "yes|no";
        IsPluginEnabled.DisplayValues = new List<string> { Translation.Yes, Translation.No };
        IsPluginEnabled.ConfigFile = "Mediaportal.xml";
        DefaultConfigs.Add(IsPluginEnabled);
        }
        if (!string.IsNullOrEmpty(listedInHome))
        {
            ExtensionSetting ListedInHome = new ExtensionSetting();
            ListedInHome.EntryName = "home";
            ListedInHome.Name = entryName;
            ListedInHome.DisplayName = Translation.SettingListedHomeName;
            ListedInHome.Description = package.ReplaceInfo("Enable this setting for [Name] plugin to appear in the main Home screen menu items.");
            ListedInHome.DefaultValue = listedInHome;
            ListedInHome.Type = SettingType.SString;
            ListedInHome.ListValues = "yes|no";
            ListedInHome.DisplayValues = new List<string> { Translation.Yes, Translation.No };
            ListedInHome.ConfigFile = "Mediaportal.xml";
            DefaultConfigs.Add(ListedInHome);
        }
        if (!string.IsNullOrEmpty(listedInPlugins))
        {
            ExtensionSetting ListedInPlugins = new ExtensionSetting();
            ListedInPlugins.EntryName = "myplugins";
            ListedInPlugins.Name = entryName;
            ListedInPlugins.DisplayName = Translation.SettingListedPluginsName;
            ListedInPlugins.Description = package.ReplaceInfo("Enable this setting for [Name] plugin to appear in the My Plugins screen menu items.");
            ListedInPlugins.DefaultValue = listedInPlugins;
            ListedInPlugins.Type = SettingType.SString;
            ListedInPlugins.ListValues = "yes|no";
            ListedInPlugins.DisplayValues = new List<string> { Translation.Yes, Translation.No };
            ListedInPlugins.ConfigFile = "Mediaportal.xml";
            DefaultConfigs.Add(ListedInPlugins);
        }
        Settings.Add("Plugin", DefaultConfigs);
    }

    /// <summary>
    /// Reduces a name to letters and digits so that "World Weather", "WorldWeather" and
    /// "world-weather" compare equal. Used only as a fallback when the exact name lookup
    /// in MediaPortal.xml found nothing.
    /// </summary>
    private static string NormalizeName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return string.Empty;
        var sb = new System.Text.StringBuilder(name.Length);
        foreach (char c in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
                sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Returns the entry name MediaPortal.xml uses for the given package name, or an empty
    /// string. Sections are searched in the order plugins, home, myplugins.
    /// </summary>
    private static string FindEntryName(string configFile, string packageName)
    {
        if (string.IsNullOrEmpty(packageName))
            return string.Empty;
        string wanted = NormalizeName(packageName);
        if (wanted.Length == 0)
            return string.Empty;
        try
        {
            var doc = new XmlDocument();
            doc.Load(configFile);
            foreach (string section in new[] { "plugins", "home", "myplugins" })
            {
                XmlNode sec = doc.SelectSingleNode("/profile/section[@name='" + section + "']");
                if (sec == null)
                    continue;
                XmlNodeList entries = sec.SelectNodes("entry");
                if (entries == null)
                    continue;
                foreach (XmlNode entry in entries)
                {
                    if (entry.Attributes == null || entry.Attributes["name"] == null)
                        continue;
                    string candidate = entry.Attributes["name"].Value;
                    if (string.Equals(NormalizeName(candidate), wanted, StringComparison.Ordinal))
                        return candidate;
                }
            }
        }
        catch (Exception ex)
        {
            MediaPortal.GUI.Library.Log.Error("[MPEI] Settings: lookup in '{0}' failed: {1}", configFile, ex.Message);
        }
        return string.Empty;
    }
  }
}
