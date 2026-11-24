using System;
using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Traffic
{
    public enum VehicleServiceKind { Fuel, Parking, Workshop }

    public sealed class VehicleServiceBay : MonoBehaviour
    {
        public const float MaxHalfWidth = 1.11f, MaxHalfLength = 2.42f;
        [SerializeField] private VehicleServiceKind kind;
        [SerializeField] private int link, entry, exit;
        [SerializeField] private Vector3[] arrival, departure;
        [SerializeField] private Vector3 servicePoint;
        [SerializeField] private Vector3 fuelSocket;
        [SerializeField] private Vector3 fuelHoseGuide;
        [SerializeField] private Material hoseMaterial;
        [SerializeField] private Animator technician;
        [SerializeField] private FuelServiceAttendant attendant;
        [SerializeField] private MeshCollider pavedEntrance, pavedExit;
        [SerializeField] private int[] queueStops = Array.Empty<int>();
        private static readonly int Browse = Animator.StringToHash("Browse");
        [SerializeField] private int completedVisits;
        private readonly List<TrafficCar> admissions = new List<TrafficCar>(4);
        private float availableAt;

        public VehicleServiceKind Kind => kind;
        public int Link => link;
        public int Entry => entry;
        public int Exit => exit;
        public Vector3[] Arrival => arrival;
        public Vector3[] Departure => departure;
        public Vector3 ServicePoint => servicePoint;
        public Vector3 FuelSocket => fuelSocket;
        public Vector3 FuelHoseGuide => fuelHoseGuide;
        public Material HoseMaterial => hoseMaterial;
        public FuelServiceAttendant Attendant => attendant;
        public bool HasPavedAccess => pavedEntrance != null && pavedEntrance.sharedMesh != null
            && pavedExit != null && pavedExit.sharedMesh != null;
        public int WaitingSpaces => queueStops.Length;
        public int ReservedCount => admissions.Count;
        public bool Available => isActiveAndEnabled && admissions.Count <= queueStops.Length && Time.time >= availableAt
            && (admissions.Count == 0 || !admissions[admissions.Count - 1].ApproachingService);
        public bool OccupiedBy(TrafficCar car) => isActiveAndEnabled && admissions.Contains(car);

        internal int StopFor(TrafficCar car)
        {
            int position = admissions.IndexOf(car);
            return position <= 0 ? arrival.Length - 1 : queueStops[position - 1];
        }

        internal bool HasFollower(TrafficCar car)
        {
            int position = admissions.IndexOf(car);
            return position >= 0 && position + 1 < admissions.Count;
        }

        public void Configure(VehicleServiceKind service, int road, int entrancePoint, int exitPoint,
            Vector3[] inRoute, Vector3[] outRoute, Vector3 workPoint, Vector3 pumpSocket, Vector3 guide, Material hose)
        {
            kind = service;
            link = road;
            entry = entrancePoint;
            exit = exitPoint;
            arrival = inRoute;
            departure = outRoute;
            servicePoint = workPoint;
            fuelSocket = pumpSocket;
            fuelHoseGuide = guide;
            hoseMaterial = hose;
        }

        public void ConfigureTechnician(Animator actor) => technician = actor;
        public void ConfigureFuel(FuelServiceAttendant worker, int[] stops)
        {
            attendant = worker;
            queueStops = stops;
        }

        public void SetFuelWorkerPoint(Vector3 point) => servicePoint = point;

        public void ConfigurePavedAccess(MeshCollider entrance, MeshCollider exitSurface)
        {
            pavedEntrance = entrance;
            pavedExit = exitSurface;
        }

        internal void AttendWorkshop(bool working)
        {
            if (technician != null && technician.isActiveAndEnabled) technician.SetBool(Browse, working);
        }

        internal bool Reserve(TrafficCar car)
        {
            if (!Available || admissions.Contains(car)) return false;
            admissions.Add(car);
            return true;
        }

        internal void LogFuelVisit(TrafficCar car, string action)
            => Debug.Log($"Servicio de combustible | {transform.parent.name} | {name} | auto {car.GetInstanceID()} | {action}.", this);

        internal void Release(TrafficCar car, bool completed)
        {
            bool front = admissions.Count > 0 && admissions[0] == car;
            if (!admissions.Remove(car) || !front) return;
            if (completed) completedVisits++;
            if (kind != VehicleServiceKind.Fuel) availableAt = Time.time + (completed ? 10f : 5f);
            AttendWorkshop(false);
        }
    }
}
