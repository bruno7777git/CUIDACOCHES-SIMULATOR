using System;
using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.World
{
    public enum RoadKind
    {
        Avenue,
        Ring,
        InternalOneWay,
        Access,
        ParkingLot,
        VipBay
    }

    public enum OneWayDirection
    {
        None,
        North,
        South,
        East,
        West
    }

    public readonly struct RoadRect
    {
        public readonly string Name;
        public readonly string NeighborhoodId;
        public readonly float MinX;
        public readonly float MaxX;
        public readonly float MinZ;
        public readonly float MaxZ;
        public readonly RoadKind Kind;
        public readonly OneWayDirection OneWay;

        public float WidthX => MaxX - MinX;
        public float DepthZ => MaxZ - MinZ;
        public float CenterX => (MinX + MaxX) * 0.5f;
        public float CenterZ => (MinZ + MaxZ) * 0.5f;
        public Rect BoundsXZ => Rect.MinMaxRect(MinX, MinZ, MaxX, MaxZ);

        public RoadRect(
            string name,
            string neighborhoodId,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            RoadKind kind,
            OneWayDirection oneWay = OneWayDirection.None)
        {
            Name = name;
            NeighborhoodId = neighborhoodId;
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
            Kind = kind;
            OneWay = oneWay;
        }
    }

    public readonly struct BlockRect
    {
        public readonly string Name;
        public readonly string NeighborhoodId;
        public readonly float MinX;
        public readonly float MaxX;
        public readonly float MinZ;
        public readonly float MaxZ;
        public readonly float SidewalkWidth;
        public readonly bool HasRoundaboutChamfer;

        public float WidthX => MaxX - MinX;
        public float DepthZ => MaxZ - MinZ;
        public float CenterX => (MinX + MaxX) * 0.5f;
        public float CenterZ => (MinZ + MaxZ) * 0.5f;
        public Rect BoundsXZ => Rect.MinMaxRect(MinX, MinZ, MaxX, MaxZ);

        public BlockRect(
            string name,
            string neighborhoodId,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float sidewalkWidth,
            bool hasRoundaboutChamfer = false)
        {
            Name = name;
            NeighborhoodId = neighborhoodId;
            MinX = minX;
            MaxX = maxX;
            MinZ = minZ;
            MaxZ = maxZ;
            SidewalkWidth = sidewalkWidth;
            HasRoundaboutChamfer = hasRoundaboutChamfer;
        }
    }

    public readonly struct StreetZoneSpec
    {
        public readonly string ZoneId;
        public readonly string NeighborhoodId;
        public readonly string RoadName;
        public readonly Vector3 CurbOriginPos;
        public readonly float YawDegrees;
        public readonly float CurbLengthMeters;
        public readonly float LaneOffsetX;
        public readonly bool IsInternalStreet;
        public readonly CurbSegmentDef[] SpecialZones;

        public StreetZoneSpec(
            string zoneId,
            string neighborhoodId,
            string roadName,
            Vector3 curbOriginPos,
            float yawDegrees,
            float curbLengthMeters,
            float laneOffsetX,
            bool isInternalStreet,
            CurbSegmentDef[] specialZones)
        {
            ZoneId = zoneId;
            NeighborhoodId = neighborhoodId;
            RoadName = roadName;
            CurbOriginPos = curbOriginPos;
            YawDegrees = yawDegrees;
            CurbLengthMeters = curbLengthMeters;
            LaneOffsetX = laneOffsetX;
            IsInternalStreet = isInternalStreet;
            SpecialZones = specialZones ?? Array.Empty<CurbSegmentDef>();
        }

        public Vector3 Forward
        {
            get
            {
                float rad = YawDegrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            }
        }

        public Vector3 Right
        {
            get
            {
                float rad = YawDegrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
            }
        }

        public Vector3 EndPos => CurbOriginPos + Forward * CurbLengthMeters;

        public Vector3 MidPos => CurbOriginPos + Forward * (CurbLengthMeters * 0.5f);

        public Vector3 CurbMetersToWorld(float meters, float lateralOffset = 0f)
        {
            return CurbOriginPos + Forward * meters + Right * lateralOffset;
        }
    }

    public readonly struct DistrictSpec
    {
        public readonly string NeighborhoodId;
        public readonly Vector3 Center;
        public readonly float ActivateRadius;
        public readonly float DeactivateRadius;
        public readonly Rect BoundsXZ;

        public DistrictSpec(string id, Vector3 center, float activateRadius, float deactivateRadius, Rect boundsXZ)
        {
            NeighborhoodId = id;
            Center = center;
            ActivateRadius = activateRadius;
            DeactivateRadius = deactivateRadius;
            BoundsXZ = boundsXZ;
        }
    }

    /// <summary>
    /// Única fuente de verdad matemática del mapa paramétrico de Neighborhood_01.
    /// Todas las dimensiones de avenidas, rotonda, anillo, calles internas, manzanas,
    /// veredas, StreetZones, centros de barrio y minimapa derivan de esta clase.
    /// </summary>
    public static class CityLayoutSpec
    {
        // Centro geométrico exacto
        public static readonly Vector2 Center = Vector2.zero;

        // Cruz de avenidas principales (doble mano, 12.0 m)
        public const float AvenueWidth = 12.0f;
        public const float AvenueHalfWidth = AvenueWidth * 0.5f;         // 6.0 m
        public const float AvenueDoubleYellowOffset = 0.14f;
        public const float AvenueDriveLaneOffset = 2.0f;
        public const float AvenueParkCenterOffset = 4.85f;
        public const float AvenueZoneLaneOffsetX = AvenueDriveLaneOffset - AvenueParkCenterOffset; // -2.85 m

        // Rotonda central
        public const float RoundaboutOuterRadius = 15.0f;
        public const float RoundaboutInnerRadius = 6.5f;
        public const float RoundaboutCurbOuterRadius = 7.0f;
        public const float RoundaboutDriveRadius = 11.0f;
        public const float RoundaboutChamferOuterRadius = 18.5f;

        // Anillo perimetral (doble mano, 11.0 m)
        public const float RingWidth = 11.0f;
        public const float RingHalfWidth = RingWidth * 0.5f;             // 5.5 m
        public const float RingCenterX = 100.0f;
        public const float RingCenterZ = 98.5f;
        public const float InnerBoundX = RingCenterX - RingHalfWidth;    // 94.5 m
        public const float InnerBoundZ = RingCenterZ - RingHalfWidth;    // 93.0 m
        public const float OuterBoundX = RingCenterX + RingHalfWidth;    // 105.5 m
        public const float OuterBoundZ = RingCenterZ + RingHalfWidth;    // 104.0 m
        public const float RingDriveLaneOffset = 2.5f;

        // Calles internas mano única (9.0 m) — distribución anti-congestión
        public const float InternalStreetWidth = 9.0f;
        public const float InternalHalfWidth = InternalStreetWidth * 0.5f;      // 4.5 m
        public const float InternalParkCenterOffset = 3.35f;                    // +3.35 m desde eje (cordón en +4.5 m)
        public const float InternalWaitLaneOffset = 0.70f;                      // +0.70 m desde eje
        public const float InternalZoneLaneOffsetX = InternalWaitLaneOffset - InternalParkCenterOffset; // -2.65 m
        public const float InternalThroughLaneOffset = -2.15f;                  // -2.15 m libre para RoadTrafficAgent

        // Anchos de vereda por barrio
        public const float SidewalkComercial = 3.5f;
        public const float SidewalkRicos = 4.0f;
        public const float SidewalkPeligroso = 3.0f;
        public const float SidewalkEstadio = 3.5f;

        // Estándar de vehículo sedán y margen contra cordón
        public const float StandardSedanWidth = 1.85f;
        public const float MinCurbMarginMeters = 0.22f;

        // Límites para minimapa cenital (incluye anillo exterior + margen verde)
        public const float WorldMinX = -114.0f;
        public const float WorldMaxX = 114.0f;
        public const float WorldMinZ = -112.0f;
        public const float WorldMaxZ = 112.0f;

        // Geometrías clave reutilizadas por Builder y Minimapa
        public static readonly Rect PlazaUrbanoRect = Rect.MinMaxRect(-91.0f, 9.5f, -79.5f, 41.5f);
        public static readonly Rect VipBayRect = Rect.MinMaxRect(41.0f, 72.0f, 59.5f, 88.0f);
        public static readonly Rect StadiumComplexRect = Rect.MinMaxRect(60.5f, -93.0f, 94.5f, -6.0f);
        public static readonly Rect StadiumPitchRect = Rect.MinMaxRect(71.5f, -73.0f, 87.5f, -26.0f);
        public static readonly Rect StadiumParkingLotRect = Rect.MinMaxRect(20.5f, -84.0f, 59.5f, -15.0f);

        // Coordenadas de calles internas (centros exactos)
        public const float UrbNsWestX = -66.5f;
        public const float UrbNsEastX = -34.0f;
        public const float UrbEwMidZ = 49.5f;

        public const float RicosNsWestX = 34.0f;
        public const float RicosNsEastX = 66.5f;
        public const float RicosEwMidZ = 49.5f;

        public const float PelEwMidZ = -49.5f;
        public const float PelNsEastX = -34.0f;
        public const float PelNsWestNorthX = -66.5f;
        public const float PelNsWestSouthX = -56.5f;

        public const float EstadioAccessCenterX = 25.0f; // [20.5..29.5]

        // Radios de activación calibrados en escena (defaults estáticos de Evaluator se preservan)
        public const float DistrictActivateRadius = 72.0f;
        public const float DistrictDeactivateRadius = 86.0f;

        // Margen mínimo entre extremos de StreetZone y bocacalles
        public const float CornerSetbackInternal = 4.5f;

        /// <summary>
        /// Margen libre (en metros) entre el costado exterior del vehículo estacionado y el cordón.
        /// </summary>
        public static float GetCurbMarginMeters(float vehicleWidthMeters, bool isInternalStreet = false)
        {
            float halfW = vehicleWidthMeters * 0.5f;
            if (isInternalStreet)
            {
                return InternalHalfWidth - (InternalParkCenterOffset + halfW);
            }
            return AvenueHalfWidth - (AvenueParkCenterOffset + halfW);
        }

        public static List<DistrictSpec> GetAllDistricts()
        {
            return new List<DistrictSpec>
            {
                new DistrictSpec(
                    "urbano",
                    new Vector3(-50.25f, 0f, 49.5f),
                    DistrictActivateRadius,
                    DistrictDeactivateRadius,
                    Rect.MinMaxRect(-InnerBoundX, AvenueHalfWidth, -AvenueHalfWidth, InnerBoundZ)),
                new DistrictSpec(
                    "ricos",
                    new Vector3(50.25f, 0f, 49.5f),
                    DistrictActivateRadius,
                    DistrictDeactivateRadius,
                    Rect.MinMaxRect(AvenueHalfWidth, AvenueHalfWidth, InnerBoundX, InnerBoundZ)),
                new DistrictSpec(
                    "peligroso",
                    new Vector3(-50.25f, 0f, -49.5f),
                    DistrictActivateRadius,
                    DistrictDeactivateRadius,
                    Rect.MinMaxRect(-InnerBoundX, -InnerBoundZ, -AvenueHalfWidth, -AvenueHalfWidth)),
                new DistrictSpec(
                    "estadio",
                    new Vector3(50.25f, 0f, -49.5f),
                    DistrictActivateRadius,
                    DistrictDeactivateRadius,
                    Rect.MinMaxRect(AvenueHalfWidth, -InnerBoundZ, InnerBoundX, -AvenueHalfWidth)),
            };
        }

        public static List<RoadRect> GetAllRoads()
        {
            return new List<RoadRect>
            {
                // 1. Cruz de avenidas principales (12.0 m)
                new RoadRect("Road_Av_EW_West", "shared", -InnerBoundX, -AvenueHalfWidth, -AvenueHalfWidth, AvenueHalfWidth, RoadKind.Avenue),
                new RoadRect("Road_Av_EW_East", "shared", AvenueHalfWidth, InnerBoundX, -AvenueHalfWidth, AvenueHalfWidth, RoadKind.Avenue),
                new RoadRect("Road_Av_NS_South", "shared", -AvenueHalfWidth, AvenueHalfWidth, -InnerBoundZ, -AvenueHalfWidth, RoadKind.Avenue),
                new RoadRect("Road_Av_NS_North", "shared", -AvenueHalfWidth, AvenueHalfWidth, AvenueHalfWidth, InnerBoundZ, RoadKind.Avenue),

                // 2. Anillo perimetral (11.0 m)
                new RoadRect("Road_Ring_North", "ring", -OuterBoundX, OuterBoundX, InnerBoundZ, OuterBoundZ, RoadKind.Ring),
                new RoadRect("Road_Ring_South", "ring", -OuterBoundX, OuterBoundX, -OuterBoundZ, -InnerBoundZ, RoadKind.Ring),
                new RoadRect("Road_Ring_West", "ring", -OuterBoundX, -InnerBoundX, -InnerBoundZ, InnerBoundZ, RoadKind.Ring),
                new RoadRect("Road_Ring_East", "ring", InnerBoundX, OuterBoundX, -InnerBoundZ, InnerBoundZ, RoadKind.Ring),

                // 3. NO — Barrio Comercial / Urbano (9.0 m mano única)
                new RoadRect("Road_Urb_NS_East", "urbano", UrbNsEastX - InternalHalfWidth, UrbNsEastX + InternalHalfWidth, AvenueHalfWidth, InnerBoundZ, RoadKind.InternalOneWay, OneWayDirection.South),
                new RoadRect("Road_Urb_NS_West", "urbano", UrbNsWestX - InternalHalfWidth, UrbNsWestX + InternalHalfWidth, AvenueHalfWidth, InnerBoundZ, RoadKind.InternalOneWay, OneWayDirection.North),
                new RoadRect("Road_Urb_EW_Mid", "urbano", -InnerBoundX, -AvenueHalfWidth, UrbEwMidZ - InternalHalfWidth, UrbEwMidZ + InternalHalfWidth, RoadKind.InternalOneWay, OneWayDirection.West),

                // 4. NE — Barrio de los Ricos (9.0 m mano única + Dársena VIP)
                new RoadRect("Road_Ricos_NS_West", "ricos", RicosNsWestX - InternalHalfWidth, RicosNsWestX + InternalHalfWidth, AvenueHalfWidth, InnerBoundZ, RoadKind.InternalOneWay, OneWayDirection.North),
                new RoadRect("Road_Ricos_NS_East", "ricos", RicosNsEastX - InternalHalfWidth, RicosNsEastX + InternalHalfWidth, AvenueHalfWidth, InnerBoundZ, RoadKind.InternalOneWay, OneWayDirection.South),
                new RoadRect("Road_Ricos_EW_Mid", "ricos", AvenueHalfWidth, InnerBoundX, RicosEwMidZ - InternalHalfWidth, RicosEwMidZ + InternalHalfWidth, RoadKind.InternalOneWay, OneWayDirection.East),
                new RoadRect("Road_Ricos_VIP_Bay", "ricos", VipBayRect.xMin, VipBayRect.xMax, VipBayRect.yMin, VipBayRect.yMax, RoadKind.VipBay),

                // 5. SO — Barrio Peligroso (9.0 m calles quebradas mano única)
                new RoadRect("Road_Pel_EW_Mid", "peligroso", -InnerBoundX, -AvenueHalfWidth, PelEwMidZ - InternalHalfWidth, PelEwMidZ + InternalHalfWidth, RoadKind.InternalOneWay, OneWayDirection.East),
                new RoadRect("Road_Pel_NS_East", "peligroso", PelNsEastX - InternalHalfWidth, PelNsEastX + InternalHalfWidth, -InnerBoundZ, -AvenueHalfWidth, RoadKind.InternalOneWay, OneWayDirection.North),
                new RoadRect("Road_Pel_NS_West_N", "peligroso", PelNsWestNorthX - InternalHalfWidth, PelNsWestNorthX + InternalHalfWidth, PelEwMidZ + InternalHalfWidth, -AvenueHalfWidth, RoadKind.InternalOneWay, OneWayDirection.South),
                new RoadRect("Road_Pel_NS_West_S", "peligroso", PelNsWestSouthX - InternalHalfWidth, PelNsWestSouthX + InternalHalfWidth, -InnerBoundZ, PelEwMidZ - InternalHalfWidth, RoadKind.InternalOneWay, OneWayDirection.South),

                // 6. SE — Barrio del Estadio (accesos en x=25.0 [20.5..29.5] + playa)
                new RoadRect("Road_Estadio_Access_N", "estadio", 20.5f, 29.5f, -15.0f, -AvenueHalfWidth, RoadKind.Access, OneWayDirection.South),
                new RoadRect("Road_Estadio_Access_S", "estadio", 20.5f, 29.5f, -InnerBoundZ, -84.0f, RoadKind.Access, OneWayDirection.South),
                new RoadRect("Road_Estadio_ParkingLot", "estadio", StadiumParkingLotRect.xMin, StadiumParkingLotRect.xMax, StadiumParkingLotRect.yMin, StadiumParkingLotRect.yMax, RoadKind.ParkingLot),
            };
        }

        public static List<BlockRect> GetAllBlocks()
        {
            return new List<BlockRect>
            {
                // NO — Comercial / Urbano (6 manzanas exactas de 23.5 × 39.0 m)
                new BlockRect("U_SW", "urbano", -94.5f, -71.0f, 6.0f, 45.0f, SidewalkComercial),
                new BlockRect("U_SC", "urbano", -62.0f, -38.5f, 6.0f, 45.0f, SidewalkComercial),
                new BlockRect("U_SE", "urbano", -29.5f, -6.0f, 6.0f, 45.0f, SidewalkComercial, hasRoundaboutChamfer: true),
                new BlockRect("U_NW", "urbano", -94.5f, -71.0f, 54.0f, 93.0f, SidewalkComercial),
                new BlockRect("U_NC", "urbano", -62.0f, -38.5f, 54.0f, 93.0f, SidewalkComercial),
                new BlockRect("U_NE", "urbano", -29.5f, -6.0f, 54.0f, 93.0f, SidewalkComercial),

                // NE — Ricos (6 manzanas exactas de 23.5 × 39.0 m)
                new BlockRect("R_SW", "ricos", 6.0f, 29.5f, 6.0f, 45.0f, SidewalkRicos, hasRoundaboutChamfer: true),
                new BlockRect("R_SC", "ricos", 38.5f, 62.0f, 6.0f, 45.0f, SidewalkRicos),
                new BlockRect("R_SE", "ricos", 71.0f, 94.5f, 6.0f, 45.0f, SidewalkRicos),
                new BlockRect("R_NW", "ricos", 6.0f, 29.5f, 54.0f, 93.0f, SidewalkRicos),
                new BlockRect("R_NC", "ricos", 38.5f, 62.0f, 54.0f, 93.0f, SidewalkRicos),
                new BlockRect("R_NE", "ricos", 71.0f, 94.5f, 54.0f, 93.0f, SidewalkRicos),

                // SO — Peligroso (6 manzanas completas incluyendo P_NE y P_SW 33.5 × 39.0 m)
                new BlockRect("P_NW", "peligroso", -94.5f, -71.0f, -45.0f, -6.0f, SidewalkPeligroso),
                new BlockRect("P_NC", "peligroso", -62.0f, -38.5f, -45.0f, -6.0f, SidewalkPeligroso),
                new BlockRect("P_NE", "peligroso", -29.5f, -6.0f, -45.0f, -6.0f, SidewalkPeligroso, hasRoundaboutChamfer: true),
                new BlockRect("P_SW", "peligroso", -94.5f, -61.0f, -93.0f, -54.0f, SidewalkPeligroso),
                new BlockRect("P_SC", "peligroso", -52.0f, -38.5f, -93.0f, -54.0f, SidewalkPeligroso),
                new BlockRect("P_SE", "peligroso", -29.5f, -6.0f, -93.0f, -54.0f, SidewalkPeligroso),

                // SE — Estadio (franja oeste sobre Av_NS_South, franjas de playa N/S y complejo estadio)
                new BlockRect("E_WestStrip", "estadio", 6.0f, 20.5f, -93.0f, -6.0f, SidewalkEstadio, hasRoundaboutChamfer: true),
                new BlockRect("E_Parking_N_SW", "estadio", 29.5f, 60.5f, -15.0f, -6.0f, SidewalkEstadio),
                new BlockRect("E_Parking_S_SW", "estadio", 29.5f, 60.5f, -93.0f, -84.0f, SidewalkEstadio),
                new BlockRect("E_StadiumComplex", "estadio", 60.5f, 94.5f, -93.0f, -6.0f, SidewalkEstadio),
            };
        }

        public static List<StreetZoneSpec> GetAllStreetZones()
        {
            return new List<StreetZoneSpec>
            {
                // 1. Comercial (NO) — Inicio del jugador en Urb_NS_East tramo Sur (mano Sur, cordón Oeste)
                new StreetZoneSpec(
                    "cuadra_1",
                    "urbano",
                    "Road_Urb_NS_East",
                    new Vector3(UrbNsEastX - InternalParkCenterOffset, 0f, 40.5f),
                    180f,
                    30.0f,
                    InternalZoneLaneOffsetX,
                    isInternalStreet: true,
                    new[] { new CurbSegmentDef(12.0f, 17.5f, CurbZoneType.NoParking) }),

                // 2. Comercial (NO) — Urb_NS_West tramo Sur (mano Norte, cordón Este)
                new StreetZoneSpec(
                    "cuadra_2",
                    "urbano",
                    "Road_Urb_NS_West",
                    new Vector3(UrbNsWestX + InternalParkCenterOffset, 0f, 10.5f),
                    0f,
                    30.0f,
                    InternalZoneLaneOffsetX,
                    isInternalStreet: true,
                    new[] { new CurbSegmentDef(20.0f, 25.5f, CurbZoneType.Driveway) }),

                // 3. Comercial (NO) — Urb_NS_East tramo Norte (mano Sur, cordón Oeste)
                new StreetZoneSpec(
                    "cuadra_3",
                    "urbano",
                    "Road_Urb_NS_East",
                    new Vector3(UrbNsEastX - InternalParkCenterOffset, 0f, 88.5f),
                    180f,
                    30.0f,
                    InternalZoneLaneOffsetX,
                    isInternalStreet: true,
                    new[] { new CurbSegmentDef(11.0f, 16.5f, CurbZoneType.NoParking) }),

                // 4. Ricos (NE) — Ricos_NS_West tramo Sur (mano Norte, cordón Este)
                new StreetZoneSpec(
                    "zone_ricos_01",
                    "ricos",
                    "Road_Ricos_NS_West",
                    new Vector3(RicosNsWestX + InternalParkCenterOffset, 0f, 10.5f),
                    0f,
                    30.0f,
                    InternalZoneLaneOffsetX,
                    isInternalStreet: true,
                    new[] { new CurbSegmentDef(14.0f, 19.5f, CurbZoneType.NoParking) }),

                // 5. Ricos (NE) — Ricos_NS_East tramo Norte (mano Sur, cordón Oeste, junto a Dársena VIP)
                new StreetZoneSpec(
                    "zone_ricos_02",
                    "ricos",
                    "Road_Ricos_NS_East",
                    new Vector3(RicosNsEastX - InternalParkCenterOffset, 0f, 88.5f),
                    180f,
                    30.0f,
                    InternalZoneLaneOffsetX,
                    isInternalStreet: true,
                    new[] { new CurbSegmentDef(8.0f, 13.5f, CurbZoneType.Driveway) }),

                // 6. Peligroso (SO) — Pel_NS_East tramo Norte (mano Norte, cordón Este, junto a P_NE)
                new StreetZoneSpec(
                    "zone_peligroso_01",
                    "peligroso",
                    "Road_Pel_NS_East",
                    new Vector3(PelNsEastX + InternalParkCenterOffset, 0f, -40.5f),
                    0f,
                    30.0f,
                    InternalZoneLaneOffsetX,
                    isInternalStreet: true,
                    new[] { new CurbSegmentDef(12.0f, 17.5f, CurbZoneType.NoParking) }),

                // 7. Peligroso (SO) — Pel_EW_Mid tramo Oeste (mano Este, cordón Sur sobre P_SW frente a Garito/Reducidor)
                new StreetZoneSpec(
                    "zone_peligroso_02",
                    "peligroso",
                    "Road_Pel_EW_Mid",
                    new Vector3(-90.5f, 0f, PelEwMidZ - InternalParkCenterOffset),
                    90f,
                    26.0f,
                    InternalZoneLaneOffsetX,
                    isInternalStreet: true,
                    new[] { new CurbSegmentDef(16.0f, 21.5f, CurbZoneType.NoParking) }),

                // 8. Estadio (SE) — Av_EW_East tramo Playa (mano Este, cordón Sur al Este del acceso x=25)
                new StreetZoneSpec(
                    "zone_estadio_01",
                    "estadio",
                    "Road_Av_EW_East",
                    new Vector3(32.0f, 0f, -AvenueParkCenterOffset),
                    90f,
                    26.0f,
                    AvenueZoneLaneOffsetX,
                    isInternalStreet: false,
                    new[] { new CurbSegmentDef(10.0f, 15.5f, CurbZoneType.NoParking) }),

                // 9. Estadio (SE) — Av_NS_South tramo Estadio (mano Norte, cordón Este frente a Galpón/Puestos,
                // al Sur de la senda peatonal y stop line de la rotonda)
                new StreetZoneSpec(
                    "zone_estadio_02",
                    "estadio",
                    "Road_Av_NS_South",
                    new Vector3(AvenueParkCenterOffset, 0f, -52.0f),
                    0f,
                    30.0f,
                    AvenueZoneLaneOffsetX,
                    isInternalStreet: false,
                    new[] { new CurbSegmentDef(12.0f, 17.5f, CurbZoneType.Driveway) }),
            };
        }

        public static bool TryGetStreetZone(string zoneId, out StreetZoneSpec spec)
        {
            var all = GetAllStreetZones();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i].ZoneId, zoneId, StringComparison.OrdinalIgnoreCase))
                {
                    spec = all[i];
                    return true;
                }
            }
            spec = default;
            return false;
        }

        public static bool TryGetRoad(string roadName, out RoadRect road)
        {
            var all = GetAllRoads();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i].Name, roadName, StringComparison.OrdinalIgnoreCase))
                {
                    road = all[i];
                    return true;
                }
            }
            road = default;
            return false;
        }
    }
}
