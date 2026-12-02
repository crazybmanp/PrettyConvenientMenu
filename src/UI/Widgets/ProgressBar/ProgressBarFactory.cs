using System.Collections.Generic;
using UI.Builder;
using UnityEngine;

namespace PrettyConvenientMenu.UI.Widgets.ProgressBar
{
    /// <summary>
    /// Factory for creating standard and specialized progress bars across the facility monitor.
    /// </summary>
    public static class ProgressBarFactory
    {
        /// <summary>
        /// Creates a compact 8px mini progress bar for collapsed buffer summaries.
        /// </summary>
        public static RectTransform? CreateMiniBar(
            UIPanelBuilder builder,
            float stockRatio,
            float deliveryRatio = 0f,
            float outgoingRatio = 0f)
        {
            SquareProgressBar bar = new SquareProgressBar();

            if (stockRatio > 0.001f)
            {
                bar.AddBar(stockRatio, SegmentStyle.Solid(new Color(0.94f, 0.92f, 0.88f, 1f)), StackDirection.Forward);
            }

            if (deliveryRatio > 0.001f)
            {
                bar.AddBar(deliveryRatio, SegmentStyle.Solid(new Color(0.30f, 0.69f, 0.31f, 0.85f)), StackDirection.Forward);
            }

            if (outgoingRatio > 0.001f)
            {
                bar.AddBar(outgoingRatio, SegmentStyle.Solid(new Color(1.0f, 0.60f, 0.0f, 1f)), StackDirection.Backward);
            }

            return bar.Build(builder);
        }

        /// <summary>
        /// Creates a commercial commodity progress bar with optional multi-landing stacked breakdown.
        /// </summary>
        public static void CreateCommercialBar(
            UIPanelBuilder builder,
            float stockRatio,
            float deliveryRatio = 0f,
            float outgoingRatio = 0f,
            float committedRatio = 0f,
            float inboundRatio = 0f,
            IReadOnlyList<LandingSegment>? landingStack = null)
        {
            CreateStandardTransferBar(
                builder,
                stockRatio,
                deliveryRatio,
                outgoingRatio,
                committedRatio,
                inboundRatio,
                stockColor: new Color(0.94f, 0.92f, 0.88f, 1f),
                deliveryColor: new Color(0.30f, 0.69f, 0.31f, 0.85f),
                outgoingColor: new Color(1.0f, 0.60f, 0.0f, 1f),
                landingStack: landingStack
            );
        }

        /// <summary>
        /// Creates a locomotive engine supply progress bar.
        /// </summary>
        public static void CreateEngineSupplyBar(
            UIPanelBuilder builder,
            float stockRatio,
            float deliveryRatio = 0f,
            float outgoingRatio = 0f,
            float committedRatio = 0f,
            float inboundRatio = 0f)
        {
            CreateStandardTransferBar(
                builder,
                stockRatio,
                deliveryRatio,
                outgoingRatio,
                committedRatio,
                inboundRatio,
                stockColor: new Color(0.94f, 0.92f, 0.88f, 1f),
                deliveryColor: new Color(0.30f, 0.69f, 0.31f, 0.85f),
                outgoingColor: new Color(1.0f, 0.60f, 0.0f, 1f)
            );
        }

        /// <summary>
        /// Creates a maintenance-of-way reserve material progress bar with an optional target-stock marker.
        /// </summary>
        public static void CreateMowBar(
            UIPanelBuilder builder,
            float stockRatio,
            float deliveryRatio = 0f,
            float outgoingRatio = 0f,
            float committedRatio = 0f,
            float inboundRatio = 0f,
            float? targetRatio = null,
            float? storageCapRatio = null)
        {
            CreateStandardTransferBar(
                builder,
                stockRatio,
                deliveryRatio,
                outgoingRatio,
                committedRatio,
                inboundRatio,
                stockColor: new Color(0.94f, 0.92f, 0.88f, 1f),
                deliveryColor: new Color(0.30f, 0.69f, 0.31f, 0.85f),
                outgoingColor: new Color(1.0f, 0.60f, 0.0f, 1f),
                targetRatio: targetRatio,
                storageCapRatio: storageCapRatio
            );
        }

        /// <summary>
        /// Creates a specialized 4-segment repair parts progress bar.
        /// </summary>
        public static void CreateRepairPartsBar(
            UIPanelBuilder builder,
            float baseRatio,
            float unloadingRatio,
            float programRatio,
            float spotRatio,
            float arrivingRatio)
        {
            SquareProgressBar bar = new SquareProgressBar();

            Color stockColor = new Color(0.94f, 0.92f, 0.88f, 1f);
            Color greenColor = new Color(0.30f, 0.69f, 0.31f, 0.95f);
            Color orangeColor = new Color(1.0f, 0.60f, 0.0f, 1f);
            Color cyanColor = new Color(0.30f, 0.82f, 0.88f, 1f);

            // 1. Base Stock in storage bin (Solid Cream/White forward)
            if (baseRatio > 0.001f)
            {
                bar.AddBar(baseRatio, SegmentStyle.Solid(stockColor), StackDirection.Forward);
            }

            // 2. Unloading cars parked on track (Solid Green forward adding to base stock before demand)
            if (unloadingRatio > 0.001f)
            {
                bar.AddBar(unloadingRatio, SegmentStyle.Solid(greenColor), StackDirection.Forward);
            }

            // 3. Program Demand (Striped Orange reducing backward from on-site stock)
            if (programRatio > 0.001f)
            {
                bar.AddBar(programRatio, SegmentStyle.Striped(orangeColor), StackDirection.Backward);
            }

            // 4. Spot Demand (Striped Cyan reducing backward from program balance)
            if (spotRatio > 0.001f)
            {
                bar.AddBar(spotRatio, SegmentStyle.Striped(cyanColor), StackDirection.Backward);
            }

            // 5. Caliper for arriving en-route shipments (projecting forward)
            if (arrivingRatio > 0.001f)
            {
                float caliperOrigin = Mathf.Clamp01(baseRatio + unloadingRatio);
                bar.WithCaliper(origin: caliperOrigin, rightSpan: arrivingRatio, rightColor: greenColor);
            }

            bar.Build(builder);
        }

        private static void CreateStandardTransferBar(
            UIPanelBuilder builder,
            float stockRatio,
            float deliveryRatio,
            float outgoingRatio,
            float committedRatio,
            float inboundRatio,
            Color stockColor,
            Color deliveryColor,
            Color outgoingColor,
            IReadOnlyList<LandingSegment>? landingStack = null,
            float? targetRatio = null,
            float? storageCapRatio = null)
        {
            SquareProgressBar bar = new SquareProgressBar();

            // 1. Normal Stock (extends forward)
            if (stockRatio > 0.001f)
            {
                bar.AddBar(stockRatio, SegmentStyle.Solid(stockColor), StackDirection.Forward);
            }

            // 2. Current Deliveries (extends forward onto stock)
            if (deliveryRatio > 0.001f)
            {
                bar.AddBar(deliveryRatio, SegmentStyle.Solid(deliveryColor), StackDirection.Forward);
            }

            // 3. Current Outgoing (carves backward from top, striped)
            if (outgoingRatio > 0.001f)
            {
                bar.AddBar(outgoingRatio, SegmentStyle.Striped(outgoingColor), StackDirection.Backward);
            }

            // 4. Transition Needle / Storage Cap / Target Stock Markers
            float totalAdded = stockRatio + deliveryRatio;
            float netActivePoint = Mathf.Clamp01(outgoingRatio > 0.001f ? totalAdded - outgoingRatio : totalAdded);
            if (storageCapRatio.HasValue && storageCapRatio.Value > 0.001f && storageCapRatio.Value < 0.999f)
            {
                bar.WithMarker(Mathf.Clamp01(storageCapRatio.Value), new Color(0.85f, 0.88f, 0.92f, 0.95f), width: 2f);
            }
            if (targetRatio.HasValue && targetRatio.Value > 0.001f)
            {
                bar.WithMarker(Mathf.Clamp01(targetRatio.Value), new Color(1.0f, 0.78f, 0.22f, 1f), width: 2f);
            }
            else if (deliveryRatio > 0.001f || outgoingRatio > 0.001f)
            {
                bar.WithMarker(netActivePoint, Color.white);
            }

            // 5. Caliper Projections
            if (committedRatio > 0.001f || inboundRatio > 0.001f)
            {
                float? left = committedRatio > 0.001f ? committedRatio : null;
                float? right = inboundRatio > 0.001f ? inboundRatio : null;
                bar.WithCaliper(
                    origin: netActivePoint,
                    leftSpan: left,
                    leftColor: new Color(1.0f, 0.60f, 0.0f, 0.95f),
                    rightSpan: right,
                    rightColor: new Color(0.30f, 0.69f, 0.31f, 0.95f)
                );
            }

            // 6. Landing Stack Decorator (Lower Half)
            if (landingStack != null && landingStack.Count > 0)
            {
                bar.WithLandingStack(landingStack);
            }

            bar.Build(builder);
        }
    }
}
