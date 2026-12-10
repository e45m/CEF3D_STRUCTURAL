using System.Text;
namespace CEF;
internal static class DataMagrIO
{
    internal static ModelDB mdb ;
    internal static string ruta;
   



    public static void SaveModelFile()
    {
        using var sw = new StreamWriter(ruta, false, Encoding.UTF8);
        sw.Write(SaveToStream());
    }


    public static string  SaveToStream()
    {
         var sw = new StringBuilder();
        sw.AppendLine("CEF3D_File_ver=0");
        void W(string table, IEnumerable<string> rows)
        {
            sw.AppendLine(table);
            foreach (var r in rows)
                sw.AppendLine(r);
        }
        W("programParams",
            mdb.programParams.Select(x =>
                $"Name={x.Name}\tValue={x.Value}"));
        W("materials",
            mdb.materials.Select(x =>
                $"ID={x.ID}\tName={x.Name}\tType={x.Type}\tv={x.v}\tE={x.E}\tG={x.G}\tM={x.M}\tW={x.W}\tfc={x.fc}\tfy={x.fy}\tfu={x.fu}"));
        W("sections",
            mdb.sections.Select(x =>
                $"ID={x.ID}\tName={x.Name}\tType={x.Type}\tMaterialID={x.MaterialID}\tMaterialName={x.MaterialName}\th={x.h}\tb={x.b}\ttw={x.tw}\ttf={x.tf}\tAg={x.Ag}\tIyy={x.Iyy}\tIzz={x.Izz}\tIyz={x.Iyz}\tTor={x.Tor}\tAcyy={x.Acyy}\tAczz={x.Aczz}\tSyy={x.Syy}\tSzz={x.Szz}\tPyy={x.Pyy}\tPzz={x.Pzz}\tryy={x.ryy}\trzz={x.rzz}"));
        W("gridCoordsX", mdb.gridCoordsX.Select(x => $"ID={x.ID}\tCoord={x.Coord}\tcoordSys={x.coordSys}"));
        W("gridCoordsY", mdb.gridCoordsY.Select(x => $"ID={x.ID}\tCoord={x.Coord}\tcoordSys={x.coordSys}"));
        W("gridCoordsZ", mdb.gridCoordsZ.Select(x => $"ID={x.ID}\tCoord={x.Coord}\tcoordSys={x.coordSys}"));
        W("nodes",
            mdb.nodes.Select(x =>
                $"ID={x.ID}\tlabel={x.label}\tX={x.X}\tY={x.Y}\tZ={x.Z}"));
        W("bars",
            mdb.bars.Select(x =>
                $"ID={x.ID}\tlabel={x.label}\tstartNode={x.startNode}\tendNode={x.endNode}\tSectionID={x.SectionID}\tSectionName={x.SectionName}\tunused={x.unused}\tRotation={x.Rotation}\treleases={x.releases}\toffsetY={x.offsetY}\toffsetZ={x.offsetZ}"));
        W("nodalRestraints",
            mdb.nodalRestraints.Select(x =>
                $"ID={x.ID}\tux={x.ux}\tuy={x.uy}\tuz={x.uz}\trx={x.rx}\try={x.ry}\trz={x.rz}"));
        W("nodalConstraints",
            mdb.nodalConstraints.Select(x =>
                $"ID={x.ID}\tlabel={x.label}\tType={x.Type}\tnodesIDList={x.nodesIDList}\tmasterNodeID={x.masterNodeID}"));
        W("loadCases",
            mdb.loadCases.Select(x =>
                $"ID={x.ID}\tName={x.Name}\tType={x.Type}"));
        W("loadCombs",
            mdb.loadCombs.Select(x =>
                $"ID={x.ID}\tName={x.Name}\tType={x.Type}\tCase={x.Case}\tFactor={x.Factor}"));
        W("nodalLoads",
            mdb.nodalLoads.Select(x =>
                $"ID={x.ID}\tNodeID={x.NodeID}\tCase={x.Case}\tFx={x.Fx}\tfy={x.Fy}\tFz={x.Fz}\tMx={x.Mx}\tMy={x.My}\tMz={x.Mz}"));
        W("barDistrLoads",
            mdb.barDistrLoads.Select(x =>
                $"ID={x.ID}\tBarID={x.BarID}\tl1={x.l1}\tl2={x.l2}\tBarID={x.BarID}\tCase={x.Case}\tType={x.Type}\tFx={x.Flx}\tFy={x.Fly}\tFz={x.Flz}"));
        W("barPunctLoads",
            mdb.barPunctLoads.Select(x =>
                $"ID={x.ID}\tl1={x.l1}\tBarID={x.BarID}\tCase={x.Case}\tType={x.Type}\tFx={x.Fx}\tfy={x.Fy}\tFz={x.Fz}\tMx={x.Mx}\tMy={x.My}\tMz={x.Mz}"));
        W("barThermalLoads",
            mdb.barThermalLoads.Select(x =>
                $"ID={x.ID}\tBarID={x.BarID}\tCase={x.Case}\textTheperature={x.extTheperature}\tintThemperature={x.intThemperature}\tb={x.b}\th={x.h}"));
        W("nodalDisplacements",
            mdb.nodalDisplacements.Select(x =>
                $"ID={x.ID}\tNodeID={x.NodeID}\tCase={x.Case}\tdx={x.dx}\tdy={x.dy}\tdz={x.dz}\trx={x.rx}\try={x.ry}\trz={x.rz}"));
        W("nodalReactions",
            mdb.nodalReactions.Select(x =>
                $"ID={x.ID}\tNodeID={x.NodeID}\tCase={x.Case}\tFx={x.Fx}\tfy={x.Fy}\tFz={x.Fz}\tMx={x.Mx}\tMy={x.My}\tMz={x.Mz}"));
        W("barInternForces",
            mdb.barInternForces.Select(x =>
                $"ID={x.ID}\tBarID={x.BarID}\tCase={x.Case}\tSubdivision={x.St}\tDistance={x.Pos}\tFxi={x.Fxi}\tFyi={x.Fyi}\tFzi={x.Fzi}\tMxi={x.Mxi}\tMyi={x.Myi}\tMzi={x.Mzi}\tFxj={x.Fxj}\tFyj={x.Fyj}\tFzj={x.Fzj}\tMxj={x.Mxj}\tMyj={x.Myj}\tMzj={x.Mzj}"));
         W("areaSections",
            mdb.areaSections.Select(x =>
               $"ID={x.ID}\tName={x.Name}\tKind={x.Kind}\tMaterialID={x.MaterialID}\tMaterialName={x.MaterialName}\tThickness={x.Thickness}"));
         W("areas",
            mdb.areas.Select(x =>
                $"ID={x.ID}\tlabel={x.label}\tSectionID={x.SectionID}\tSectionName={x.SectionName}\tNode1={x.Node1}\tNode2={x.Node2}\tNode3={x.Node3}\tNode4={x.Node4}"));
        W("designBars",
            mdb.designBars.Select(x =>
                $"ID={x.ID}\tBarID={x.BarID}\tKind={x.Kind}\tCover={x.Cover}\tfy={x.fy}\tStirrupIdx={x.StirrupIdx}\tLongIdx={x.LongIdx}\tDuctility={x.Ductility}\tSupportW={x.SupportW}\tK={x.K}\tGroup={x.Group}"));
        W("designRecs",
            mdb.designRecs.Select(x =>
                $"ID={x.ID}\tType={x.Type}\tRef={x.Ref}\tData={x.Data}"));
        W("designFootings",
            mdb.designFootings.Select(x =>
                $"ID={x.ID}\tNodeID={x.NodeID}\tB={x.B}\tL={x.L}\tH={x.H}\tQa={x.Qa}\tCover={x.Cover}\tfy={x.fy}\tColX={x.ColX}\tColY={x.ColY}\tServiceCombo={x.ServiceCombo}\tBarIdx={x.BarIdx}\tFric={x.Fric}"));


        return sw.ToString();
    }
    public static void LoadModelFile( bool reload = true)
    {
        if (reload)
            mdb.InitThisClassProperies(); 
        parseFile();
    }


    static void parseFile()
    {
        if (!File.Exists(ruta))
            throw new FileNotFoundException("Archivo no encontrado", ruta);
        string[] lines = File.ReadAllLines(ruta);
        parseStringLines(lines);

    }

   public static void LoadStringFile(string fileDump)
    {
        if (string.IsNullOrEmpty(fileDump)) return;
        if (fileDump=="") return;
        mdb.InitThisClassProperies(); 
        string[] lines = fileDump.Split("\r\n").ToArray();
        parseStringLines(lines);

    }


    static void parseStringLines(string[] lines)
    {

        var Tabla = "";
        foreach(var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.Contains("CEF3D_File_ver=0"))
            {
                continue;
            }
            if (!line.Contains("="))
            {
                Tabla = line;
                continue;
            }
            switch (Tabla)
            {
                case "programParams":
                    programParams(line);
                    break;
                case "materials":
                    materials(line);
                    break;
                case "sections":
                    sections(line);
                    break;
                case "gridCoordsX":
                    gridCoordsX(line);
                    break;
                case "gridCoordsY":
                    gridCoordsY(line);
                    break;
                case "gridCoordsZ":
                    gridCoordsZ(line);
                    break;
                case "nodes":
                    nodes(line);
                    break;
                case "bars":
                    bars(line);
                    break;
                case "nodalRestraints":
                    nodalRestraints(line);
                    break;
                case "nodalConstraints":
                    nodalConstraints(line);
                    break;
                case "loadCases":
                    loadCases(line);
                    break;
                case "loadCombs":
                    loadCombs(line);
                    break;
                case "nodalLoads":
                    nodalLoads(line);
                    break;
                case "barDistrLoads":
                    barDistrLoads(line);
                    break;
                case "barPunctLoads":
                    barPunctLoads(line);
                    break;
                case "barThermalLoads":
                    barThermalLoads(line);
                    break;
                case "nodalDisplacements":
                    nodalDisplacements(line);
                    break;
                case "nodalReactions":
                    nodalReactions(line);
                    break;
                case "barInternForces":
                    barInternForces(line);
                    break;
                case "areaSections":
                    areaSections(line);
                    break;
                case "areas":
                    areas(line);
                    break;
                case "designBars":
                    designBars(line);
                    break;
                case "designFootings":
                    designFootings(line);
                    break;
                case "designRecs":
                    designRecs(line);
                    break;
            }
        }
    }

    static void designBars(string linea)
    {
        var reg = new designBar() { Cover = 0.04, fy = 420000, StirrupIdx = 0, LongIdx = -1, Ductility = 0, SupportW = 0.4, K = 1.0 };
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split('=', 2);
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : "";
            switch (varName)
            {
                case "ID": reg.ID = int.Parse(value); break;
                case "BarID": reg.BarID = int.Parse(value); break;
                case "Kind": reg.Kind = int.Parse(value); break;
                case "Cover": reg.Cover = double.Parse(value); break;
                case "fy": reg.fy = double.Parse(value); break;
                case "Fy": reg.fy = double.Parse(value) * 1000.0; break;   // legacy files: MPa
                case "StirrupIdx": reg.StirrupIdx = int.Parse(value); break;
                case "LongIdx": reg.LongIdx = int.Parse(value); break;
                case "Ductility": reg.Ductility = int.Parse(value); break;
                case "SupportW": reg.SupportW = double.Parse(value); break;
                case "K": reg.K = double.Parse(value); break;
                case "Group": reg.Group = int.Parse(value); break;
            }
        }
        mdb.designBars.Add(reg);
    }
    // Generic design records (configuration, steel / area assignments, persisted results). Data is escaped by Kv: no tab, no new line.
    static void designRecs(string linea)
    {
        var reg = new designRec();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split('=', 2);
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : "";
            switch (varName)
            {
                case "ID": reg.ID = int.Parse(value); break;
                case "Type": reg.Type = value; break;
                case "Ref": reg.Ref = int.Parse(value); break;
                case "Data": reg.Data = value; break;
            }
        }
        mdb.designRecs.Add(reg);
    }
    static void designFootings(string linea)
    {
        var reg = new designFooting() { Qa = 150, Cover = 0.075, fy = 420000, ColX = 0.4, ColY = 0.4, ServiceCombo = "", BarIdx = -1, Fric = 0.4 };
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split('=', 2);
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : "";
            switch (varName)
            {
                case "ID": reg.ID = int.Parse(value); break;
                case "NodeID": reg.NodeID = int.Parse(value); break;
                case "B": reg.B = double.Parse(value); break;
                case "L": reg.L = double.Parse(value); break;
                case "H": reg.H = double.Parse(value); break;
                case "Qa": reg.Qa = double.Parse(value); break;
                case "Cover": reg.Cover = double.Parse(value); break;
                case "fy": reg.fy = double.Parse(value); break;
                case "Fy": reg.fy = double.Parse(value) * 1000.0; break;   // legacy files: MPa
                case "ColX": reg.ColX = double.Parse(value); break;
                case "ColY": reg.ColY = double.Parse(value); break;
                case "ServiceCombo": reg.ServiceCombo = value; break;
                case "BarIdx": reg.BarIdx = int.Parse(value); break;
                case "Fric": reg.Fric = double.Parse(value); break;
            }
        }
        mdb.designFootings.Add(reg);
    }
    static void programParams(string linea)
    {
        var reg = new programParam();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "Name":
                    reg.Name = value;
                    break;
                case "Value":
                    reg.Value = value;
                      break;
               }
        }
        mdb.programParams.Add(reg);
    }
    static void materials(string linea)
    {
       var reg = new Material();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "Name":
                    reg.Name = value;
                    break;
                case "Type":
                    reg.Type = int.Parse(value);
                    break;
                case "v":
                    reg.v = double.Parse(value);
                    break;
                case "E":
                    reg.E = double.Parse(value);
                    break;
                case "G":
                    reg.G = double.Parse(value);
                    break;
                case "M":
                    reg.M = double.Parse(value);
                    break;
                case "W":
                    reg.W = double.Parse(value);
                    break;
                case "fc":
                    reg.fc = double.Parse(value);
                    break;
                case "fy":
                    reg.fy = double.Parse(value);
                    break;
                case "fu":
                    reg.fu = double.Parse(value);
                    break;
            }
        }
        mdb.materials.Add(reg);
    }
    static void sections(string linea)
    {
        var reg = new Section();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : "";
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "Name":
                    reg.Name = value;
                    break;
                case "Type":
                    reg.Type = int.Parse(value);
                    break;
                case "MaterialID":
                    reg.MaterialID = int.Parse(value);
                    break;
                case "MaterialName":
                    reg.MaterialName = value;
                    break;
                case "h":
                    reg.h = double.Parse(value);
                    break;
                case "tw":
                    reg.tw = double.Parse(value);
                    break;
                case "tf":
                    reg.tf = double.Parse(value);
                    break;
                case "Ag":
                    reg.Ag = double.Parse(value);
                    break;
                case "Iyy":
                    reg.Iyy = double.Parse(value);
                    break;
                case "Izz":
                    reg.Izz = double.Parse(value);
                    break;
                case "Iyz":
                    reg.Iyz = double.Parse(value);
                    break;
                case "b":
                    reg.b = double.Parse(value);
                    break;
                case "G":
                    reg.tw = double.Parse(value);
                    break;
                case "M":
                    reg.tf = double.Parse(value);
                    break;
                case "W":
                    reg.Ag = double.Parse(value);
                    break;
                case "fc":
                    reg.Iyy = double.Parse(value);
                    break;
                case "Fy":
                    reg.Izz = double.Parse(value);
                    break;
                case "Fu":
                    reg.Iyz = double.Parse(value);
                    break;
                case "Tor":
                    reg.Tor = double.Parse(value);
                    break;
                case "Acyy":
                    reg.Acyy = double.Parse(value);
                    break;
                case "Aczz":
                    reg.Aczz = double.Parse(value);
                    break;
                case "Syy":
                    reg.Syy = double.Parse(value);
                    break;
                case "Szz":
                    reg.Szz = double.Parse(value);
                    break;
                case "Pyy":
                    reg.Pyy = double.Parse(value);
                    break;
                case "Pzz":
                    reg.Pzz = double.Parse(value);
                    break;
                case "ryy":
                    reg.ryy = double.Parse(value);
                    break;
                case "rzz":
                    reg.rzz = double.Parse(value);
                    break;
            }
        }
        mdb.sections.Add(reg);
    }
    static void gridCoordsX(string linea)
    {
         var reg = new Coordinate();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "Coord":
                    reg.Coord = double.Parse(value);
                    break;
                case "coordSys":
                    reg.coordSys = value;
                    break;              
            }
        }  
            mdb.gridCoordsX.Add(reg);
    }
    static void gridCoordsY(string linea)
    {
        var reg = new Coordinate();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "Coord":
                    reg.Coord = double.Parse(value);
                    break;
                case "coordSys":
                    reg.coordSys = value;
                    break;
            }
        }
            mdb.gridCoordsY.Add(reg);
    }
    static void gridCoordsZ(string linea)
    {
        var reg = new Coordinate();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "Coord":
                    reg.Coord = double.Parse(value);
                    break;
                case "coordSys":
                    reg.coordSys = value;
                    break;
            }
        }
            mdb.gridCoordsZ.Add(reg);
    }
    static void nodes(string linea)
    {
        var reg = new Node();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "label":
                    reg.label = value;
                    break;
                case "X":
                    reg.X = double.Parse(value);
                    break;
                case "Y":
                    reg.Y = double.Parse(value);
                    break;
                case "Z":
                    reg.Z = double.Parse(value);
                    break;
            }
        }
            mdb.nodes.Add(reg);
    }
    static void bars(string linea)
    {
        var reg = new Bar();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "label":
                    reg.label = value;
                    break;
                case "startNode":
                    reg.startNode = int.Parse(value);
                    break;
                case "endNode":
                    reg.endNode = int.Parse(value);
                    break;
                case "SectionID":
                    reg.SectionID = int.Parse(value);
                    break;
                case "SectionName":
                    reg.SectionName = value;
                    break;
                case "unused":
                    reg.unused = int.Parse(value);
                    break;
                case "Rotation":
                    reg.Rotation = double.Parse(value);
                    break;
                case "releases":
                    reg.releases = int.Parse(value);
                    break;
                case "offsetY":
                    reg.offsetY = int.Parse(value);
                    break;
                case "offsetZ":
                    reg.offsetZ = int.Parse(value);
                    break;
            }
        }
            mdb.bars.Add(reg);
    }
    static void nodalRestraints(string linea)
    {
        var reg = new nodalRestraint();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "ux":
                    reg.ux = int.Parse(value);
                    break;
                case "uy":
                    reg.uy = int.Parse(value);
                    break;
                case "uz":
                    reg.uz = int.Parse(value);
                    break;
                case "rx":
                    reg.rx = int.Parse(value);
                    break;
                case "ry":
                    reg.ry = int.Parse(value);
                    break;
                case "rz":
                    reg.rz = int.Parse(value);
                    break;
            }
        }
            mdb.nodalRestraints.Add(reg);
    }
    static void nodalConstraints(string linea)
    {
        var reg = new nodalConstraint();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "label":
                    reg.label = value;
                    break;
                case "type":
                    reg.Type = int.Parse(value);
                    break;
                case "nodesIDList":
                    reg.nodesIDList = value;
                    break;
                case "masterNodeID":
                    reg.masterNodeID = int.Parse(value);
                    break;
                 }
        }
            mdb.nodalConstraints.Add(reg);
    }
    static void loadCases(string linea)
    {
        var reg = new loadCase();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "Name":
                    reg.Name = value;
                    break;
                case "Type":
                    reg.Type = int.Parse(value);
                    break;
            }
        }
            mdb.loadCases.Add(reg);
    }
    static void loadCombs(string linea)
    {
        var reg = new loadComb();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "Name":
                    reg.Name = value;
                    break;
                case "Type":
                    reg.Type = int.Parse(value);
                    break;
                case "Case":
                    reg.Case = int.Parse(value);
                    break;
                case "Factor":
                    reg.Factor = double.Parse(value);
                    break;
            }
        }
            mdb.loadCombs.Add(reg);
    }
    static void nodalLoads(string linea)
    {
        var reg = new nodalLoad();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "NodeID":
                    reg.NodeID = int.Parse(value);
                    break;
                case "Case":
                    reg.Case = int.Parse(value);
                    break;
                case "Fx":
                    reg.Fx = double.Parse(value);
                    break;
                case "Fy":
                    reg.Fy = double.Parse(value);
                    break;
                case "Fz":
                    reg.Fz = double.Parse(value);
                    break;
                case "Mx":
                    reg.Mx = double.Parse(value);
                    break;
                case "My":
                    reg.My = double.Parse(value);
                    break;
                case "Mz":
                    reg.Mz = double.Parse(value);
                    break;
            }
        }
            mdb.nodalLoads.Add(reg);
    }
    static void barDistrLoads(string linea)
    {
        var reg = new barDistrLoad();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "l1":
                    reg.l1 = double.Parse(value);
                    break;
                case "l2":
                    reg.l2 = double.Parse(value);
                    break;
                case "BarID":
                    reg.BarID = int.Parse(value);
                    break;
                case "Type":
                    reg.Type = int.Parse(value);
                    break;                
				case "Case":
                    reg.Case = int.Parse(value);
                    break;
                case "Fx":
                    reg.Flx = double.Parse(value);
                    break;
                case "Fy":
                    reg.Fly = double.Parse(value);
                    break;
                case "Fz":
                    reg.Flz = double.Parse(value);
                    break;

            }
        }
            mdb.barDistrLoads.Add(reg);
    }
    static void barPunctLoads(string linea)
    {
        var reg = new barPunctLoad();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "a":
                    reg.l1 = int.Parse(value);
                    break;
                case "BarID":
                    reg.BarID = int.Parse(value);
                    break;
				case "Type":
                    reg.Type = int.Parse(value);
                    break;
                case "Case":
                    reg.Case = int.Parse(value);
                    break;
                case "Fx":
                    reg.Fx = double.Parse(value);
                    break;
                case "Fy":
                    reg.Fy = double.Parse(value);
                    break;
                case "Fz":
                    reg.Fz = double.Parse(value);
                    break;
                case "Mx":
                    reg.Mx = double.Parse(value);
                    break;
                case "My":
                    reg.My = double.Parse(value);
                    break;
                case "Mz":
                    reg.Mz = double.Parse(value);
                    break;
            }
        }
            mdb.barPunctLoads.Add(reg);
    }
    static void barThermalLoads(string linea)
    {
        var reg = new barThermalLoad();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "BarID":
                    reg.BarID = int.Parse(value);
                    break;
                case "Case":
                    reg.Case = int.Parse(value);
                    break;
                case "TemExterior":
                    reg.extTheperature = double.Parse(value);
                    break;
                case "TemInterior":
                    reg.intThemperature = double.Parse(value);
                    break;
                case "b":
                    reg.b = double.Parse(value);
                    break;
                case "h":
                    reg.h = double.Parse(value);
                    break;
            }
        }
            mdb.barThermalLoads.Add(reg);
    }
    static void nodalDisplacements(string linea)
    {
        var reg = new nodalDisplacement();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "NodeID":
                    reg.NodeID = int.Parse(value);
                    break;
                case "Case":
                    reg.Case = int.Parse(value);
                    break;
                case "dx":
                    reg.dx = double.Parse(value);
                    break;
                case "dy":
                    reg.dy = double.Parse(value);
                    break;
                case "dz":
                    reg.dz = double.Parse(value);
                    break;
                case "rx":
                    reg.rx = double.Parse(value);
                    break;
                case "ry":
                    reg.ry = double.Parse(value);
                    break;
                case "rz":
                    reg.rz = double.Parse(value);
                    break;
            }
        }
            mdb.nodalDisplacements.Add(reg);
    }
    static void nodalReactions(string linea)
    {
        var reg = new nodalReaction();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "NodeID":
                    reg.NodeID = int.Parse(value);
                    break;
                case "Case":
                    reg.Case = int.Parse(value);
                    break;
                case "Fx":
                    reg.Fx = double.Parse(value);
                    break;
                case "Fy":
                    reg.Fy = double.Parse(value);
                    break;
                case "Fz":
                    reg.Fz = double.Parse(value);
                    break;
                case "Mx":
                    reg.Mx = double.Parse(value);
                    break;
                case "My":
                    reg.My = double.Parse(value);
                    break;
                case "Mz":
                    reg.Mz = double.Parse(value);
                    break;
            }
        }
            mdb.nodalReactions.Add(reg);
    }
    static void barInternForces(string linea)
    {
        var reg = new barInternForce();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "BarID":
                    reg.BarID = int.Parse(value);
                    break;
                case "Case":
                    reg.Case = int.Parse(value);
                    break;
                case "Subdivision":
                    reg.St = int.Parse(value);
                    break;
                case "Distance":
                    reg.Pos = double.Parse(value);
                    break;
                case "Fxi":
                    reg.Fxi = double.Parse(value);
                    break;
                case "Fyi":
                    reg.Fyi = double.Parse(value);
                    break;
                case "Fzi":
                    reg.Fzi = double.Parse(value);
                    break;
                case "Mxi":
                    reg.Mxi = double.Parse(value);
                    break;
                case "Myi":
                    reg.Myi = double.Parse(value);
                    break;
                case "Mzi":
                    reg.Mzi = double.Parse(value);
                    break;
                case "Fxj":
                    reg.Fxj = double.Parse(value);
                    break;
                case "Fyj":
                    reg.Fyj = double.Parse(value);
                    break;
                case "Fzj":
                    reg.Fzj = double.Parse(value);
                    break;
                case "Mxj":
                    reg.Mxj = double.Parse(value);
                    break;
                case "Myj":
                    reg.Myj = double.Parse(value);
                    break;
                case "Mzj":
                    reg.Mzj = double.Parse(value);
                    break;
            }
        }
            mdb.barInternForces.Add(reg);
    }

   static void areaSections(string linea)
    {
        var reg = new areaSection();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "Name":
                    reg.Name = value;
                    break;
                case "Kind":
                    reg.Kind = int.Parse(value);
                    break;
                case "MaterialID":
                    reg.MaterialID = int.Parse(value);
                    break;
                case "MaterialName":
                    reg.MaterialName = value;
                    break;
                case "Thickness":
                    reg.Thickness = double.Parse(value);
                    break;
              
            }
        }
            mdb.areaSections.Add(reg);
    }

    
        static void areas(string linea)
    {
        var reg = new Area();
        var l = linea.Split("\t");
        foreach (var x in l)
        {
            if (string.IsNullOrWhiteSpace(x)) continue;
            var l1 = x.Split("=");
            string varName = l1[0];
            string value = l1.Length > 1 ? l1[1] : ""; 
            switch (varName)
            {
                case "ID":
                    reg.ID = int.Parse(value);
                    break;
                case "label":
                    reg.label = value;
                    break;
                case "sign":
                    reg.sign = int.Parse(value);
                    break;
                case "SectionID":
                    reg.SectionID = int.Parse(value);
                    break;
                case "SectionName":
                    reg.SectionName = value;
                    break;
                case "Node1":
                    reg.Node1 = int.Parse(value);
                    break;
                case "Node2":
                    reg.Node2 = int.Parse(value);
                    break;
                case "Node3":
                    reg.Node3 = int.Parse(value);
                    break;              
                case "Node4":
                    reg.Node4 = int.Parse(value);
                    break;              
            }
        }
            mdb.areas.Add(reg);
    }
}