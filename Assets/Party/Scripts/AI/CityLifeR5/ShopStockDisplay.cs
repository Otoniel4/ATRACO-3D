using System;
using UnityEngine;
namespace Alarma.AI.CityLife
{
    public sealed class ShopStockDisplay:MonoBehaviour
    {
        private ShopActivity shop;private GameObject[] displayed;
        private int[] generations;
        private string[][] stationOptions;
        public void Configure(ShopActivity target)
        {
            shop = target;
            displayed = new GameObject[shop.StationCount];
            generations = new int[shop.StationCount];
            stationOptions = new string[shop.StationCount][];
            for (int i = 0; i < stationOptions.Length; i++) stationOptions[i] = shop.ProductIdAt(i)?.Split('|');
        }
        private void Start(){if(shop==null)Configure(GetComponent<ShopActivity>());Refill();}
        public GameObject Claim(ShoppingSession session)
        {
            if(shop==null)Configure(GetComponent<ShopActivity>());
            int index = session.Station;
            if (index < 0 || index >= displayed.Length) return null;
            if (displayed[index] == null || displayed[index].transform.parent != shop.ProductPoint(index))
                displayed[index] = MakeProduct(index);
            return displayed[index];
        }
        private void Refill()
        {
            if(shop==null || shop.Tasks==null || shop.Service.Stock<1)return;
            for(int i=0;i<displayed.Length;i++)if(!shop.Service.IsStationBusy(i) && (displayed[i]==null || displayed[i].transform.parent!=shop.ProductPoint(i)))displayed[i]=MakeProduct(i);
        }
        private GameObject MakeProduct(int station)
        {
            var anchor=shop.ProductPoint(station);
            var catalog=shop.Tasks.Products;
            string[] options = stationOptions[station];
            int generation = generations[station]++;
            string fixedId = options != null ? options[generation % options.Length] : null;
            var definition = fixedId != null ? Array.Find(catalog, product => product.Id == fixedId)
                : catalog != null && catalog.Length > 0 ? catalog[(station + generation) % catalog.Length] : null;
            var model = definition != null ? definition.Model : shop.Tasks.ProductPrefab;
            if (model == null) return null;
            var container = shop.Tasks.ProductContainer;
            if (definition != null && container != null && container.Model != null)
            {
                var caseObject = new GameObject("Estuche de venta · " + definition.Id);
                caseObject.transform.SetParent(anchor, false);
                var tray = Instantiate(container.Model, caseObject.transform, false);
                tray.transform.localPosition = -container.Support;
                caseObject.AddComponent<ShopProductInstance>().Definition = container;
                var jewel = Instantiate(model, caseObject.transform, false);
                jewel.transform.localPosition = Vector3.up * .020f - definition.Support;
                return caseObject;
            }
            var item=Instantiate(model,anchor);
            if(definition!=null)
            {
                item.name = definition.Id;
                item.AddComponent<ShopProductInstance>().Definition=definition;
            }
            var parts=definition==null && shop.Tasks.Animation!=null?shop.Tasks.Animation.ProductParts:null;
            Bounds bounds=default;bool found=false;
            foreach(var renderer in item.GetComponentsInChildren<Renderer>(true))
            {
                bool selected=parts==null || parts.Length==0 || Array.Exists(parts,
                    part=>renderer.name==part || renderer.name.StartsWith(part+".",StringComparison.Ordinal));
                renderer.gameObject.SetActive(selected);
                if(!selected)continue;
                if (shop.GarmentMaterial(station) is Material swatch
                    && (renderer.name.StartsWith("Camiseta_doblada", StringComparison.Ordinal) || renderer.name.StartsWith("Sudadera_tela", StringComparison.Ordinal))
                    && !renderer.name.Contains("_Costura", StringComparison.Ordinal))
                    renderer.sharedMaterial = swatch;
                if(found)bounds.Encapsulate(renderer.bounds);else {bounds=renderer.bounds;found=true;}
            }
            if (definition != null)
            {
                Quaternion facing = anchor.rotation;
                if (shop.HasProtectedPickup(station))
                    item.transform.rotation = facing * definition.Model.transform.localRotation;
                else if (definition.UsesAuthoredGrip)
                {
                    Vector3 fromAisle = Vector3.ProjectOnPlane(anchor.position - shop.BrowsePoint(station).position, Vector3.up);
                    if (fromAisle.sqrMagnitude > .001f)
                        facing = definition.FacingForGrip(Quaternion.LookRotation(fromAisle, Vector3.up));
                    item.transform.rotation = facing * definition.Model.transform.localRotation;
                }
                item.transform.position = anchor.position - facing * definition.Support;
            }
            else if(found)item.transform.position+=anchor.position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            if (shop.HasProtectedPickup(station) && item.TryGetComponent<ShopProductInstance>(out var instance))
                instance.PickupBody = new DiningOrderBody(item, shop.transform);
            return item;
        }
        private void LateUpdate()=>Refill();
        private void OnDestroy(){if(displayed!=null)foreach(var item in displayed)if(item!=null)Destroy(item);}
    }
}
