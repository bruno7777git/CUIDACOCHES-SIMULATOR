using UnityEngine;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Vehicles
{
    /// <summary>
    /// Utilidad compartida para calcular la hitbox real (OBB) de un vehículo a partir
    /// de su BoxCollider / VehicleArchetypeSO y verificar superposición o barrido
    /// contra otros vehículos y obstáculos sólidos.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class VehicleHitboxUtility
    {
        public const float DefaultLengthMeters = 4.5f;
        public const float DefaultWidthMeters = 1.85f;
        public const float DefaultHeightMeters = 1.35f;
        public const float GroundClearanceMeters = 0.25f;
        public const float LateralShrinkMargin = 0.06f;
        public const float LongitudinalShrinkMargin = 0.04f;

        private static readonly Collider[] OverlapBuffer = new Collider[32];

        public static float GetVehicleLength(CarAIController car)
        {
            if (car == null) return DefaultLengthMeters;
            if (car.Archetype != null && car.Archetype.LengthMeters > 0.1f)
            {
                return car.Archetype.LengthMeters;
            }
            var box = car.GetComponent<BoxCollider>();
            if (box != null && box.size.z > 0.1f)
            {
                return box.size.z * Mathf.Abs(car.transform.lossyScale.z);
            }
            return DefaultLengthMeters;
        }

        public static float GetVehicleWidth(CarAIController car)
        {
            if (car == null) return DefaultWidthMeters;
            if (car.Archetype != null && car.Archetype.WidthMeters > 0.1f)
            {
                return car.Archetype.WidthMeters;
            }
            var box = car.GetComponent<BoxCollider>();
            if (box != null && box.size.x > 0.1f)
            {
                return box.size.x * Mathf.Abs(car.transform.lossyScale.x);
            }
            return DefaultWidthMeters;
        }

        public static void GetVehicleDimensions(CarAIController car, out Vector3 localCenter, out Vector3 size)
        {
            if (car != null)
            {
                var box = car.GetComponent<BoxCollider>();
                if (box != null && !box.isTrigger && box.size.x > 0.1f && box.size.z > 0.1f)
                {
                    Vector3 scale = car.transform.lossyScale;
                    size = new Vector3(
                        box.size.x * Mathf.Abs(scale.x),
                        box.size.y * Mathf.Abs(scale.y),
                        box.size.z * Mathf.Abs(scale.z));
                    localCenter = new Vector3(
                        box.center.x * scale.x,
                        box.center.y * scale.y,
                        box.center.z * scale.z);
                    return;
                }
            }

            float width = GetVehicleWidth(car);
            float length = GetVehicleLength(car);
            size = new Vector3(width, DefaultHeightMeters, length);
            localCenter = new Vector3(0f, DefaultHeightMeters * 0.5f, 0f);
        }

        /// <summary>
        /// Garantiza que el vehículo tenga un BoxCollider sólido en la raíz con las dimensiones reales del arquetipo.
        /// </summary>
        public static BoxCollider EnsureRootBodyCollider(CarAIController car)
        {
            if (car == null) return null;
            var box = car.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = car.gameObject.AddComponent<BoxCollider>();
                float width = car.Archetype != null && car.Archetype.WidthMeters > 0.1f
                    ? car.Archetype.WidthMeters
                    : DefaultWidthMeters;
                float length = car.Archetype != null && car.Archetype.LengthMeters > 0.1f
                    ? car.Archetype.LengthMeters
                    : DefaultLengthMeters;
                float height = DefaultHeightMeters;
                box.isTrigger = false;
                box.size = new Vector3(width, height, length);
                box.center = new Vector3(0f, height * 0.5f, 0f);
            }
            return box;
        }

        /// <summary>
        /// Evalúa si el volumen orientado (OBB) de un vehículo al desplazarse desde
        /// (prevPos, prevRot) hacia (nextPos, nextRot) impacta con otro vehículo u obstáculo sólido.
        /// </summary>
        public static bool IsMoveBlockedByWorld(
            CarAIController vehicle,
            Vector3 prevPos,
            Quaternion prevRot,
            Vector3 nextPos,
            Quaternion nextRot,
            LayerMask collisionMask,
            Transform ignoredExtraRoot = null,
            float extraFrontPadding = 0.04f)
        {
            if (vehicle == null) return false;

            GetVehicleDimensions(vehicle, out Vector3 localCenter, out Vector3 fullSize);

            // Recortamos la parte inferior (despeje al suelo) para no enganchar con asfalto/cordones bajos
            float bottomY = Mathf.Max(GroundClearanceMeters, localCenter.y - fullSize.y * 0.5f + GroundClearanceMeters);
            float topY = Mathf.Max(bottomY + 0.4f, localCenter.y + fullSize.y * 0.5f);
            float boxCenterY = (bottomY + topY) * 0.5f;
            float halfHeight = (topY - bottomY) * 0.5f;

            Vector3 halfExtents = new Vector3(
                Mathf.Max(0.25f, fullSize.x * 0.5f - LateralShrinkMargin),
                Mathf.Max(0.2f, halfHeight),
                Mathf.Max(0.5f, fullSize.z * 0.5f - LongitudinalShrinkMargin));

            Vector3 localProbeCenter = new Vector3(localCenter.x, boxCenterY, localCenter.z);
            Vector3 startCenter = prevPos + prevRot * localProbeCenter;
            Vector3 endCenter = nextPos + nextRot * localProbeCenter;

            Vector3 delta = nextPos - prevPos;
            delta.y = 0f;
            float moveDist = delta.magnitude;

            // 1. Barrido direccional (evita túnel cuando hay pasos grandes en un frame)
            if (moveDist > 0.0005f)
            {
                Vector3 moveDir = delta / moveDist;
                RaycastHit[] hits = Physics.BoxCastAll(
                    startCenter,
                    halfExtents,
                    moveDir,
                    nextRot,
                    moveDist + extraFrontPadding,
                    collisionMask,
                    QueryTriggerInteraction.Ignore);

                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (IsIgnoredCollider(col, vehicle.transform, ignoredExtraRoot)) continue;
                    if (col.bounds.max.y <= prevPos.y + GroundClearanceMeters) continue;

                    // Si el impacto ya estaba superpuesto al inicio, permitir alejarse del obstáculo
                    if (hits[i].distance <= 0.0001f)
                    {
                        Vector3 refPoint = col is MeshCollider mc && !mc.convex
                            ? col.bounds.ClosestPoint(startCenter)
                            : col.ClosestPoint(startCenter);
                        Vector3 toObstacle = refPoint - startCenter;
                        toObstacle.y = 0f;
                        if (toObstacle.sqrMagnitude > 0.00001f && Vector3.Dot(moveDir, toObstacle.normalized) <= 0.05f)
                        {
                            continue;
                        }
                    }

                    return true;
                }
            }

            // 2. Chequeo de superposición en la pose destino (captura giros y solapamientos exactos)
            int overlapCount = Physics.OverlapBoxNonAlloc(
                endCenter,
                halfExtents,
                OverlapBuffer,
                nextRot,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = OverlapBuffer[i];
                if (IsIgnoredCollider(col, vehicle.transform, ignoredExtraRoot)) continue;
                if (col.bounds.max.y <= nextPos.y + GroundClearanceMeters) continue;

                // Si ya estaba superpuesto en prevPos y el movimiento aumenta la distancia al obstáculo, permitir salir
                if (moveDist > 0.0005f)
                {
                    Vector3 prevRef = col is MeshCollider mc1 && !mc1.convex
                        ? col.bounds.ClosestPoint(startCenter)
                        : col.ClosestPoint(startCenter);
                    Vector3 nextRef = col is MeshCollider mc2 && !mc2.convex
                        ? col.bounds.ClosestPoint(endCenter)
                        : col.ClosestPoint(endCenter);

                    float prevSqr = FlatSqrDistance(startCenter, prevRef);
                    float nextSqr = FlatSqrDistance(endCenter, nextRef);
                    if (nextSqr > prevSqr + 0.0001f)
                    {
                        continue;
                    }
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// Chequeo geométrico 2D (plano XZ) bumper-a-bumper para determinar si otro vehículo
        /// está bloqueando el carril por delante en la dirección de avance.
        /// Independiente de Physics.SyncTransforms() y válido tanto en runtime como en EditMode tests.
        /// </summary>
        public static bool IsPointAheadBlockedByVehicle(
            Vector3 selfPos,
            Vector3 moveDirFlat,
            float selfLength,
            float selfWidth,
            Vector3 otherPos,
            float otherLength,
            float otherWidth,
            float minBumperGapMeters)
        {
            if (moveDirFlat.sqrMagnitude < 0.0001f) return false;
            Vector3 fwd = moveDirFlat.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            Vector3 delta = otherPos - selfPos;
            delta.y = 0f;

            float longitudinal = Vector3.Dot(fwd, delta);
            if (longitudinal < -0.25f) return false;

            float lateral = Mathf.Abs(Vector3.Dot(right, delta));
            float combinedHalfWidth = (selfWidth + otherWidth) * 0.5f + 0.15f;
            if (lateral > combinedHalfWidth) return false;

            float minCenterDistance = (selfLength + otherLength) * 0.5f + Mathf.Max(0f, minBumperGapMeters);
            return longitudinal < minCenterDistance;
        }

        /// <summary>
        /// Chequeo geométrico 2D (plano XZ) para saber si dos autos se superponen o están
        /// demasiado cerca (sin depender de la dirección de movimiento, útil para spawn).
        /// </summary>
        public static bool AreVehiclesTooCloseOnLane(
            Vector3 posA,
            Vector3 laneForwardFlat,
            float lengthA,
            float widthA,
            Vector3 posB,
            float lengthB,
            float widthB,
            float minBumperGapMeters)
        {
            if (laneForwardFlat.sqrMagnitude < 0.0001f) return false;
            Vector3 fwd = laneForwardFlat.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            Vector3 delta = posB - posA;
            delta.y = 0f;

            float lateral = Mathf.Abs(Vector3.Dot(right, delta));
            float combinedHalfWidth = (widthA + widthB) * 0.5f + 0.15f;
            if (lateral > combinedHalfWidth) return false;

            float longitudinal = Mathf.Abs(Vector3.Dot(fwd, delta));
            float minCenterDistance = (lengthA + lengthB) * 0.5f + Mathf.Max(0f, minBumperGapMeters);
            return longitudinal < minCenterDistance;
        }

        private static bool IsIgnoredCollider(Collider col, Transform selfRoot, Transform extraIgnoredRoot)
        {
            if (col == null) return true;
            if (col.isTrigger) return true;
            if (selfRoot != null && (col.transform == selfRoot || col.transform.IsChildOf(selfRoot))) return true;
            if (extraIgnoredRoot != null && (col.transform == extraIgnoredRoot || col.transform.IsChildOf(extraIgnoredRoot))) return true;
            if (ExternalFirstPersonParkController.IsTraversableSurface(col)) return true;
            return false;
        }

        private static float FlatSqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
