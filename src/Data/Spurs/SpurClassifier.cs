using System;
using System.Collections.Generic;
using Model;
using Model.Ops;
using PrettyConvenientMenu.Data.Facilities;
using PrettyConvenientMenu.Data.Helpers;
using PrettyConvenientMenu.Data.RollingStock;
using Track;

namespace PrettyConvenientMenu.Data.Spurs
{
    /// <summary>
    /// Classifies physical industry spur tracks and assigns their operational roles.
    /// Groups co-located track components and coordinates car evaluation.
    /// </summary>
    public static class SpurClassifier
    {
        /// <summary>
        /// Resolves the operational role and UI badge style for a spur based purely on its track capabilities.
        /// Unhandled track configurations resolve to Unknown so they are surfaced immediately.
        /// </summary>
        public static CarGroupRole ResolveSpurRole(SpurCapabilities caps)
        {
            if (caps.IsInterchange)
            {
                return CarGroupRole.Interchange;
            }

            if (caps.CanRepair)
            {
                return CarGroupRole.LocomotiveRepair;
            }

            if (caps.CanStorageTransfer)
            {
                return CarGroupRole.MowMaterialHandling;
            }

            if (caps.CanTeamTrack)
            {
                return CarGroupRole.TeamTrack;
            }

            if (caps.CanLoad && caps.CanUnload)
            {
                return CarGroupRole.CommercialDual;
            }

            if (caps.CanLoad)
            {
                return CarGroupRole.CommercialOutbound;
            }

            if (caps.CanUnload)
            {
                return CarGroupRole.CommercialInbound;
            }

            return CarGroupRole.Unknown;
        }

        /// <summary>
        /// Groups all operational track components across an industry by physical track name
        /// and classifies each whole physical spur once.
        /// </summary>
        public static void ClassifyAllSpurs(
            Industry industry,
            FacilitySnapshot snapshot,
            OpsController? opsController = null)
        {
            List<IndustryComponent>? components = industry.Components;
            if (components == null || components.Count == 0) return;

            opsController ??= OpsController.Shared;
            if (opsController == null) return;

            Dictionary<int, List<IndustryComponent>> spursByTrack = new Dictionary<int, List<IndustryComponent>>();

            foreach (IndustryComponent comp in components)
            {
                if (comp is not (IndustryLoaderBase or IndustryUnloader or RepairTrack or TeamTrack or StorageLoader or StorageUnloader or IndustrySeller or Interchange)
                    && !CarTrackingHelper.TryGetFuelingStandLoaderInfo(comp, out _, out _))
                {
                    continue;
                }

                if (comp.trackSpans == null || comp.trackSpans.Length == 0)
                {
                    continue;
                }

                int trackHash = comp.TrackGrouping();
                if (!spursByTrack.TryGetValue(trackHash, out List<IndustryComponent> spurList))
                {
                    spurList = new List<IndustryComponent>(2);
                    spursByTrack[trackHash] = spurList;
                }
                spurList.Add(comp);
            }

            List<(string TrackName, List<IndustryComponent> Components, List<Car> Cars)> collectedSpurs =
                new List<(string, List<IndustryComponent>, List<Car>)>(spursByTrack.Count);
            Dictionary<string, int> claimedSpurByCarId = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (List<IndustryComponent> spurComponents in spursByTrack.Values)
            {
                string trackName = spurComponents[0].ShortName(industry) ?? spurComponents[0].DisplayName ?? "Spur";
                IEnumerable<Car>? rawCars = opsController.CarsAtPosition(spurComponents[0]);
                List<Car> cars = rawCars != null ? new List<Car>(rawCars) : new List<Car>();
                int spurIndex = collectedSpurs.Count;
                collectedSpurs.Add((trackName, spurComponents, cars));

                for (int i = 0; i < cars.Count; i++)
                {
                    Car car = cars[i];
                    if (car == null || string.IsNullOrEmpty(car.id)) continue;

                    if (SpurOwnsCarOrderOrRepair(car, spurComponents, industry, opsController))
                    {
                        claimedSpurByCarId[car.id] = spurIndex;
                    }
                }
            }

            HashSet<string> assignedCarIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < collectedSpurs.Count; i++)
            {
                (string trackName, List<IndustryComponent> spurComponents, List<Car> cars) = collectedSpurs[i];
                List<Car> deduplicatedCars = new List<Car>(cars.Count);
                for (int c = 0; c < cars.Count; c++)
                {
                    Car car = cars[c];
                    if (car == null || string.IsNullOrEmpty(car.id)) continue;
                    if (claimedSpurByCarId.TryGetValue(car.id, out int ownerIndex) && ownerIndex != i)
                    {
                        continue;
                    }
                    if (!assignedCarIds.Add(car.id))
                    {
                        continue;
                    }
                    deduplicatedCars.Add(car);
                }

                ClassifySpur(trackName, spurComponents, deduplicatedCars, industry, snapshot, opsController);
            }
        }

        private static bool SpurOwnsCarOrderOrRepair(
            Car car,
            IReadOnlyList<IndustryComponent> components,
            Industry industry,
            OpsController opsController)
        {
            for (int i = 0; i < components.Count; i++)
            {
                IndustryComponent comp = components[i];
                if (CarTrackingHelper.IsWaybilledHere(car.Waybill, industry, comp))
                {
                    return true;
                }
                if (comp is RepairTrack rt &&
                    RepairTrackHelper.TryGetProgramRepairMode(car, rt, opsController, out _))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Classifies a physical spur track by its components and delegates its spotted cars for evaluation.
        /// </summary>
        public static void ClassifySpur(
            string trackName,
            IReadOnlyList<IndustryComponent> componentsOnSpur,
            Industry industry,
            FacilitySnapshot snapshot,
            OpsController opsController)
        {
            ClassifySpur(trackName, componentsOnSpur, null, industry, snapshot, opsController);
        }

        private static void ClassifySpur(
            string trackName,
            IReadOnlyList<IndustryComponent> componentsOnSpur,
            IReadOnlyList<Car>? preCollectedCars,
            Industry industry,
            FacilitySnapshot snapshot,
            OpsController opsController)
        {
            if (componentsOnSpur == null || componentsOnSpur.Count == 0 || opsController == null)
            {
                return;
            }

            SpurCapabilities caps = SpurCapabilities.FromComponents(componentsOnSpur);
            CarGroupRole role = ResolveSpurRole(caps);
            FacilityCarGroup spurGroup = snapshot.GetOrAddCarGroup(trackName, role);

            // Match spur to multi-landing swatch if applicable
            spurGroup.SwatchHex = snapshot.Buffers.FindSwatch(componentsOnSpur);

            // Collect unique valid track span IDs so hovering the spur header highlights the track in the world
            foreach (IndustryComponent component in componentsOnSpur)
            {
                CollectValidSpanIds(component, spurGroup.TrackSpanIds);
            }

            IEnumerable<Car>? carsOnTrack = preCollectedCars ?? opsController.CarsAtPosition(componentsOnSpur[0]);
            if (carsOnTrack == null) return;

            SpottedCarClassifier.ClassifySpurCars(
                spurGroup, componentsOnSpur, carsOnTrack,
                industry, snapshot, opsController, caps, role);
        }

        /// <summary>
        /// Appends unique, valid, non-zero-length track span IDs from <paramref name="component"/> into <paramref name="destination"/>.
        /// </summary>
        internal static void CollectValidSpanIds(IndustryComponent? component, List<string> destination)
        {
            if (component?.TrackSpans == null) return;

            foreach (TrackSpan? span in component.TrackSpans)
            {
                if (span != null && !string.IsNullOrEmpty(span.id) && span.IsValid && span.Length > 0f && !destination.Contains(span.id))
                {
                    destination.Add(span.id);
                }
            }
        }
    }
}
