
using System;
using System.Collections.Generic;
//using System.Windows.Forms;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using MediaPortal.GUI.Library;
using MediaPortal.Dialogs;
using MpeCore;
using MPEIPlugin.Classes;
using Action = MediaPortal.GUI.Library.Action;

namespace MPEIPlugin
{
  public class GUISettings : GuiBase
  {
    [SkinControlAttribute(50)]
    protected GUIFacadeControl facadeView = null;
    [SkinControlAttribute(2)]
    protected GUIButtonControl btnSections = null;
    [SkinControlAttribute(3)]
    protected GUIButtonControl btnDefaults = null;

    public string SettingsFile { get; set; }
    public string PackageId { get; set; }
    private bool SettingsChanged { get; set; }
    private KeyValuePair<int,string> CurrentSection { get; set; }
    private string GUID { get; set; }
    private ExtensionSettings settings = new ExtensionSettings();

    public delegate void SettingsChangedHandler(string guid);
    public event SettingsChangedHandler OnSettingsChanged;

    public GUISettings()
    {
      GetID = 803;
    }

    public override string GetModuleName()
    {
      return Translation.NameSettings;
    }

    public override bool Init()
    {
      return Load(GUIGraphicsContext.Skin + @"\myextensions2settings.xml");
    }

    protected override void OnPageLoad()
    {
      ClearProperties();

      if (!string.IsNullOrEmpty(_loadParameter) && File.Exists(_loadParameter))
        SettingsFile = _loadParameter;

      if (SettingsFile == null)
      {
        Log.Debug("[MPEI] Unable to Load Settings File, file must exist!");
        GUIWindowManager.ShowPreviousWindow();
        return;
      }

      // The package id comes with the window (GuiBase.ConfigureExtension / context menu).
      // The path regex is only the fallback: LocationFolder is Installer\V2\<id>\<version>\
      // and the id may be an installed-only package the online list does not know.
      if (string.IsNullOrEmpty(PackageId))
      {
        Match match = Regex.Match(SettingsFile, @"\\Installer\\V\d+\\(?<guid>[^\\]+)\\", RegexOptions.Singleline);
        if (match.Success) PackageId = match.Groups["guid"].Value;
      }
      GUID = PackageId;

      // get package details (we may have jumped from external plugin so properties may not be loaded)
      PackageClass pk = null;
      if (!string.IsNullOrEmpty(PackageId))
      {
        pk = MpeInstaller.InstalledExtensions.Get(PackageId, false);
        if (pk == null) pk = MpeInstaller.KnownExtensions.Get(PackageId, true);
      }
      SetPackageProperties(pk);
      if (File.Exists(SettingsFile))
      {
          settings.Load(SettingsFile);
      }
      else
      {
          settings.LoadDefaultSettings(pk);
      }
      PopulateFacade(0);
      base.OnPageLoad();
    }

    void PopulateFacade(int section)
    {
      GUIControl.ClearControl(GetID, facadeView.GetID);

      // count every section, not just the shown one: an empty first section must not hide
      // a menu that can still switch to sections which do have entries
      int totalSettings = 0;
      foreach (KeyValuePair<string, List<ExtensionSetting>> sectionEntry in settings.Settings)
        totalSettings += sectionEntry.Value.Count;

      // MediaPortal refuses to give the focus to a disabled button (GUIControl.OnMessage,
      // GUI_MSG_SETFOCUS). Disabling "Sections" as soon as there was only the single default
      // section therefore also killed the LEFT key: the action menu could never open.
      if (btnSections != null)
        btnSections.Disabled = settings.Settings.Count == 0 || totalSettings == 0;
      int i = 0;
      foreach (KeyValuePair<string, List<ExtensionSetting>> settingsection in settings.Settings)
      {
        if (i == section)
        {
          CurrentSection = new KeyValuePair<int, string>(i, settingsection.Key);
          foreach (ExtensionSetting setting in settingsection.Value)
          {
            var item = new GUIListItem {Label = setting.DisplayName, Label2 = setting.DisplayValue, MusicTag = setting};
            item.OnItemSelected += new GUIListItem.ItemSelectedHandler(item_OnItemSelected);
            facadeView.Add(item);
          }
        }
        i++;
      }
      
      // A package without a single setting must not leave a blank page. The list control is
      // the one element a skin always draws, so give it a hint line instead of hiding it -
      // only the action menu (tab textures) is switched off for such packages.
      if (totalSettings == 0)
      {
        var hint = new GUIListItem { Label = Translation.NoSettingsAvailable };
        hint.OnItemSelected += new GUIListItem.ItemSelectedHandler(item_OnItemSelected);
        facadeView.Add(hint);
      }

      GUIControl.SelectItemControl(GetID, facadeView.GetID, 0);
      GUIPropertyManager.SetProperty("#itemcount", facadeView.Count.ToString());

      UpdateActionMenu(totalSettings > 0);
    }

    /// <summary>
    /// Packages without a single setting have no action menu to offer. MediaPortal still
    /// draws the tab of the action group (Action_nofocus.png) unconditionally in
    /// GUIActionGroup.Render, and a focus request on a disabled button walks on to that
    /// button's onleft target, so LEFT would pull out an empty panel. Hide the two tab
    /// textures and disable "Restore Defaults" instead: LEFT then falls through
    /// 2 -> 3 -> 50 and stays on the list.
    /// </summary>
    void UpdateActionMenu(bool available)
    {
      if (btnDefaults != null)
        btnDefaults.Disabled = !available;

      foreach (GUIControl control in Children)
      {
        GUIActionGroup group = control as GUIActionGroup;
        if (group == null) continue;

        // Hide the whole action group, not only its tab textures. GUIActionGroup.Render
        // does not check its own visibility: it paints the tab textures (independent
        // GUIAnimation controls) and then renders its child controls unconditionally.
        // A skin that draws the panel inside the group (DWHD 1.39: white overlay,
        // Backslide, buttons) therefore kept covering the settings list although the
        // tab textures were hidden - the hint line of a page without settings was
        // behind it. GUIActionGroup.OnInit also moves the group to the end of the
        // window's children, so the panel paints over everything else.
        SetVisibleTree(group, available);

        // the tab textures are private members of the group and have no skin control id
        foreach (string fieldName in new[] {"_imageFocused", "_imageNonFocused"})
        {
          FieldInfo field = typeof (GUIActionGroup).GetField(fieldName,
                                                            BindingFlags.Instance | BindingFlags.NonPublic);
          GUIControl image = field == null ? null : field.GetValue(group) as GUIControl;
          if (image != null) image.Visible = available;
        }
      }
    }

    /// <summary>
    /// Switches a control and everything below it off (when the page has nothing to
    /// offer). When switching back on, controls with their own &lt;visible&gt; condition
    /// are left to MediaPortal's per-frame UpdateVisibility, which evaluates the
    /// condition again.
    /// </summary>
    void SetVisibleTree(GUIControl control, bool visible)
    {
      if (control == null) return;
      if (!visible)
      {
        control.Visible = false;
      }
      else if (control.GetVisibleCondition() == 0)
      {
        control.Visible = true;
      }

      GUIGroup group = control as GUIGroup;
      if (group == null) return;
      foreach (GUIControl child in group.Children)
      {
        SetVisibleTree(child, visible);
      }
    }

    protected override void OnPageDestroy(int new_windowId)
    {
      MediaPortal.Profile.Settings.SaveCache();

      // signal to plugins that property re-load should occur
      if (OnSettingsChanged != null && SettingsChanged)
        OnSettingsChanged(GUID);

      base.OnPageDestroy(new_windowId);
    }

    protected override void OnClicked(int controlId, GUIControl control, Action.ActionType actionType)
    {
      // mandatory control
      if (control == btnSections)
      {
        GUIDialogMenu dlg = (GUIDialogMenu)GUIWindowManager.GetWindow((int)Window.WINDOW_DIALOG_MENU);
        if (dlg == null) return;
        dlg.Reset();
        dlg.SetHeading(Translation.Sections);
        foreach (KeyValuePair<string, List<ExtensionSetting>> settingsection in settings.Settings)
        {
          dlg.Add(settingsection.Key);
        }
        dlg.DoModal(GetID);
        if (dlg.SelectedId == -1) return;
        PopulateFacade(dlg.SelectedId - 1);
        GUIControl.FocusControl(GetID, facadeView.GetID);
        return;
      }

      // non-mandatory control - check for null
      // control can be null so have to be careful with check
      // otherwise we will restore defaults
      if (control != null && control == btnDefaults)
      {
        RestoreDefaults();
        return;
      }

      // mandatory control
      if (control == facadeView)
      {
        GUIMessage msg = new GUIMessage(GUIMessage.MessageType.GUI_MSG_ITEM_SELECTED, GetID, 0, controlId, 0, 0, null);
        OnMessage(msg);
        int itemIndex = (int)msg.Param1;
        if (actionType == Action.ActionType.ACTION_SELECT_ITEM)
        {
          GUIListItem item = facadeView.SelectedListItem;
          // the hint line of a page without settings carries no ExtensionSetting - a click
          // on it must do nothing instead of throwing
          if (item == null || !(item.MusicTag is ExtensionSetting)) return;
          ExtensionSetting set = (ExtensionSetting)item.MusicTag;
          GetValue(set);
          item.Label2 = set.DisplayValue;
          return;
        }
      }

      base.OnClicked(controlId, control, actionType);
    }

    protected override void OnShowContextMenu()
    {
      GUIDialogMenu dlg = (GUIDialogMenu)GUIWindowManager.GetWindow((int)Window.WINDOW_DIALOG_MENU);
      if (dlg == null) return;
      
      dlg.Reset();
      dlg.SetHeading(Translation.Settings);

      dlg.Add(new GUIListItem(Translation.RestoreDefaultValue));
      dlg.Add(new GUIListItem(Translation.RestoreAllDefaults));

      dlg.DoModal(GetID);
      if (dlg.SelectedId == -1) return;

      if (dlg.SelectedLabelText == Translation.RestoreDefaultValue)
      {
        // get currently selected setting
        ExtensionSetting setting = facadeView.SelectedListItem.MusicTag as ExtensionSetting;
        if (setting == null) return;

        setting.Value = setting.DefaultValue;
        facadeView.SelectedListItem.Label2 = setting.DisplayValue;
      }
      else if (dlg.SelectedLabelText == Translation.RestoreAllDefaults)
      {
        RestoreDefaults();
      }

      base.OnShowContextMenu();
    }

    private void RestoreDefaults()
    {
      // restore the defaults for selected section
      List<ExtensionSetting> sectionSettings;
      if (CurrentSection.Value == null || !settings.Settings.TryGetValue(CurrentSection.Value, out sectionSettings))
        return;
      foreach (var setting in sectionSettings)
      {
        setting.Value = setting.DefaultValue;
      }
      PopulateFacade(CurrentSection.Key);
      GUIControl.FocusControl(GetID, facadeView.GetID);
    }

    private void GetValue(ExtensionSetting setting)
    {
      string settingValue = setting.Value;

      if (setting.Values != null && setting.Values.Count > 0)
      {
        GUIDialogMenu dlg = (GUIDialogMenu)GUIWindowManager.GetWindow((int)Window.WINDOW_DIALOG_MENU);
        if (dlg == null) return;
        dlg.Reset();
        dlg.SetHeading(setting.DisplayName);
        foreach (string displayValue in setting.DisplayValues)
        {
          GUIListItem pItem = new GUIListItem(displayValue);
          if (displayValue == setting.DisplayValue)
            pItem.Selected = true;
          dlg.Add(pItem);
        }
        dlg.DoModal(GetID);
        if (dlg.SelectedId == -1) return;
        setting.Value = setting.Values[dlg.SelectedId - 1];
      }
      else
      {
        string enteredValue = settingValue;
        if (GUIUtils.GetStringFromKeyboard(ref enteredValue))
        {
          // do some validation based on type
          switch (setting.Type)
          {
            case SettingType.SInt:
              int outValue;
              if (!Int32.TryParse(enteredValue, out outValue))
              {
                GUIUtils.ShowOKDialog(Translation.Error, Translation.SettingsValidationInt);
                return;
              }
              else
              {
                // check withing min/max value limits
                if (setting.HasMinValue && setting.MinValue > outValue)
                {
                  GUIUtils.ShowOKDialog(Translation.Error, string.Format(Translation.SettingsValidationIntMin, setting.MinValue));
                  return;
                }
                if (setting.HasMaxValue && setting.MaxValue < outValue)
                {
                  GUIUtils.ShowOKDialog(Translation.Error, string.Format(Translation.SettingsValidationIntMax, setting.MaxValue));
                  return;
                }
              }
              break;
          }
          setting.Value = enteredValue;
        }
      }

      if (settingValue != setting.Value)
      {
        SettingsChanged = true;
      }

    }

    private void ClearProperties()
    {
      // Only the settings-specific property. The #MPE.Selected.* values belong to the
      // package the info window (804) is still showing; clearing them here left the info
      // page without plugin name, version, author, date and status when you went back.
      GUIUtils.SetProperty("#MPE.Selection.Description", string.Empty);
    }

    private void item_OnItemSelected(GUIListItem item, GUIControl parent)
    {
      ExtensionSetting setting = item.MusicTag as ExtensionSetting;
      if (setting == null) return;

      GUIUtils.SetProperty("#MPE.Selection.Description", setting.Description);
    }
  }
}
