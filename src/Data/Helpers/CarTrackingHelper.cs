using System;
using System.Collections.Generic;
using Model;
using Model.Ops;
using Model.Ops.AutoDestinations;
using Model.Ops.Definition;

namespace PrettyConvenientMenu.Data.Helpers
{
    public static class CarTrackingHelper
    {
        public static (Load? load, float quantity, float capacity) GetCarCargo(Car? car, IOpsCar? opsCar)
        {
            if (ReferenceEquals(car, null) || car == null || car.Definition == null || car.Definition.LoadSlots == null)
            {
                return (null, 0f, 0f);
            }

            for (int i = 0; i < car.Definition.LoadSlots.Count; i++)
            {
                CarLoadInfo? info = car.GetLoadInfo(i);
                if (info.HasValue && !string.IsNullOrEmpty(info.Value.LoadId) && info.Value.Quantity > 0.001f)
                {
                    Load load = CarLoadLibrary.GetLoad(info.Value.LoadId);
                    float cap = car.Definition.LoadSlots[i].CalculateMaximumCapacity(load, car);
                    return (load, info.Value.Quantity, cap);
                }
            }

            return (null, 0f, 0f);
        }

        public static bool IsWaybilledHere(Waybill? waybill, Industry? industry, IndustryComponent? specificComponent = null)
        {
            if (!waybill.HasValue || industry == null)
            {
                return false;
            }

            if (specificComponent != null)
            {
                return string.Equals(waybill.Value.Destination.Identifier, specificComponent.Identifier, StringComparison.OrdinalIgnoreCase)
                    || waybill.Value.Destination.Equals((OpsCarPosition)specificComponent);
            }

            if (industry.Components != null)
            {
                foreach (IndustryComponent c in industry.Components)
                {
                    if (string.Equals(waybill.Value.Destination.Identifier, c.Identifier, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                    if (waybill.Value.Destination.Equals((OpsCarPosition)c))
                    {
                        return true;
                    }
                }
            }

            if (!string.IsNullOrEmpty(industry.identifier) && !string.IsNullOrEmpty(waybill.Value.Destination.Identifier))
            {
                if (waybill.Value.Destination.Identifier.StartsWith(industry.identifier, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsWaybilledFromHere(Waybill? waybill, Industry? industry)
        {
            if (!waybill.HasValue || industry == null || string.IsNullOrEmpty(industry.identifier))
            {
                return false;
            }

            return waybill.Value.Origin.HasValue
                && !string.IsNullOrEmpty(waybill.Value.Origin.Value.Identifier)
                && waybill.Value.Origin.Value.Identifier.StartsWith(industry.identifier, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Inspects a General Waybilling <c>GeneralIndustryComponent</c> via reflection to extract its
        /// target load and destination type (<c>Empty</c> for loading, <c>Load</c> for unloading).
        /// </summary>
        public static bool TryGetGeneralComponentInfo(
            IndustryComponent? component,
            out Load? targetLoad,
            out AutoDestinationType destinationType)
        {
            targetLoad = null;
            destinationType = AutoDestinationType.Empty;
            if (component == null || component.GetType().Name != "GeneralIndustryComponent")
            {
                return false;
            }

            Type type = component.GetType();
            targetLoad = type.GetProperty("TargetLoad")?.GetValue(component) as Load;
            if (type.GetProperty("TargetDestinationType")?.GetValue(component) is AutoDestinationType destType)
            {
                destinationType = destType;
            }

            return true;
        }

        /// <summary>
        /// Inspects a General Waybilling <c>FuelingStandLoader</c> via reflection to extract its
        /// target load and per-minute loading rate.
        /// </summary>
        public static bool TryGetFuelingStandLoaderInfo(
            IndustryComponent? component,
            out Load? targetLoad,
            out float ratePerMin)
        {
            targetLoad = null;
            ratePerMin = 0f;
            if (component == null || component.GetType().Name != "FuelingStandLoader")
            {
                return false;
            }

            Type type = component.GetType();
            targetLoad = type.GetProperty("TargetLoad")?.GetValue(component) as Load;
            if (targetLoad == null)
            {
                return false;
            }

            if (type.GetProperty("FuelingStand")?.GetValue(component) is global::RollingStock.CarLoadTargetLoader stand && stand.outputRate > 0f)
            {
                ratePerMin = stand.outputRate * 60f;
            }
            else if (component.Industry?.Components is { } siblings)
            {
                foreach (IndustryComponent sibling in siblings)
                {
                    if (sibling is IndustryUnloader unloader && unloader.load == targetLoad && unloader.carUnloadRate > 0f)
                    {
                        ratePerMin = unloader.carUnloadRate / 1440f;
                        break;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// A captive loader does not order empties. A captive unloader does not order loads.
        /// Those are the two auto-destination stops the game offers for captive service.
        /// </summary>
        public static bool IsCaptiveServiceComponent(IndustryComponent? component)
        {
            switch (component)
            {
                case IndustryLoaderBase loader:
                    return !loader.orderEmpties;
                case IndustryUnloader unloader:
                    return !unloader.orderLoads;
                case IndustrySeller:
                    return true;
                default:
                    return TryGetGeneralComponentInfo(component, out _, out _)
                        || TryGetFuelingStandLoaderInfo(component, out _, out _);
            }
        }

        /// <summary>
        /// True when a captive component on this spur is the car's "when loaded" or "when empty" auto destination,
        /// supporting direct domain position equivalence for composite destinations.
        /// </summary>
        public static bool IsCaptiveAutoStop(
            IReadOnlyList<IndustryComponent>? spurComponents,
            ResolvedAutoDestination? loadedAutoDestination,
            ResolvedAutoDestination? emptyAutoDestination)
        {
            if (spurComponents == null || (!loadedAutoDestination.HasValue && !emptyAutoDestination.HasValue))
            {
                return false;
            }

            foreach (IndustryComponent component in spurComponents)
            {
                if (!IsCaptiveServiceComponent(component))
                {
                    continue;
                }

                OpsCarPosition compPos = (OpsCarPosition)component;

                if (loadedAutoDestination.HasValue)
                {
                    OpsCarPosition loadPos = loadedAutoDestination.Value.Position;
                    if (string.Equals(component.Identifier, loadPos.Identifier, StringComparison.OrdinalIgnoreCase)
                        || loadPos.Equals(compPos)
                        || compPos.Equals(loadPos))
                    {
                        return true;
                    }
                }

                if (emptyAutoDestination.HasValue)
                {
                    OpsCarPosition emptyPos = emptyAutoDestination.Value.Position;
                    if (string.Equals(component.Identifier, emptyPos.Identifier, StringComparison.OrdinalIgnoreCase)
                        || emptyPos.Equals(compPos)
                        || compPos.Equals(emptyPos))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// True when a captive component on this spur is the car's "when loaded" or "when empty" auto destination.
        /// </summary>
        public static bool IsCaptiveAutoStop(
            IReadOnlyList<IndustryComponent>? spurComponents,
            string? loadedAutoDestinationId,
            string? emptyAutoDestinationId)
        {
            if (spurComponents == null)
            {
                return false;
            }

            if (string.IsNullOrEmpty(loadedAutoDestinationId) && string.IsNullOrEmpty(emptyAutoDestinationId))
            {
                return false;
            }

            foreach (IndustryComponent component in spurComponents)
            {
                if (!IsCaptiveServiceComponent(component))
                {
                    continue;
                }

                string identifier = component.Identifier;
                if (string.IsNullOrEmpty(identifier))
                {
                    continue;
                }

                if (string.Equals(identifier, loadedAutoDestinationId, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(identifier, emptyAutoDestinationId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
