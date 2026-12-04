using System;
using System.Collections.Generic;
using Model;
using Model.Ops;
using Model.Ops.AutoDestinations;
using PrettyConvenientMenu.Data.Buffers;
using PrettyConvenientMenu.Data.Facilities;
using PrettyConvenientMenu.Data.Helpers;
using PrettyConvenientMenu.Data.Spurs;
using UnityEngine;

namespace PrettyConvenientMenu.Data.RollingStock
{
    /// <summary>
    /// Evaluates and tracks the operational and passive lifecycle states of rolling stock spotted on industry spurs.
    /// </summary>
    public static class SpottedCarClassifier
    {
        /// <summary>
        /// Instantiates tracked car records for stationary cars on a physical spur and classifies their status in-place.
        /// </summary>
        public static void ClassifySpurCars(
            FacilityCarGroup spurGroup,
            IReadOnlyList<IndustryComponent> componentsOnSpur,
            IEnumerable<Car> carsOnTrack,
            Industry industry,
            FacilitySnapshot snapshot,
            OpsController opsController,
            SpurCapabilities caps,
            CarGroupRole role)
        {
            spurGroup.Cars.Clear();
            int trackIndex = 0;
            foreach (Car car in carsOnTrack)
            {
                if (car == null || Mathf.Abs(car.velocity) > 0.05f) continue;
                if (opsController.CachedOpsCar(car) is not { } opsCar) continue;
                spurGroup.Cars.Add(new SpottedCarInfo(car, opsCar, trackIndex++));
            }

            if (spurGroup.Cars.Count == 0) return;

            ReserveBuffer? repairBuffer = caps.CanRepair ? snapshot.Buffers.FindRepairBuffer() : null;
            float contractMultiplier = industry.GetContractMultiplier();

            // Sequence FIFO unloader/loader queues (Commercial & Storage) across the spur
            TransferQueueHelper.SequenceSpurQueues(
                spurGroup.Cars, componentsOnSpur, industry, snapshot.Buffers, contractMultiplier);

            // Evaluate each car on the spur through the classification hierarchy
            foreach (SpottedCarInfo carInfo in spurGroup.Cars)
            {
                if (role == CarGroupRole.Interchange)
                {
                    ClassifyInterchangeCar(carInfo, componentsOnSpur, industry, snapshot);
                }
                else
                {
                    ClassifyCar(carInfo, componentsOnSpur, industry, repairBuffer, opsController, role);
                }
            }
        }

        private static void ClassifyInterchangeCar(
            SpottedCarInfo carInfo,
            IReadOnlyList<IndustryComponent> componentsOnSpur,
            Industry industry,
            FacilitySnapshot snapshot)
        {
            IOpsCar opsCar = carInfo.OpsCar;
            if (opsCar.Waybill is not { } waybill)
            {
                carInfo.MarkPassive("Parked");
                return;
            }

            Interchange? interchange = null;
            for (int i = 0; i < componentsOnSpur.Count; i++)
            {
                if (componentsOnSpur[i] is Interchange ic)
                {
                    interchange = ic;
                    break;
                }
            }

            if (interchange != null && waybill.Destination.Equals(interchange))
            {
                if (!opsCar.IsOwnedByPlayer)
                {
                    carInfo.MarkInterchange(CarStatus.Completed, "Outbound");
                    return;
                }

                if (waybill.Tag == "sell" && carInfo.Car != null)
                {
                    int tradeIn = Game.State.EquipmentPurchase.TradeInValueForCar(carInfo.Car);
                    carInfo.MarkInterchange(CarStatus.Completed, $"Sell ({tradeIn:C0})");
                    return;
                }
            }

            if (InterchangeHelper.FindTargetLoader(industry, waybill) is { } loader &&
                InterchangeHelper.TryCalculateLoaderOrderCost(
                    opsCar,
                    loader,
                    out Model.Ops.Definition.Load? load,
                    out int goodsCost,
                    out int handlingFee) &&
                load != null)
            {
                if (snapshot.InterchangeInfo != null)
                {
                    snapshot.InterchangeInfo.OnTrackOrderCount++;
                    snapshot.InterchangeInfo.OnTrackGoodsCost += goodsCost;
                    snapshot.InterchangeInfo.OnTrackHandlingCost += handlingFee;
                }

                (float qty, float cap) = opsCar.QuantityOfLoad(load);
                carInfo.SetLoad(load, qty, cap);
                carInfo.MarkInterchange(CarStatus.Queued, $"Order {load.description} ({goodsCost + handlingFee:C0})");
                return;
            }

            string destName = !string.IsNullOrEmpty(waybill.Destination.DisplayName)
                ? waybill.Destination.DisplayName
                : waybill.Destination.Identifier;
            if (destName.Length > 24) destName = destName.Substring(0, 22) + "...";
            carInfo.MarkInterchange(CarStatus.ActiveTransfer, $"To {destName}");
        }

        private static void ClassifyCar(
            SpottedCarInfo carInfo,
            IReadOnlyList<IndustryComponent> componentsOnSpur,
            Industry industry,
            ReserveBuffer? repairBuffer,
            OpsController opsController,
            CarGroupRole role)
        {
            // Step 1: Active Component Work (Queue already classified, or RepairTrack / TeamTrack match)
            if (carInfo.IsClassified || TryClassifyComponentWork(carInfo, componentsOnSpur, industry, repairBuffer, opsController))
            {
                return;
            }

            IOpsCar opsCar = carInfo.OpsCar;

            // Step 2: Finished Work Here (Ordered away, or released onto the car's other captive auto destination)
            if (CarTrackingHelper.IsWaybilledFromHere(opsCar.Waybill, industry)
                || (opsCar.Waybill.HasValue && IsAtCaptiveAutoStop(carInfo.Car, componentsOnSpur, opsController)))
            {
                carInfo.MarkReady();
                return;
            }

            // Step 3: Foreign Waybill (Staged on maintenance tracks vs Misspotted on commercial tracks)
            if (opsCar.Waybill is { } waybill)
            {
                if (role is CarGroupRole.MowMaterialHandling or CarGroupRole.MowStaging)
                {
                    carInfo.MarkPassive("Staged");
                }
                else
                {
                    string destName = !string.IsNullOrEmpty(waybill.Destination.DisplayName)
                        ? waybill.Destination.DisplayName
                        : waybill.Destination.Identifier;
                    if (destName.Length > 20) destName = destName.Substring(0, 18) + "...";
                    carInfo.MarkMisspotted(destName);
                }
                return;
            }

            // Step 4: Passive Stock (Stored yard stock vs Parked commercial empties)
            string passiveAction = role is CarGroupRole.MowMaterialHandling or CarGroupRole.MowStaging ? "Stored" : "Parked";
            carInfo.MarkPassive(passiveAction);
        }

        /// <summary>
        /// Captive service leaves the waybill origin blank and points the car at its other auto destination.
        /// The loaded stop is <see cref="AutoDestinationType.Load"/> and the empty stop is <see cref="AutoDestinationType.Empty"/>.
        /// </summary>
        private static bool IsAtCaptiveAutoStop(
            Car? car,
            IReadOnlyList<IndustryComponent> componentsOnSpur,
            OpsController opsController)
        {
            if (car == null)
            {
                return false;
            }

            ResolvedAutoDestination? loadDest = car.GetAutoDestination(AutoDestinationType.Load, opsController);
            ResolvedAutoDestination? emptyDest = car.GetAutoDestination(AutoDestinationType.Empty, opsController);

            return CarTrackingHelper.IsCaptiveAutoStop(componentsOnSpur, loadDest, emptyDest);
        }

        private static bool TryClassifyComponentWork(
            SpottedCarInfo carInfo,
            IReadOnlyList<IndustryComponent> componentsOnSpur,
            Industry industry,
            ReserveBuffer? repairBuffer,
            OpsController opsController)
        {
            foreach (IndustryComponent comp in componentsOnSpur)
            {
                switch (comp)
                {
                    case RepairTrack repairTrack when TryClassifyRepairTrack(carInfo, repairTrack, opsController, repairBuffer):
                        return true;
                    case TeamTrack teamTrack when TryClassifyTeamTrack(carInfo, teamTrack, industry):
                        return true;
                }
            }

            if (carInfo.OpsCar?.Waybill is { } waybill)
            {
                foreach (IndustryComponent comp in componentsOnSpur)
                {
                    if (CarTrackingHelper.IsWaybilledHere(waybill, industry, comp))
                    {
                        carInfo.MarkPassive("Spotted");
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryClassifyRepairTrack(
            SpottedCarInfo carInfo,
            RepairTrack repairTrack,
            OpsController opsController,
            ReserveBuffer? repairBuffer)
        {
            Car? car = carInfo.Car;
            if (car == null) return false;

            if (RepairTrackHelper.TryGetProgramRepairMode(car, repairTrack, opsController, out bool isOverhaul))
            {
                float partsDemand = RepairTrackHelper.CalculateCarRepairPartsDemand(car);
                if (repairBuffer is not null)
                {
                    repairBuffer.ProgramDemand += partsDemand;
                }

                CarStatus state = isOverhaul ? CarStatus.ProgramOverhaul : CarStatus.ProgramRepair;
                string detail = isOverhaul ? "Program Overhaul" : "Program Repair";
                TimeSpan? eta = RepairTrackHelper.CalculateRepairEta(partsDemand, repairTrack);
                carInfo.MarkRepair(partsDemand, state, detail, car.Condition, eta);
                return true;
            }

            if (car.Condition < car.RepairCap - 0.001f || car.NeedsOiling || car.HasHotbox)
            {
                float partsDemand = RepairTrackHelper.CalculateCarRepairPartsDemand(car);
                if (repairBuffer is not null)
                {
                    repairBuffer.SpotDemand += partsDemand;
                }

                TimeSpan? eta = RepairTrackHelper.CalculateRepairEta(partsDemand, repairTrack);
                carInfo.MarkRepair(partsDemand, CarStatus.SpotRepair, "Spot Repair", car.Condition, eta);
                return true;
            }

            carInfo.MarkServiced(car.Condition, carInfo.OpsCar?.Waybill.HasValue == true);
            return true;
        }

        private static bool TryClassifyTeamTrack(SpottedCarInfo carInfo, TeamTrack teamTrack, Industry industry)
        {
            IOpsCar opsCar = carInfo.OpsCar;
            if (opsCar?.Waybill is not { } waybill || !CarTrackingHelper.IsWaybilledHere(waybill, industry, teamTrack))
            {
                return false;
            }

            TeamTrackProfile.Entry? matchedEntry = null;
            foreach (TeamTrackProfile.Entry profile in teamTrack.profileEntries)
            {
                if (profile.tag == waybill.Tag)
                {
                    matchedEntry = profile;
                    break;
                }
            }

            if (matchedEntry is not { load: { } ttLoad } entry)
            {
                return false;
            }

            (float qty, float cap) = opsCar.QuantityOfLoad(ttLoad);
            carInfo.SetLoad(ttLoad, qty, cap);

            float loadingTimeDays = Mathf.Max(0.1f, entry.loadingTime);
            float ratePerMin = (carInfo.CapacityAmount / loadingTimeDays) / 1440f;
            float toTransfer = entry.export ? Mathf.Max(0f, carInfo.CapacityAmount - qty) : qty;

            if (toTransfer <= 0.001f)
            {
                carInfo.MarkReady();
                return true;
            }

            TimeSpan? eta = ratePerMin > 0.0001f ? TimeSpan.FromMinutes(toTransfer / ratePerMin) : null;
            carInfo.MarkTransfer(ratePerMin, eta, entry.export ? "Loading" : "Unloading");
            return true;
        }
    }
}
