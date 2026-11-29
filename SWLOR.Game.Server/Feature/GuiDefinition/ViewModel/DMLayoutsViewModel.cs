using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using SWLOR.Game.Server.Entity;
using SWLOR.Game.Server.Service;
using SWLOR.Game.Server.Service.DBService;
using SWLOR.Game.Server.Service.DMToolService;
using SWLOR.Game.Server.Service.GuiService;
using SWLOR.Game.Server.Service.GuiService.Component;
using SWLOR.Game.Server.Service.LogService;
using SWLOR.NWN.API.NWNX;
using SWLOR.NWN.API.NWScript.Enum;
using SWLOR.NWN.API.NWScript.Enum.VisualEffect;

namespace SWLOR.Game.Server.Feature.GuiDefinition.ViewModel
{
    public class DMLayoutsViewModel: GuiViewModelBase<DMLayoutsViewModel, GuiPayloadBase>
    {
        private const int EntriesPerPage = 20;
        private const int MaxLayoutsPerArea = 30;
        private const int MaxSpawnAttemptsPerEntry = 200;
        private const int LayoutLoadCooldownSeconds = 5;
        private const string NextAreaLayoutLoadTimestampVariable = "DMTOOLS_NEXT_AREA_LAYOUT_LOAD_TS";
        private const int LayoutSaveLockTimeoutSeconds = 10;
        private const string AreaLayoutSaveLockTimestampVariable = "DMTOOLS_AREA_LAYOUT_SAVE_LOCK_TS";
        private const string EditingDungeonMasterIdVariable = "DMTOOLS_EDITING_DM_ID";
        private const string EditingDungeonMasterNameVariable = "DMTOOLS_EDITING_DM_NAME";
        private const string EditingLastTouchTimestampVariable = "DMTOOLS_EDITING_LAST_TS";
        private const int EditingClaimStaleSeconds = 120;
        private bool _skipPaginationSearch;
        private int SelectedEntryIndex { get; set; }
        private ObjectType SelectedType { get; set; }
        private readonly ImmutableList<ObjectType> _supportedObjectTypes = ImmutableList.Create(ObjectType.Placeable, ObjectType.Creature);
        private readonly Dictionary<ObjectType, List<uint>> _allEntries = new();
        private readonly Dictionary<ObjectType, List<string>> _allEntryDisplayNames = new();
        private readonly List<uint> _entries = new();
        private readonly List<string> _entryDisplayNames = new();
        private readonly List<string> _layoutIds = new();
        private int _selectedLayoutIndex;
        private uint _highlightedEntry;

        public string Instructions
        {
            get => Get<string>();
            set => Set(value);
        }

        public GuiColor InstructionColor
        {
            get => Get<GuiColor>();
            set => Set(value);
        }

        public int SelectedTypeIndex 
        {
            get => Get<int>();
            set 
            { 
                Set(value);
                SelectedType = (DMBlueprintCategory)value switch
                {
                    DMBlueprintCategory.Creatures => ObjectType.Creature,
                    DMBlueprintCategory.Placeables => ObjectType.Placeable,
                    _ => throw new Exception("Misconfigured GUI defintion: index out of bounds"),
                };
                RebuildEntries();
                Search();
            }
        }

        public GuiBindingList<string> EntryNames
        {
            get => Get<GuiBindingList<string>>();
            set => Set(value);
        }

        public GuiBindingList<bool> EntryToggles
        {
            get => Get<GuiBindingList<bool>>();
            set => Set(value);
        }

        public GuiBindingList<GuiComboEntry> PageNumbers
        {
            get => Get<GuiBindingList<GuiComboEntry>>();
            set => Set(value);
        }

        public int SelectedPageIndex
        {
            get => Get<int>();
            set
            {
                Set(value);

                if (!_skipPaginationSearch)
                    Search();
            }
        }

        public string SearchText
        {
            get => Get<string>();
            set => Set(value);
        }

        public bool IsEntrySelected
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool IsEntrySelectedPositionableOnZ
        {
            get => Get<bool>();
            set => Set(value);
        }

        public string LayoutName
        {
            get => Get<string>();
            set => Set(value);
        }

        public bool IsLayoutSelected
        {
            get => Get<bool>();
            set => Set(value);
        }

        public GuiBindingList<string> LayoutNames
        {
            get => Get<GuiBindingList<string>>();
            set => Set(value);
        }

        public GuiBindingList<bool> LayoutToggles
        {
            get => Get<GuiBindingList<bool>>();
            set => Set(value);
        }

        protected override void Initialize(GuiPayloadBase initialPayload)
        {
            _skipPaginationSearch = true;
            Instructions = string.Empty;
            InstructionColor = GuiColor.Green;
            SelectedTypeIndex = (int)DMBlueprintCategory.Placeables;
            _highlightedEntry = OBJECT_INVALID;
            SelectedEntryIndex = -1;
            SelectedPageIndex = 0;
            IsEntrySelected = false;
            IsEntrySelectedPositionableOnZ = false;
            SearchText = string.Empty;
            LayoutName = string.Empty;
            IsLayoutSelected = false;
            EntryNames = new GuiBindingList<string>();
            EntryToggles = new GuiBindingList<bool>();
            PageNumbers = new GuiBindingList<GuiComboEntry>();
            LayoutNames = new GuiBindingList<string>();
            LayoutToggles = new GuiBindingList<bool>();

            RebuildEntries();
            Search();
            LoadLayouts();

            WatchOnClient(model => model.SelectedTypeIndex);
            WatchOnClient(model => model.SelectedPageIndex);
            WatchOnClient(model => model.SearchText);
            WatchOnClient(model => model.LayoutName);
            _skipPaginationSearch = false;
        }

        private string GetAreaResref()
        {
            return GetResRef(GetArea(Player));
        }

        private void LoadLayouts()
        {
            var query = new DBQuery<DMAreaPlaceableLayout>()
                .AddFieldSearch(nameof(DMAreaPlaceableLayout.AreaResref), GetAreaResref(), false)
                .OrderBy(nameof(DMAreaPlaceableLayout.Name));
            var layouts = DB.Search(query);

            var layoutNames = new GuiBindingList<string>();
            var layoutToggles = new GuiBindingList<bool>();
            _layoutIds.Clear();
            _selectedLayoutIndex = -1;
            IsLayoutSelected = false;

            foreach (var layout in layouts)
            {
                _layoutIds.Add(layout.Id);
                layoutNames.Add(layout.Name);
                layoutToggles.Add(false);
            }

            LayoutNames = layoutNames;
            LayoutToggles = layoutToggles;
        }

        private void UpdatePagination(int totalRecordCount)
        {
            _skipPaginationSearch = true;
            var pagination = GuiPaginationState.Create(
                totalRecordCount,
                EntriesPerPage,
                SelectedPageIndex);
            PageNumbers = pagination.PageNumbers;
            SelectedPageIndex = pagination.SelectedPageIndex;

            _skipPaginationSearch = false;
        }

        private void RebuildEntries()
        {
            _allEntries.Clear();
            _allEntryDisplayNames.Clear();

            foreach (var supportedType in _supportedObjectTypes)
            {
                _allEntries.Add(supportedType, new());
                _allEntryDisplayNames.Add(supportedType, new());
            }

            var area = GetArea(Player);
            for (var obj = GetFirstObjectInArea(area); GetIsObjectValid(obj); obj = GetNextObjectInArea(area))
            {
                var objType = GetObjectType(obj);
                if (!_supportedObjectTypes.Contains(objType))
                    continue;

                if (!DMActions.IsDMSpawnedObject(obj))
                    continue;

                var objectName = GetName(obj);
                if (string.IsNullOrWhiteSpace(objectName))
                    objectName = GetResRef(obj);

                _allEntries[objType].Add(obj);
                _allEntryDisplayNames[objType].Add($"{objectName} [{GetTag(obj)}]");
            }
        }

        private void Search()
        {
            var entryNames = new GuiBindingList<string>();
            var entryToggles = new GuiBindingList<bool>();

            ClearHighlight();
            _entries.Clear();
            _entryDisplayNames.Clear();
            SelectedEntryIndex = -1;
            IsEntrySelected = false;
            IsEntrySelectedPositionableOnZ = false;

            var allSelectedEntries = _allEntries[SelectedType];
            var allSelectedEntryDisplayNames = _allEntryDisplayNames[SelectedType];

            var filteredIndexes = Enumerable.Range(0, allSelectedEntries.Count);
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var searchUpper = GetStringUpperCase(SearchText);
                filteredIndexes = filteredIndexes.Where(x =>
                    GetStringUpperCase(allSelectedEntryDisplayNames[x]).Contains(searchUpper));
            }

            var indexList = filteredIndexes.ToList();
            UpdatePagination(indexList.Count);
            var pageOffset = SelectedPageIndex * EntriesPerPage;
            var pageIndexes = indexList.Skip(pageOffset).Take(EntriesPerPage);

            foreach (var index in pageIndexes)
            {
                _entries.Add(allSelectedEntries[index]);
                _entryDisplayNames.Add(allSelectedEntryDisplayNames[index]);
                entryNames.Add(allSelectedEntryDisplayNames[index]);
                entryToggles.Add(false);
            }

            EntryNames = entryNames;
            EntryToggles = entryToggles;

            if (allSelectedEntries.Count <= 0)
            {
                var entriesDescription = SelectedType == ObjectType.Placeable? "placeables" : "creatures";
                Instructions = $"No DM-spawned {entriesDescription} found in this area.";
                InstructionColor = GuiColor.Red;
            }
            else if (_entries.Count <= 0)
            {
                Instructions = "No objects match your search.";
                InstructionColor = GuiColor.Red;
            }
            else
            {
                Instructions = "Select an entry to begin editing.";
                InstructionColor = GuiColor.Green;
            }
        }

        private void ClearHighlight()
        {
            if (!GetIsObjectValid(_highlightedEntry))
                return;

            ReleaseEditingClaimIfOwned(_highlightedEntry);
            PlayerPlugin.ApplyLoopingVisualEffectToObject(Player, _highlightedEntry, VisualEffect.None);
            _highlightedEntry = OBJECT_INVALID;
        }

        private (uint dm, string dmId, string dmName) GetActiveDungeonMaster()
        {
            var dm = Player;
            if (GetIsDMPossessed(dm))
            {
                var master = GetMaster(dm);
                if (GetIsObjectValid(master))
                    dm = master;
            }

            return (dm, GetObjectUUID(dm), GetName(dm));
        }

        private static int NowUnix()
        {
            return (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        private bool IsEditingClaimStale(uint obj)
        {
            var lastTouch = GetLocalInt(obj, EditingLastTouchTimestampVariable);
            return lastTouch > 0 && NowUnix() - lastTouch > EditingClaimStaleSeconds;
        }

        private void TouchClaim(uint obj, string dmId, string dmName)
        {
            SetLocalString(obj, EditingDungeonMasterIdVariable, dmId);
            SetLocalString(obj, EditingDungeonMasterNameVariable, dmName);
            SetLocalInt(obj, EditingLastTouchTimestampVariable, NowUnix());
        }

        private void ReleaseEditingClaimIfOwned(uint obj)
        {
            if (!GetIsObjectValid(obj))
                return;

            var (_, dmId, _) = GetActiveDungeonMaster();
            var currentId = GetLocalString(obj, EditingDungeonMasterIdVariable);
            if (currentId != dmId)
                return;

            DeleteLocalString(obj, EditingDungeonMasterIdVariable);
            DeleteLocalString(obj, EditingDungeonMasterNameVariable);
            DeleteLocalInt(obj, EditingLastTouchTimestampVariable);
        }

        private bool TryClaimSpawn(uint obj, out string ownerName)
        {
            ownerName = string.Empty;

            var (_, dmId, dmName) = GetActiveDungeonMaster();
            var currentId = GetLocalString(obj, EditingDungeonMasterIdVariable);
            if (string.IsNullOrWhiteSpace(currentId) || currentId == dmId || IsEditingClaimStale(obj))
            {
                TouchClaim(obj, dmId, dmName);
                return true;
            }

            ownerName = GetLocalString(obj, EditingDungeonMasterNameVariable);
            return false;
        }

        private bool EnsureEditingOwnership(uint obj)
        {
            var (_, dmId, dmName) = GetActiveDungeonMaster();
            var currentId = GetLocalString(obj, EditingDungeonMasterIdVariable);
            if (currentId == dmId || IsEditingClaimStale(obj))
            {
                TouchClaim(obj, dmId, dmName);
                return true;
            }

            var ownerName = GetLocalString(obj, EditingDungeonMasterNameVariable);
            if (string.IsNullOrWhiteSpace(ownerName))
                ownerName = "another DM";

            Instructions = $"That spawned object is currently being edited by {ownerName}.";
            InstructionColor = GuiColor.Red;
            return false;
        }

        private void ApplyHighlight(uint obj)
        {
            ClearHighlight();
            PlayerPlugin.ApplyLoopingVisualEffectToObject(Player, obj, VisualEffect.Vfx_Dur_Aura_Green);
            _highlightedEntry = obj;
        }

        private uint GetSelectedEntry()
        {
            if (SelectedEntryIndex < 0 || SelectedEntryIndex >= _entries.Count)
                return OBJECT_INVALID;

            var entry = _entries[SelectedEntryIndex];
            if (!GetIsObjectValid(entry))
            {
                Instructions = "Selected spawned object no longer exists (possibly removed by another DM). List refreshed.";
                InstructionColor = GuiColor.Red;
                ClearHighlight();
                RebuildEntries();
                Search();
                return OBJECT_INVALID;
            }

            return entry;
        }

        public Action OnCloseWindow() => () =>
        {
            ClearHighlight();
        };

        public Action OnOpenBattleGrid() => () =>
        {
            DMPresence.ToggleWindow(Player, GuiWindowType.DMBattleGrid);
        };

        public Action OnRefreshEntries() => () =>
        {
            RebuildEntries();
            Search();
        };

        public Action OnPreviousPage() => () =>
        {
            _skipPaginationSearch = true;
            var newPage = SelectedPageIndex - 1;
            if (newPage < 0)
                newPage = 0;

            SelectedPageIndex = newPage;
            Search();
            _skipPaginationSearch = false;
        };

        public Action OnNextPage() => () =>
        {
            _skipPaginationSearch = true;
            var newPage = SelectedPageIndex + 1;
            if (newPage > PageNumbers.Count - 1)
                newPage = PageNumbers.Count - 1;

            SelectedPageIndex = newPage;
            Search();
            _skipPaginationSearch = false;
        };

        public Action OnSelectEntry() => () =>
        {
            var previousIndex = SelectedEntryIndex;
            if (previousIndex > -1 && previousIndex < _entries.Count)
                ReleaseEditingClaimIfOwned(_entries[previousIndex]);

            if (SelectedEntryIndex > -1 && SelectedEntryIndex < EntryToggles.Count)
                EntryToggles[SelectedEntryIndex] = false;

            SelectedEntryIndex = NuiGetEventArrayIndex();
            if (SelectedEntryIndex < 0 || SelectedEntryIndex >= EntryToggles.Count)
                return;

            EntryToggles[SelectedEntryIndex] = true;
            IsEntrySelected = true;
            var entry = GetSelectedEntry();
            if (!GetIsObjectValid(entry))
            {
                IsEntrySelected = false;
                return;
            }

            if (!TryClaimSpawn(entry, out var ownerName))
            {
                EntryToggles[SelectedEntryIndex] = false;
                SelectedEntryIndex = -1;
                IsEntrySelected = false;
                Instructions = $"That spawned object is currently being edited by {ownerName}.";
                InstructionColor = GuiColor.Red;
                ClearHighlight();
                return;
            }

            ApplyHighlight(entry);
            IsEntrySelectedPositionableOnZ = SelectedType == ObjectType.Placeable;
            Instructions = $"Editing: {_entryDisplayNames[SelectedEntryIndex]}";
            InstructionColor = GuiColor.Green;
        };

        public Action OnSearch() => () =>
        {
            SelectedPageIndex = 0;
            Search();
        };

        public Action OnClearSearch() => () =>
        {
            SearchText = string.Empty;
            SelectedPageIndex = 0;
            Search();
        };

        public Action OnSelectLayout() => () =>
        {
            if (_selectedLayoutIndex > -1 && _selectedLayoutIndex < LayoutToggles.Count)
                LayoutToggles[_selectedLayoutIndex] = false;

            _selectedLayoutIndex = NuiGetEventArrayIndex();
            if (_selectedLayoutIndex < 0 || _selectedLayoutIndex >= LayoutToggles.Count)
                return;

            LayoutToggles[_selectedLayoutIndex] = true;
            IsLayoutSelected = true;
            LayoutName = LayoutNames[_selectedLayoutIndex];
        };

        private List<DMAreaPlaceableLayoutEntry> BuildCurrentLayoutEntries()
        {
            RebuildEntries();
            var entries = new List<DMAreaPlaceableLayoutEntry>();
            var groupedCounts = new Dictionary<string, int>();

            foreach ((var type, var entryList) in _allEntries)
            {
                foreach (var entry in entryList)
                {
                    var tag = GetTag(entry);
                    var resref = GetResRef(entry);
                    var key = $"{tag}|{resref}";
                    if (!groupedCounts.ContainsKey(key))
                        groupedCounts[key] = 0;

                    var position = GetPosition(entry);
                    var facing = GetFacing(entry);
                    var scale = GetObjectVisualTransform(entry, ObjectVisualTransform.Scale);
                    entries.Add(new DMAreaPlaceableLayoutEntry
                    {
                        Tag = tag,
                        Resref = resref,
                        Type = type,
                        MatchIndex = groupedCounts[key],
                        X = position.X,
                        Y = position.Y,
                        Z = position.Z,
                        Facing = facing,
                        Scale = scale
                    });
                    groupedCounts[key]++;
                }
            }

            return entries;
        }

        public Action OnSaveLayout() => () =>
        {
            var layoutName = (LayoutName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(layoutName))
            {
                Instructions = "Enter a layout name before saving.";
                InstructionColor = GuiColor.Red;
                return;
            }

            var entries = BuildCurrentLayoutEntries();
            if (entries.Count <= 0)
            {
                Instructions = "No DM-spawned objects available to save.";
                InstructionColor = GuiColor.Red;
                return;
            }

            var area = GetArea(Player);
            if (!GetIsObjectValid(area))
            {
                Instructions = "Area is invalid.";
                InstructionColor = GuiColor.Red;
                return;
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var lockUntil = GetLocalInt(area, AreaLayoutSaveLockTimestampVariable);
            if (lockUntil > now)
            {
                Instructions = "Another DM is currently saving layouts in this area. Please try again in a moment.";
                InstructionColor = GuiColor.Red;
                return;
            }

            SetLocalInt(area, AreaLayoutSaveLockTimestampVariable, (int)now + LayoutSaveLockTimeoutSeconds);
            try
            {
                var areaResref = GetResRef(area);
                var areaQuery = new DBQuery<DMAreaPlaceableLayout>()
                    .AddFieldSearch(nameof(DMAreaPlaceableLayout.AreaResref), areaResref, false);
                var areaLayouts = DB.Search(areaQuery).ToList();
                var existing = areaLayouts
                    .FirstOrDefault(x => string.Equals(x.Name, layoutName, StringComparison.OrdinalIgnoreCase));

                if (existing == null && areaLayouts.Count >= MaxLayoutsPerArea)
                {
                    Instructions = $"This area already has {MaxLayoutsPerArea} layouts. Delete one before saving a new layout.";
                    InstructionColor = GuiColor.Red;
                    return;
                }

                if (existing == null)
                {
                    existing = new DMAreaPlaceableLayout
                    {
                        AreaResref = areaResref,
                        Name = layoutName
                    };
                }

                LayoutName = layoutName;
                existing.Entries = entries;
                DB.Set(existing);
                LoadLayouts();
                Instructions = $"Layout '{layoutName}' saved ({entries.Count} spawns).";
                InstructionColor = GuiColor.Green;
            }
            catch (Exception ex)
            {
                Log.Write(LogGroup.Error, $"Failed to save DM-spawned object layout '{layoutName}' in area '{GetResRef(area)}'. {ex}");
                Instructions = "Unable to save layout right now. Please try again.";
                InstructionColor = GuiColor.Red;
            }
            finally
            {
                SetLocalInt(area, AreaLayoutSaveLockTimestampVariable, 0);
            }
        };

        public Action OnLoadLayout() => () =>
        {
            if (!IsLayoutSelected || _selectedLayoutIndex < 0 || _selectedLayoutIndex >= _layoutIds.Count)
            {
                Instructions = "Select a layout to load.";
                InstructionColor = GuiColor.Red;
                return;
            }

            var area = GetArea(Player);
            if (!GetIsObjectValid(area))
            {
                Instructions = "Area is invalid.";
                InstructionColor = GuiColor.Red;
                return;
            }

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var nextAllowedLoad = GetLocalInt(area, NextAreaLayoutLoadTimestampVariable);
            if (nextAllowedLoad > now)
            {
                var secondsRemaining = nextAllowedLoad - now;
                Instructions = $"Please wait {secondsRemaining}s before loading another layout.";
                InstructionColor = GuiColor.Red;
                return;
            }

            SetLocalInt(area, NextAreaLayoutLoadTimestampVariable, (int)now + LayoutLoadCooldownSeconds);

            var layout = DB.Get<DMAreaPlaceableLayout>(_layoutIds[_selectedLayoutIndex]);
            if (layout?.Entries == null || layout.Entries.Count <= 0)
            {
                Instructions = "Selected layout is empty or missing.";
                InstructionColor = GuiColor.Red;
                return;
            }

            var groupedSpawns = new Dictionary<string, List<uint>>();
            var dungeonMaster = Player;
            if (GetIsDMPossessed(dungeonMaster))
            {
                var master = GetMaster(dungeonMaster);
                if (GetIsObjectValid(master))
                    dungeonMaster = master;
            }

            var dmId = GetObjectUUID(dungeonMaster);
            var dmName = GetName(dungeonMaster);
            for (var obj = GetFirstObjectInArea(area); GetIsObjectValid(obj); obj = GetNextObjectInArea(area))
            {
                if (!_supportedObjectTypes.Contains(GetObjectType(obj)))
                    continue;
                if (!DMActions.IsDMSpawnedObject(obj))
                    continue;

                var key = $"{GetTag(obj)}|{GetResRef(obj)}";
                if (!groupedSpawns.ContainsKey(key))
                    groupedSpawns[key] = new List<uint>();

                groupedSpawns[key].Add(obj);
            }

            var movedCount = 0;
            var spawnedCount = 0;
            var skippedCount = 0;
            foreach (var entry in layout.Entries)
            {
                if (entry == null || entry.MatchIndex < 0 || string.IsNullOrWhiteSpace(entry.Resref))
                {
                    skippedCount++;
                    continue;
                }

                var key = $"{entry.Tag}|{entry.Resref}";
                if (!groupedSpawns.TryGetValue(key, out var keyedSpawns))
                {
                    keyedSpawns = new List<uint>();
                    groupedSpawns[key] = keyedSpawns;
                }

                // If this keyed position doesn't exist yet, spawn a new object for it.
                var spawnAttempts = 0;
                while (entry.MatchIndex >= keyedSpawns.Count && spawnAttempts < MaxSpawnAttemptsPerEntry)
                {
                    var location = Location(area, new Vector3(entry.X, entry.Y, entry.Z), entry.Facing);
                    var spawn = CreateObject(entry.Type, entry.Resref, location);
                    if (!GetIsObjectValid(spawn))
                    {
                        skippedCount++;
                        break;
                    }

                    if (!string.IsNullOrWhiteSpace(entry.Tag))
                        SetTag(spawn, entry.Tag);

                    if (ObjectType.Creature == entry.Type)
                    {
                        Spawn.PrepareDMSpawnedCreature(spawn);
                        DMActions.MakeInventoryUndroppable(spawn);
                    }
                    DMActions.MarkDMSpawnedObject(dungeonMaster, spawn);

                    keyedSpawns.Add(spawn);
                    spawnedCount++;
                    spawnAttempts++;
                }

                if (entry.MatchIndex >= keyedSpawns.Count)
                {
                    skippedCount++;
                    continue;
                }

                var spawned = keyedSpawns[entry.MatchIndex];
                if (!GetIsObjectValid(spawned))
                {
                    skippedCount++;
                    continue;
                }

                ObjectPlugin.SetPosition(spawned, new Vector3(entry.X, entry.Y, entry.Z));
                SetObjectVisualTransform(spawned, ObjectVisualTransform.Scale, entry.Scale);
                AssignCommand(spawned, () => SetFacing(entry.Facing));
                movedCount++;
            }

            RebuildEntries();
            Search();
            Instructions = $"Loaded '{layout.Name}': moved {movedCount}, spawned {spawnedCount}, skipped {skippedCount}.";
            InstructionColor = movedCount + spawnedCount > 0 ? GuiColor.Green : GuiColor.Red;
        };

        public Action OnDeleteLayout() => () =>
        {
            if (!IsLayoutSelected || _selectedLayoutIndex < 0 || _selectedLayoutIndex >= _layoutIds.Count)
            {
                Instructions = "Select a layout to delete.";
                InstructionColor = GuiColor.Red;
                return;
            }

            var layoutId = _layoutIds[_selectedLayoutIndex];
            var selectedLayoutName = LayoutNames[_selectedLayoutIndex];

            ShowModal($"Delete layout '{selectedLayoutName}' for this area?", () =>
            {
                if (!DB.Exists<DMAreaPlaceableLayout>(layoutId))
                {
                    LayoutName = string.Empty;
                    LoadLayouts();
                    Instructions = "Layout was already deleted.";
                    InstructionColor = GuiColor.Red;
                    return;
                }

                try
                {
                    DB.Delete<DMAreaPlaceableLayout>(layoutId);
                }
                catch
                {
                    LayoutName = string.Empty;
                    LoadLayouts();
                    Instructions = "Unable to delete layout. It may have already been removed.";
                    InstructionColor = GuiColor.Red;
                    return;
                }

                LayoutName = string.Empty;
                LoadLayouts();
                Instructions = "Layout deleted.";
                InstructionColor = GuiColor.Green;
            });
        };

        private void AdjustPosition(float x, float y, float z)
        {
            var spawned = GetSelectedEntry();
            if (!GetIsObjectValid(spawned))
                return;
            if (!EnsureEditingOwnership(spawned))
                return;

            var position = GetPosition(spawned);
            position.X += x;
            position.Y += y;
            position.Z += z;

            ObjectPlugin.SetPosition(spawned, position);
        }

        public Action OnYAxisUp() => () =>
        {
            AdjustPosition(0f, 0.1f, 0f);
        };

        public Action OnYAxisDown() => () =>
        {
            AdjustPosition(0f, -0.1f, 0f);
        };

        public Action OnXAxisUp() => () =>
        {
            AdjustPosition(0.1f, 0f, 0f);
        };

        public Action OnXAxisDown() => () =>
        {
            AdjustPosition(-0.1f, 0f, 0f);
        };

        public Action OnZAxisUp() => () =>
        {
            AdjustPosition(0f, 0f, 0.1f);
        };

        public Action OnZAxisDown() => () =>
        {
            AdjustPosition(0f, 0f, -0.1f);
        };

        public Action OnZAxisReset() => () =>
        {
            var spawned = GetSelectedEntry();
            if (!GetIsObjectValid(spawned))
                return;
            if (!EnsureEditingOwnership(spawned))
                return;

            var location = GetLocation(spawned);
            var position = GetPosition(spawned);
            var z = GetGroundHeight(location);

            if (z == -6f)
                return;

            position.Z = z;
            ObjectPlugin.SetPosition(spawned, position);
        };

        private static float NormalizeFacing(float facing)
        {
            return GameMath.NormalizeDegrees(facing);
        }

        private void AdjustFacing(float facing)
        {
            var spawned = GetSelectedEntry();
            if (!GetIsObjectValid(spawned))
                return;
            if (!EnsureEditingOwnership(spawned))
                return;

            facing = NormalizeFacing(facing);
            AssignCommand(spawned, () => SetFacing(facing));
        }

        public Action OnRotateClockwise() => () =>
        {
            var spawned = GetSelectedEntry();
            if (!GetIsObjectValid(spawned))
                return;

            var facing = GetFacing(spawned) + 20f;
            AdjustFacing(facing);
        };

        public Action OnRotateCounterClockwise() => () =>
        {
            var spawned = GetSelectedEntry();
            if (!GetIsObjectValid(spawned))
                return;

            var facing = GetFacing(spawned) - 20f;
            AdjustFacing(facing);
        };

        public Action OnSetFacingNorth() => () =>
        {
            AdjustFacing(90f);
        };

        public Action OnSetFacingSouth() => () =>
        {
            AdjustFacing(270f);
        };

        public Action OnSetFacingEast() => () =>
        {
            AdjustFacing(0f);
        };

        public Action OnSetFacingWest() => () =>
        {
            AdjustFacing(180f);
        };

        public Action OnSaveChanges() => () =>
        {
            var entry = GetSelectedEntry();
            if (!GetIsObjectValid(entry))
                return;

            var position = GetPosition(entry);
            var facing = GetFacing(entry);
            var targetName = _entryDisplayNames[SelectedEntryIndex];
            Instructions = $"Changes are live for {targetName} ({position.X:0.00}, {position.Y:0.00}, {position.Z:0.00}, {facing:0.0}). Use Save Layout to persist.";
            InstructionColor = GuiColor.Green;
        };

        public Action OnDeleteSpawnedObject() => () =>
        {
            var spawned = GetSelectedEntry();
            if (!GetIsObjectValid(spawned))
                return;
            if (!EnsureEditingOwnership(spawned))
                return;

            var selectedEntryName = _entryDisplayNames[SelectedEntryIndex];
            ShowModal($"Delete spawned '{selectedEntryName}'?", () =>
            {
                ClearHighlight();
                DestroyObject(spawned);
                RebuildEntries();
                Search();
                Instructions = $"Deleted: {selectedEntryName}";
                InstructionColor = GuiColor.Green;
            });
        };

        public Action OnResetArea() => () =>
        {
            ShowModal("Delete all DM-spawned placeables and NPCs in this area?", () =>
            {
                ClearHighlight();
                foreach ((_, var entryList) in _allEntries)
                {
                    entryList.ForEach((entry) => DestroyObject(entry));
                }
                RebuildEntries();
                Search();
                Instructions = "Deleted all DM-spawned placeables and NPCs.";
                InstructionColor = GuiColor.Green;
            });
        };
    }
}
