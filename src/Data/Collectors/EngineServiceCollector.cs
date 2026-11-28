using System;
using System.Collections.Generic;
using Model.Ops;
using PrettyConvenientMenu.Data.Buffers;
using PrettyConvenientMenu.Data.Facilities;
using UnityEngine;

namespace PrettyConvenientMenu.Data.Collectors
{
    public sealed class EngineServiceCollector : IFacilityDataCollector
    {
        public FacilityType FacilityType => FacilityType.EngineService;

        public void PopulateFacilityMetadata(Industry industry, FacilitySnapshot snapshot)
        {
            snapshot.CurrentTier = 0;
            snapshot.TierDescription = "Locomotive Service Facility";
            snapshot.State = ProductionState.Running;
            snapshot.StatusMessage = "Terminal reserves ready for locomotive fueling, servicing, and repair.";
        }

        public void PopulateBuffers(Industry industry, FacilitySnapshot snapshot)
        {
            List<IndustryComponent>? components = industry.Components;
            if (components == null) return;

            RepairTrack? repairTrack = null;
            foreach (IndustryComponent comp in components)
            {
                if (comp is RepairTrack rt)
                {
                    repairTrack = rt;
                    break;
                }
            }

            foreach (IndustryComponent component in components)
            {
                if (component is IndustryUnloader unloader && unloader.load is { } load)
                {
                    AddUnloaderReserve(industry, snapshot, repairTrack, unloader, load, unloader.maxStorage, unloader.sharedStorage);
                }
                else if (component is StorageUnloader storageUnloader && storageUnloader.loads != null)
                {
                    foreach (StorageUnloader.LoadEntry entry in storageUnloader.loads)
                    {
                        if (entry.load is { } storageLoad)
                        {
                            float capacity = entry.storage * storageLoad.NominalQuantityPerCarLoad;
                            AddUnloaderReserve(industry, snapshot, repairTrack, storageUnloader, storageLoad, capacity, storageUnloader.sharedStorage);
                        }
                    }
                }
            }
        }

        private static void AddUnloaderReserve(
            Industry industry,
            FacilitySnapshot snapshot,
            RepairTrack? repairTrack,
            IndustryComponent component,
            Model.Ops.Definition.Load load,
            float maxCapacity,
            bool sharedStorage)
        {
            string? prefix = !sharedStorage ? component.subIdentifier : null;
            float currentStock = industry.Storage != null
                ? industry.Storage.QuantityInStorage(load, prefix)
                : 0f;

            bool isRepairParts = repairTrack != null &&
                (string.Equals(load.id, repairTrack.repairPartsLoadId, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(component.ShortName(industry), repairTrack.ShortName(industry), StringComparison.OrdinalIgnoreCase));

            BufferRole role = isRepairParts ? BufferRole.MaintenanceReserve : BufferRole.LocomotiveSupply;
            string? qualifier = !sharedStorage ? (component.ShortName(industry) ?? component.subIdentifier) : null;
            snapshot.Buffers.AddReserve(load, role, currentStock, Mathf.Max(0.001f, maxCapacity), prefix, qualifier, isRepairParts);
        }

        public void EvaluateFacilityDiagnostics(Industry industry, FacilitySnapshot snapshot)
        {
            // Engine terminals are servicing depots with optional supplies (e.g. diesel, coal, sand, repair parts).
            // Empty reserves are normal operational state (e.g. running an all-steam roster) and do not halt operations.
            for (int i = 0; i < snapshot.Buffers.Count; i++)
            {
                if (snapshot.Buffers[i] is ReserveBuffer reserve && reserve.IsRepairParts)
                {
                    float totalStock = reserve.CurrentAmount + reserve.ActiveInbound + reserve.ScheduledInbound;
                    if (totalStock < reserve.ProgramDemand - 0.001f)
                    {
                        snapshot.AddAlert("Insufficient repair parts for program demand.", AdvisoryLevel.Hold);
                    }
                    else if (totalStock - reserve.ProgramDemand < reserve.SpotDemand - 0.001f)
                    {
                        snapshot.AddAlert("Spot repairs may consume repair parts needed for program demand.", AdvisoryLevel.Caution);
                    }
                }
            }
        }
    }
}
