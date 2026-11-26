using UnityEngine;
using System.Collections.Generic;

namespace Alarma.AI.CityLife
{
    // El pedido se guía al llevarlo. Las consultas prueban el volumen entero antes de cada paso.
    internal sealed class DiningOrderBody
    {
        private const float Skin = .003f, SampleStep = .032f;
        private readonly Transform model;
        private Transform customer;
        private readonly Rigidbody body;
        private readonly Vector3 center, halfSize;
        private readonly Collider[] contacts = new Collider[24];
        private readonly RaycastHit[] sweeps = new RaycastHit[24];
        private RaycastHit[] supports;

        internal DiningOrderBody(GameObject order, Transform customer)
        {
            model = order.transform;
            this.customer = customer;
            var bounds = LocalBounds(model);
            center = Vector3.Scale(bounds.center, model.lossyScale);
            halfSize = Vector3.Scale(bounds.extents, model.lossyScale);
            var shape = new GameObject("Colisión del pedido").transform;
            shape.SetParent(model, false);
            // La bandeja se comprueba por separado y no bloquea las rutas de sus portadores.
            shape.gameObject.layer = 31;
            var collider = shape.gameObject.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;
            collider.contactOffset = Skin;
            body = order.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.mass = Mathf.Clamp(bounds.size.magnitude, .14f, .7f);
            AtTarget = true;
        }

        internal bool AtTarget { get; private set; }
        internal string Obstacle { get; private set; }
        internal bool SettledOnTable { get; private set; }

        internal void AssignCarrier(Transform carrier) => customer = carrier;

        internal void HoldOnDock()
        {
            body.isKinematic = true;
            body.useGravity = false;
            SettledOnTable = true;
        }

        internal bool Move(Vector3 goal, Quaternion facing, Transform cashier)
        {
            if (SettledOnTable) return true;
            Obstacle = null;
            Vector3 from = model.position;
            Quaternion rotation = model.rotation;
            Vector3 to = Vector3.MoveTowards(from, goal, .14f);
            Quaternion toFacing = Quaternion.RotateTowards(rotation, facing, 30f);
            var probes = new Vector3(Mathf.Max(.002f, halfSize.x - Skin), Mathf.Max(.002f, halfSize.y - Skin),
                Mathf.Max(.002f, halfSize.z - Skin));
            int samples = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Vector3.Distance(from, to) / SampleStep,
                Quaternion.Angle(rotation, toFacing) / 8f)));
            for (int i = 1; i <= samples; i++)
            {
                float fraction = (float)i / samples;
                var position = Vector3.Lerp(from, to, fraction);
                var next = Quaternion.Slerp(rotation, toFacing, fraction);
                if (!ClearSweep(model.position, model.rotation, position + next * center, probes, cashier)
                    || !HasRoom(position + next * center, next, probes, cashier))
                {
                    AtTarget = false;
                    return false;
                }
                model.SetPositionAndRotation(position, next);
            }
            AtTarget = (to - goal).sqrMagnitude < .002f * .002f && Quaternion.Angle(toFacing, facing) < .5f;
            return AtTarget;
        }

        internal void SupportOnTable()
        {
            if (SettledOnTable) return;
            SettledOnTable = true;
            body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
            body.isKinematic = false;
            body.useGravity = true;
        }

        internal bool TrySupportOnTable(float maxGap, bool stayFixed = false)
        {
            Quaternion rotation = model.rotation;
            float vertical = Mathf.Abs((rotation * Vector3.right).y) * halfSize.x
                + Mathf.Abs((rotation * Vector3.up).y) * halfSize.y
                + Mathf.Abs((rotation * Vector3.forward).y) * halfSize.z;
            Vector3 origin = model.position + rotation * center - Vector3.up * (vertical - Skin);
            supports ??= new RaycastHit[12];
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, supports, maxGap + Skin,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = supports[i];
                if (hit.collider == null || hit.rigidbody != null || hit.normal.y < .85f
                    || hit.collider.transform.IsChildOf(customer)) continue;
                if (stayFixed) HoldOnDock(); else SupportOnTable();
                return true;
            }
            return false;
        }

        internal void LiftFromTable()
        {
            SettledOnTable = false;
            body.isKinematic = true;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.None;
        }

        private bool ClearSweep(Vector3 position, Quaternion rotation, Vector3 destination, Vector3 probes, Transform cashier)
        {
            Vector3 origin = position + rotation * center;
            Vector3 travel = destination - origin;
            float distance = travel.magnitude;
            if (distance < .0001f) return true;
            int count = Physics.BoxCastNonAlloc(origin, probes, travel / distance, sweeps, rotation, distance,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (count == sweeps.Length)
            {
                Obstacle = "espacio ocupado";
                return false;
            }
            for (int i = 0; i < count; i++)
            {
                var hit = sweeps[i];
                // El apoyo puede estar tocando el origen. El volumen final comprueba que no se entre en él.
                if (hit.distance <= .0001f || Ignore(hit.collider, cashier)) continue;
                Obstacle = hit.collider.name;
                return false;
            }
            return true;
        }

        private bool HasRoom(Vector3 boxCenter, Quaternion rotation, Vector3 probes, Transform cashier)
        {
            int count = Physics.OverlapBoxNonAlloc(boxCenter, probes, contacts, rotation,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (count == contacts.Length)
            {
                Obstacle = "espacio ocupado";
                return false;
            }
            for (int i = 0; i < count; i++)
            {
                var other = contacts[i];
                if (Ignore(other, cashier)) continue;
                Obstacle = other.name;
                return false;
            }
            return true;
        }

        private bool Ignore(Collider other, Transform cashier)
            => other == null || other.attachedRigidbody == body || other.transform.IsChildOf(customer)
                || cashier != null && other.transform.IsChildOf(cashier);

        private static Bounds LocalBounds(Transform root)
        {
            var parts = VisiblePartBounds(root);
            if (parts.Length == 0) return default;
            var total = parts[0];
            for (int i = 1; i < parts.Length; i++) total.Encapsulate(parts[i]);
            return total;
        }

        internal static Bounds[] VisiblePartBounds(Transform root)
        {
            var parts = new List<Bounds>();
            foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!part.enabled) continue;
                Bounds box = part.localBounds;
                Matrix4x4 toRoot = root.worldToLocalMatrix * part.localToWorldMatrix;
                var bounds = new Bounds(toRoot.MultiplyPoint3x4(box.min), Vector3.zero);
                for (int corner = 1; corner < 8; corner++)
                {
                    var point = toRoot.MultiplyPoint3x4(new Vector3((corner & 1) == 0 ? box.min.x : box.max.x,
                        (corner & 2) == 0 ? box.min.y : box.max.y, (corner & 4) == 0 ? box.min.z : box.max.z));
                    bounds.Encapsulate(point);
                }
                parts.Add(bounds);
            }
            return parts.ToArray();
        }
    }
}
