using SWLOR.Game.Server.Feature.GuiDefinition.ViewModel;
using SWLOR.Game.Server.Service.DMToolService;
using SWLOR.Game.Server.Service.GuiService;
using SWLOR.NWN.API.NWScript.Enum;

namespace SWLOR.Game.Server.Feature.GuiDefinition
{
    public class DMLayoutsDefinition: IGuiWindowDefinition
    {
        private readonly GuiWindowBuilder<DMLayoutsViewModel> _builder = new();

        public GuiConstructedWindow BuildWindow()
        {
            _builder.CreateWindow(GuiWindowType.DMLayouts)
                .SetIsResizable(true)
                .SetIsCollapsible(true)
                .SetInitialGeometry(0, 0, 955f, 525f)
                .SetTitle("DM Layouts")
                .BindOnClosed(model => model.OnCloseWindow())

                .AddColumn(col =>
                {
                    col.AddRow(row =>
                    {
                        row.AddComboBox()
                            .AddOption("Creatures", (int)DMBlueprintCategory.Creatures)
                            .AddOption("Placeables", (int)DMBlueprintCategory.Placeables)
                            .BindSelectedIndex(model => model.SelectedTypeIndex)
                            .SetWidth(140f)
                            .SetHeight(35f);

                        row.AddLabel()
                            .BindColor(model => model.InstructionColor)
                            .BindText(model => model.Instructions)
                            .BindTooltip(model => model.Instructions)
                            .SetHeight(35f);
                    });

                    col.AddRow(row =>
                    {
                        row.AddList(template =>
                        {
                            template.AddCell(cell =>
                            {
                                cell.AddToggleButton()
                                    .BindText(model => model.EntryNames)
                                    .BindOnClicked(model => model.OnSelectEntry())
                                    .BindIsToggled(model => model.EntryToggles);
                            });
                        })
                        .BindRowCount(model => model.EntryNames);

                        row.SetHeight(300f);
                    });

                    col.AddPagination(
                        model => model.PageNumbers,
                        model => model.SelectedPageIndex,
                        model => model.OnPreviousPage(),
                        model => model.OnNextPage());

                    col.AddRow(row =>
                    {
                        row.AddButton()
                            .SetText("Refresh")
                            .BindOnClicked(model => model.OnRefreshEntries())
                            .SetHeight(35f);

                        row.AddButton()
                            .SetText("Save Changes")
                            .BindOnClicked(model => model.OnSaveChanges())
                            .BindIsEnabled(model => model.IsEntrySelected)
                            .SetHeight(35f);

                        row.AddButton()
                            .SetText("Delete Spawned")
                            .BindOnClicked(model => model.OnDeleteSpawnedObject())
                            .BindIsEnabled(model => model.IsEntrySelected)
                            .SetHeight(35f);
                    });

                    col.AddRow(row =>
                    {
                        row.AddButton()
                            .SetText("Battle Grid")
                            .SetTooltip("Project a sizable grid over this area for battles")
                            .BindOnClicked(model => model.OnOpenBattleGrid())
                            .SetHeight(35f);
                        
                        row.AddButton()
                            .SetText("Reset Area")
                            .SetTooltip("Delete all DM-spawned objects in this area")
                            .BindOnClicked(model => model.OnResetArea())
                            .SetHeight(35f);
                    });
                })

                .AddColumn(col =>
                {
                    col.AddRow(row =>
                    {
                        row.AddTextEdit()
                            .BindValue(model => model.SearchText)
                            .SetPlaceholder("Search entries...");
                    });

                    col.AddRow(row =>
                    {
                        row.AddButton()
                            .SetText("Search")
                            .BindOnClicked(model => model.OnSearch())
                            .SetHeight(35f);
                        row.AddButton()
                            .SetText("Clear")
                            .BindOnClicked(model => model.OnClearSearch())
                            .SetHeight(35f);
                    });

                    col.AddRow(row =>
                    {
                        row.AddLabel()
                            .SetText("Position")
                            .SetHeight(20f);
                    });

                    col.AddRow(row =>
                    {
                        row.AddSpacer();

                        row.AddButtonImage()
                            .SetImageResref("arrow_up")
                            .SetTooltip("Y-Axis +")
                            .BindOnClicked(model => model.OnYAxisUp())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("arrow_down")
                            .SetTooltip("Y-Axis -")
                            .BindOnClicked(model => model.OnYAxisDown())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("arrow_right")
                            .SetTooltip("X-Axis +")
                            .BindOnClicked(model => model.OnXAxisUp())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("arrow_left")
                            .SetTooltip("X-Axis -")
                            .BindOnClicked(model => model.OnXAxisDown())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("arrow_zup")
                            .SetTooltip("Z-Axis +")
                            .BindOnClicked(model => model.OnZAxisUp())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelectedPositionableOnZ);

                        row.AddButtonImage()
                            .SetImageResref("arrow_zdown")
                            .SetTooltip("Z-Axis -")
                            .BindOnClicked(model => model.OnZAxisDown())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelectedPositionableOnZ);

                        row.AddButtonImage()
                            .SetImageResref("level")
                            .SetTooltip("Z-Axis Reset")
                            .BindOnClicked(model => model.OnZAxisReset())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelectedPositionableOnZ);

                        row.AddSpacer();
                    });

                    col.AddRow(row =>
                    {
                        row.AddLabel()
                            .SetText("Facing")
                            .SetHeight(20f);
                    });

                    col.AddRow(row =>
                    {
                        row.AddSpacer();

                        row.AddButtonImage()
                            .SetImageResref("clockwise")
                            .SetTooltip("Clockwise")
                            .BindOnClicked(model => model.OnRotateClockwise())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("counterclockwise")
                            .SetTooltip("Counter-Clockwise")
                            .BindOnClicked(model => model.OnRotateCounterClockwise())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("north")
                            .SetTooltip("North")
                            .BindOnClicked(model => model.OnSetFacingNorth())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("south")
                            .SetTooltip("South")
                            .BindOnClicked(model => model.OnSetFacingSouth())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("east")
                            .SetTooltip("East")
                            .BindOnClicked(model => model.OnSetFacingEast())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddButtonImage()
                            .SetImageResref("west")
                            .SetTooltip("West")
                            .BindOnClicked(model => model.OnSetFacingWest())
                            .SetWidth(32f)
                            .SetHeight(32f)
                            .BindIsEnabled(model => model.IsEntrySelected);

                        row.AddSpacer();
                    });

                    col.AddRow(row =>
                    {
                        row.AddLabel()
                            .SetText("Layout Presets (This Area)")
                            .SetHeight(20f);
                    });

                    col.AddRow(row =>
                    {
                        row.AddTextEdit()
                            .BindValue(model => model.LayoutName)
                            .SetPlaceholder("Layout Name")
                            .SetMaxLength(32);
                    });

                    col.AddRow(row =>
                    {
                        row.AddList(template =>
                        {
                            template.AddCell(cell =>
                            {
                                cell.AddToggleButton()
                                    .BindText(model => model.LayoutNames)
                                    .BindOnClicked(model => model.OnSelectLayout())
                                    .BindIsToggled(model => model.LayoutToggles);
                            });
                        })
                        .BindRowCount(model => model.LayoutNames);

                        row.SetHeight(110f);
                    });

                    col.AddRow(row =>
                    {
                        row.AddButton()
                            .SetText("Save Layout")
                            .BindOnClicked(model => model.OnSaveLayout())
                            .SetHeight(35f);
                        row.AddButton()
                            .SetText("Load Layout")
                            .BindOnClicked(model => model.OnLoadLayout())
                            .BindIsEnabled(model => model.IsLayoutSelected)
                            .SetHeight(35f);
                        row.AddButton()
                            .SetText("Delete")
                            .BindOnClicked(model => model.OnDeleteLayout())
                            .BindIsEnabled(model => model.IsLayoutSelected)
                            .SetHeight(35f);
                    });
                });

            return _builder.Build();
        }
    }
}
