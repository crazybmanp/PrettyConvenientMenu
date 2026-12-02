using System;
using System.Collections.Generic;
using Helpers;
using Model.Ops;
using PrettyConvenientMenu.Data.Helpers;
using Track;
using UnityEngine;

namespace PrettyConvenientMenu.Interaction
{
    /// <summary>
    /// Resolves an Industry facility from track locations or raycast collider hits.
    /// Preserves Unity-safe null equality checks for UnityEngine.Object types.
    /// </summary>
    internal static class FacilityResolver
    {
        private const float SidingClearanceRadius = 50f;
        private const float CoarseIndustryRadiusSq = 400f * 400f;

        /// <summary>
        /// Attempts to match a track Location to an Industry containing that track span.
        /// </summary>
        public static bool TryResolveFromTrack(Location loc, out Industry? industry)
        {
            industry = null;
            if (OpsController.Shared is not { AllIndustries: { } allIndustries })
            {
                return false;
            }

            foreach (Industry? candidate in allIndustries)
            {
                if (candidate is not { Components: { } components } || !IsFacilityClickable(candidate))
                {
                    continue;
                }

                foreach (IndustryComponent? comp in components)
                {
                    if (comp is not { trackSpans: { } spans })
                    {
                        continue;
                    }

                    foreach (TrackSpan? span in spans)
                    {
                        if (span is not null && span.Contains(loc))
                        {
                            industry = candidate;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Attempts to resolve an Industry from a raycast hit on a physical structure.
        /// </summary>
        public static bool TryResolveFromHit(RaycastHit hit, out Industry? industry)
        {
            industry = null;
            Collider? hitCollider = hit.collider;
            if (hitCollider == null || hitCollider.gameObject == null || OpsController.Shared is not { AllIndustries: { } allIndustries })
            {
                return false;
            }

            return TryResolveFromSpatialProximity(hit, hitCollider, allIndustries, out industry);
        }

        private static bool IsFacilityClickable(Industry candidate)
        {
            if (candidate == null ||
                (!string.IsNullOrEmpty(candidate.identifier) &&
                 (candidate.identifier.StartsWith("gw_area_", StringComparison.OrdinalIgnoreCase) ||
                  candidate.identifier.StartsWith("gw_zone_", StringComparison.OrdinalIgnoreCase))))
            {
                return false;
            }

            Interchange? interchange = candidate.GetComponentInChildren<Interchange>();
            if (interchange != null)
            {
                return InterchangeHelper.IsInterchangeActive(candidate, interchange);
            }

            return true;
        }

        private static bool TryResolveFromSpatialProximity(RaycastHit hit, Collider hitCollider, Industry[] allIndustries, out Industry? industry)
        {
            industry = null;
            Bounds buildingBounds = hitCollider.bounds;

            PropInstance? prop = hitCollider.gameObject.GetComponentInParent<PropInstance>();
            if (prop != null)
            {
                Collider[] propColliders = prop.GetComponentsInChildren<Collider>();
                for (int i = 0; i < propColliders.Length; i++)
                {
                    Collider child = propColliders[i];
                    if (child != null && child.enabled)
                    {
                        buildingBounds.Encapsulate(child.bounds);
                    }
                }
            }

            Vector3 gamePoint = hit.point.WorldToGame();
            float bestBoundsDistSq = SidingClearanceRadius * SidingClearanceRadius;
            float bestClickDistSq = float.MaxValue;

            foreach (Industry? candidate in allIndustries)
            {
                if (candidate == null || !IsFacilityClickable(candidate))
                {
                    continue;
                }

                // Coarse spatial filter: skip industries outside the clicked town Area and far from the click
                bool inArea = candidate.Area is { } area && area.Contains(gamePoint);
                bool nearCenter = (candidate.Position - gamePoint).sqrMagnitude <= CoarseIndustryRadiusSq;
                if (!inArea && !nearCenter)
                {
                    continue;
                }

                (float boundsDistSq, float clickDistSq) = MeasureClosestIndustrySpans(buildingBounds, hit.point, candidate);
                if (boundsDistSq < bestBoundsDistSq - 0.01f ||
                    (Mathf.Abs(boundsDistSq - bestBoundsDistSq) <= 0.01f && clickDistSq < bestClickDistSq))
                {
                    bestBoundsDistSq = boundsDistSq;
                    bestClickDistSq = clickDistSq;
                    industry = candidate;
                }
            }

            return industry is not null;
        }

        private static (float boundsDistSq, float clickDistSq) MeasureClosestIndustrySpans(
            Bounds buildingBounds,
            Vector3 clickWorld,
            Industry candidate)
        {
            float minBoundsDistSq = float.MaxValue;
            float minClickDistSq = float.MaxValue;

            if (candidate.Components is { } components)
            {
                foreach (IndustryComponent? comp in components)
                {
                    if (comp is { trackSpans: { } spans })
                    {
                        AccumulateClosestSpan(buildingBounds, clickWorld, spans, ref minBoundsDistSq, ref minClickDistSq);
                    }
                }
            }

            if (candidate.PassengerStop is { Spans: { Length: > 0 } stopSpans })
            {
                AccumulateClosestSpan(buildingBounds, clickWorld, stopSpans, ref minBoundsDistSq, ref minClickDistSq);
            }

            return (minBoundsDistSq, minClickDistSq);
        }

        private static void AccumulateClosestSpan(
            Bounds buildingBounds,
            Vector3 clickWorld,
            IEnumerable<TrackSpan> spans,
            ref float minBoundsDistSq,
            ref float minClickDistSq)
        {
            foreach (TrackSpan? span in spans)
            {
                if (span is not { } validSpan)
                {
                    continue;
                }

                foreach (Vector3 trackGamePoint in validSpan.GetPoints())
                {
                    Vector3 trackWorldPoint = trackGamePoint.GameToWorld();
                    float boundsDistSq = (buildingBounds.ClosestPoint(trackWorldPoint) - trackWorldPoint).sqrMagnitude;
                    float clickDistSq = (clickWorld - trackWorldPoint).sqrMagnitude;
                    if (boundsDistSq < minBoundsDistSq - 0.01f ||
                        (Mathf.Abs(boundsDistSq - minBoundsDistSq) <= 0.01f && clickDistSq < minClickDistSq))
                    {
                        minBoundsDistSq = boundsDistSq;
                        minClickDistSq = clickDistSq;
                    }
                }
            }
        }
    }
}
