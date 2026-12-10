using System.Collections.Frozen;

namespace CEF
{

    internal static class I18n
    {
     public static FrozenDictionary<string, string> translateTableNames;
    //special cases 
       public const string SplitChar = ","; //not to be localizable
       public const string GroupingKey = "@"; //not to be localizable

       public const string SnapPoint = "Pnt";
       public const string SnapEnd = "End";
       public const string SnapCenter ="Cen";
       public const string SnapNear ="Nea";
       public const string SnapPerpendicular = "Per";
        public const string LocalsDir = "Locals";
        public const string BaseFile = "I18n.txt";

        private static readonly object Sync = new object();
        private static Dictionary<string, string> _translations =
            new Dictionary<string, string>(StringComparer.Ordinal);
        //----

        public static string Lang { get; private set; } = "";

        static I18n()
        {
            Init();
        }


        public static void Init(string lang = null)
        {
            lock (Sync)
            {
                string selectedLanguage = lang ??"";

                selectedLanguage = (selectedLanguage ?? "").Trim();

                string directory = Path.Combine(AppContext.BaseDirectory, LocalsDir);
                string basePath = Path.Combine(directory, BaseFile);

                // El archivo base se mantiene como catálogo de claves.
                var translations = new Dictionary<string, string>(StringComparer.Ordinal);
                LoadFile(basePath, translations, onlyMissing: false);

                if (!string.IsNullOrEmpty(selectedLanguage))
                {
                    string localizedPath = Path.Combine(
                        directory, selectedLanguage + "_" + BaseFile);

                    // Los valores del idioma activo sobrescriben los valores base.
                    LoadFile(localizedPath, translations, onlyMissing: false);
                }

                _translations = translations;
                Lang = selectedLanguage;
            }

            setTableNames();
        }


        public static string T(string defaultText)
        {
            if (defaultText == null)
                return null;

            var snapshot = _translations;
            return snapshot.TryGetValue(defaultText, out string translated)
                ? translated
                : defaultText;
        }

        private static void LoadFile(
            string path,
            Dictionary<string, string> destination,
            bool onlyMissing)
        {
            if (!File.Exists(path))
                return;

            foreach (string line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                    continue;

                int separator = line.IndexOf('→');
                if (separator < 0)
                    continue;

                string key = line.Substring(0, separator);
                string value = line.Substring(separator + 1);

                if (key.Length == 0)
                    continue;

                if (!onlyMissing || !destination.ContainsKey(key))
                    destination[key] = value;
            }
        }
        public static void setTableNames(){
        translateTableNames = new Dictionary<string, string>
        {
            ["gridCoordsX"] = T("X Coordinates"),
            ["gridCoordsY"] = T("Y Coordinates"),
            ["gridCoordsZ"] = T("Z Coordinates"),
            ["barThermalLoads"] =T("Bar Thermal Loads"),
            ["programParams"] = T("Program Parameters"),
            ["loadCombs"] = T("Load Combinations"),
            ["loadCases"] = T("Load Cases"),
            ["nodalDisplacements"] = T("Nodal Displacements"),
            ["nodalReactions"] = T("Nodal Reactions"),
            ["nodalRestraints"] = T("Nodal Restraints"),
            ["nodes"] = T("Nodes"),
            ["nodalLoads"] = T("Nodal Loads"),
            ["materials"] = T("Materials"),
            ["sections"] = T("Sections"),
            ["bars"] = T("Bars"),
            ["barDistrLoads"] = T("Distributed Loads on Bars"),
            ["barPunctLoads"] = T("Point Loads on Bars"),
            ["barInternForces"] = T("Internal Forces in Bars"),
            ["nodalConstraints"] = T("Kinematic Constraints"),
            ["Name"] = T("Name"),
            ["Type"] = T("Type"),
            ["Value"] = T("Value"),
            ["Coord"] = T("Coordinate"),
            ["coordSys"] = T("Coordinate System"),
            ["label"] = T("Label"),
            ["startNode"] = T("Start Node"),
            ["endNode"] = T("End Node"),
            ["Case"] = T("Case"),
            ["Distance"] = T("Distance"),
            ["MaterialID"] = T("Material ID"),
            ["SectionID"] = T("Section ID"),
            ["MaterialName"] = T("Material Name"),
            ["SectionName"] = T("Section Name"),
            ["unused"] = T("Unused"),
            ["Rotation"] = T("Rotation"),
            ["releases"] = T("DOF Releases"),
            ["offsetY"] = T("Insertion Point Y"),
            ["offsetZ"] = T("Insertion Point Z"),
            ["masterNodeID"] = T("Master Node"),
            ["nodesIDList"] = T("Node List"),
            ["areaSections"] = T("Area Sections"),
            ["areas"] = T("Areas"),
            ["designBars"] = T("Beams & Columns Desing"),
            ["designFootings"] = T("Footings Desing"),
        }.ToFrozenDictionary();
    }}

    
}
