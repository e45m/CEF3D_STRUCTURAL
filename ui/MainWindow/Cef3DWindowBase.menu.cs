namespace CEF;

// Main menu. One builder per top-level menu.
// Not implemented features use todoItem(): visible but disabled; change to menuItem() when the handler is ready.
public partial class Cef3DWindowBase
{
 static MainWindow mw => App.mainWindow;

    static ToolStripMenuItem menuItem(string text, EventHandler onClick = null,Keys scKeys= Keys.None)
    {
        var m = new ToolStripMenuItem(text);
        if (onClick != null) m.Click += onClick;
        if(scKeys != Keys.None)  m.ShortcutKeys = scKeys;
        return m;
    }

    static ToolStripMenuItem todoItem(string text, EventHandler onClick = null,Keys scKeys= Keys.None)
    {
        var m = menuItem(text, onClick);
        m.Enabled = false;
        return m;
    }

    static ToolStripMenuItem submenu(string text, params ToolStripItem[] items)
    {
        var m = new ToolStripMenuItem(text);
        m.DropDownItems.AddRange(items);
        return m;
    }

    // Names are kept because other code finds menus by name
    ToolStripMenuItem editOnly(ToolStripMenuItem m, string name)
    {
        m.Name = name;
        editOnlyItems.Add(m);
        return m;
    }

    internal void mainMenuSetUp()
    {
        MainMenuCEF = MainMenuStrip = new();
        mnuResults = buildResultsMenu();

        MainMenuCEF.Items.AddRange(new ToolStripItem[]
        {
            buildFileMenu(), buildViewMenu(), buildEditMenu(), buildSelectMenu(), buildDrawMenu(),
            buildModelMenu(), buildAnalysisMenu(), mnuResults, buildDesignMenu(), buildWindowsMenu(), buildHelpMenu()
        });
    }

    ToolStripMenuItem buildFileMenu() => submenu(I18n.T("File"),
        menuItem(I18n.T("New"), mw.addNewFile,Keys.Control|Keys.N),
        menuItem(I18n.T("Open"), mw.openFile,Keys.Control|Keys.O),
        menuItem(I18n.T("Save"), mw.saveFile,Keys.Control|Keys.S),
        menuItem(I18n.T("Save As"), mw.saveFileAs,Keys.Control|Keys.Shift|Keys.N),
        submenu(I18n.T("Export..."), menuItem(I18n.T("Export to DXF"), mw.exportFileToDxf)),
        submenu(I18n.T("Import..."), menuItem(I18n.T("Import SAP2000 S2K"), mw.importFileFromS2K)),
        menuItem(I18n.T("Exit"), mw.closeApp,Keys.Alt|Keys.F4));

    ToolStripMenuItem buildEditMenu()
    {
        var splitMenu = submenu(I18n.T("Split"),
            menuItem(I18n.T("Split by length or elements"), mw.divideByLenOrPartsSelectedBars),
            menuItem(I18n.T("Split at intersection with selected bars"), mw.divideByIntersectsSelectedBars),
            menuItem(I18n.T("Split at intersection with selected nodes"), mw.divideByIntersectsSelectedNodes),
            new ToolStripSeparator(),
            menuItem(I18n.T("Divide areas into NX x NY"), mw.divideAreasXY),
            menuItem(I18n.T("Divide areas at selected nodes"), mw.divideAreasAtSelectedNodes));

         var conectivityMenu = submenu(I18n.T("Conectivity"),
			menuItem(I18n.T("Invert Bar Nodes "),mw.InvertBarAxes),
            menuItem(I18n.T("Align Bar Selection With First selected Bar"),mw.AligneBarWithFirst),
            new ToolStripSeparator(),
	        menuItem(I18n.T("Invert Area Axes (Swap Faces)"),mw.InverAreaAxes),
            menuItem(I18n.T("Align Area With First Selected Area"),mw.AligneAtraWithFist),
            menuItem(I18n.T("Shift Area Nodes Counter Clockwise"),mw.ShiftAreaNodes));

        return editOnly(submenu(I18n.T("Edit"),
            menuItem(I18n.T("Copy"), mw.copySelected,Keys.Control|Keys.C),   
            menuItem(I18n.T("Replicate"), mw.replicateSelected,Keys.Control|Keys.R),
            menuItem(I18n.T("Move"), mw.moveSelected,Keys.Control|Keys.M),
            menuItem(I18n.T("Rotate"), mw.rotateSelected,Keys.Control|Keys.Shift|Keys.N),
            menuItem(I18n.T("Delete"), mw.deleteSelected,Keys.Delete),
            splitMenu,conectivityMenu,
            menuItem(I18n.T("Move Node graphically"), mw.moveNodeOnScreen),
            menuItem(I18n.T("Remove orphan nodes"), mw.deleteOrfanNodes),
            menuItem(I18n.T("Remove overlapping nodes"), mw.joinNearNodes),
            menuItem(I18n.T("Merge selected bars"), mw.joinSelectedBars),
            menuItem(I18n.T("Undo"), mw.undoLastAction,Keys.Control|Keys.Z)), "Edit");
    }

    ToolStripMenuItem buildDrawMenu() => editOnly(submenu(I18n.T("Draw"),
        menuItem(I18n.T("Node"), mw.addNewNode),
        menuItem(I18n.T("Node (graphically)"), mw.addNewNodeOnScreen),
        menuItem(I18n.T("Bar"), mw.addNewFrame),
        menuItem(I18n.T("Area"), mw.addNewArea)), "Draw");

    ToolStripMenuItem buildSelectMenu() => submenu(I18n.T("Select"),
        menuItem(I18n.T("Select overlapping nodes"), mw.SelectNearNodes),
        menuItem(I18n.T("Select overlapping bars"), mw.selectOverlapedBars),
        /*todoItem(I18n.T("Select overlapping areas"), mw.selectOverlapedAreas),*/
        menuItem(I18n.T("Select all"), mw.selectAllBtn,Keys.Control|Keys.A),
        menuItem(I18n.T("Deselect all"), mw.clearSelectionBtn,Keys.Control|Keys.Shift|Keys.A));

    ToolStripMenuItem buildModelMenu()
    {
        var nodes = editOnly(submenu(I18n.T("Nodes"),
            menuItem(I18n.T("Boundary Conditions"), mw.restraintDlg),
            menuItem(I18n.T("Loads"), mw.nodalLoadDlg),
            menuItem(I18n.T("Displacements"), mw.nodalDisplDlg),
            menuItem(I18n.T("Kinematic Constraints"), mw.mfconstraintsDlg)), "Nodes");

        var bars = editOnly(submenu(I18n.T("Bars"),
            menuItem(I18n.T("Sections"), mw.setBarsSectionDlg),
            submenu(I18n.T("Loads"),
                menuItem(I18n.T("Distributed Loads"), mw.setDistrBarLoadsDlg),
                menuItem(I18n.T("Point Loads on Bars"), mw.setPunctBarLoadsDlg)),
            menuItem(I18n.T("Release Degree of Freedom"), mw.setBarReleasedDOF),
            menuItem(I18n.T("Insertion Points"), mw.setBarInsertionPoint)
           ), "Bars");

        var areas = editOnly(submenu(I18n.T("Areas"),
            menuItem(I18n.T("Assign Section to Areas"), mw.setAreasSectionDlg)/*,
            submenu(I18n.T("Loads"),
                todoItem(I18n.T("Distributed Loads"), mw.setDistrAreaLoadsDlg),
                todoItem(I18n.T("Point Loads"), mw.setPunctAreaLoadsDlg),
                todoItem(I18n.T("Coordinate Pattern Loads"), mw.setCoordPatAreaLoadsDlg)),
            todoItem(I18n.T("Area Edge Releases"), mw.setAreaReleasesDlg)*/), "Areas");
       
    
        var databases = submenu(I18n.T("Databases"),
            menuItem(I18n.T("Tree View"), mw.showModelTree,Keys.Control|Keys.T),
            menuItem(I18n.T("Table View"), mw.showModelInTable,Keys.Control|Keys.Shift|Keys.T));

        return submenu(I18n.T("Model"),
            menuItem(I18n.T("Materials"), mw.openMaterialDlg),
            menuItem(I18n.T("Sections"), mw.openSectionDlg),
            menuItem(I18n.T("Area Sections"), mw.openAreaSectionDlg),
            nodes, bars, areas,
            editOnly(menuItem(I18n.T("Coordinate System"), mw.setupNewCoordSys), "CoordSys"),
            editOnly(menuItem(I18n.T("Load Cases"), mw.setupNewLoadCase), "CreateCases"),
            editOnly(menuItem(I18n.T("Load Combinations"),mw.loadCombDlg),"CreateCases"),
            editOnly(menuItem(I18n.T("Equivalent Lateral Force (ELF)..."), mw.fheDlg), "CreateCases"),
            databases);
    }

    ToolStripMenuItem buildAnalysisMenu() => submenu(I18n.T("Analysis"),
        menuItem(I18n.T("Linear Elastic Analysis"), mw.runLinearAnalysis,Keys.F5),
        menuItem(I18n.T("Linear Analysis with P-Δ"), mw.runLinearPDAnalysis, Keys.Shift|Keys.F5),
        menuItem(I18n.T("Options"), mw.analysisOptionsDlg));

    // ---- Concrete design (beams, columns, footings, detailing) ----
    static ToolStripMenuItem tagged(string text, EventHandler onClick, object tag)
    {
        var m = menuItem(text, onClick);
        m.Tag = tag;
        return m;
    }

    ToolStripMenuItem buildDesignMenu()
    {
        var codeMenu = submenu(I18n.T("Design code"),
            tagged("NSR-10", mw.designSetCode, 0),
            tagged("ACI 318-19", mw.designSetCode, 1),
            new ToolStripSeparator(),
            tagged(I18n.T("Positive bending moment: tension at the bottom"), mw.designToggleFlag, RcParams.MomentPositiveBottom),
            tagged(I18n.T("Positive axial force: tension"), mw.designToggleFlag, RcParams.AxialTensionPositive));
        codeMenu.DropDownOpening += (s, e) =>
        {
            var mdl = Engine.getModel();
            if (mdl == null) return;
            int cv = mdl.getParamValue(RcParams.Code);
            ((ToolStripMenuItem)codeMenu.DropDownItems[0]).Checked = cv != 1;
            ((ToolStripMenuItem)codeMenu.DropDownItems[1]).Checked = cv == 1;
            ((ToolStripMenuItem)codeMenu.DropDownItems[3]).Checked = mdl.getParamValue(RcParams.MomentPositiveBottom) != 0;
            ((ToolStripMenuItem)codeMenu.DropDownItems[4]).Checked = mdl.getParamValue(RcParams.AxialTensionPositive) != 0;
        };
        mnuDesignRun = menuItem(I18n.T("Run design (requires analysis)"), mw.designRunDlg, Keys.F6);
        mnuDesignView = menuItem(I18n.T("View design"), mw.designViewDlg, Keys.F7);
        refreshDesignMenu();
        var m = submenu(I18n.T("Design"),
            codeMenu,
            menuItem(I18n.T("Design combinations..."), mw.designCombosDlg),
            menuItem(I18n.T("Design settings..."), mw.designConfigDlg),
            menuItem(I18n.T("Connections and base plates..."), mw.designConnectionsDlg),
            new ToolStripSeparator(),
            menuItem(I18n.T("Assign beams / columns to selected bars..."), mw.designAssignBarsDlg),
            menuItem(I18n.T("Assign steel profiles to selected bars..."), mw.designAssignSteelDlg),
            menuItem(I18n.T("Assign footings to selected nodes..."), mw.designAssignFootingsDlg),
            menuItem(I18n.T("Assign walls / slabs to selected areas..."), mw.designAssignAreasDlg),
            menuItem(I18n.T("Remove assignments from selection"), mw.designClearAssign),
            menuItem(I18n.T("Shell forces of selected areas..."), mw.designShellForcesDlg),
            new ToolStripSeparator(),
            mnuDesignRun,
            mnuDesignView,
            new ToolStripSeparator(),
            menuItem(I18n.T("Design drawings (DXF)..."), mw.designDrawExportDlg));
        m.Name = "Design";
        return m;
    }

   
   ToolStripMenuItem buildResultsMenu()
    {
        var m = submenu(I18n.T("Results"),
            submenu(I18n.T("View Tables"),
                menuItem(I18n.T("Node Displacements"), mw.nodeDisplTable),
                menuItem(I18n.T("Node Reactions"), mw.nodeReactTable),
                menuItem(I18n.T("Bar Internal Forces"), mw.barInternalActionsTable),
                menuItem(I18n.T("Area Forces"), mw.areaForcesTable)),
            submenu(I18n.T("Diagrams"),
                menuItem(I18n.T("Bars"), mw.barInertnalForcesGraphView),
                menuItem(I18n.T("Areas"), mw.areaForcesGraphView)),
            menuItem(I18n.T("Clear Results"), mw.deleteResultsFromMenu));
        m.Name = "Results";
        return m;
    }

    ToolStripMenuItem buildViewMenu() => submenu(I18n.T("View"),
        menuItem(I18n.T("Display Options"), mw.setModelViewOptions,Keys.Control|Keys.F2),
        menuItem(I18n.T("Restore View"), mw.mvResteView),
        submenu(I18n.T("Viewframes"),
            menuItem(I18n.T("1"), mw.setViewframes),
            menuItem(I18n.T("2"), mw.setViewframes),
            menuItem(I18n.T("3"), mw.setViewframes),
            menuItem(I18n.T("4"), mw.setViewframes)),
        submenu(I18n.T("Views"),
            menuItem(I18n.T("XY"), mw.setXYView),
            menuItem(I18n.T("XZ"), mw.setXZView),
            menuItem(I18n.T("YZ"), mw.setYZView),
            menuItem(I18n.T("3D"), mw.set3DView)),
        submenu(I18n.T("Zoom"),
            menuItem(I18n.T("Zoom Window"), mw.zoomBox),
            menuItem(I18n.T("Zoom Extents"), mw.zommAll),
            menuItem(I18n.T("Zoom to Selection"), mw.zoomToSelected)),
        submenu(I18n.T("Info"),
            menuItem(I18n.T("Measure distance between two nodes"), mw.measureDist2Nodes),
            menuItem(I18n.T("Selected bars information"), mw.showSelectBarsInfo),
            menuItem(I18n.T("Selected areas information"), mw.showSelectAreasInfo)));

    ToolStripMenuItem buildWindowsMenu() => submenu(I18n.T("Windows"),
        menuItem(I18n.T("New window"), mw.addNewWindow));

    ToolStripMenuItem buildHelpMenu() => submenu(I18n.T("Help"),
        menuItem(I18n.T("Reference Manual")),
        menuItem(I18n.T("License"), mw.abuotDlgShow),
        menuItem(I18n.T("Test"), mw.testDlg));
}
