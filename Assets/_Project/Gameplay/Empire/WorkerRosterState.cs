using System.Collections.Generic;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Empire
{
    /// <summary>
    /// Gestiona la plantilla de empleados y su asignacion fisica a StreetZone.AssignedWorkerIds.
    /// Mantiene roster y cuadras sincronizados ante contratacion, reasignacion y despido.
    /// </summary>
    public sealed class WorkerRosterState
    {
        private readonly List<WorkerRecord> _workers = new List<WorkerRecord>();

        public IReadOnlyList<WorkerRecord> Workers => _workers;

        public bool TryHireAndAssign(WorkerRecord worker, StreetZone zone)
        {
            if (worker == null || string.IsNullOrEmpty(worker.WorkerId)) return false;
            if (GetWorker(worker.WorkerId) != null) return false;
            if (!CanAssignToZone(zone)) return false;

            worker.AssignedZoneId = zone.ZoneId;
            worker.WorkState = WorkerWorkState.Working;
            zone.AssignedWorkerIds.Add(worker.WorkerId);
            _workers.Add(worker);
            EventBus.Publish(new WorkerHiredEvent(worker.WorkerId, zone.ZoneId));
            return true;
        }

        /// <summary>Contrata sin cuadra asignada; se asigna despues con TryAssign.</summary>
        public bool TryAddWorker(WorkerRecord worker)
        {
            if (worker == null || string.IsNullOrEmpty(worker.WorkerId)) return false;
            if (GetWorker(worker.WorkerId) != null) return false;
            worker.AssignedZoneId = string.Empty;
            worker.WorkState = WorkerWorkState.Idle;
            _workers.Add(worker);
            EventBus.Publish(new WorkerHiredEvent(worker.WorkerId, string.Empty));
            return true;
        }

        public bool TryAssign(string workerId, StreetZone zone)
        {
            var worker = GetWorker(workerId);
            if (worker == null || worker.IsAssigned) return false;
            if (!CanAssignToZone(zone)) return false;
            worker.AssignedZoneId = zone.ZoneId;
            worker.WorkState = WorkerWorkState.Working;
            zone.AssignedWorkerIds.Add(worker.WorkerId);
            return true;
        }

        public bool TryReassign(string workerId, StreetZone oldZone, StreetZone newZone)
        {
            var worker = GetWorker(workerId);
            if (worker == null || oldZone == null || newZone == null) return false;
            if (oldZone == newZone) return false;
            if (worker.AssignedZoneId != oldZone.ZoneId) return false;
            if (!CanAssignToZone(newZone)) return false;

            oldZone.AssignedWorkerIds.Remove(worker.WorkerId);
            newZone.AssignedWorkerIds.Add(worker.WorkerId);
            worker.AssignedZoneId = newZone.ZoneId;
            return true;
        }

        public bool FireWorker(string workerId, StreetZone currentZone)
        {
            var worker = GetWorker(workerId);
            if (worker == null) return false;
            if (currentZone == null && worker.IsAssigned) return false;
            if (currentZone != null && worker.AssignedZoneId != currentZone.ZoneId) return false;

            string zoneId = currentZone != null ? currentZone.ZoneId : worker.AssignedZoneId;
            if (currentZone != null) currentZone.AssignedWorkerIds.Remove(workerId);
            worker.AssignedZoneId = string.Empty;
            worker.WorkState = WorkerWorkState.Idle;
            _workers.Remove(worker);
            EventBus.Publish(new WorkerFiredEvent(workerId, zoneId));
            return true;
        }

        public void Clear()
        {
            _workers.Clear();
        }

        /// <summary>Reinserta un empleado restaurado de un save sin publicar evento de contratacion.</summary>
        public void RestoreWorker(WorkerRecord worker, StreetZone zone)
        {
            if (worker == null || string.IsNullOrEmpty(worker.WorkerId)) return;
            if (GetWorker(worker.WorkerId) != null) return;
            if (zone != null)
            {
                worker.AssignedZoneId = zone.ZoneId;
                if (worker.WorkState == WorkerWorkState.Idle) worker.WorkState = WorkerWorkState.Working;
                if (!zone.AssignedWorkerIds.Contains(worker.WorkerId)) zone.AssignedWorkerIds.Add(worker.WorkerId);
            }
            else
            {
                worker.AssignedZoneId = string.Empty;
                worker.WorkState = WorkerWorkState.Idle;
            }
            _workers.Add(worker);
        }

        public WorkerRecord GetWorkerForZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return null;
            for (int i = 0; i < _workers.Count; i++)
            {
                if (_workers[i] != null && _workers[i].AssignedZoneId == zoneId) return _workers[i];
            }
            return null;
        }

        public WorkerRecord GetWorker(string workerId)
        {
            if (string.IsNullOrEmpty(workerId)) return null;
            for (int i = 0; i < _workers.Count; i++)
            {
                if (_workers[i] != null && _workers[i].WorkerId == workerId) return _workers[i];
            }
            return null;
        }

        private static bool CanAssignToZone(StreetZone zone)
        {
            return zone != null && zone.OwnerId == "Player" && zone.AssignedWorkerIds.Count == 0;
        }
    }
}
