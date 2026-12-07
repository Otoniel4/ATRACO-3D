using Alarma.AI.CityLife;
using Alarma.AI.CityLife.Editor;
using Alarma.Traffic;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal sealed class City25FuelStation
    {
        private readonly StaffPost uniform = new StaffPost
        {
            top = "Alarma_Uniforme_Comida_Polera", bottom = "Alarma_Uniforme_Super_Pantalon"
        };
        private readonly City25Staff wardrobe;
        private readonly GameObject checkout;
        private readonly GameObject bill;
        private readonly GameObject nozzleModel;
        private readonly HandPose pinch;
        private readonly System.Collections.Generic.Dictionary<string, Material> materials;

        public City25FuelStation(CityBusinessUniforms businessUniforms)
        {
            wardrobe = City25Staff.Load(new[] { new ShopLayout { staff = new[] { uniform } } }, businessUniforms);
            const string checkoutPath = "Assets/Party/Art/Props/Prop_Checkout.fbx";
            checkout = AssetDatabase.LoadAssetAtPath<GameObject>(checkoutPath);
            bill = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Party/Art/Props/ShopObjects/Billete_Alarma.fbx");
            pinch = AssetDatabase.LoadAssetAtPath<HandPose>("Assets/Party/Art/Props/ShopObjects/HandPoses/Mercado_Billetes.asset");
            nozzleModel = AssetDatabase.LoadAssetAtPath<GameObject>(City25Kit.FuelNozzlePath);
            materials = FlatMaterialLibrary.Create(City25Paths.Kit, City25Paths.ColorManifests,
                FlatMaterialLibrary.UsedNames(new[] { checkoutPath }));
        }

        public FuelServiceAttendant Build(Transform site, VehicleServiceBay bay, PedestrianActor template)
        {
            if (checkout == null || bill == null || pinch == null || nozzleModel == null)
                throw new System.InvalidOperationException("Falta la caja, la boquilla, el billete o la pose de agarre de Petro Villa.");
            Vector3 post = bay.ServicePoint;
            Vector3 front = site.forward;
            Vector3 outward = site.right * Mathf.Sign(Vector3.Dot(post - bay.FuelSocket, site.right));
            Vector3 panel = post - outward * .43f - front * .55f + Vector3.up * 1.06f;
            Vector3 cabinetFront = Vector3.ProjectOnPlane(post - panel, Vector3.up).normalized;
            var wall = Marker(bay.transform, "Caja de la isla del surtidor", panel, Quaternion.LookRotation(cabinetFront));
            var prop = (GameObject)PrefabUtility.InstantiatePrefab(checkout, wall);
            var baseMesh = City25Kit.Part(prop, "Counter").GetComponent<Renderer>();
            var topMesh = City25Kit.Part(prop, "Countertop").GetComponent<Renderer>();
            Transform register = City25Kit.Part(prop, "Register");
            Transform screen = City25Kit.Part(prop, "RegisterScreen");
            Transform tray = City25Kit.Part(prop, "Conveyor");
            Vector3 rise = topMesh.bounds.center - baseMesh.bounds.center;
            prop.transform.rotation = Quaternion.FromToRotation(rise, Vector3.up) * prop.transform.rotation;
            Vector3 cabinetRight = Vector3.ProjectOnPlane(register.right, Vector3.up);
            if (cabinetRight.sqrMagnitude > .01f)
                prop.transform.rotation = Quaternion.FromToRotation(cabinetRight, wall.right) * prop.transform.rotation;
            wall.localScale = new Vector3(.88f, 1f, .48f);
            var housing = register.GetComponent<Renderer>();
            prop.transform.position += wall.position - housing.bounds.center;
            baseMesh.enabled = false;
            topMesh.enabled = false;
            foreach (var renderer in prop.GetComponentsInChildren<Renderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null && materials.TryGetValue(slots[i].name, out Material material)) slots[i] = material;
                renderer.sharedMaterials = slots;
            }
            tray.name = "Cajón de efectivo";
            tray.position = housing.bounds.center - Vector3.up * .048f;
            tray.localScale *= .55f;
            screen.position = housing.bounds.center + cabinetFront * .079f + Vector3.up * .082f;
            var deposit = Marker(tray, "Billete dentro del cajón", tray.position + Vector3.up * .022f, wall.rotation);
            var clerk = Marker(bay.transform, "Puesto del encargado en caja", post, Quaternion.LookRotation(-cabinetFront));
            // El cobro usa los mismos pies que el agarre de la manguera y el conductor queda fuera de la carrocería.
            Vector3 customerPoint = post + outward * .90f;
            float clearance = Vector3.Dot(bay.transform.position - customerPoint, front);
            customerPoint -= front * Mathf.Max(0f, VehicleServiceBay.MaxHalfWidth + .54f - clearance);
            var customer = Marker(bay.transform, "Conductor junto al surtidor", customerPoint, Quaternion.LookRotation(post - customerPoint));
            var handoff = Marker(bay.transform, "Entrega en mano", (post + customerPoint) * .5f + Vector3.up * 1.10f,
                Quaternion.LookRotation(customerPoint - post));

            float supportBottom = site.position.y + .20f;
            float supportHeight = wall.position.y - .064f - supportBottom;
            Vector3 supportCenter = wall.position - front * .045f;
            supportCenter.y = supportBottom + supportHeight * .5f;
            var pedestal = Mount(bay.transform, "Pedestal anclado a la isla", baseMesh, supportCenter, wall.rotation,
                new Vector3(.24f, supportHeight, .19f));
            Bounds pedestalMesh = pedestal.GetComponent<MeshFilter>().sharedMesh.bounds;
            var collider = pedestal.AddComponent<BoxCollider>();
            collider.center = pedestalMesh.center;
            collider.size = pedestalMesh.size;

            Vector3 dock = wall.position - wall.right * .23f + cabinetFront * .26f + Vector3.up * .12f;
            var dockRotation = Quaternion.LookRotation(-cabinetFront - Vector3.up * .65f);
            var nozzle = Marker(bay.transform, "Boquilla de combustible", dock, dockRotation);
            var nozzleProp = (GameObject)PrefabUtility.InstantiatePrefab(nozzleModel, nozzle);
            Transform coupling = City25Kit.Part(nozzleProp, "HoseCoupling");
            Transform nozzleGrip = City25Kit.Part(nozzleProp, "NozzleGrip");
            nozzle.position += dock - nozzleGrip.position;
            Vector3 cradle = nozzle.position + dockRotation * Vector3.forward * .025f;
            Material rubber = bay.HoseMaterial;
            Mount(bay.transform, "Soporte de la boquilla", topMesh, cradle, wall.rotation, new Vector3(.13f, .13f, .07f), rubber);
            for (int side = -1; side <= 1; side += 2)
                Mount(bay.transform, "Guía lateral de la boquilla", topMesh,
                    cradle + wall.right * (.068f * side) + cabinetFront * .025f, wall.rotation,
                    new Vector3(.024f, .14f, .11f), rubber);
            Mount(bay.transform, "Anclaje lateral del soporte", topMesh, Vector3.Lerp(cradle, wall.position, .5f), wall.rotation,
                new Vector3(.28f, .082f, .065f), rubber);
            var supply = Marker(bay.transform, "Acople fijo de la manguera",
                supportCenter - wall.right * .13f + cabinetFront * .03f + Vector3.up * .10f, wall.rotation);
            Mount(bay.transform, "Salida de la manguera", topMesh, supply.position, wall.rotation, new Vector3(.064f, .075f, .075f), rubber);

            var worker = Object.Instantiate(template, site);
            worker.name = "Encargado de surtidor";
            worker.enabled = false;
            worker.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            Vector3 towardPump = Vector3.ProjectOnPlane(dock - post, Vector3.up);
            worker.transform.SetPositionAndRotation(post, Quaternion.LookRotation(towardPump));
            wardrobe.DressPost(worker.gameObject, template.name, uniform, "gasolinera");
            var animator = worker.GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            worker.GetComponent<PedestrianPresentation>().WalkOnly(0f);
            var hand = worker.ConfigureReach();
            var payment = wall.gameObject.AddComponent<FuelPayment>();
            payment.Configure(hand, wall, tray, deposit, bill, pinch, handoff);
            var attendant = worker.gameObject.AddComponent<FuelServiceAttendant>();
            attendant.Configure(hand, animator, clerk, customer, payment, bay, nozzle, coupling, nozzleGrip, supply);
            return attendant;
        }

        // Reutiliza las mallas y los materiales de la caja original para montar el equipo en la isla.
        private static GameObject Mount(Transform parent, string label, Renderer source, Vector3 center,
            Quaternion rotation, Vector3 size, Material material = null)
        {
            Mesh mesh = source.GetComponent<MeshFilter>().sharedMesh;
            Vector3 bounds = mesh.bounds.size;
            Vector3 scale = new Vector3(size.x / bounds.x, size.y / bounds.y, size.z / bounds.z);
            var child = Marker(parent, label, center - rotation * Vector3.Scale(mesh.bounds.center, scale), rotation);
            child.localScale = scale;
            child.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.gameObject.AddComponent<MeshRenderer>().sharedMaterials = material != null ? new[] { material } : source.sharedMaterials;
            return child.gameObject;
        }

        private static Transform Marker(Transform parent, string label, Vector3 position, Quaternion rotation)
        {
            var child = new GameObject(label).transform;
            child.SetParent(parent, false);
            child.SetPositionAndRotation(position, rotation);
            return child;
        }
    }
}
