# Changelog

## 0.5.4
- Added support for **General Waybilling v0.3.1** `FuelingStandLoader` components (such as fueling stands and repair parts tracks), classifying waybilled cars as active loading with queue/ETA and buffer matching instead of `Misspotted`.
- Added a fallback in `SpottedCarClassifier` so cars waybilled to any component on a spur are never marked `Misspotted`.

## 0.5.3
- Replaced `AccessTools.MethodDelegate` with standard `Delegate.CreateDelegate` in `RepairTrackHelper` and `TransferQueueHelper` to prevent `TypeInitializationException` when an older `0Harmony.dll` is loaded first.
- Fixed 3D building click resolution (`FacilityResolver`) matching reused building props across towns (e.g., Snowbird Paper vs Appalachian Hardwoods) and resolved passenger station clicks (e.g., Andrews Station) to their own depot instead of neighboring industries.

## 0.5.2
- Added distance (`Dist`) column and closest-first sorting to all en-route car groups in the Facility Monitor (#16).
- Added collapsible storage buffer sections with compact single-row mini bars and persistent fold state in `settings.json` (#14).
- Added support for combined MOW and Engine Service facilities in the Supply & MOW Fleet Manager (#20).
- Used official Railroader `Area.tagColor` values for Supply & MOW Fleet Manager area colors.
- Updated `TransferQueueHelper` to invoke `IndustryComponent.CarTypeMatches(IOpsCar)` for compatibility with mods like Special Delivery.
- Added an error modal popup when `FacilityWindow.Open` fails, and improved Supply Fleet UI/work-car behavior and spur car deduplication (#19).

## 0.5.1
- Added locomotive sand (`silica-sand` / `StorageUnloader`) support to Engine Service facilities in both the Facility Monitor and Supply & MOW Fleet Manager (compatible with Tet'z Locomotive Traction mod).
- Updated facility and spur classification so `RepairTrack` takes precedence over co-located `StorageUnloader` components at engine houses.
- Fixed Supply & MOW Fleet Manager on-track delivery measurement counting parked locomotives or unwaybilled cars on shared track spans.

## 0.5.0
- Added **Supply & MOW Fleet Manager (In-Development)**: track supply cars, manage MOW stockpile targets and projects, dispatch supply work orders, and manage work trains from the fleet window and Car Inspector.
- Added interchange Facility Monitor support, tracking outbound/returning off-map cars, interchange orders, and fee estimates (#13).
- Added support for General Waybilling area and zone destinations.
- Unified advisory levels, rail tags, and MoW diversion diagnostics (#11).
- Fixed `StorageUnloader` capacity reporting and omitted unconfigured `StorageLoader` limits (#12).
- Fixed inbound delivery tracking on unloaders for locomotive engine supplies and MoW maintenance reserves.

## 0.4.1
- Added track-span hover highlighting: hovering a spur header in **Rolling Stock** or a storage buffer header in **Storage Buffers** / **Locomotive Supplies & Reserves** / **Track Maintenance Material Reserves** highlights the corresponding track(s) in the 3D world (#10).
- Updated `railroader-mod-settings` (`SettingsSection.cs`) to Revision 10, adding search/filtering and alphabetical sorting in the shared **Preferences -> Mods** tab along with improved label wrapping and UI refinements.

## 0.4.0
- Added single-window mode and window pinning support, with a mod preference to keep a single facility monitor open and pin specific windows (#8).
- Added integration with Ashenmare's MoW Producer Priority mod, displaying dedicated MoW reserve buffers, refill progress, and status alerts at commercial producers.
- Expanded and unified en-route car tracking and buffer caliper projections across all commercial freight and facility types (#2).
- Fixed base game transfer queues splitting continuous production rates evenly across all active drawers (loaders/sellers) sharing storage (#6).
- Refactored facility advisory system to support multiple concurrent notices with optional color overrides, explicitly reporting refill requirements per commodity.
- Fixed false `Loading` status and buffer accumulation on empty commercial outputs when production is prioritized to MoW reserves.
- Refined MoW reserve buffer cards to display clean cargo names without badges on dedicated MoW yards.

## 0.3.1
- Implemented support for crzbp.GeneralWaybilling mod
- Changed some core logic to be more stable

## 0.3.0
- Fixed logging camps and multi-track facilities only showing data for a single track, adding composite buffers to aggregate capacity, stock, and recipes across all tracks (#7).
- Expanded the scroll area to encompass the entire window rather than just the rolling stock section, allowing all buffers and tracks to scroll together so nothing is cut off on large facilities (#5).
- Added configurable modifier keys for clicking tracks vs. buildings (`None`, `Any`, `Control`, `Alt`, `Shift`) to prevent accidental opening during switching operations, configurable in **Preferences -> Mods** via `railroader-mod-settings` by ashenmare (#9).
- Set mod scope to `optional` in `Info.json`.

## 0.2.1
- Fixed MOW supply cars (ties, ballast, concrete) being incorrectly marked as Misspotted at IndustrySeller spurs like Scott Tie Plant and Rock Products (#4).
- Added support for TeleportLoadingIndustry raw material mines (Alarka Copper Mines, Robinson Gap Coal, Nantahala Talc & Limestone): empty inbound tracks are now classified as loading spurs, queue ETAs are accurately projected from the mine's loading cycle, and buffer capacities are correctly reported.
- Fixed MOW depot multi-load storage unloaders and parallel batch loaders reporting incorrect concurrent transfer stats or empty car cargo (#3).

## 0.2.0 - Refactoring and Bugfixes, with a small UI rebrand
- Renamed the window to **Facility Monitor** (was "Production Monitor"); the Company window button is now **Open Facility Monitor**.
- Rolling stock is now classified per track (spur) instead of per industry component, so every facility type shows its cars grouped by the track they are actually on.
- Added an **Arriving** group showing waybilled cars en route to locomotive service terminals, repair tracks, and MOW yards.
- Repair tracks now have their own table columns (**Cond** and **Parts**) instead of the generic Load/Rate columns.
- Transfer queue ETAs are now sequenced across the cars on a spur.
- Fixed incorrect waybill checks on industry tracks, team tracks, and progression tracks (#1).
- Fixed unloaded cars still waybilled to the facility being marked as Misspotted.
- Fixed the rolling stock table leaving an uneven gap against the window edge or the scrollbar, including when resizing the window.

## 0.1.0
- Initial experimental release.
