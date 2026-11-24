using System;
using System.IO;
using System.Text.Json;
using System.Reflection;
using UnityEngine;
using Alarma.AI.CityLife;

static class Transfers44
{
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static FieldInfo Field(string n)=>typeof(ShoppingPresentation).GetField(n,Flags);
    static int checks;
    static void Check(bool value,string text){if(!value)throw new Exception(text);checks++;}
    static Vector3 V(JsonElement a)=>new(a.GetProperty("x").GetSingle(),a.GetProperty("y").GetSingle(),a.GetProperty("z").GetSingle());
    static void Place(ShoppingPresentation v,GameObject item,ItemPlace place)=>typeof(ShoppingPresentation).GetMethod("Place",Flags).Invoke(v,new object[]{item,place,Field("productPose").GetValue(v)});
    static void CashApproach()
    {
        var shop = new ShopActivity();
        var root = new GameObject("Cliente");
        var palm = new GameObject("Palma").transform;
        var cash = new GameObject("Billetes");
        cash.renderer = new Renderer { gameObject = cash, localBounds = new Bounds(Vector3.zero, new Vector3(.09f,.01f,.045f)) };
        var view = new ShoppingPresentation { transform = root.transform };
        view.Configure(shop, palm);
        Field("money").SetValue(view, cash);
        var pose = Field("moneyPose").GetValue(view);
        var place = typeof(ShoppingPresentation).GetMethod("Place", Flags);
        void PlaceCash(ItemPlace target) => place.Invoke(view, new[] { cash, (object)target, pose });
        PlaceCash(ItemPlace.CustomerHand);
        var reference = typeof(ShoppingPresentation).GetMethod("Reference", Flags);
        Vector3 Endpoint(ItemPlace target) => (Vector3)reference.Invoke(view, new[] { cash, pose, (object)target });
        Check(Endpoint(ItemPlace.CustomerHand).y > Endpoint(ItemPlace.CashierHand).y,
            "Al pagar, la palma del cliente queda sobre el billete y la del cajero debajo");
        palm.position = view.CustomerContact.Value;
        PlaceCash(ItemPlace.CustomerHand);
        Time.time += .5f;
        PlaceCash(ItemPlace.CustomerHand);
        shop.exchange.bag.position = new Vector3(0,1.3f,.4f);
        PlaceCash(ItemPlace.CashierHand);
        Check((view.CustomerContact.Value - palm.position).magnitude > .3f, "Donante debe avanzar hacia el punto de entrega");
        shop.exchange.cashier.position = view.CashierContact.Value;
        palm.position = view.CustomerContact.Value * .5f;
        PlaceCash(ItemPlace.CashierHand);
        Check(cash.transform.parent == palm, "El cajero no recibe los billetes si el donante aún está lejos");
        palm.position = view.CustomerContact.Value + Vector3.up * .028f;
        PlaceCash(ItemPlace.CashierHand);
        shop.exchange.cashier.position = view.CashierContact.Value + Vector3.up * .026f;
        Time.time += .5f;
        PlaceCash(ItemPlace.CashierHand);
        Check(cash.transform.parent == palm, "La mano alineada en planta pero demasiado alta no toma el billete");
        shop.exchange.cashier.position = view.CashierContact.Value;
        PlaceCash(ItemPlace.CashierHand);
        Time.time += .08f;
        PlaceCash(ItemPlace.CashierHand);
        Check(cash.transform.parent == palm, "El donante espera mientras cierran los dedos del receptor");
        Time.time += .12f;
        PlaceCash(ItemPlace.CashierHand);
        Time.time += .5f;
        PlaceCash(ItemPlace.CashierHand);
        Check(cash.transform.parent == shop.exchange.cashier, "Después de alcanzar ambos extremos los billetes cambian de mano");
        Field("money").SetValue(view, null);
        Field("change").SetValue(view, cash);
        Check(Endpoint(ItemPlace.CashierHand).y > Endpoint(ItemPlace.CustomerHand).y,
            "Al dar vuelto se invierten los papeles");
    }

    static void Main()
    {
        CashApproach();
        using var catalog=JsonDocument.Parse(File.ReadAllText("Assets/Party/Art/Props/ShopObjects/catalog.json"));
        foreach(var row in catalog.RootElement.GetProperty("items").EnumerateArray())
        foreach(float yaw in new[]{0f,90f,180f,270f})
        foreach(bool reflected in new[]{false,true})
        {
            Time.time=1;
            var root=new GameObject("Customer");var right=new GameObject("Palm").transform;
            var actor=root.AddComponent<PedestrianReach>();
            var customerSupport=root.AddComponent<CommerceSupportHand>();
            var shop=new ShopActivity();var seller=new GameObject("Seller");
            shop.exchange.CashierHand=seller.AddComponent<PedestrianReach>();
            var sellerSupport=seller.AddComponent<CommerceSupportHand>();
            var definition=new ShopProductDefinition{Id=row.GetProperty("id").GetString(),Support=V(row.GetProperty("support")),RightGrip=V(row.GetProperty("right")),LeftGrip=V(row.GetProperty("left")),
                Fingers=V(row.GetProperty("fingers")),PalmNormal=V(row.GetProperty("normal")),LeftFingers=V(row.GetProperty("leftFingers")),LeftNormal=V(row.GetProperty("leftNormal")),TwoHands=row.GetProperty("twoHands").GetBoolean()};
            root.transform.rotation=Quaternion.AngleAxis(yaw,Vector3.up);
            if(reflected)
            {
                definition.RightGrip.x=-definition.RightGrip.x;definition.LeftGrip.x=-definition.LeftGrip.x;
                definition.PalmNormal.x=-definition.PalmNormal.x;definition.LeftNormal.x=-definition.LeftNormal.x;
            }
            seller.transform.rotation=Quaternion.AngleAxis(yaw+180,Vector3.up);
            shop.shelf.rotation=root.transform.rotation;shop.shelf.position=new(0,1,2);
            shop.exchange.drop.position=new(0,1,1);shop.exchange.bag.position=new(.12f,1,1);
            var item=new GameObject(definition.Id);item.AddComponent<ShopProductInstance>().Definition=definition;
            item.transform.SetParent(shop.shelf,false);item.transform.localRotation=Quaternion.identity;
            item.renderer=new Renderer{gameObject=item,localBounds=new Bounds(new(0,.15f,0),new(.3f,.3f,.3f))};
            var view=new ShoppingPresentation{transform=root.transform};view.Configure(shop,right);Field("product").SetValue(view,item);Field("station").SetValue(view,0);
            Place(view,item,ItemPlace.Shelf);
            if(definition.TwoHands)
            {
                var heading=root.transform.rotation;
                var firstGrip=view.ProductGripOffset;
                root.transform.rotation=Quaternion.AngleAxis(180,Vector3.up)*heading;
                Check((view.ProductGripOffset-firstGrip).magnitude>.1f,"Antes del contacto corrige el lado mientras gira");
                root.transform.rotation=heading;
                Check((view.ProductGripOffset-firstGrip).magnitude<.00001f,"No fija prematuramente el agarre");
            }
            foreach(var destination in new[]{ItemPlace.CustomerHand,ItemPlace.Drop,ItemPlace.CashierHand,ItemPlace.Bag,ItemPlace.CustomerHand})
            {
                var start=item.transform.position;
                Place(view,item,destination);
                Check((item.transform.position-start).magnitude<.00001f,"No mueve objeto antes del contacto: "+definition.Id);
                for(int wait=0;wait<150;wait++)
                {
                    Time.time+=1f/60f; Place(view,item,destination);
                    Check((item.transform.position-start).magnitude<.00001f,"Ni el tiempo agotado autoriza un salto: "+definition.Id);
                }
                if(view.CustomerContact.HasValue)right.position=view.CustomerContact.Value;
                if(view.CashierContact.HasValue)shop.exchange.cashier.position=view.CashierContact.Value;
                if(definition.TwoHands)
                {
                    customerSupport.Contact=sellerSupport.Contact=false;
                    start=item.transform.position;Place(view,item,destination);
                    Check((item.transform.position-start).magnitude<.00001f,"Espera también el apoyo izquierdo");
                    customerSupport.Contact=sellerSupport.Contact=true;
                }
                if (definition.Id == "Pizza" && destination is ItemPlace.CustomerHand or ItemPlace.CashierHand)
                {
                    var second = destination == ItemPlace.CustomerHand ? customerSupport : sellerSupport;
                    second.Distance = .018f;
                    for (int f = 0; f < 10; f++)
                    {
                        Time.time += 1f / 60f;
                        Place(view, item, destination);
                    }
                    Check((item.transform.position - start).magnitude < .00001f,
                        "La pizza sigue apoyada si la segunda mano se queda a 18 mm del borde");
                    second.Distance = 0f;
                }
                Place(view,item,destination);
                if (destination is ItemPlace.CustomerHand or ItemPlace.CashierHand)
                    Check((item.transform.position - start).magnitude < .00001f,
                        "El producto sigue en su apoyo mientras empieza a cerrar la mano");
                Vector3 previous=item.transform.position;
                for(int f=0;f<36;f++)
                {
                    Time.time+=1f/60f;Place(view,item,destination);
                    Check((item.transform.position-previous).magnitude<.025f,"Continuidad de posición "+definition.Id);
                    previous=item.transform.position;
                }
                if(destination==ItemPlace.Drop||destination==ItemPlace.Bag)
                {
                    var support=item.transform.position+item.transform.rotation*definition.Support;
                    var target=destination==ItemPlace.Drop?shop.exchange.drop.position:shop.exchange.bag.position;
                    Check((support-target).magnitude<.00001f,"La base queda sobre el mostrador");
                }
                if (definition.Id is "LataCola" or "Aceite" or "Cereal")
                {
                    if (destination == ItemPlace.Drop)
                    {
                        var lateralGrip = view.CashierGripOffset;
                        lateralGrip.y = 0f;
                        Check(Vector3.Dot(lateralGrip.normalized, seller.transform.right) > .98f,
                            "El envase queda listo para la mano derecha del cajero");
                        Check(!view.CashierProductSupport.HasValue, "Un envase en la bandeja todavía no cuenta como escaneado");
                    }
                    if (destination == ItemPlace.CashierHand)
                    {
                        Check(view.CashierProductSupport.HasValue, "El lector puede seguir el envase después del agarre");
                        item.renderer.enabled = false;
                        Check(!view.CashierProductSupport.HasValue, "El lector no cuenta un producto invisible");
                        item.renderer.enabled = true;
                        var palm = view.CashierProductSupport.Value + view.CashierGripOffset;
                        Check((palm - shop.exchange.cashier.position).magnitude < .00001f,
                            "La separación de la palma se conserva durante el escaneo");
                    }
                    if (destination == ItemPlace.Bag)
                    {
                        var lateralGrip = view.ProductGripOffset;
                        lateralGrip.y = 0f;
                        Check(Vector3.Dot(lateralGrip.normalized, root.transform.right) > .98f,
                            "La bandeja presenta el lateral para la mano derecha del comprador");
                    }
                }
                Check(item.name==definition.Id,"Conserva identidad del objeto");
                if(destination==ItemPlace.CustomerHand) Check(view.HasPickedUp,"Detiene acercamiento de pies cuando ya lo sostiene");
                if (definition.Id == "Pizza" && destination is ItemPlace.CustomerHand or ItemPlace.CashierHand)
                {
                    var second = destination == ItemPlace.CustomerHand ? customerSupport : sellerSupport;
                    Check(second.Following != null, "Al levantar la pizza, el segundo brazo sigue a la primera palma");
                }
                if (destination == ItemPlace.Bag)
                    Check(!view.CollectionReady, "La compra en la bandeja todavía no se puede llevar");
                if(destination==ItemPlace.CustomerHand)
                {
                    Check(view.CollectionReady, "La compra se puede llevar cuando queda asegurada en la mano");
                    item.renderer.enabled = false;
                    Check(!view.CollectionReady, "La recogida exige un producto visible en la mano");
                    item.renderer.enabled = true;
                    var beforeTurn=item.transform.position;var heading=root.transform.rotation;
                    root.transform.rotation=Quaternion.AngleAxis(180,Vector3.up)*heading;
                    Place(view,item,destination);
                    Check((item.transform.position-beforeTurn).magnitude<.00001f,"Girar no cambia el extremo agarrado");
                    root.transform.rotation=heading;
                    Field("orientCarriedProduct").SetValue(view,true);
                    root.transform.rotation=Quaternion.AngleAxis(90,Vector3.up)*heading;
                    for(int turn=0;turn<100;turn++)
                    {
                        var beforeMove=item.transform.position;
                        Time.time+=Time.deltaTime;Place(view,item,destination);
                        var pose=Field("productPose").GetValue(view);
                        var held=(Vector3)typeof(ShoppingPresentation).GetMethod("Reference",Flags).Invoke(view,new object[]{item,pose,destination});
                        Check((item.transform.position+item.transform.rotation*held-right.position).magnitude<.00001f,"Gira alrededor de la palma sin soltar contacto");
                        Check((item.transform.position-beforeMove).magnitude<.02f,"Giro transportado sin salto");
                    }
                    Field("orientCarriedProduct").SetValue(view,false);
                    root.transform.rotation=heading;
                }
            }
        }
        Console.WriteLine("R44_TRANSFER_CHECKS "+checks+"; 18 objetos, 4 orientaciones, ejes normales/reflejados, cinco cambios de apoyo y ambas manos");
    }
}
