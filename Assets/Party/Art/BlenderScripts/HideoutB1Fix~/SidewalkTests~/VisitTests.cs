using System;
using System.Collections.Generic;
using Alarma.AI.CityLife;
using Alarma.AI.Street;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    public class PedestrianSettings { public float BuyChance = .66f; }
    public class ShopTaskSettings { public bool IsWithdrawal; public int PriceCents = 700, CustomerWalletCents = 1500; }
    public class ShopDoor { public Transform Gateway; }
    public class ShopActivity : MonoBehaviour
    {
        public bool IsConfigured = true;
        public int StationCount = 5;
        public int CheckoutCount = 1;
        public int DiningSeatCount;
        public bool IsService;
        public CheckoutLanes Lanes = new CheckoutLanes(1, 3);
        public ShopService Service = new ShopService("test", new CheckoutLanes(1, 3), 1, 3, 700);
        public ShopTaskSettings Tasks = new ShopTaskSettings();
        public ShopDoor Entrance;
        public object Traffic;
    }
    public class PedestrianActor
    {
        public bool Failed;
        public bool HasClearedExit;
        public bool ServiceFinishing;
        public PedestrianState CurrentState;
        public int WalletCents = 1200;
        public int Begins, Insides;
        public bool? WantsToBuy;
        public bool BeginInside(int id, ShopActivity shop, PedestrianSettings settings, int marker, object traffic, int wallet,
            bool? wantsToBuy = null, Func<Vector3, bool> canSeed = null)
        {
            if (canSeed != null && !canSeed(shop.transform.position)) return false;
            Insides++;
            WantsToBuy = wantsToBuy;
            CurrentState = PedestrianState.Browsing;
            return true;
        }
        public bool Begin(int id, Vector3 position, ShopActivity shop, PedestrianSettings settings, bool shopper, int marker,
            object traffic, bool oneVisit, int? wallet, bool? wantsToBuy = null)
        {
            Begins++;
            WantsToBuy = wantsToBuy;
            CurrentState = PedestrianState.Entering;
            return oneVisit;
        }
        public void TryLeaveVisit() { }
        public void Suspend() => CurrentState = PedestrianState.Inactive;
    }
}

internal static class VisitTests
{
    private sealed class Motor : IPedestrianMotor
    {
        public bool HasArrived { get; set; } = true;
        public CityPoint Destination { get; private set; }
        public bool MoveTo(CityPoint destination) { Destination = destination; return true; }
        public void Stop() { }
    }

    public static void Run(Action<bool,string> check, Action<SidewalkWalker[]> tick)
    {
        var nodes = new Vector2[10];
        var edges = new List<(int,int,int,int)>();
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[i] = new Vector2(i * 2, 0);
            if (i > 0) edges.Add((i - 1, i, i == 3 ? SidewalkGraph.FreeCrossing : SidewalkGraph.Sidewalk, -1));
        }
        var graph = new SidewalkGraph();
        graph.Build(nodes, edges, 4);
        check(graph.CanSpawn(1) && !graph.CanSpawn(2) && !graph.CanSpawn(3), "aparición fuera de la boca del cruce");
        var sameSide = new SidewalkVisit(new ShopActivity(), 1, 0, new Vector3(2,.175f,1.7f), new[]{0});
        var across = new SidewalkVisit(new ShopActivity(), 3, 0, new Vector3(6,.175f,1.7f));
        var planner = new SidewalkVisitPlanner();
        var path = new List<int>();
        check(planner.Find(graph, 0, new[]{across,sameSide}, path) == sameSide && path.Count == 1 && path[0] == 1,
            "elige local alcanzable por la acera del mismo lado");
        check(planner.Find(graph, 0, new[]{across}, path) == null, "no cruza la calzada para atajar a un comercio");
        planner.IncomingNodes(graph, sameSide, path);
        check(path.Count == 1 && path[0] == 0, "el origen de llegada se queda del mismo lado del cruce");
        var walker = new SidewalkWalker { Component = new PedestrianActor() };
        var shopper = (PedestrianActor)walker.Component;
        walker.Configure(new Animator());
        var walkable = new SidewalkGraph();
        edges[2] = (2, 3, SidewalkGraph.Sidewalk, -1);
        walkable.Build(nodes, edges, 4);
        walker.Begin(walkable, null, 0, 8, planner, new[]{sameSide}, new PedestrianSettings(), 11);
        for (int i = 0; i < 150 && shopper.Begins == 0; i++) tick(new[]{walker});
        check(shopper.Begins == 1 && (walker.transform.position - sameSide.Approach).sqrMagnitude <= .05f * .05f,
            "el peatón llega andando y activa la visita en el mismo cuerpo");
        check(planner.Find(graph, 0, new[]{sameSide}, path) == null, "un local ocupado no acumula otra visita");
        shopper.CurrentState = PedestrianState.Completed;
        for (int i = 0; i < 19; i++) tick(new[]{walker});
        check(shopper.Begins == 1 && shopper.CurrentState == PedestrianState.Inactive && Math.Abs(walker.transform.position.z) <= .28f,
            "el mismo actor vuelve a la acera después de la visita");
        walker.End();
        BlockedReturn(walkable, sameSide, check, tick);
        ExitHasPriority(walkable, check, tick);
        CheckCustomers(graph, walkable, check, tick);
        CheckVisitDistribution(walkable, check);
        CheckLongApproach(walkable, check, tick);
        EarlyReplacement(walkable, check, tick);
        CheckTransaction(false, check);
        CheckTransaction(true, check);
        CheckServiceCycles(check);
        CheckBarter(check);
        CheckFuelTerminal(check);
        var queue = new CheckoutLanes(1, 1);
        var service = new ShopService("Mercado", queue, 1, 2, 700);
        var motor = new Motor();
        CityPoint[] outside = { new CityPoint(0, 0, 4) }, inside = { new CityPoint(0, 0, -4) };
        var plan = new PedestrianPlan
        {
            Walk = outside, Entry = inside, BrowseStations = inside, Queues = new[]{inside},
            Exit = new[] { inside[0], outside[0] }, OneVisit = true, WalletCents = 1500
        };
        var blocked = new PedestrianRoutine(14, motor, queue, plan, service);
        blocked.Start();
        blocked.Tick(.1f);
        blocked.Tick(.1f);
        blocked.ReturnFromEntrance();
        check(blocked.State == PedestrianState.Leaving && motor.Destination.Z == outside[0].Z && service.Find(14) == null,
            "si la entrada se bloquea libera su reserva y regresa directamente a la acera");
        blocked.Tick(.1f);
        check(blocked.State == PedestrianState.Completed && service.PurchaseCount == 0, "la salida sin entrar completa la visita sin cobro");
    }

    private static void CheckVisitDistribution(SidewalkGraph graph, Action<bool,string> check)
    {
        var closer = new SidewalkVisit(new ShopActivity(), 1, 0, graph.Position(1));
        var farther = new SidewalkVisit(new ShopActivity(), 7, 0, graph.Position(7));
        var visits = new[] { closer, farther };
        var planner = new SidewalkVisitPlanner(3);
        var path = new List<int>();
        check(planner.Find(graph, 0, visits, path) == closer, "a igual demanda se elige el comercio cercano");
        var visitor = new SidewalkWalker();
        closer.Reserve(visitor, SidewalkVisitPlanner.ArrivalSpacing);
        check(!closer.CanDispatch(3), "un comercio con huecos respeta la separación de llegadas");
        closer.Release(visitor, 0f);
        Time.time += SidewalkVisitPlanner.ArrivalSpacing + .1f;
        check(closer.CanDispatch(3) && planner.Find(graph, 0, visits, path) == farther && path.Count == 7,
            "el comercio con más tiempo sin visitas recibe al siguiente peatón aunque esté más lejos");

        int buyers = 0;
        for (int i = 0; i < 100; i++)
        {
            if (farther.WantsToBuy(.8f)) buyers++;
            farther.RecordEntry(.8f);
        }
        check(buyers == 80, "80 de cada 100 visitas intentan comprar y las otras 20 miran");
    }

    private static void CheckLongApproach(SidewalkGraph graph, Action<bool,string> check, Action<SidewalkWalker[]> tick)
    {
        var shop = new SidewalkVisit(new ShopActivity(), 4, 0, new Vector3(8f, .175f, 13.52f));
        var actor = new PedestrianActor();
        var visitor = new SidewalkWalker { Component = actor };
        visitor.Configure(new Animator());
        visitor.Begin(graph, null, shop.Node, 7, new SidewalkVisitPlanner(), new[] { shop }, new PedestrianSettings(), 35, shop);
        for (int i = 0; i < 150 && actor.Begins == 0; i++) tick(new[] { visitor });
        check(actor.Begins == 1 && visitor.IsInsideVisit, "el acceso real máximo de 13,52 m conserva su reserva hasta entrar");
        visitor.End();
    }

    private static void BlockedReturn(SidewalkGraph graph, SidewalkVisit shop, Action<bool,string> check, Action<SidewalkWalker[]> tick)
    {
        var actor = new PedestrianActor();
        var visitor = new SidewalkWalker { Component = actor };
        visitor.Configure(new Animator());
        visitor.Begin(graph, null, shop.Node, 3, new SidewalkVisitPlanner(), new[]{shop}, new PedestrianSettings(),
            31, shop, VisitStart.Door);
        tick(new[]{visitor});
        var obstacle = new Collider { transform = new Transform { position = graph.Position(shop.Node) }, Radius = .50f };
        Physics.Bodies.Add(obstacle);
        actor.CurrentState = PedestrianState.Completed;
        for (int i = 0; i < 65; i++) tick(new[]{visitor});
        check(actor.WantsToBuy == false && visitor.transform.position.x < 1.5f && Math.Abs(visitor.transform.position.z) < .50f,
            "quien mira vuelve por otro punto cuando la salida principal está ocupada");
        Physics.Bodies.Remove(obstacle);
        visitor.End();
    }

    private static void ExitHasPriority(SidewalkGraph graph, Action<bool,string> check, Action<SidewalkWalker[]> tick)
    {
        var activity = new ShopActivity { Entrance = new ShopDoor { Gateway = new Transform { position = new Vector3(8, .175f, 2.2f) } } };
        var shop = new SidewalkVisit(activity, 4, 0, new Vector3(8.85f, .175f, 1.7f), new[]{5});
        var planner = new SidewalkVisitPlanner(3);
        var settings = new PedestrianSettings();
        var leaving = new PedestrianActor();
        var entering = new PedestrianActor();
        var outgoing = new SidewalkWalker { Component = leaving };
        var incoming = new SidewalkWalker { Component = entering };
        outgoing.Begin(graph, null, shop.Node, 6, planner, new[]{shop}, settings, 32, shop, VisitStart.Inside);
        incoming.Begin(graph, null, shop.Node, 7, planner, new[]{shop}, settings, 33, shop, VisitStart.Door);
        outgoing.transform.position = new Vector3(8, .175f, 1.15f);
        var outgoingBody = new Collider { transform = outgoing.transform, Radius = .25f };
        var incomingBody = new Collider { transform = incoming.transform, Radius = .25f };
        Physics.Bodies.Add(outgoingBody);
        Physics.Bodies.Add(incomingBody);
        leaving.CurrentState = PedestrianState.Leaving;
        leaving.HasClearedExit = true; // El cuerpo ya está fuera, pero el destino de la rutina sigue reservado.
        for (int i = 0; i < 16; i++) tick(new[]{outgoing, incoming});
        check(entering.Begins == 0 && incoming.transform.position.x > 9.5f && !incoming.Visiting,
            "el visitante cede la puerta por el tramo alternativo sin esperar sobre el nodo de salida");
        check(leaving.CurrentState == PedestrianState.Leaving && shop.HasExitAtDoor,
            "el visitante que sale conserva prioridad mientras cruza el umbral");
        for (int i = 0; i < 35; i++) tick(new[]{outgoing, incoming});
        check(leaving.CurrentState == PedestrianState.Inactive && Math.Abs(outgoing.transform.position.z) <= .28f
            && Math.Abs(outgoing.transform.position.x - 8) > .3f && !shop.HasExitAtDoor,
            "si el destino está ocupado tras cruzar, la rutina cede el control y el mismo NPC sigue por la acera");
        Physics.Bodies.Remove(outgoingBody);
        Physics.Bodies.Remove(incomingBody);
        outgoing.End();
        incoming.End();
        var nextActor = new PedestrianActor();
        var nextCustomer = new SidewalkWalker { Component = nextActor };
        nextCustomer.Begin(graph, null, shop.Node, 8, planner, new[]{shop}, settings, 34, shop, VisitStart.Sidewalk);
        for (int i = 0; i < 30 && nextActor.Begins == 0; i++) tick(new[]{nextCustomer});
        check(nextActor.Begins == 1 && nextActor.WantsToBuy == false,
            "después de la salida entra el siguiente visitante y puede mirar sin comprar");
        nextCustomer.End();
    }

    // Revisión 23: varios clientes por local, clientes enviados por la población y arranque en la puerta.
    private static void CheckCustomers(SidewalkGraph crossing, SidewalkGraph walkable, Action<bool,string> check, Action<SidewalkWalker[]> tick)
    {
        var shared = new SidewalkVisit(new ShopActivity(), 4, 0, new Vector3(8,.175f,1.7f));
        var planner = new SidewalkVisitPlanner(3);
        var visits = new[]{shared};
        var settings = new PedestrianSettings();
        var path = new List<int>();
        SidewalkWalker Customer() { var w = new SidewalkWalker { Component = new PedestrianActor() }; w.Configure(new Animator()); return w; }

        var blocked = Customer();
        check(!blocked.Begin(crossing, null, 0, 3, planner, visits, settings, 20, shared) && shared.Customers == 0,
            "no envía un cliente que tendría que cruzar la calzada");

        var first = Customer(); var second = Customer();
        bool sent = first.Begin(walkable, null, 0, 4, planner, visits, settings, 21, shared)
            && second.Begin(walkable, null, 8, 5, planner, visits, settings, 22, shared);
        check(sent && shared.Customers == 2 && first.Visiting && second.Visiting, "un local admite varios clientes a la vez");
        check(planner.Find(walkable, 6, visits, path) == null, "separa la siguiente llegada a la puerta");
        Time.time += SidewalkVisitPlanner.ArrivalSpacing + .1f;
        check(planner.Find(walkable, 6, visits, path) == shared, "hay espacio para una tercera llegada escalonada");

        var shopper = (PedestrianActor)first.Component;
        for (int i = 0; i < 150 && shopper.Begins == 0; i++) tick(new[]{first});
        check(shopper.Begins == 1 && (first.transform.position - shared.Approach).sqrMagnitude <= .05f * .05f,
            "el cliente enviado camina por su acera y entra al local");

        var door = Customer();
        bool placed = door.Begin(walkable, null, 9, 6, planner, visits, settings, 23, shared, VisitStart.Door);
        bool startsAtDoor = (door.transform.position - shared.Approach).sqrMagnitude < .0001f;
        tick(new[]{door});
        check(placed && startsAtDoor && ((PedestrianActor)door.Component).Begins == 1 && shared.Customers == 3,
            "al llegar el jugador un cliente ya está entrando por la puerta");
        Time.time += SidewalkVisitPlanner.ArrivalSpacing + .1f;
        check(planner.Find(walkable, 6, visits, path) == null, "respeta la capacidad del local");

        var small = new SidewalkVisit(new ShopActivity { StationCount = 1 }, 4, 0, new Vector3(8,.175f,1.7f));
        var lone = Customer();
        lone.Begin(walkable, null, 0, 7, planner, new[]{small}, settings, 24, small);
        Time.time += SidewalkVisitPlanner.ArrivalSpacing + .1f;
        check(small.Customers == 1 && planner.Find(walkable, 6, new[]{small}, path) == null,
            "nunca admite más clientes que puestos tiene el local");
        lone.End();
        first.End(); second.End(); door.End();
        Time.time += 4.1f; // pausa que deja libre el lugar de quien se va
        check(shared.Customers == 0 && planner.Find(walkable, 6, visits, path) == shared,
            "al terminar cada cliente libera su lugar");

        var passer = Customer();
        passer.Begin(walkable, null, 6, 12, planner, Array.Empty<SidewalkVisit>(), settings, 25);
        Time.time += 3f;
        Vector3 position = passer.transform.position;
        check(passer.TryScheduleVisit(shared) && (passer.transform.position - position).sqrMagnitude < .0001f,
            "un peatón que ya camina recibe una visita sin saltar a la puerta");
        var passerActor = (PedestrianActor)passer.Component;
        for (int i = 0; i < 150 && passerActor.Begins == 0; i++) tick(new[]{passer});
        check(passerActor.Begins == 1, "el peatón termina el tramo y entra desde la acera");
        passer.End();
    }

    private static void EarlyReplacement(SidewalkGraph graph, Action<bool,string> check, Action<SidewalkWalker[]> tick)
    {
        var shop = new SidewalkVisit(new ShopActivity { StationCount = 2 }, 4, 0, new Vector3(8, .175f, 1.7f));
        var planner = new SidewalkVisitPlanner(3);
        var visits = new[]{shop};
        var settings = new PedestrianSettings();
        SidewalkWalker Customer(int id, int node, VisitStart start)
        {
            var walker = new SidewalkWalker { Component = new PedestrianActor() };
            walker.Begin(graph, null, node, id, planner, visits, settings, id, shop, start);
            return walker;
        }

        var finishing = Customer(40, shop.Node, VisitStart.Inside);
        var second = Customer(41, shop.Node, VisitStart.Inside);
        var third = Customer(42, shop.Node, VisitStart.Inside);
        check(!shop.CanDispatch(planner.Capacity) && !shop.CanAdmit(planner.Capacity),
            "un restaurante lleno de clientes que siguen comprando no envía un relevo");
        var actor = (PedestrianActor)finishing.Component;
        actor.CurrentState = PedestrianState.Collecting;
        check(shop.CanDispatch(planner.Capacity) && !shop.CanAdmit(planner.Capacity),
            "el relevo puede empezar a caminar mientras termina el último paso de la compra");

        var early = Customer(43, shop.Node, VisitStart.Sidewalk);
        check(!early.Visiting && !shop.CanAdmit(planner.Capacity),
            "si el relevo llega antes de que haya sitio, continúa por la acera");
        early.End();
        var replacement = Customer(44, 0, VisitStart.Sidewalk);
        check(shop.Customers == 4 && !shop.CanDispatch(planner.Capacity),
            "el local lleno admite un solo relevo en camino y conserva su aforo");

        actor.CurrentState = PedestrianState.Completed;
        var entrants = new[]{finishing, replacement};
        var replacementActor = (PedestrianActor)replacement.Component;
        for (int i = 0; i < 150 && replacementActor.Begins == 0; i++) tick(entrants);
        check(replacementActor.Begins == 1 && actor.CurrentState == PedestrianState.Inactive && shop.Customers == 3,
            "el relevo entra al liberarse el sitio y el cliente saliente sigue su recorrido");
        finishing.End(); second.End(); third.End(); replacement.End();
    }

    private static void CheckServiceCycles(Action<bool, string> check)
    {
        const int capacity = 8;
        var queue = new CheckoutLanes(1, 1);
        var service = new ShopService("Atención", queue, capacity, 0, 100);
        var outside = new[] { new CityPoint(0, 0, 7) };
        var entry = new[] { new CityPoint(0, 0, 1) };
        var stations = new CityPoint[capacity];
        for (int i = 0; i < stations.Length; i++) stations[i] = new CityPoint(i * 1.5f, 0, -2);
        PedestrianRoutine Visitor(int id, float seconds)
        {
            var plan = new PedestrianPlan
            {
                Walk = outside, Entry = entry, BrowseStations = stations, Exit = outside,
                Buys = false, OneVisit = true, ServiceSeconds = seconds, WalletCents = 600
            };
            return new PedestrianRoutine(id, new Motor(), queue, plan, service);
        }
        var visitors = new List<PedestrianRoutine>();
        for (int i = 0; i < capacity; i++)
        {
            var visitor = Visitor(i + 1, 15f + i);
            int station = visitor.BeginInside();
            if (station == i) visitors.Add(visitor);
            visitor.ResumeInside();
        }
        check(visitors.Count == capacity && Visitor(99, 22f).BeginInside() == -1,
            "los ocho puestos son exclusivos y el noveno cliente no invade otro puesto");
        for (int i = 0; i < 10; i++)
            foreach (var visitor in visitors) visitor.Tick(.5f);
        check(visitors.TrueForAll(v => v.State == PedestrianState.UsingService) && service.ServiceCount == 0,
            "los clientes usan el terminal durante su turno antes de pedir la salida");
        for (int i = 0; i < 24; i++)
            foreach (var visitor in visitors) visitor.Tick(.5f);
        var replacement = Visitor(30, 15f);
        replacement.Start();
        for (int i = 0; i < 85; i++)
        {
            foreach (var visitor in visitors) visitor.Tick(.5f);
            replacement.Tick(.5f);
        }
        check(visitors.TrueForAll(v => v.State == PedestrianState.Completed) && replacement.State == PedestrianState.Completed
            && service.ServiceCount == capacity + 1 && service.PurchaseCount == 0 && replacement.WalletCents == 600,
            "ocho visitas y un relevo completan su turno y salida sin comprar ni cobrar dos veces");
        check(!service.CompleteService(30) && service.Find(30) == null, "la salida deja libre el puesto del nuevo cliente");
    }

    private static void CheckFuelTerminal(Action<bool, string> check)
    {
        var lanes = new CheckoutLanes(1, 1);
        var shop = new ShopService("Petro Villa", lanes, 1, 0, 1);
        CityPoint[] stop = { new CityPoint(0, 0, 0) };
        CityPoint[] exit = { new CityPoint(0, 0, 7) };
        PedestrianRoutine Visitor(int id) => new PedestrianRoutine(id, new Motor(), lanes, new PedestrianPlan
        {
            Walk = exit, Entry = stop, BrowseStations = stop, Exit = exit, RequiresServiceContact = true,
            ServiceSeconds = 3.5f, Buys = false, OneVisit = true
        }, shop);
        var customer = Visitor(1);
        customer.Start();
        for (int i = 0; i < 30; i++) customer.Tick(.2f);
        check(customer.WaitingForServiceContact && shop.ServiceCount == 0,
            "Petro Villa espera contacto aunque ya haya pasado la duración de autorización");
        check(customer.ConfirmServiceContact() && !customer.ConfirmServiceContact(), "el toque del terminal se registra una sola vez");
        customer.Tick(3.4f);
        check(shop.ServiceCount == 0 && customer.State == PedestrianState.UsingService, "el terminal completa la autorización después del toque");
        for (int i = 0; i < 5; i++) customer.Tick(.2f);
        check(customer.State == PedestrianState.Completed && shop.ServiceCount == 1 && shop.Find(1) == null,
            "el cliente autorizado sale y deja libre el terminal");
        var blocked = Visitor(2);
        blocked.Start();
        for (int i = 0; i < 60; i++) blocked.Tick(.2f);
        check(blocked.State == PedestrianState.Completed && shop.ServiceCount == 1 && shop.Find(2) == null,
            "una visita sin contacto deja el terminal libre sin registrar carga");
    }

    private static void CheckBarter(Action<bool, string> check)
    {
        var queues = new CheckoutLanes(2, 1);
        var shop = new ShopService("Don Trueque", queues, 3, 0, 3200);
        PedestrianRoutine Visitor(int id, Motor motor = null)
        {
            var outside = new[] { new CityPoint(0, 0, 7) };
            var inside = new[] { new CityPoint(0, 0, -2) };
            return new PedestrianRoutine(id, motor ?? new Motor(), queues, new PedestrianPlan
            {
                Walk = outside, Entry = inside, Exit = outside,
                BrowseStations = new[] { new CityPoint(-2, 0, 0), new CityPoint(0, 0, 0), new CityPoint(2, 0, 0) },
                Counters = new[] { new CityPoint(-4, 0, -4), new CityPoint(4, 0, -4) },
                Barter = true, ServiceSeconds = 1f, OneVisit = true, WalletCents = 600, Buys = false
            }, shop);
        }
        var firstMotor = new Motor();
        var first = Visitor(1, firstMotor);
        var second = Visitor(2);
        var third = Visitor(3);
        foreach (var actor in new[] { first, second, third }) actor.Start();
        for (int i = 0; i < 20; i++)
            foreach (var actor in new[] { first, second, third }) actor.Tick(.2f);
        check(first.State == PedestrianState.Bartering && second.State == PedestrianState.Bartering
            && third.State == PedestrianState.UsingService && third.WalletCents == 600 && shop.ServiceCount == 0,
            "Don Trueque usa dos mostradores exclusivos y no abona mientras espera el canje");
        check(first.AcceptBarterCash() && !first.AcceptBarterCash() && first.WalletCents == 3800
            && first.State == PedestrianState.Bartering && shop.ServiceCount == 1,
            "recibir el billete acredita una sola vez aunque el cliente aún esté guardándolo");
        firstMotor.HasArrived = false;
        check(first.FinishBarter() && first.State == PedestrianState.ClearingCounter
            && shop.IsStationBusy(0) && !shop.TryBegin(4, 600, out _, true),
            "el puesto queda reservado mientras el primer cliente despeja el mostrador");
        check(firstMotor.Destination.Z == 7, "después de guardar el billete va directo a la salida");
        first.Tick(.6f);
        check(shop.IsStationBusy(0) && first.State == PedestrianState.ClearingCounter,
            "si todavía no logra salir del puesto, conserva el turno");
        first.ClearBarterCounter();
        check(first.State == PedestrianState.Leaving && !shop.IsStationBusy(0) && firstMotor.Destination.Z == 7,
            "el primer paso libera el puesto y conserva la meta exterior");
        firstMotor.HasArrived = true;
        second.CancelBarter();
        for (int i = 0; i < 10; i++)
            foreach (var actor in new[] { first, second, third }) actor.Tick(.2f);
        check(first.State == PedestrianState.Completed && second.State == PedestrianState.Completed
            && second.WalletCents == 600 && third.State == PedestrianState.Bartering,
            "el canje cancelado conserva el saldo y cede el mostrador al siguiente cliente");
        check(first.WalletCents == 3800 && !shop.IsStationBusy(0) && shop.TryBegin(4, 600, out _, true),
            "la salida conserva el pago y vuelve a admitir un cliente en el puesto liberado");
        check(third.AcceptBarterCash(), "un relevo puede recibir dinero después del canje anterior");
        third.CancelBarter();
        check(third.WalletCents == 3800 && shop.Find(3) == null && shop.ServiceCount == 2,
            "una interrupción después de recoger el billete conserva el pago y libera el turno");
    }

    private static void CheckTransaction(bool withdrawal, Action<bool,string> check)
    {
        var queue = new CheckoutLanes(1, 1);
        var service = new ShopService(withdrawal ? "Banco" : "Tienda", queue, 1, 2, 700, withdrawal);
        CityPoint[] route = {new CityPoint(0,0,0)};
        var plan = new PedestrianPlan
        {
            Walk = route, Entry = route, BrowseStations = route, Queues = new[]{route}, Exit = route,
            OneVisit = true, WalletCents = 2000
        };
        var visitor = new PedestrianRoutine(8, new Motor(), queue, plan, service);
        bool browsed = false;
        visitor.StateChanged += state => browsed |= state == PedestrianState.Browsing;
        visitor.Start();
        for (int i = 0; i < 300; i++) visitor.Tick(.1f);
        int expectedWallet = withdrawal ? 2700 : 1300;
        check(visitor.State == PedestrianState.Completed && visitor.WalletCents == expectedWallet
            && service.Stock == 1 && service.TillCents == 700 && browsed
            && (withdrawal ? service.WithdrawalCount == 1 && service.PurchaseCount == 0 : service.PurchaseCount == 1 && service.WithdrawalCount == 0),
            withdrawal ? "retira efectivo del banco y completa la visita una vez" : "elige, paga y completa la compra una vez");
        check(queue[0].IndexOf(8) < 0 && service.Find(8) == null, "libera caja y sesión al salir " + (withdrawal ? "del banco" : "de tienda"));
    }
}
