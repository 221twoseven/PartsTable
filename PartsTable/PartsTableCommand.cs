// Grasshopper Script Instance
#region Usings
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.DocObjects.Tables;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using PartsTable;

#endregion

[CommandStyle(Style.ScriptRunner)]
public class CreatePartsTableCommand : Rhino.Commands.Command
{
    enum GroupHandling
    {
        CommaSeparated = 0,
        First = 1,
        MostCommon = 2,
        Intersection = 3,
    }

    bool m_escape_key_pressed = false;

    void RhinoApp_EscapeKeyPressed(object sender, EventArgs e)
    {
        m_escape_key_pressed = true;
    }

    public override string EnglishName => "PartsTable";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        m_escape_key_pressed = false;
        RhinoApp.EscapeKeyPressed += RhinoApp_EscapeKeyPressed;
        try
        {
            return RunPartsTable(doc);
        }
        finally
        {
            // Unsubscribe on every exit path, including early returns and exceptions
            RhinoApp.EscapeKeyPressed -= RhinoApp_EscapeKeyPressed;
        }
    }

    Result RunPartsTable(RhinoDoc doc)
    {
        string pageBodyName = "$BODY";
        string rowDetailName = "$DETAIL";
        string helpMessage =
            $"~Overview~\n" +
            $"The {this.EnglishName} command automatically creates one or more tables in layout space using pre-defined blocks, where each row references an object in the selection. " +
            $"Object information like name, rendering material, bounding-box-size and quantity are saved to the row block's attribute user text. The contents of the block can use text " +
            $"fields to display this information however the user chooses." +
            $"\n\n~Page Block~\n" +
            $"A block definition with page-level information like title and headers. " +
            $"Its base point should be the top-left of the layout and it must contain a rectangular curve whose name contains \"{pageBodyName}\" - this is where the rows will be placed. " +
            $"For pages with multiple bodies (like for a 2-column page), name them \"{pageBodyName}1\", \"{pageBodyName}2\", etc." +
            $"\n\n~Row Block~\n" +
            $"A block definition containing information pertaining to a single row in the parts table. " +
            $"For each instance created, information will be written to its block attributes that can then be referenced by its embedded text fields. " +
            $"Its base point should be top-left and it must contain a rectangular curve whose name contains \"{rowDetailName}\" - This is where the detail view will be placed. " +
            $"For rows with multiple details, name them \"{rowDetailName}1\", \"{rowDetailName}2\", etc. You can also add the name of the type of view you want to place there. " +
            $"Options include: NE, NW, SE, SW, Top, Bottom, Front, Back, Left, Right. Ex.) \"{rowDetailName}1_Top\"." +
            $"\n\n~Groups~\n" +
            $"When \"RespectGroups\" is enabled, grouped objects will count as a single entry in the parts table. This complicates attributes like name, material, layer, etc. " +
            $"For more control over how attributes are written for grouped objects, select the \"GroupHandling\" option that best suits your needs:" +
            $"\n• CommaSeparated: Object attributes like name, material, etc. will be written as a comma-separated list." +
            $"\n• First: Only the attributes of the first object in the list will be written." +
            $"\n• MostCommon: For each attribute, the most common occurrence will be written." +
            $"\n• Intersection: The intersection of names will be written. For example, the \"Name\" field for a group containing objects \"Dresser Side\", \"Dresser Top\" and \"Dresser Bottom\" will be \"Dresser\"." +
            $"\n\n~Row Attributes/Dimension~\n" +
            $"Object dimensions are calculated using an automatically-oriented bounding box. The base plane of the bounding box is determined to be the largest (in terms of area) " +
            $"collection of co-planar faces belonging to that object. Note that this dimension may not be accurate, as the orientation of the bounding box is just a best guess. " +
            $"The formatting of these dimensions is done according to the current annotation style." +
            $"\n\n~Row Attributes/Quantity~\n" +
            $"Objects with the same name and surface area (within document tolerance) will be considered the same and will contribute to the object's quantity." +
            $"\n\n~Using Text Fields~\n" +
            $"For more information on TextFields, see https://www.rhino3d.com/features/text/formulas/. Note that text fields can be further enhanced by using basic Python functions. " +
            $"For example, \"stringA, stringB, stringC\".split(',')[0] => \"stringA\". This can be helpful when using \"{GroupHandling.CommaSeparated.ToString()}\" group handling, where " +
            $"some object attributes like name and material are made into a comma-separated list. Whitespace can be trimmed with .strip(), strings can be converted by casting them, ex.) " +
            $"nextPageNumString = string(int(Page) + 1), and text can be converted to uppercase with \".ToUpper()\".";

        char nameSeparator = '\n';
        string nameSeparatorReplacement = "_";
        List<Tuple<string, Vector3d>> views = new List<Tuple<string, Vector3d>> {
            Tuple.Create("SW", new Vector3d(1, 1, -1)),
            Tuple.Create("NE", new Vector3d(-1, -1, -1)),
            Tuple.Create("SE", new Vector3d(-1, 1, -1)),
            Tuple.Create("NW", new Vector3d(1, -1, -1)),
            Tuple.Create("Top", new Vector3d(0, 0, -1)),
            // Camera directions (where the camera looks), matching Rhino's standard views
            Tuple.Create("Front", new Vector3d(0, 1, 0)),
            Tuple.Create("Right", new Vector3d(-1, 0, 0)),
            Tuple.Create("Bottom", new Vector3d(0, 0, 1)),
            Tuple.Create("Back", new Vector3d(0, -1, 0)),
            Tuple.Create("Left", new Vector3d(1, 0, 0))
        };

        // Getting options for list selections
        string[] sortingModes = new string[] { "NameAlphabetical", "LayerAplhabetical", "MaterialAlphabetical", "None" };
        string[] groupHandlings = Enum.GetNames(typeof(GroupHandling));
        string[] dimUnitOptions = new string[] { "Name", "Symbol" };
        string[] blockNames = doc.InstanceDefinitions.Select(x => x.Name).ToArray();
        blockNames = blockNames.Prepend("None").ToArray();
        DisplayModeDescription[] displayModes = DisplayModeDescription.GetDisplayModes();

        if (blockNames.Length == 1)
        {
            RhinoApp.WriteLine("No block definitions found.");
            var result = Dialogs.ShowMessage(
                "No block definitions found. Please import or create block definitions for at least one row/page. For more information on creating row/page blocks, press \"OK\".",
                "Help?",
                ShowMessageButton.OKCancel,
                ShowMessageIcon.Information
                );
            if (result == ShowMessageResult.OK)
            {
                Dialogs.ShowMessage(
                    helpMessage,
                    "Help",
                    ShowMessageButton.OK,
                    ShowMessageIcon.Information
                    );
            }
            return Result.Cancel;
        }

        if (displayModes == null || displayModes.Length == 0)
        {
            RhinoApp.WriteLine("No display modes found.");
            return Result.Cancel;
        }

        // Prepare the list of display mode names for the prompt
        string[] cleanedDisplayModeNames = new string[displayModes.Length];
        for (int i = 0; i < displayModes.Length; i++)
        {
            cleanedDisplayModeNames[i] = displayModes[i].EnglishName.Replace(" ", "").Replace("-", "");
        }

        // PERSISTENT SETTINGS
        string displayModeName = "Shaded";
        bool perspectiveProjection = false;
        bool isolate = true;
        bool respectGroups = true;
        int groupHandling = (int)GroupHandling.CommaSeparated;
        int sortingMode = 0;
        string pageBlockName = "$PartsInventory_Page_11x17_A";
        string rowBlockName = "$PartsInventory_Row_11x17_A_Small";
        double marginTop = 0.5;
        double marginBttm = 0.5;
        double marginLeft = 0.5;

        Dictionary<string, bool> rowAttributesDict = new Dictionary<string, bool>()
        {
            { "Name", true },
            { "ObjectId", true },
            { "Layer", true },
            { "Material", true },
            { "Color", false },
            { "DimUnits", true },
            { "DimX", true },
            { "DimY", true },
            { "DimZ", true },
            { "DimXYZ", false },
            { "Area", false },
            { "Quantity", true },
            { "PageRowNum", true },
            { "NumPageRows", true },
            { "TotalRowNum", true },
            { "NumTotalRows", true },
            { "QuantityMultiplier", false },
            { "Finish", true },
            { "Assembly", true },
            { "Notes", false }
        };

        Dictionary<string, bool> pageAttributesDict = new Dictionary<string, bool>()
        {
            { "Page", true },
            { "NumPages", true },
            { "DimUnits", true },
            { "Notes", false }
        };

        Dictionary<string, Tuple<bool, string, string[], int>> _rowAttributes = new Dictionary<string, Tuple<bool, string, string[], int>>
        {
            {"Name", Tuple.Create(true, "Name of the object. Select the desired group-handling option from the dropdown.", groupHandlings, 3) },
            {"ObjectId", Tuple.Create(true, "Object's GUID. This can be combined with text field functions to keep object information like name and layer parametrically updated. Select the desired group-handling option from the dropdown.", groupHandlings, 0) },
            {"Layer", Tuple.Create(true, "Name of the object's layer. Select the desired group-handling option from the dropdown.", groupHandlings, 2) },
            {"Material", Tuple.Create(true, "Object's render material. Select the desired group-handling option from the dropdown.", groupHandlings, 2) },
            {"Color", Tuple.Create(false, "Object's display color in hexidecimal. Select the desired group-handling option from the dropdown.", groupHandlings, 2) },
            {"DimUnits", Tuple.Create(true, "The units display. Note dimension formatting will be done according to the current annotation style.", dimUnitOptions, 0) },
            {"DimX", Tuple.Create(true, "Bounding dimension in the X axis formatted according to the current annotation style.", Array.Empty<string>(), 0) },
            {"DimY",  Tuple.Create(true, "Bounding dimension in the Y axis formatted according to the current annotation style.", Array.Empty<string>(), 0) },
            {"DimZ",  Tuple.Create(true, "Bounding dimension in the Z axis formatted according to the current annotation style.", Array.Empty<string>(), 0) },
            {"DimXYZ", Tuple.Create(false, "Bounding dimension written as \"XxYxZ\" and formatted according to the current annotation style.", Array.Empty<string>(), 0) },
            {"Area", Tuple.Create(false, "Object's surface area.", Array.Empty<string>(), 0) },
            {"Quantity", Tuple.Create(true, "Object's quantity, determined by comparing name and surface area.", Array.Empty<string>(), 0) },
            {"PageRowNum", Tuple.Create(true, "The number of the row within the page.", Array.Empty<string>(), 0) },
            {"NumPageRows", Tuple.Create(true, "The number of rows in the page.", Array.Empty<string>(), 0) },
            {"TotalRowNum", Tuple.Create(true, "The number of the row across all total rows.", Array.Empty<string>(), 0) },
            {"NumTotalRows",  Tuple.Create(true, "The total number of rows.", Array.Empty<string>(), 0) },
            {"QuantityMultiplier", Tuple.Create(false, "Set to 1 by default, this can be used in the row block's text fields to multiply the quantity value when dealing with multiple assemblies, for example.", Array.Empty<string>(), 0) },
            {"Finish", Tuple.Create(true, "A blank attribute titled \"Finish\". It can be used to add additional material information like \"Gloss\" or \"Matte\", for example.", Array.Empty<string>(), 0) },
            {"Assembly", Tuple.Create(true, "A blank attribute titled \"Assembly\". It can be used to describe the assembly the object belongs to.", Array.Empty<string>(), 0) },
            {"Notes", Tuple.Create(false, "A blank attribute titled \"Notes\". It can be used to add additional information for the object.", Array.Empty<string>(), 0) }
        };

        Dictionary<string, Tuple<bool, string, string[], int>> _pageAttributes = new Dictionary<string, Tuple<bool, string, string[], int>>
        {
            {"DimUnits", Tuple.Create(true, "The units display. Note dimension formatting will be done according to the current annotation style.", dimUnitOptions, 0) },
            {"Page", Tuple.Create(true, "The number of the page relative to the rest of the pages in the Parts Table.", Array.Empty<string>(), 0) },
            {"NumPages", Tuple.Create(true, "The total number of pages in the Parts Table.", Array.Empty<string>(), 0) },
            {"Notes", Tuple.Create(false, "A blank attribute titled \"Notes\". It can be used to add additional information for the object.", Array.Empty<string>(), 0) }
        };

        string HandleGroup(int groupHandlingMode, List<string> stringGroup)
        {
            if (stringGroup == null || stringGroup.Count == 0)
            {
                return null;
            }

            if (groupHandlingMode == (int)GroupHandling.CommaSeparated)
            {
                return String.Join(", ", stringGroup);
            }
            else if (groupHandlingMode == (int)GroupHandling.First)
            {
                return stringGroup.FirstOrDefault();

            }
            else if (groupHandlingMode == (int)GroupHandling.MostCommon)
            {
                return GetMostCommonItem(stringGroup);
            }
            else if (groupHandlingMode == (int)GroupHandling.Intersection)
            {
                return GetStringIntersection(stringGroup);
            }
            else
            {
                return null;
            }
        }

        void LoadAttributes(string key, ref Dictionary<string, Tuple<bool, string, string[], int>> dict)
        {
            if (this.Settings.Keys.Contains(key))
            {
                KeyValuePair<string, string>[] attributesKVP = this.Settings.GetStringDictionary(key);

                if (attributesKVP != null)
                {
                    foreach (var kvp in attributesKVP)
                    {
                        // Skip saved entries that are malformed or no longer exist
                        string[] splitString = kvp.Value?.Split(',');
                        if (splitString != null && splitString.Length == 2
                            && dict.TryGetValue(kvp.Key, out var oldAttributes)
                            && bool.TryParse(splitString[0], out bool enabled)
                            && int.TryParse(splitString[1], out int index))
                        {
                            dict[kvp.Key] = Tuple.Create(enabled, oldAttributes.Item2, oldAttributes.Item3, index);
                        }
                    }
                }
            }
        }
        void SaveAttributes(string key, Dictionary<string, Tuple<bool, string, string[], int>> dictToSave)
        {
            KeyValuePair<string, string>[] kvps = new KeyValuePair<string, string>[dictToSave.Count];

            int index = 0;
            foreach (var k in dictToSave.Keys)
            {
                string joinedString = String.Join(",", new string[] { dictToSave[k].Item1.ToString(), dictToSave[k].Item4.ToString() });
                kvps[index] = new KeyValuePair<string, string>(k, joinedString);
                index++;
            }
            this.Settings.SetStringDictionary(key, kvps);
        }

        string displayModeNameKey = "displayModeName";
        string perspectiveProjectionKey = "perspectiveProjection";
        string isolateKey = "isolate";
        string respectGroupsKey = "respectGroups";
        string groupHandlingKey = "groupHandling";
        string sortingModeKey = "sortingMode";
        string pageBlockNameKey = "pageBlockName";
        string rowBlockNameKey = "rowBlockName";
        string marginTopKey = "marginTop";
        string marginBttmKey = "marginBttm";
        string marginLeftKey = "marginLeft";
        string rowAttributesKey = "rowAttributes";
        string pageAttributesKey = "pageAttributes";

        displayModeName =       this.Settings.GetString(displayModeNameKey, displayModeName);
        perspectiveProjection = this.Settings.GetBool(perspectiveProjectionKey, perspectiveProjection);
        isolate =               this.Settings.GetBool(isolateKey, isolate);
        respectGroups =         this.Settings.GetBool(respectGroupsKey, respectGroups);
        groupHandling =         this.Settings.GetInteger(groupHandlingKey, groupHandling);
        sortingMode =           this.Settings.GetInteger(sortingModeKey, sortingMode, 0, sortingModes.Length - 1);
        pageBlockName =         this.Settings.GetString(pageBlockNameKey, pageBlockName);
        rowBlockName =          this.Settings.GetString(rowBlockNameKey, rowBlockName);
        marginTop =             this.Settings.GetDouble(marginTopKey, marginTop);
        marginBttm =            this.Settings.GetDouble(marginBttmKey, marginBttm);
        marginLeft =            this.Settings.GetDouble(marginLeftKey, marginLeft);

        LoadAttributes(pageAttributesKey, ref _pageAttributes);
        LoadAttributes(rowAttributesKey, ref _rowAttributes);

        pageBlockName = doc.InstanceDefinitions.Find(pageBlockName) is null ? "None" : pageBlockName;
        rowBlockName = doc.InstanceDefinitions.Find(rowBlockName) is null ? "None" : rowBlockName;

        GetObject getObject = new GetObject();
        getObject.SetCommandPrompt("Select objects to continue");
        getObject.GeometryFilter = ObjectType.AnyObject;
        getObject.GroupSelect = true;
        //go.GeometryFilter = ObjectType.Brep | ObjectType.Extrusion | ObjectType.Mesh | ObjectType.SubD | ObjectType.Surface; 

        GetResult getResult = getObject.GetMultiple(1, 0);

        if (getResult != GetResult.Object)
        {
            RhinoApp.WriteLine("No objects selected.");
            return Result.Cancel;
        }

        GetOption getOption = new GetOption();
        getOption.AcceptNothing(true);
        getOption.SetCommandPrompt("TableOptions");

        // Get the index of the display mode
        int displayModeIndex = 0;
        for (int i = 0; i < displayModes.Length; i ++)
        {
            string thisDisplayModeName = displayModes[i].EnglishName;
            if (displayModeName == thisDisplayModeName)
            {
                displayModeIndex = i;
                break;
            }
        }

        DisplayModeDescription selectedDisplayMode = DisplayModeDescription.GetDisplayModes()[displayModeIndex];

        OptionToggle projectionToggle = new OptionToggle(perspectiveProjection, "Parallel", "Perspective");
        OptionToggle isolationToggle = new OptionToggle(isolate, "No", "Yes");
        OptionToggle respectGroupsToggle = new OptionToggle(respectGroups, "No", "Yes");

        int displayModeOptionIndex = 0;
        int projectionOptionIndex = 1;
        int isolateOptionIndex = 2;
        int sortingModeOptionIndex = 3;
        int respectGroupsOptionIndex = 4;
        int pageBlockOptionIndex = 5;
        int rowBlockOptionIndex = 6;
        int pageAttributesOptionIndex = 7;
        int rowAttributesOptionIndex = 8;
        int helpOptionIndex = 9;

        AddOptions();

        void AddOptions()
        {
            displayModeOptionIndex = getOption.AddOptionList("DisplayMode", cleanedDisplayModeNames, displayModeIndex);
            projectionOptionIndex = getOption.AddOptionToggle("Projection", ref projectionToggle);
            isolateOptionIndex = getOption.AddOptionToggle("Isolate", ref isolationToggle);
            sortingModeOptionIndex = getOption.AddOptionList("SortingMode", sortingModes, sortingMode);
            respectGroupsOptionIndex = getOption.AddOptionToggle("RespectGroups", ref respectGroupsToggle);
            pageBlockOptionIndex = getOption.AddOption("PageBlock", pageBlockName);
            rowBlockOptionIndex = getOption.AddOption("RowBlock", rowBlockName);
            pageAttributesOptionIndex = getOption.AddOption("PageAttributes");
            rowAttributesOptionIndex = getOption.AddOption("RowAttributes");
            helpOptionIndex = getOption.AddOption("Help");
        }

        while (true)
        {
            GetResult getViewOptionResult = getOption.Get();

            if (getViewOptionResult == GetResult.Option)
            {
                int optionIndex = getOption.OptionIndex();

                if (optionIndex == displayModeOptionIndex)
                {
                    selectedDisplayMode = DisplayModeDescription.GetDisplayModes()[getOption.Option().CurrentListOptionIndex];
                    this.Settings.SetString(displayModeNameKey, selectedDisplayMode.EnglishName); // Saving displayMode to persistent settings
                }
                else if (optionIndex == projectionOptionIndex)
                {
                    perspectiveProjection = projectionToggle.CurrentValue;
                    this.Settings.SetBool(perspectiveProjectionKey, perspectiveProjection); // Saving projectionMode to persistent settings
                }
                else if (optionIndex == isolateOptionIndex)
                {
                    isolate = isolationToggle.CurrentValue;
                    this.Settings.SetBool(isolateKey, isolate); // Saving isolate to persistent settings
                }
                else if (optionIndex == sortingModeOptionIndex)
                {
                    sortingMode = getOption.Option().CurrentListOptionIndex;
                    this.Settings.SetInteger(sortingModeKey, sortingMode); // Saving sortingMode mode to persistent settings
                }
                else if (optionIndex == respectGroupsOptionIndex)
                {
                    respectGroups = respectGroupsToggle.CurrentValue;
                    this.Settings.SetBool(respectGroupsKey, respectGroups); // Saving respectGroups to persistent settings
                    getOption.ClearCommandOptions();
                    AddOptions();
                }
                else if (optionIndex == pageBlockOptionIndex)
                {
                    // Open the block selection dialogue
                    object pBlockResult = Dialogs.ShowListBox("Page Block", "Select block containing page information like title and headers (recommended).", blockNames, pageBlockName);
                    if (pBlockResult != null)
                    {
                        pageBlockName = pBlockResult.ToString();
                        getOption.ClearCommandOptions();
                        AddOptions();
                    }
                    this.Settings.SetString(pageBlockNameKey, pageBlockName); // Saving pageBlockName to persistent settings
                }
                else if (optionIndex == rowBlockOptionIndex)
                {
                    // Open the block selection dialogue
                    object rBlockResult = Dialogs.ShowListBox("Row Block", "Select block containing row information (required).", blockNames, rowBlockName);
                    if (rBlockResult != null)
                    {
                        rowBlockName = rBlockResult.ToString();
                        getOption.ClearCommandOptions();
                        AddOptions();
                    }
                    this.Settings.SetString(rowBlockNameKey, rowBlockName); // Saving rowBlockName to persistent settings
                }
                else if (optionIndex == pageAttributesOptionIndex)
                {
                    var pageAttributesDialog = new AttributesDialog("Page Attributes", "Set the attributes that will be saved to the page block's attribute user data.", _pageAttributes);
                    pageAttributesDialog.ShowSemiModal(doc, RhinoEtoApp.MainWindow);
                    var results = pageAttributesDialog.Result;

                    foreach (var key in results.Keys)
                    {
                        var oldAttribute = _pageAttributes[key];
                        var attributeResult = results[key];
                        var newAttribute = Tuple.Create(attributeResult.Item1, oldAttribute.Item2, oldAttribute.Item3, attributeResult.Item2);
                        _pageAttributes[key] = newAttribute; //Tuple.Create(attributeResult.Item1, oldAttribute.Item2, oldAttribute.Item3, attributeResult.Item2);
                    }
                    SaveAttributes(pageAttributesKey, _pageAttributes);
                }
                else if (optionIndex == rowAttributesOptionIndex)
                {
                    var rowAttributesDialog = new AttributesDialog("Row Attributes", "Set the attributes that will be saved to the row block's attribute user data.", _rowAttributes);
                    rowAttributesDialog.ShowSemiModal(doc, RhinoEtoApp.MainWindow);
                    var results = rowAttributesDialog.Result;

                    foreach (var key in results.Keys)
                    {
                        var oldAttribute = _rowAttributes[key];
                        var attributeResult = results[key];
                        var newAttribute = Tuple.Create(attributeResult.Item1, oldAttribute.Item2, oldAttribute.Item3, attributeResult.Item2);
                        _rowAttributes[key] = newAttribute; //Tuple.Create(attributeResult.Item1, oldAttribute.Item2, attributeResult.Item2);
                    }
                    SaveAttributes(rowAttributesKey, _rowAttributes);
                }
                else if (optionIndex == helpOptionIndex)
                {
                    Dialogs.ShowMessage(
                        this,
                        SpliceText(helpMessage, 150),
                        $"{this.EnglishName} Help",
                        ShowMessageButton.OK,
                        ShowMessageIcon.Information,
                        ShowMessageDefaultButton.Button1,
                        ShowMessageOptions.None,
                        ShowMessageMode.ApplicationModal
                        );
                }
            }
            else if (getViewOptionResult == GetResult.Nothing)
            {
                // User pressed Enter
                if (rowBlockName.ToUpper() == "NONE")
                {
                    ShowMessageResult showMessageResult = Dialogs.ShowMessage(
                        this,
                        "Command will abort due to missing row block. If you have not defined a row block, please do so before running the command again. For information regarding row block formatting, see this command's \"Help\" section in the commandline options.",
                        "Abort?",
                        ShowMessageButton.RetryCancel,
                        ShowMessageIcon.Stop,
                        ShowMessageDefaultButton.Button2,
                        ShowMessageOptions.None,
                        ShowMessageMode.ApplicationModal
                        );
                    if (showMessageResult == ShowMessageResult.Cancel)
                    {
                        RhinoApp.WriteLine("Cancelling command.");
                        return Result.Cancel;
                    }
                }
                else
                {
                    break; // Exit the loop
                }
            }
            else if (getViewOptionResult == GetResult.Cancel)
            {
                // User pressed Escape
                RhinoApp.WriteLine("Cancelling command because user pressed ESCAPE during getOptions.");
                return Result.Cancel;
            }
        }

        InstanceDefinition pageBlock = doc.InstanceDefinitions.Find(pageBlockName);
        InstanceDefinition rowBlock = doc.InstanceDefinitions.Find(rowBlockName);
        bool pageBlockIsValid = pageBlockName.ToUpper() != "NONE" && pageBlock != null;
        bool rowBlockIsValid = rowBlockName.ToUpper() != "NONE" && rowBlock != null;

        if (pageBlockIsValid)
        {
            pageBlockIsValid = false;
            foreach (RhinoObject obj in pageBlock.GetObjects())
            {
                if (obj.Attributes.IsValid && obj.Attributes.Name != null)
                {
                    if (obj.Attributes.Name.ToUpper().Contains(pageBodyName))
                    {
                        pageBlockIsValid = true;
                        break;
                    }
                }
            }
        }

        if (rowBlockIsValid)
        {
            rowBlockIsValid = false;
            foreach (RhinoObject obj in rowBlock.GetObjects())
            {
                if (obj.Attributes.IsValid && obj.Attributes.Name != null)
                {
                    if (obj.Attributes.Name.ToUpper().Contains(rowDetailName))
                    {
                        rowBlockIsValid = true;
                        break;
                    }
                }
            }
        }

        // -------------------------------------------------------
        // 1. GROUPING OBJECTS
        // -------------------------------------------------------
        var rhinoObjects = new Dictionary<int, List<RhinoObject>>(128);
        bool atLeastOneMeshSelected = false;

        var selected = getObject.Objects();
        int selectedCount = selected.Length;

        if (respectGroups)
        {
            int nextIndex = doc.Groups.Count;
            var groupMembersCache = new Dictionary<int, RhinoObject[]>(32);

            foreach (var objRef in selected)
            {
                RhinoObject rObj = objRef.Object();
                if (rObj == null)
                    continue;

                if (!atLeastOneMeshSelected && rObj.Geometry is Mesh)
                    atLeastOneMeshSelected = true;

                int[] groups = rObj.GetGroupList();
                if (groups != null && groups.Length > 0)
                {
                    int topGroup = groups[groups.Length - 1];

                    List<RhinoObject> list;
                    if (!rhinoObjects.TryGetValue(topGroup, out list))
                    {
                        list = new List<RhinoObject>();
                        rhinoObjects[topGroup] = list;
                    }

                    RhinoObject[] members;
                    if (!groupMembersCache.TryGetValue(topGroup, out members))
                    {
                        members = doc.Groups.GroupMembers(topGroup).ToArray();
                        groupMembersCache[topGroup] = members;
                    }

                    for (int i = 0; i < members.Length; i++)
                    {
                        var gObj = members[i];
                        if (!list.Contains(gObj))
                            list.Add(gObj);
                    }
                }
                else
                {
                    rhinoObjects[nextIndex] = new List<RhinoObject> { rObj };
                    nextIndex++;
                }
            }
        }
        else
        {
            int idx = 0;
            foreach (var objRef in selected)
            {
                var rObj = objRef.Object();
                if (rObj != null)
                    rhinoObjects[idx++] = new List<RhinoObject> { rObj };
            }
        }

        int groupedCount = selected.Count(o => o.Object()?.GroupCount > 0);
        RhinoApp.WriteLine($"{EnglishName}: {selectedCount} objects selected, {groupedCount} in groups, RespectGroups={(respectGroups ? "Yes" : "No")}, {rhinoObjects.Count} rows before merging identical parts.");



        // -------------------------------------------------------
        // 2. BUILD QUANTITIES
        // -------------------------------------------------------
        var objectQuantities = new Dictionary<(string, string), (List<RhinoObject>, int)>(128);

        var sbNames = new System.Text.StringBuilder(256);
        var sbAreas = new System.Text.StringBuilder(256);

        foreach (var kv in rhinoObjects)
        {
            var rObjs = kv.Value;

            if (m_escape_key_pressed)
            {
                RhinoApp.WriteLine("Command cancelled by user.");
                return Result.Cancel;
            }

            var names = new List<string>(rObjs.Count);
            var areas = new List<double>(rObjs.Count);

            foreach (var rObj in rObjs)
            {
                string name;

                var instObj = rObj as InstanceObject;
                if (instObj != null)
                    name = instObj.InstanceDefinition.Name;
                else
                    name = rObj.Attributes.Name != null
                        ? rObj.Attributes.Name
                        : rObj.Geometry.GetType().Name;

                name = name.Replace(nameSeparator.ToString(), nameSeparatorReplacement);
                names.Add(name);

                double area = ToTolerance(GetArea(rObj), doc.ModelAbsoluteTolerance);
                areas.Add(area);
            }

            names.Sort();
            areas.Sort();

            sbNames.Clear();
            sbAreas.Clear();

            for (int i = 0; i < names.Count; i++)
            {
                if (i > 0) sbNames.Append(nameSeparator);
                sbNames.Append(names[i]);
            }

            for (int i = 0; i < areas.Count; i++)
            {
                if (i > 0) sbAreas.Append(nameSeparator);
                sbAreas.Append(areas[i].ToString());
            }

            string namesKey = sbNames.ToString();
            string areasKey = sbAreas.ToString();

            var key = (namesKey, areasKey);

            (List<RhinoObject>, int) existing;
            if (objectQuantities.TryGetValue(key, out existing))
            {
                objectQuantities[key] = (rObjs, existing.Item2 + 1);
            }
            else
            {
                objectQuantities[key] = (rObjs, 1);
            }
        }



        // -------------------------------------------------------
        // 3. SORT GEOMETRY
        // -------------------------------------------------------
        var sortedObjects = new SortedDictionary<string, (List<RhinoObject>, int)>();
        int objectIndex = 0;

        foreach (var kv in objectQuantities)
        {
            var key = kv.Key;
            var rObjs = kv.Value.Item1;
            int quantity = kv.Value.Item2;

            string namesJoined = key.Item1;
            string[] namesArray = namesJoined.Split('\n');

            // Find most common name (replacement for LINQ GroupBy)
            var freq = new Dictionary<string, int>(namesArray.Length);
            string mostCommonName = namesArray[0];
            int highestCount = 1;

            for (int i = 0; i < namesArray.Length; i++)
            {
                string n = namesArray[i];
                int count;
                if (freq.TryGetValue(n, out count))
                {
                    count++;
                    freq[n] = count;
                    if (count > highestCount)
                    {
                        highestCount = count;
                        mostCommonName = n;
                    }
                }
                else
                {
                    freq[n] = 1;
                }
            }

            RhinoObject r0 = rObjs[0];

            string layerName = doc.Layers[r0.Attributes.LayerIndex].Name;
            string materialName = r0.GetRenderMaterial(true)?.Name ?? r0.RenderMaterial?.Name ?? "None";

            string sortingKey = mostCommonName + "_" + layerName + "_" + objectIndex;

            switch (sortingMode)
            {
                case 1:
                    sortingKey = layerName + "_" + mostCommonName + "_" + objectIndex;
                    break;
                case 2:
                    sortingKey = materialName + "_" + mostCommonName + "_" + objectIndex;
                    break;
                case 3:
                    sortingKey = objectIndex.ToString();
                    break;
            }

            sortedObjects[sortingKey] = (rObjs, quantity);
            objectIndex++;
        }


        bool getDims = rowAttributesDict["DimX"] || rowAttributesDict["DimY"] || rowAttributesDict["DimZ"] || rowAttributesDict["DimXYZ"] || rowAttributesDict["Area"];

        // ROW BLOCK
        double rowHeight = 1;
        List<Tuple<string, Point2d>> detailPt0 = new List<Tuple<string, Point2d>>();
        List<Tuple<string, Point2d>> detailPt1 = new List<Tuple<string, Point2d>>();
        if (rowBlockIsValid)
        {
            BoundingBox bBox = BoundingBox.Empty;
            foreach (RhinoObject rowObj in rowBlock.GetObjects())
            {
                AnnotationObjectBase annotation = rowObj as AnnotationObjectBase;
                if (annotation == null)
                {
                    bBox.Union(rowObj.Geometry.GetBoundingBox(true));
                    if (rowObj.Attributes.IsValid && rowObj.Attributes.Name != null && rowObj.Attributes.Name.ToUpper().Contains(rowDetailName))
                    {
                        BoundingBox detailBBox = rowObj.Geometry.GetBoundingBox(true);
                        detailPt0.Add(Tuple.Create(rowObj.Attributes.Name, new Point2d(detailBBox.Min.X, detailBBox.Min.Y)));
                        detailPt1.Add(Tuple.Create(rowObj.Attributes.Name, new Point2d(detailBBox.Max.X, detailBBox.Max.Y)));
                    }
                }
            }
            detailPt0 = detailPt0.OrderBy(x => x.Item1).ToList();
            detailPt1 = detailPt1.OrderBy(x => x.Item1).ToList();
            rowHeight = bBox.Diagonal.Y;
        }
        else
        {
            RhinoApp.WriteLine("Cancelling command because row block is invalid or does not exist in the document. For more information on row blocks, see this command's \"Help\" dialog.");
            return Result.Failure;
        }

        // LAYOUT
        bool layoutResult = RhinoApp.RunScript("'_Layout", true);

        if (!layoutResult)
        {
            RhinoApp.WriteLine("Cancelling command because layout command was cancelled.");
            return Result.Cancel;
        }
        RhinoPageView pageView = doc.Views.ActiveView as RhinoPageView;

        if (pageView == null)
        {
            RhinoApp.WriteLine("Cancelling command because no page view is active.");
            return Result.Failure;
        }

        foreach (DetailViewObject detail in pageView.GetDetailViews())
        {
            doc.Objects.Delete(detail);
        }

        Rectangle bounds = pageView.Bounds;
        double pageWidth = pageView.PageWidth;
        double pageHeight = pageView.PageHeight;// bounds.Height / Breps.Count;

        // PAGE BLOCK
        OptionDouble topMargin = new OptionDouble(0.5);
        OptionDouble bttmMargin = new OptionDouble(0.5);
        OptionDouble leftMargin = new OptionDouble(0.5);

        List<Point2d> rowPositions = new List<Point2d>();

        List<Tuple<string, Point2d, int>> pageBodies = new List<Tuple<string, Point2d, int>>(); //name, start position, quantity

        if (pageBlockIsValid)
        {
            foreach (RhinoObject pageBlockObj in pageBlock.GetObjects())
            {
                if (pageBlockObj.Attributes.IsValid && pageBlockObj.Attributes.Name != null)
                {
                    if (pageBlockObj.Attributes.Name.ToUpper().Contains(pageBodyName))
                    {
                        Point3d min = pageBlockObj.Geometry.GetBoundingBox(true).Min;
                        Point3d max = pageBlockObj.Geometry.GetBoundingBox(true).Max;
                        int numRows = (int)Math.Round((max.Y - min.Y) / rowHeight);
                        pageBodies.Add(Tuple.Create(pageBlockObj.Attributes.Name, new Point2d(min.X, pageHeight + max.Y), numRows));
                    }
                }
            }
            pageBodies = pageBodies.OrderBy(x => x.Item1).ToList();
        }
        else
        {    // If user doesn't select a page block, or if the page block cannot be used for placement...
            GetOption getPageOption = new GetOption();
            getPageOption.AcceptNothing(true);
            getPageOption.SetCommandPrompt("Set page margins");
            getPageOption.AddOptionDouble("TopMargin", ref topMargin, "Set top margin");
            getPageOption.AddOptionDouble("BottomMargin", ref bttmMargin, "Set bottom margin");
            getPageOption.AddOptionDouble("LeftMargin", ref leftMargin, "Set left margin");
            while (true)
            {
                GetResult getPageOptionResult = getPageOption.Get();

                if (getPageOptionResult == GetResult.Nothing)
                {
                    // User pressed Enter
                    int numRows = (int)Math.Round((pageHeight - topMargin.CurrentValue - bttmMargin.CurrentValue) / rowHeight);
                    pageBodies.Add(Tuple.Create("", new Point2d(leftMargin.CurrentValue, pageHeight - topMargin.CurrentValue), numRows));
                    break; // Exit the loop
                }
                if (getPageOptionResult == GetResult.Cancel)
                {
                    // User pressed Escape
                    RhinoApp.WriteLine("Cancelling command because margin option was cancelled.");
                    return Result.Cancel;
                }
            }
        }

        // CREATING THE POSITIONS FOR EACH ROW BLOCK - ACCOUNTS FOR MULTIPLE PAGE-BODIES (COLUMNS, FOR EXAMPLE)
        int numRowsPerPage = 0;
        foreach (var pageBody in pageBodies)
        {
            double x = pageBody.Item2.X;
            for (int i = 0; i < pageBody.Item3; i++)
            {
                double y = pageBody.Item2.Y - i * rowHeight;
                rowPositions.Add(new Point2d(x, y));
                numRowsPerPage++;
            }
        }

        int numPages = (int)Math.Ceiling((double)sortedObjects.Count() / numRowsPerPage);

        DimensionStyle dimStyle = doc.DimStyles.Current;
        UnitSystem unitSystemFrom = doc.ModelUnitSystem;
        UnitSystem unitSystemTo = dimStyle.DimensionLengthDisplayUnit(doc.RuntimeSerialNumber);
        DimensionStyle.LengthDisplay lengthDisplay = dimStyle.DimensionLengthDisplay;
        int precision = dimStyle.ToleranceResolution;

        var userInstructionResult = Dialogs.ShowMessage("Creating Parts Table... Do not interact with the Rhino document until process is finished (unless to terminate the command, in which case press Escape).", "Instruction", ShowMessageButton.OK, ShowMessageIcon.Exclamation);
        if (userInstructionResult == ShowMessageResult.Cancel)
        {
            return Result.Cancel;
        }

        // BUILDING TABLE (DETAILS + ROW BLOCKS)
        int j = numRowsPerPage; // Starting our row iterator at the max rows-per-page so we trigger the adding of a new page at the beginning of the loop
        int currentPage = 0;
        string pageName = pageView.PageName;

        doc.Objects.UnselectAll();

        foreach (var objectAndQuantity in sortedObjects.Values)
        {
            if (m_escape_key_pressed)
            {
                RhinoApp.WriteLine("Command cancelled by user.");
                return Result.Cancel;
            }

            // If we've run out of room, create a new page and continue on
            if (j >= numRowsPerPage)
            {
                currentPage++;

                // CREATING NEW LAYOUT (UNLESS WE ARE ON THE FIRST PAGE)
                if (currentPage != 1)
                {
                    RhinoPageView newPageView = doc.Views.AddPageView($"{pageName}({currentPage.ToString()})", pageWidth, pageHeight);
                    doc.Views.ActiveView = newPageView;
                    pageView = newPageView;
                }

                // ADDING PAGE BLOCK TO THE LAYOUT
                if (pageBlockIsValid)
                {
                    ObjectAttributes pageInstanceAttributes = new ObjectAttributes();
                    pageInstanceAttributes.ViewportId = pageView.MainViewport.Id;
                    RhinoObject pageInstance = AddBlockToLayout(doc, pageBlock.Index, new Point2d(0, pageHeight), pageInstanceAttributes);

                    string pageDimUnits = GetDimUnits(_pageAttributes["DimUnits"].Item4, unitSystemTo);

                    if (_pageAttributes["Page"].Item1) { pageInstance.Attributes.SetUserString("Page", currentPage.ToString()); }
                    if (_pageAttributes["NumPages"].Item1) { pageInstance.Attributes.SetUserString("NumPages", numPages.ToString()); }
                    if (_pageAttributes["DimUnits"].Item1) { pageInstance.Attributes.SetUserString("DimUnits", pageDimUnits); }
                    if (_pageAttributes["Notes"].Item1) { pageInstance.Attributes.SetUserString("Notes", " "); }
                }
                doc.Views.Redraw();
                j = 0;
            }

            List<RhinoObject> rObjs = objectAndQuantity.Item1;
            List<string> names = new List<string>();
            int quantity = objectAndQuantity.Item2;
            List<string> objectIds = new List<string>();
            List<string> layers = new List<string>();
            List<string> materials = new List<string>();
            List<string> colors = new List<string>();
            var planes = new List<(Plane, double)>();

            foreach (RhinoObject rObj in rObjs)
            {
                if (rObj is InstanceObject instanceObject)   // If we are dealing with a block instance
                {
                    names.Add(instanceObject.InstanceDefinition.Name);    // Name of block instance
                }
                else
                {
                    names.Add(rObj.Attributes.Name);
                }
                objectIds.Add(rObj.Id.ToString());
                layers.Add(doc.Layers.FindIndex(rObj.Attributes.LayerIndex).Name);
                Color drawColor = rObj.Attributes.DrawColor(doc);
                string hexColor = ColorTranslator.ToHtml(drawColor);
                colors.Add(hexColor);

                // This is an expensive calculation, so only do it if we are planning on writing dimensions
                if (getDims)
                {
                    var faces = GetFaces(rObj, doc.ModelAbsoluteTolerance);
                    planes.Add(GetMajorityPlane(faces, doc.ModelAbsoluteTolerance));
                }

                if (rObj.RenderMaterial != null)
                {
                    materials.Add(rObj.RenderMaterial.Name);
                }
                else
                {
                    materials.Add("None");
                }
            }

            string name = " ";
            string objectId = " ";
            string layer = " ";
            string material = "None";
            string color = " ";
            string dimUnits = " ";

            if (_rowAttributes["Name"].Item1)
            {
                name = HandleGroup(_rowAttributes["Name"].Item4, names);
            }
            if (_rowAttributes["ObjectId"].Item1)
            {
                objectId = HandleGroup(_rowAttributes["ObjectId"].Item4, objectIds);
            }
            if (_rowAttributes["Layer"].Item1)
            {
                layer = HandleGroup(_rowAttributes["Layer"].Item4, layers);
            }
            if (_rowAttributes["Material"].Item1)
            {
                material = HandleGroup(_rowAttributes["Material"].Item4, materials);
            }
            if (_rowAttributes["Color"].Item1)
            {
                color = HandleGroup(_rowAttributes["Color"].Item4, colors);
            }

            BoundingBox boundingBox = BoundingBox.Empty;
            Plane majorityPlane = planes.OrderBy(a => a.Item2).ToList().LastOrDefault().Item1;
            string dimX = " ";
            string dimY = " ";
            string dimZ = " ";
            string area = " ";

            if (getDims)
            {
                double areaDbl = 0.0;
                foreach (RhinoObject rObj in rObjs)
                {
                    areaDbl += GetArea(rObj);
                    boundingBox.Union(rObj.Geometry.GetBoundingBox(majorityPlane));
                }
                Vector3d dimensionXYZ = boundingBox.Diagonal;
                dimX = FormatValue(dimensionXYZ.X, unitSystemFrom, unitSystemTo, lengthDisplay, precision, false);
                dimY = FormatValue(dimensionXYZ.Y, unitSystemFrom, unitSystemTo, lengthDisplay, precision, false);
                dimZ = FormatValue(dimensionXYZ.Z, unitSystemFrom, unitSystemTo, lengthDisplay, precision, false);
                double scaleFactor = RhinoMath.UnitScale(unitSystemFrom, unitSystemTo);
                double scaledArea = areaDbl * scaleFactor;
                area = Localization.FormatArea(scaledArea, unitSystemTo, dimStyle, false);

                dimUnits = GetDimUnits(_rowAttributes["DimUnits"].Item4, unitSystemTo);
            }

            name = (name == "" || name == null) ? " " : name;
            objectId = (objectId == "" || objectId == null) ? " " : objectId;
            layer = (layer == "" || layer == null) ? " " : layer;
            material = (material == "" || material == null) ? " " : material;
            color = (color == "" || color == null) ? " " : color;
            dimUnits = (dimUnits == "" || dimUnits == null) ? " " : dimUnits;

            Point2d rowStart = rowPositions[j];

            var rowInstance = AddBlockToLayout(doc, rowBlock.Index, new Point2d(rowStart.X, rowStart.Y));

            if (_rowAttributes["Name"].Item1) { rowInstance.Attributes.SetUserString("Name", name); }
            if (_rowAttributes["ObjectId"].Item1) { rowInstance.Attributes.SetUserString("ObjectId", objectId); }
            if (_rowAttributes["Material"].Item1) { rowInstance.Attributes.SetUserString("Material", material); }
            if (_rowAttributes["Layer"].Item1) { rowInstance.Attributes.SetUserString("Layer", layer); }
            if (_rowAttributes["Color"].Item1) { rowInstance.Attributes.SetUserString("Color", color); }
            if (_rowAttributes["DimX"].Item1) { rowInstance.Attributes.SetUserString("DimX", dimX); }
            if (_rowAttributes["DimY"].Item1) { rowInstance.Attributes.SetUserString("DimY", dimY); }
            if (_rowAttributes["DimZ"].Item1) { rowInstance.Attributes.SetUserString("DimZ", dimZ); }
            if (_rowAttributes["DimXYZ"].Item1) { rowInstance.Attributes.SetUserString("DimXYZ", $"{dimX}x{dimY}x{dimZ}"); }
            if (_rowAttributes["Area"].Item1) { rowInstance.Attributes.SetUserString("Area", area); }
            if (_rowAttributes["DimUnits"].Item1) { rowInstance.Attributes.SetUserString("DimUnits", dimUnits); }
            if (_rowAttributes["Quantity"].Item1) { rowInstance.Attributes.SetUserString("Quantity", quantity.ToString()); }
            if (_rowAttributes["PageRowNum"].Item1) { rowInstance.Attributes.SetUserString("PageRowNum", (j + 1).ToString()); }
            if (_rowAttributes["TotalRowNum"].Item1) { rowInstance.Attributes.SetUserString("TotalRowNum", ((currentPage-1) * numRowsPerPage + j + 1).ToString()); }
            if (_rowAttributes["NumPageRows"].Item1) { rowInstance.Attributes.SetUserString("NumPageRows", numRowsPerPage.ToString()); }
            if (_rowAttributes["NumTotalRows"].Item1) { rowInstance.Attributes.SetUserString("NumTotalRows", sortedObjects.Count().ToString()); }
            if (_rowAttributes["QuantityMultiplier"].Item1) { rowInstance.Attributes.SetUserString("QuantityMultiplier", "1"); }
            if (_rowAttributes["Finish"].Item1) { rowInstance.Attributes.SetUserString("Finish", " "); }
            if (_rowAttributes["Assembly"].Item1) { rowInstance.Attributes.SetUserString("Assembly", " "); }
            if (_rowAttributes["Notes"].Item1) { rowInstance.Attributes.SetUserString("Notes", " "); }

            List<Guid> groupIds = new List<Guid>();

            // CREATING THE DETAILS
            for (int i = 0; i < detailPt0.Count; i ++)
            {
                var view = views[i % views.Count];
                string detailCurveName = detailPt0[i].Item1;
                // "$DETAIL1_Top" -> "Top". Exact match, any case; otherwise keep the cycled view.
                int suffixStart = detailCurveName.LastIndexOf('_');
                if (suffixStart >= 0)
                {
                    string suffix = detailCurveName.Substring(suffixStart + 1);
                    var match = views.FirstOrDefault(v => string.Equals(v.Item1, suffix, StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                        view = match;
                }
                var pt0 = detailPt0[i].Item2;
                var pt1 = detailPt1[i].Item2;

                Point2d corner0 = rowStart + pt0;
                Point2d corner1 = rowStart + pt1;

                DetailViewObject detail = pageView.AddDetailView(
                    view.Item1,
                    corner0,
                    corner1,
                    DefinedViewportProjection.Top
                );

                if (detail == null)
                {
                    RhinoApp.WriteLine("Failed to create detail view.");
                }
                else
                {
                    RhinoViewport detailViewport = detail.Viewport;
                    // World Z is up on screen, as in Rhino's own views. Top and Bottom look along Z, so world Y is up there.
                    Vector3d direction = view.Item2;
                    direction.Unitize();
                    Vector3d up = direction.IsParallelTo(Vector3d.ZAxis) != 0 ? Vector3d.YAxis : Vector3d.ZAxis;
                    up -= (up * direction) * direction;
                    up.Unitize();
                    detailViewport.SetCameraDirection(direction, false);
                    detailViewport.CameraUp = up;
                    if (perspectiveProjection)
                    {
                        detailViewport.ChangeToPerspectiveProjection(true, 50);
                    }
                    detail.CommitViewportChanges();
                    detail.IsActive = true;
                    foreach (RhinoObject rO in rObjs)
                    {
                        rO.Select(true, true, true, true, true, true);
                    }
                    RhinoApp.RunScript("_Zoom Selected", false);
                    if (isolate)
                    {
                        RhinoApp.RunScript("_Invert _HideInDetail", false);
                    }
                    detailViewport.DisplayMode = selectedDisplayMode; // Example: "Wireframe", "Shaded", "Rendered"
                    detail.CommitViewportChanges();
                    detail.IsActive = false;
                    groupIds.Add(detail.Id);
                }
            }

            groupIds.Add(rowInstance.Id);
            doc.Groups.Add(groupIds);

            //doc.Views.Redraw();
            j++;
        }
        doc.Views.Redraw();

        return Result.Success;
    }

    private static double GetArea(RhinoObject rObj)
    {
        double area = 0.0;
        GeometryBase geometry = rObj.Geometry;

        if (rObj is InstanceObject instanceObject)
        {
            foreach (RhinoObject instanceMember in instanceObject.InstanceDefinition.GetObjects())
            {
                area += GetArea(instanceMember);
            }
        }
        else
        {
            var amp = AreaMassProperties.Compute(new GeometryBase[1] { rObj.Geometry });
            if (amp != null)
            {
                area += amp.Area;
            }
        }
        return area;
    }

    // Supports Breps, Extrusions, Surfaces, SubDs and Meshes
    private static List<SurfaceProxy> GetFaces(RhinoObject rObj, double tolerance)
    {
        List<SurfaceProxy> faces = new List<SurfaceProxy>();
        Plane plane = new Plane();
        GeometryBase geo = rObj.Geometry;

        if (rObj is InstanceObject instanceObject)
        {
            foreach (RhinoObject instanceMember in instanceObject.InstanceDefinition.GetObjects())
            {
                faces.AddRange(GetFaces(instanceMember, tolerance));
            }
        }
        else if (geo.GetType() == typeof(SubD))
        {
            geo = (geo as SubD).ToBrep();
        }
        else if (geo.GetType() == typeof(Extrusion))
        {
            geo = (geo as Extrusion).ToBrep();
        }

        if (geo.GetType() == typeof(Brep))
        {
            foreach (BrepFace face in (geo as Brep).Faces)
            {
                if (face.TryGetPlane(out plane))
                {
                    faces.Add(face);
                }
            }
        }
        else if (geo.GetType() == typeof(Mesh))
        {
            Mesh mesh = (geo as Mesh);
            foreach (MeshFace face in mesh.Faces)
            {
                List<int> vertexIndices = new List<int> { face.A, face.B, face.C, face.D };
                vertexIndices = vertexIndices.Distinct().ToList();
                List<Point3d> vertices = new List<Point3d>();
                List<Vector3d> normals = new List<Vector3d>();
                foreach (int index in vertexIndices)
                {
                    vertices.Add(mesh.Vertices[index]);
                    normals.Add(mesh.Normals[index]);
                }
                Point3d origin = new Point3d(vertices.Average(v => v.X), vertices.Average(v => v.Y), vertices.Average(v => v.Z));
                Vector3d normal = new Vector3d(vertices.Average(n => n.X), vertices.Average(n => n.Y), vertices.Average(n => n.Z));
                Brep surface = null;

                if (face.IsTriangle)
                {
                    surface = Brep.CreateFromCornerPoints(vertices[0], vertices[1], vertices[2], tolerance);
                }
                else
                {
                    surface = Brep.CreateFromCornerPoints(vertices[0], vertices[1], vertices[2], vertices[3], tolerance);
                }
                faces.Add(surface.Faces[0]);
            }
        }
        else if (geo.GetType() == typeof(Surface))
        {
            if ((geo as Surface).TryGetPlane(out plane))
            {
                faces.Add((geo as Surface).ToBrep().Faces[0]);
            }
        }
        return faces;
    }

    private static (Plane, double) GetMajorityPlane(List<SurfaceProxy> faces, double tolerance)
    {
        if (faces == null || faces.Count == 0)
            return (Plane.Unset, 0.0);

        int count = faces.Count;

        // Cache planes and areas for major speed-up
        var planes = new Plane[count];
        var areas = new double[count];
        var valid = new bool[count];  // whether the plane is valid

        for (int i = 0; i < count; i++)
        {
            Plane p;
            if (faces[i].TryGetPlane(out p))
            {
                planes[i] = p;
                valid[i] = true;

                AreaMassProperties amp = AreaMassProperties.Compute(faces[i]);
                areas[i] = (amp != null ? amp.Area : 0.0);
            }
            else
            {
                valid[i] = false;
                areas[i] = 0.0;
            }
        }

        // Track accumulated area for each face's plane
        var totalAreas = new double[count];

        // Compare each face with every other face ONCE
        for (int i = 0; i < count; i++)
        {
            if (!valid[i])
                continue;

            Plane pi = planes[i];
            double sum = 0.0;

            for (int j = 0; j < count; j++)
            {
                if (i == j || !valid[j])
                    continue;

                if (pi.IsCoplanar(planes[j], tolerance))
                {
                    sum += areas[j];
                }
            }

            totalAreas[i] = sum;
        }

        // Find index of max area (fastest possible: no LINQ!)
        int maxIndex = 0;
        double maxArea = totalAreas[0];

        for (int i = 1; i < count; i++)
        {
            if (totalAreas[i] > maxArea)
            {
                maxArea = totalAreas[i];
                maxIndex = i;
            }
        }

        Plane majorityPlane = planes[maxIndex];
        return (majorityPlane, maxArea);
    }


    private static RhinoObject AddBlockToLayout(RhinoDoc doc, int blockIndex, Point2d insertionPoint, ObjectAttributes attributes = null)
    {
        Plane targetPlane = new Plane(new Point3d(insertionPoint.X, insertionPoint.Y, 0), Vector3d.ZAxis);
        Transform xform = Transform.PlaneToPlane(Plane.WorldXY, targetPlane);

        Guid instanceId = doc.Objects.AddInstanceObject(blockIndex, xform, attributes);
        if (instanceId == Guid.Empty)
        {
            RhinoApp.WriteLine("Failed to add block instance.");
            return null;
        }
        else
        {
            return doc.Objects.Find(instanceId);
        }
    }

    private static T GetMostCommonItem<T>(List<T> list)
    {
        if (list == null || !list.Any())
        {
            return default(T);
        }

        var mostCommon = list.GroupBy(i => i)
                             .OrderByDescending(grp => grp.Count())
                             .Select(grp => grp.Key)
                             .First();

        return mostCommon;
    }

    private static string GetStringIntersection(List<string> strings)
    {
        // Check if the list is null or empty
        if (strings == null || strings.Count == 0)
        {
            return "";
        }

        strings.RemoveAll(string.IsNullOrEmpty);
        var sortedWords = strings.OrderBy(s => s.Length).ToList();
        if (sortedWords.Count == 0)
        {
            return "";
        }
        string shortest = sortedWords[0];
        var otherWords = sortedWords.Skip(1).ToArray();

        // Iterate through all possible substrings of the shortest word, from longest to shortest
        for (int length = shortest.Length; length > 0; length--)
        {
            for (int startIndex = 0; startIndex <= shortest.Length - length; startIndex++)
            {
                string subStr = shortest.Substring(startIndex, length);

                // Check if this substring is present in all other words
                if (otherWords.All(s => s.Contains(subStr)))
                {
                    return subStr; // Found the longest
                }
            }
        }

        return string.Empty; // No common substring found
    }

    private static double ToTolerance(double value, double tolerance)
    {
        return Math.Round(value / tolerance) * tolerance;
    }
    private static string FormatValue(double value, UnitSystem from, UnitSystem to, DimensionStyle.LengthDisplay lengthDisplay, int precision, bool includeUnit = true)
    {
        double scaleFactor = RhinoMath.UnitScale(from, to);

        double scaledValue = value * scaleFactor;

        Rhino.UI.DistanceDisplayMode distanceDisplayMode = Rhino.UI.DistanceDisplayMode.Decimal;

        if (lengthDisplay == DimensionStyle.LengthDisplay.InchesFractional)
        {
            distanceDisplayMode = Rhino.UI.DistanceDisplayMode.Fractional;
        }
        else if (lengthDisplay == DimensionStyle.LengthDisplay.FeetAndInches)
        {
            distanceDisplayMode = Rhino.UI.DistanceDisplayMode.FeetInches;
        }

        string formattedNumber = Localization.FormatNumber(scaledValue, to, distanceDisplayMode, precision, includeUnit);
        // Replace "-x/y" fractions with "[[x/y]]" fractions
        if (formattedNumber.Contains('-'))
        {
            string[] integerFraction = formattedNumber.Split('-');
            formattedNumber = $"{integerFraction[0]}[[{integerFraction[1]}]]";

            // For some reason evaluating stacked fractions in text fields only works when the stacked fraction is preceeded by a character seems like an established bug.
            //if (integerFraction.Length == 1)
            //{
            //    formattedNumber = $"[[{integerFraction[0]}]]";  // If the whole number is a fraction
            //}
            //else
            //{
            //    formattedNumber = $"{integerFraction[0]}[[{integerFraction[1]}]]";  // If the number is an integer + fraction
            //}
        }
        return formattedNumber;
    }
    private static string SpliceText(string text, int lineLength)
    {
        var paragraphs = text.Split(new string[] { "\n" }, StringSplitOptions.None);
        List<string>splicedText = new List<string>();

        foreach (var paragraph in paragraphs)
        {
            var charCount = 0;
            var lines = paragraph.Split(new string[] { " " }, StringSplitOptions.None)
                        .GroupBy(w => (charCount += w.Length + 1) / lineLength)
                        .Select(g => string.Join(" ", g));
            splicedText.Add(String.Join("\n", lines.ToArray()));
        }

        return String.Join("\n", splicedText.ToArray());
    }

    private static string GetDimUnits(int style, UnitSystem unitSystem)
    {
        if (style == 0)
        {
            return unitSystem.ToString();
        }
        else
        {
            if (unitSystem == UnitSystem.Centimeters)
            {
                return "cm";
            }
            else if (unitSystem == UnitSystem.Feet)
            {
                return "'";
            }
            else if (unitSystem == UnitSystem.Inches)
            {
                return "\"";
            }
            else if (unitSystem == UnitSystem.Kilometers)
            {
                return "km";
            }
            else if (unitSystem == UnitSystem.Meters)
            {
                return "m";
            }
            else if (unitSystem == UnitSystem.Microinches)
            {
                return "µin";
            }
            else if (unitSystem == UnitSystem.Microns)
            {
                return "µm";
            }
            else if (unitSystem == UnitSystem.Miles)
            {
                return "mi";
            }
            else if (unitSystem == UnitSystem.Millimeters)
            {
                return "mm";
            }
            else if (unitSystem == UnitSystem.Nanometers)
            {
                return "nm";
            }
            else if (unitSystem == UnitSystem.Yards)
            {
                return "yd";
            }
            return "";
        }
    }
}
