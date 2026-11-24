using System;
using System.Collections.Generic;
using System.Reflection;
using Alarma.AI.CityLife;
using Alarma.AI.Street;
using Alarma.Core.Events;
using UnityEngine;

namespace UnityEngine.Pool
{
    // Pool mínimo con el mismo contrato que usa SidewalkPopulation.
    public sealed class ObjectPool<T> where T : class
    {
        private readonly Func<T> create;
        private readonly Action<T> onGet, onRelease;
        private readonly Stack<T> free = new Stack<T>();
        public ObjectPool(Func<T> create, Action<T> onGet, Action<T> onRelease, Action<T> onDestroy, bool collectionCheck, int defaultCapacity, int maxSize)
        { this.create = create; this.onGet = onGet; this.onRelease = onRelease; }
        public T Get() { T item = free.Count > 0 ? free.Pop() : create(); onGet?.Invoke(item); return item; }
        public void Release(T item) { onRelease?.Invoke(item); free.Push(item); }
    }
}

// Revisión 23: llegada con el mapa y clientes que la población envía a los locales cercanos.
internal static class PopulationTests
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly MethodInfo Awake = typeof(SidewalkPopulation).GetMethod("Awake", Hidden);
    private static readonly MethodInfo Update = typeof(SidewalkPopulation).GetMethod("Update", Hidden);
    private static readonly FieldInfo Active = typeof(SidewalkPopulation).GetField("active", Hidden);

    public static void Run(Action<bool,string> check, Action<SidewalkWalker[]> tick)
    {
        // Acera recta de 400 m con un local a 300 m del inicio.
        var nodes = new Vector2[201];
        var edges = new List<(int,int,int,int)>();
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[i] = new Vector2(i * 2, 0);
            if (i > 0) edges.Add((i - 1, i, SidewalkGraph.Sidewalk, -1));
        }
        var graph = new SidewalkGraph();
        graph.Build(nodes, edges, 50);
        var shop = new SidewalkVisit(new ShopActivity(), 150, 0, new Vector3(300, .175f, 1.7f));
        MonoBehaviour.Factory = original =>
        {
            var copy = new SidewalkWalker { Component = new PedestrianActor() };
            copy.Configure(new Animator());
            return copy;
        };
        var camera = new Camera();
        Camera.main = camera;
        var observer = new Transform { position = new Vector3(0, .175f, 0) };
        var population = new SidewalkPopulation();
        population.Configure(graph, null, new[]{ new SidewalkWalker() }, observer);
        population.ConfigureVisits(new[]{ shop }, new PedestrianSettings());
        typeof(SidewalkPopulation).GetField("budget", Hidden).SetValue(population, 12);
        typeof(SidewalkPopulation).GetField("shopVisitorBudget", Hidden).SetValue(population, 2);
        typeof(SidewalkPopulation).GetField("customersPerShop", Hidden).SetValue(population, 3);
        Awake.Invoke(population, null);

        Step(population);
        var walkers = (List<SidewalkWalker>)Active.GetValue(population);
        check(walkers.Count == 12 && shop.Customers == 0 && AllWithin(walkers, observer.position, 120f),
            "al empezar llena la zona del jugador sin enviar clientes a locales lejanos");

        observer.position = new Vector3(296, .175f, 0); // viaje con M frente al local
        Time.time += .02f;
        Step(population);
        check(walkers.Count == 13 && walkers.FindAll(w => !w.IsInsideVisit).Count == 12 && AllWithin(walkers, observer.position, 120f),
            "al viajar con M repuebla el interior y conserva aparte los doce peatones de la calle");
        var atDoor = walkers.Find(w => (w.transform.position - shop.Approach).sqrMagnitude < .0001f);
        var inside = walkers.Find(w => ((PedestrianActor)w.Component).Insides == 1);
        check(atDoor != null && inside != null && shop.Customers == 2 && !shop.CanDispatch(3),
            "al llegar hay un cliente dentro y otro en la puerta; el siguiente espera su turno de salida hacia el local");
        tick(new[]{ atDoor });
        check(((PedestrianActor)atDoor.Component).Begins == 1, "el cliente de la puerta empieza su rutina dentro");
        Time.time += SidewalkVisitPlanner.ArrivalSpacing + .1f;
        Step(population);
        check(shop.Customers == 3, "después del intervalo llega una tercera visita");

        // Cuando uno termina, con la cámara mirando a otro lado llega otro cliente aunque el cupo de peatones esté lleno.
        atDoor.End();
        camera.Viewport = p => new Vector3(2f, 2f, 1f);
        Time.time += 11f;
        Step(population);
        check(shop.Customers == 3 && walkers.Count >= 12 && walkers.Count <= 14,
            "las visitas se reponen dentro del margen reservado para locales");
        // Aquí los peatones no se mueven: a los 22 s quietos se reciclan fuera de cámara, por eso solo se mide el cupo.
        Time.time += 11f;
        Step(population);
        check(shop.Customers <= 3 && shop.InsideCount <= 3, "no supera la capacidad mientras cambia un cliente");

        // Todos los puntos de aparición están a la vista, pero ya hay un peatón en la misma acera.
        var nearby = new SidewalkVisit(new ShopActivity(), 50, 0, new Vector3(100, .175f, 1.7f));
        population.ConfigureVisits(Array.Empty<SidewalkVisit>(), new PedestrianSettings());
        camera.Viewport = p => new Vector3(.5f, .5f, 1f);
        observer.position = new Vector3(105, .175f, 0);
        Step(population);
        foreach (var walker in walkers) walker.End();
        walkers.Clear();
        var further = new SidewalkWalker { Component = new PedestrianActor() };
        further.Begin(graph, null, 30, 24, new SidewalkVisitPlanner(), new[]{ nearby }, new PedestrianSettings(), 99);
        walkers.Add(further);
        var recruit = new SidewalkWalker { Component = new PedestrianActor() };
        recruit.Begin(graph, null, 33, 25, new SidewalkVisitPlanner(), new[]{ nearby }, new PedestrianSettings(), 100);
        walkers.Add(recruit);
        var feet = recruit.transform.position;
        population.ConfigureVisits(new[]{ nearby }, new PedestrianSettings());
        Time.time += 5f;
        Step(population);
        check(recruit.Visiting && (recruit.transform.position - feet).sqrMagnitude < .0001f,
            "recluta al peatón a 34 m que ya camina por esa acera sin moverlo al asignarle la visita");
        check(!further.Visiting, "da prioridad al peatón que puede llegar más pronto aunque otro aparezca primero en el pool");
        CheckShopActivity(graph, camera, tick, check);
        CheckSmallShopTurn(graph, camera, check);
        Camera.main = null;
    }

    private static void CheckSmallShopTurn(SidewalkGraph graph, Camera camera, Action<bool,string> check)
    {
        var supermarket = new SidewalkVisit(new ShopActivity { StationCount = 9, CheckoutCount = 3 }, 25, 0, graph.Position(25));
        var smallShop = new SidewalkVisit(new ShopActivity { StationCount = 1 }, 34, 0, graph.Position(34));
        var previous = new SidewalkWalker();
        supermarket.Reserve(previous, SidewalkVisitPlanner.ArrivalSpacing);
        supermarket.Release(previous, 0f);
        var observer = new Transform { position = graph.Position(22) };
        var settings = new PedestrianSettings();
        var population = new SidewalkPopulation();
        population.Configure(graph, null, new[] { new SidewalkWalker() }, observer);
        population.ConfigureVisits(Array.Empty<SidewalkVisit>(), settings);
        typeof(SidewalkPopulation).GetField("budget", Hidden).SetValue(population, 1);
        typeof(SidewalkPopulation).GetField("shopVisitorBudget", Hidden).SetValue(population, 0);
        camera.Viewport = _ => new Vector3(.5f, .5f, 1f);
        Awake.Invoke(population, null);
        Step(population);

        var walkers = (List<SidewalkWalker>)Active.GetValue(population);
        foreach (var walker in walkers) walker.End();
        walkers.Clear();
        var customer = new SidewalkWalker { Component = new PedestrianActor() };
        customer.Configure(new Animator());
        customer.Begin(graph, null, 29, 14, new SidewalkVisitPlanner(), Array.Empty<SidewalkVisit>(), settings, 110);
        walkers.Add(customer);
        population.ConfigureVisits(new[] { supermarket, smallShop }, settings);

        Time.time += 4f;
        Step(population);
        check(walkers.Count == 1 && smallShop.Customers == 1 && supermarket.Customers == 0,
            "con un peatón disponible, el local pequeño vacío recibe el turno antes del supermercado atendido hace poco");
        typeof(SidewalkPopulation).GetMethod("OnDisable", Hidden).Invoke(population, null);
    }

    private static void CheckShopActivity(SidewalkGraph graph, Camera camera, Action<SidewalkWalker[]> tick, Action<bool,string> check)
    {
        var bank = new ShopActivity { CheckoutCount = 3, StationCount = 2 };
        bank.transform.parent = new Transform();
        bank.transform.position = new Vector3(160, .175f, 3f);
        var restaurant = new ShopActivity { CheckoutCount = 1, StationCount = 2 };
        restaurant.transform.parent = new Transform();
        restaurant.transform.position = new Vector3(185, .175f, 3f);
        var bankVisit = new SidewalkVisit(bank, 80, 0, bank.transform.position);
        var restaurantVisit = new SidewalkVisit(restaurant, 92, 0, restaurant.transform.position);
        var observer = new Transform { position = new Vector3(20, .175f, 0) };
        var population = new SidewalkPopulation();
        var alerts = new AlertChannel();
        population.Configure(graph, null, new[]{ new SidewalkWalker() }, observer);
        population.ConfigureVisits(new[]{ bankVisit, restaurantVisit }, new PedestrianSettings(), alerts);
        typeof(SidewalkPopulation).GetField("budget", Hidden).SetValue(population, 6);
        typeof(SidewalkPopulation).GetField("shopVisitorBudget", Hidden).SetValue(population, 6);
        Awake.Invoke(population, null);
        typeof(SidewalkPopulation).GetMethod("OnEnable", Hidden).Invoke(population, null);
        Step(population);

        var walkers = (List<SidewalkWalker>)Active.GetValue(population);
        // Llega caminando y encuentra siempre visible el restaurante. El banco está fuera de cámara.
        camera.Viewport = p => p.x >= 175f ? new Vector3(.5f, .5f, 1f) : new Vector3(2f, 2f, 1f);
        for (int i = 0; i < 15; i++)
        {
            observer.position.x += 7f;
            Time.time += .6f;
            Step(population);
        }
        check(bankVisit.InsideCount == 2 && restaurantVisit.InsideCount == 0 && bankVisit.Customers > bankVisit.InsideCount,
            "al acercarse a pie puebla el interior fuera de cámara y envía transeúntes por la acera");
        var original = walkers.Find(w => w.IsInsideVisit);
        var reservation = typeof(SidewalkWalker).GetField("visit", Hidden);
        var arriving = walkers.Find(w => ReferenceEquals(reservation.GetValue(w), bankVisit) && !w.IsInsideVisit);
        alerts.Raise(bank.transform.parent.gameObject, AlertLevel.Alarm, 1f);
        tick(new[]{arriving});
        check(!bankVisit.Open && restaurantVisit.Open && !arriving.Visiting,
            "la alarma aparta a los que venían y deja al comercio vecino operativo");

        int before = bankVisit.Customers;
        original.gameObject.SetActive(false);
        Time.time += .7f;
        Step(population);
        check(bankVisit.Customers == before - 1 && !bankVisit.CanAdmit(11),
            "el civil de reacción libera su cupo y el local en alarma no repone clientes");
        alerts.Raise(bank.transform.parent.gameObject, AlertLevel.Stealth, 0f);
        Time.time += .7f;
        Step(population);
        check(bankVisit.Open && bankVisit.Customers == before - 1 && !bankVisit.CanDispatch(11),
            "al reabrir se conserva la pausa de llegada para mantener libre la puerta");
        Time.time += 4.1f;
        Step(population);
        check(bankVisit.Open && bankVisit.Customers >= before && bankVisit.InsideCount == 1,
            "al bajar la alarma se retoman las llegadas sin volver a sembrar civiles dentro");
        typeof(SidewalkPopulation).GetMethod("OnDisable", Hidden).Invoke(population, null);
    }

    private static void Step(SidewalkPopulation population) => Update.Invoke(population, null);

    private static bool AllWithin(List<SidewalkWalker> walkers, Vector3 p, float radius)
        => walkers.TrueForAll(w => (w.transform.position - p).sqrMagnitude <= radius * radius);
}
